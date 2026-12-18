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

    public static void Save(string path, IEnumerable<SerializedFile> sources)
    {
        var root = Path.GetDirectoryName(Path.GetFullPath(path));
        var entries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources)
        {
            var file = source.originalPath ?? source.fullName;
            if (!File.Exists(file)) continue;
            var relative = Path.GetRelativePath(root, file);
            if (!IsLocal(relative)) throw new IOException("Save the index in a parent folder of all input files.");
            if (!entries.TryAdd(source.fileName, relative)) throw new InvalidDataException("Duplicate file ID: " + source.fileName);
        }
        if (entries.Count == 0) throw new InvalidDataException("No source files to index.");
        var content = JsonSerializer.SerializeToUtf8Bytes(entries);
        if (content.Length > 64L * 1024 * 1024) throw new InvalidDataException("Index exceeds 64 MiB.");
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        output.Write(content);
    }

    private static bool IsLocal(string path) => !string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path)
        && !path.Contains(':') && !path.Split('/', '\\').Any(part => part is ".." or "." or "");

    public static DependencyMap Load(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > 64L * 1024 * 1024) throw new InvalidDataException("Index exceeds 64 MiB.");
        var root = Path.GetDirectoryName(Path.GetFullPath(path));
        var map = new DependencyMap();
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(input);
        if (data == null || data.Count == 0) throw new InvalidDataException("Empty dependency index.");
        foreach (var (id, name) in data)
        {
            if (!IsLocal(name) || !map.files.TryAdd(id, Path.GetFullPath(name, root)))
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
