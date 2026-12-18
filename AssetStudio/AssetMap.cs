#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using MessagePack;

namespace AssetStudio;

[MessagePackObject]
public sealed class AssetEntry
{
    [Key(0)] public string Name { get; set; }
    [Key(1)] public string Container { get; set; }
    [Key(2)] public string Source { get; set; }
    [Key(3)] public long PathID { get; set; }
    [Key(4)] public ClassIDType Type { get; set; }
    // Legacy maps omit the serialized file name. PathIDs alone are not unique in bundles.
    [Key(5)] public string FileId { get; set; }

    public static AssetEntry From(Object obj, string name, string container) => new()
    {
        Name = name ?? "", Container = container ?? "", Type = obj.type, PathID = obj.m_PathID,
        Source = obj.assetsFile.originalPath ?? obj.assetsFile.fullName, FileId = obj.assetsFile.fileName
    };
}

[MessagePackObject]
public sealed class AssetMap
{
    [Key(0)] public int GameType { get; set; }
    [Key(1)] public List<AssetEntry> AssetEntries { get; set; }
    private static readonly MessagePackSerializerOptions Options = MessagePackSerializerOptions.Standard
        .WithSecurity(MessagePackSecurity.UntrustedData).WithCompression(MessagePackCompression.Lz4BlockArray);
    private const int Limit = 64 * 1024 * 1024;

    public static List<T> SelectEntries<T>(IEnumerable<AssetEntry> selected, string root, IEnumerable<T> items, Func<T, Object> asset, bool requireAll)
    {
        var lookup = items.ToLookup(item =>
        {
            var obj = asset(item);
            return ((obj.assetsFile.originalPath ?? obj.assetsFile.fullName).ToUpperInvariant(), obj.m_PathID, obj.type);
        });
        var result = new List<T>();
        foreach (var row in selected)
        {
            var key = (Path.GetFullPath(row.Source, root).ToUpperInvariant(), row.PathID, row.Type);
            var hits = lookup[key].Where(x => string.IsNullOrEmpty(row.FileId) || row.FileId == asset(x).assetsFile.fileName).Take(2).ToList();
            if (hits.Count > 1 || requireAll && hits.Count == 0) throw new InvalidDataException("Missing or ambiguous entry: " + row.Name);
            if (hits.Count == 1) result.Add(hits[0]);
        }
        return result.Distinct().ToList();
    }

    private static List<(List<AssetEntry> rows, List<DependencyMap.Cab> records)> IndexFile(string path, AssetsManager settings)
    {
        var rows = new List<AssetEntry>();
        var records = new List<DependencyMap.Cab>();
        var scanner = new AssetsManager { Indexing = true };
        scanner.Options.Profile = settings.Options.Profile;
        scanner.Options.ParseByTypeTree = settings.Options.ParseByTypeTree;
        scanner.SkipParsing.UnionWith(settings.SkipParsing);
        try
        {
            scanner.IndexFile(path);
            var containers = new Dictionary<Object, string>();
            foreach (var obj in scanner.AssetsFileList.SelectMany(file => file.Objects))
            {
                if (obj is ResourceManager resources)
                    foreach (var pair in resources.m_Container)
                        if (pair.Value.TryGet(out var resource)) containers.TryAdd(resource, pair.Key);
                if (obj is IndexObject index)
                    foreach (var pair in index.AssetMap)
                        if (pair.Value.Object.TryGet(out var resource)) containers.TryAdd(resource, pair.Key);
                if (obj is not AssetBundle bundle) continue;
                foreach (var (name, info) in bundle.m_Container)
                {
                    if (info.asset.TryGet(out var direct)) containers.TryAdd(direct, name);
                    if (info.preloadIndex < 0 || info.preloadSize < 0 || info.preloadIndex > bundle.m_PreloadTable.Count - info.preloadSize) continue;
                    for (int i = 0; i < info.preloadSize; i++)
                        if (bundle.m_PreloadTable[info.preloadIndex + i].TryGet(out var asset)) containers.TryAdd(asset, name);
                }
            }
            foreach (var file in scanner.AssetsFileList)
            {
                records.Add(DependencyMap.Describe(file));
                foreach (var obj in file.Objects)
                {
                    if (settings.SkipExport.Contains(obj.type)) continue;
                    string name = obj switch { NamedObject named => named.m_Name, GameObject go => go.m_Name, _ => null };
                    rows.Add(AssetEntry.From(obj, string.IsNullOrEmpty(name) ? $"{obj.type} #{obj.m_PathID}" : name, settings.Options.ResolveContainer(file, containers.GetValueOrDefault(obj))));
                }
            }
        }
        finally { scanner.Clear(); }
        return [(rows, records)];
    }

    public static void ScanFolder(string folder, string output, AssetsManager settings)
    {
        var root = Path.GetFullPath(folder);
        var cab = Path.ChangeExtension(output, ".bin");
        if (File.Exists(output) || File.Exists(cab)) throw new IOException("Index already exists.");
        var files = Directory.EnumerateFiles(root, "*", new EnumerationOptions
            { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false }).ToList();
        var results = new List<(List<AssetEntry> rows, List<DependencyMap.Cab> records)>[files.Count];
        // Each worker owns its own AssetsManager: bundle readers share temporary buffers, so
        // they must not be shared across threads. Results are merged in file order.
        Parallel.For(0, files.Count, new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2)
        }, i =>
        {
            if (settings.AbortRequested) return;
            results[i] = IndexFile(files[i], settings);
        });
        if (settings.AbortRequested) return;
        var rows = new List<AssetEntry>();
        var records = new List<DependencyMap.Cab>();
        foreach (var result in results)
        {
            if (result == null) continue;
            rows.AddRange(result[0].rows);
            records.AddRange(result[0].records);
        }
        if (settings.AbortRequested) return;
        SavePair(output, settings.Options.Profile, rows, records, root);
    }

    public static void SaveBoth(string path, GameProfile game, IEnumerable<AssetEntry> entries, IEnumerable<SerializedFile> files, string root = null)
        => SavePair(path, game, entries, files.Select(DependencyMap.Describe), root);

    private static void SavePair(string path, GameProfile game, IEnumerable<AssetEntry> entries, IEnumerable<DependencyMap.Cab> records, string root)
    {
        var cab = Path.ChangeExtension(path, ".bin");
        var temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), Guid.NewGuid().ToString("N"));
        var assetTemp = temp + Path.GetExtension(path);
        var cabTemp = temp + ".bin";
        try
        {
            Save(assetTemp, game, entries);
            DependencyMap.SaveRecords(cabTemp, records, root);
            File.Move(assetTemp, path);
            try { File.Move(cabTemp, cab); }
            catch { File.Move(path, assetTemp); throw; }
        }
        finally { File.Delete(assetTemp); File.Delete(cabTemp); }
    }

    public static void Save(string path, GameProfile game, IEnumerable<AssetEntry> entries)
    {
        var rows = entries.ToList();
        if (rows.Count == 0) throw new InvalidDataException("No assets to index.");
        using var buffer = new MemoryStream();
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".map":
                var map = new AssetMap { AssetEntries = rows, GameType = game switch
                {
                    GameProfile.CODM => 73, GameProfile.DBLegends => 74, GameProfile.ExAstris => 41,
                    GameProfile.ShiningNikki => 23, GameProfile.ArknightsEndfield => 34, GameProfile.LoveAndDeepspace => 38,
                    GameProfile.GenshinImpact => 20, GameProfile.HonkaiImpact3 => 21, GameProfile.ZenlessZoneZero => 22,
                    GameProfile.HonkaiStarRail => 24, GameProfile.HonorOfKings => 25, _ => 0
                }};
                MessagePackSerializer.Serialize(buffer, map, Options);
                break;
            case ".json": JsonSerializer.Serialize(buffer, rows); break;
            case ".xml":
                using (var xml = XmlWriter.Create(buffer, new XmlWriterSettings { Indent = true }))
                {
                    xml.WriteStartElement("Assets");
                    foreach (var row in rows)
                        new XElement("Asset", new XElement("Name", row.Name), new XElement("Container", row.Container),
                            new XElement("Type", new XAttribute("id", (int)row.Type), row.Type),
                            new XElement("PathID", row.PathID), new XElement("Source", row.Source),
                            new XElement("FileId", row.FileId)).WriteTo(xml);
                    xml.WriteEndElement();
                }
                break;
            default: throw new InvalidDataException("Expected .map, .xml or .json.");
        }
        if (buffer.Length > Limit) throw new InvalidDataException("Index exceeds 64 MiB.");
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        buffer.WriteTo(output);
    }

    public static List<AssetEntry> Load(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > Limit) throw new InvalidDataException("Index exceeds 64 MiB.");
        List<AssetEntry> rows;
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".map": rows = MessagePackSerializer.Deserialize<AssetMap>(input, Options)?.AssetEntries; break;
            case ".json": rows = JsonSerializer.Deserialize<List<AssetEntry>>(input, Object.JsonOptions); break;
            case ".xml":
                rows = new();
                using (var xml = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                {
                    xml.MoveToContent();
                    xml.ReadStartElement("Assets");
                    while (xml.MoveToContent() == XmlNodeType.Element)
                    {
                        var node = (XElement)XNode.ReadFrom(xml);
                        rows.Add(new AssetEntry { Name = (string)node.Element("Name"), Container = (string)node.Element("Container"),
                            Source = (string)node.Element("Source"), FileId = (string)node.Element("FileId"),
                            PathID = (long)node.Element("PathID"), Type = (ClassIDType)(int)node.Element("Type").Attribute("id") });
                    }
                    xml.ReadEndElement();
                }
                break;
            default: throw new InvalidDataException("Expected .map, .xml or .json.");
        }
        if (rows == null || rows.Count == 0 || rows.Any(r => r == null || string.IsNullOrWhiteSpace(r.Source)))
            throw new InvalidDataException("Invalid or empty asset map.");
        return rows;
    }
}
#endif
