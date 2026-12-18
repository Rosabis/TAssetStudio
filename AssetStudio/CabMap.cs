#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AssetStudio;

// CABMap按偏移读取：同一个物理包可能包含多个CAB，每个CAB记录在文件的指定偏移。
// 本类保存 id -> (相对路径, 偏移, 依赖)，并支持只从指定偏移打开单个CAB。
public sealed class CabMap
{
    internal sealed record Entry(string Path, long Offset, string[] References);

    private readonly Dictionary<string, Entry> entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<long>> offsets = new(StringComparer.OrdinalIgnoreCase);

    public int Count => entries.Count;

    public void Add(string id, string path, long offset, IEnumerable<string> references = null)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(path) || offset < 0)
            throw new InvalidDataException("Invalid CAB entry.");
        var entry = new Entry(path, offset, references?.ToArray() ?? []);
        if (!entries.TryAdd(id, entry))
            throw new InvalidDataException("Duplicate CAB id: " + id);
        if (!offsets.TryGetValue(path, out var set)) offsets[path] = set = new HashSet<long>();
        set.Add(offset);
    }

    public bool TryGet(string id, out string path, out long offset)
    {
        if (entries.TryGetValue(id, out var entry)) { path = entry.Path; offset = entry.Offset; return true; }
        path = null; offset = 0; return false;
    }

    public long[] OffsetsFor(string path) =>
        offsets.TryGetValue(path, out var set) ? set.OrderBy(x => x).ToArray() : [];

    // 根据偏移从同一物理文件中读取单个CAB，避免重复加载整个多CAB包。
    public FileReader OpenAt(string root, string path, long offset)
    {
        var full = DependencyMap.LocalSource(root, path);
        var stream = File.Open(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        try
        {
            if (offset < 0 || offset >= stream.Length) throw new InvalidDataException("CAB offset out of range.");
            stream.Position = offset;
            var window = new OffsetStream(stream, offset, stream.Length - offset);
            stream = null;
            return new FileReader(full, window);
        }
        finally { stream?.Dispose(); }
    }

    public static CabMap FromDependencyMap(string path, string sourceRoot = null)
    {
        var map = Load(path, sourceRoot);
        var result = new CabMap();
        foreach (var (id, entry) in map.entries)
            result.Add(id, entry.Path, entry.Offset, entry.References);
        return result;
    }

    private static CabMap Load(string path, string sourceRoot)
    {
        // DependencyMap.Load validates paths and offsets; the binary form also carries offsets.
        var root = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("CABMap offsets require a .bin index.");
        using var input = File.OpenRead(path);
        using var reader = new BinaryReader(input);
        if (input.Length > 64L * 1024 * 1024) throw new InvalidDataException("Index exceeds 64 MiB.");
        _ = reader.ReadString();
        int count = reader.ReadInt32();
        if (count < 1 || count > input.Length / 14) throw new InvalidDataException("Invalid CAB count.");
        root = Path.GetFullPath(sourceRoot ?? root);
        var map = new CabMap();
        for (int i = 0; i < count; i++)
        {
            string id = reader.ReadString(), name = reader.ReadString();
            long offset = reader.ReadInt64();
            if (string.IsNullOrWhiteSpace(id) || offset < 0) throw new InvalidDataException("Invalid CAB entry.");
            int deps = reader.ReadInt32();
            if (deps < 0 || deps > input.Length - input.Position) throw new InvalidDataException("Invalid dependency count.");
            var references = new string[deps];
            for (int j = 0; j < deps; j++) references[j] = reader.ReadString();
            var full = DependencyMap.LocalSource(root, name);
            map.Add(id, Path.GetRelativePath(root, full), offset, references);
        }
        if (input.Position != input.Length) throw new InvalidDataException("Unexpected CAB data.");
        return map;
    }
}
#endif
