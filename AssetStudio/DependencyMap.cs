#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AssetStudio;

public sealed class DependencyMap
{
    private readonly Dictionary<string, string> files = new(StringComparer.OrdinalIgnoreCase);

    public static void Save(string path, IEnumerable<SerializedFile> sources, string sourceRoot = null)
        => SaveRecords(path, sources.Select(Describe), sourceRoot);

    internal record Cab(string Id, string Path, long Offset, string[] References);
    internal static Cab Describe(SerializedFile file) => new(file.fileName, file.originalPath ?? file.fullName,
        file.BundleOffset, file.m_Externals.Select(x => x.fileName).ToArray());

    internal static void SaveRecords(string path, IEnumerable<Cab> sources, string sourceRoot)
    {
        var root = Path.GetDirectoryName(Path.GetFullPath(path));
        var binary = path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);
        if (sourceRoot != null && binary) root = Path.GetFullPath(sourceRoot);
        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var records = new List<Cab>();
        foreach (var source in sources)
        {
            if (!File.Exists(source.Path)) continue;
            var relative = Path.GetRelativePath(root, source.Path);
            if (!IsLocal(relative)) throw new IOException("Save the index in a parent folder of all input files.");
            if (binary) records.Add(source);
            if (!entries.TryAdd(source.Id, relative)) throw new InvalidDataException("Duplicate file ID: " + source.Id);
        }
        if (entries.Count == 0) throw new InvalidDataException("No source files to index.");
        byte[] content;
        if (binary)
        {
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            writer.Write(root);
            writer.Write(records.Count);
            foreach (var source in records)
            {
                writer.Write(source.Id);
                writer.Write(entries[source.Id]);
                writer.Write(source.Offset);
                writer.Write(source.References.Length);
                foreach (var reference in source.References) writer.Write(reference);
            }
            content = buffer.ToArray();
        }
        else content = JsonSerializer.SerializeToUtf8Bytes(entries);
        if (content.Length > 64L * 1024 * 1024) throw new InvalidDataException("Index exceeds 64 MiB.");
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        output.Write(content);
    }

    private static bool IsLocal(string path) => !string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path)
        && !path.Contains(':') && !path.Split('/', '\\').Any(part => part is ".." or "." or "");

    public static string LocalSource(string root, string source)
    {
        var path = Path.GetFullPath(source, root);
        var relative = Path.GetRelativePath(root, path);
        if (!IsLocal(relative) || path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(source);
        var current = root;
        foreach (var part in relative.Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            if ((Directory.Exists(current) || File.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException(current);
        }
        return path;
    }

    public static DependencyMap Load(string path, string sourceRoot = null)
    {
        using var input = File.OpenRead(path);
        if (input.Length > 64L * 1024 * 1024) throw new InvalidDataException("Index exceeds 64 MiB.");
        var root = Path.GetDirectoryName(Path.GetFullPath(path));
        var map = new DependencyMap();
        if (path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
        {
            // Never trust a map to redirect the loader to another root.
            root = Path.GetFullPath(sourceRoot ?? root);
            using var reader = new BinaryReader(input);
            _ = reader.ReadString();
            int count = reader.ReadInt32();
            if (count < 1 || count > input.Length / 14) throw new InvalidDataException("Invalid CAB count.");
            for (int i = 0; i < count; i++)
            {
                string id = reader.ReadString(), name = reader.ReadString();
                if (string.IsNullOrWhiteSpace(id) || !IsLocal(name) || !map.files.TryAdd(id, LocalSource(root, name)) || reader.ReadInt64() < 0)
                    throw new InvalidDataException("Invalid CAB entry.");
                int dependencies = reader.ReadInt32();
                if (dependencies < 0 || dependencies > input.Length - input.Position) throw new InvalidDataException("Invalid dependency count.");
                for (int j = 0; j < dependencies; j++) _ = reader.ReadString();
            }
            if (input.Position != input.Length) throw new InvalidDataException("Unexpected CAB data.");
            return map;
        }
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(input);
        if (data == null || data.Count == 0) throw new InvalidDataException("Empty dependency index.");
        foreach (var (id, name) in data)
        {
            if (!IsLocal(name) || !map.files.TryAdd(id, LocalSource(root, name)))
                throw new InvalidDataException("Invalid dependency index entry.");
        }
        return map;
    }

    internal IEnumerable<string> Resolve(SerializedFile file)
    {
        foreach (var reference in file.m_Externals)
            if (files.TryGetValue(reference.fileName, out var source) && File.Exists(source)) yield return source;
    }
}
#endif
