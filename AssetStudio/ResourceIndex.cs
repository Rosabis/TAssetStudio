#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AssetStudio;

public sealed class ResourceIndex
{
    private readonly Dictionary<(uint, uint), string> paths = new();
    private readonly Dictionary<string, string> bundles = new(StringComparer.OrdinalIgnoreCase);

    private static string Relative(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 4096 || name.Any(char.IsControl) || name.Contains(':') ||
            name.Split('/', '\\').Any(part => part.Length == 0 || part.EndsWith('.') || part.EndsWith(' ') || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw new InvalidDataException("Invalid relative resource path.");
        return name.Replace('\\', '/');
    }

    public static ResourceIndex Load(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > 64L * 1024 * 1024) throw new InvalidDataException("Resource index exceeds 64 MiB.");
        var index = new ResourceIndex();
        if (Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
        {
            using var json = JsonDocument.Parse(stream);
            var assets = Field(json.RootElement, "Assets").EnumerateObject()
                .ToDictionary(block => block.Name, block => Field(block.Value, "Id").GetUInt32(), StringComparer.Ordinal);
            foreach (var group in Field(json.RootElement, "SubAssets").EnumerateObject())
            {
                if (!assets.TryGetValue(group.Name, out var id)) continue;
                foreach (var entry in group.Value.EnumerateArray())
                {
                    var key = (id, Field(entry, "PathHashLast").GetUInt32());
                    var name = Relative(Field(entry, "Name").GetString());
                    if (!index.paths.TryAdd(key, name) && index.paths[key] != name) index.paths[key] = null;
                }
            }
        }
        else
        {
            bool opbr = Path.GetFileName(path).Equals("ab_list.txt", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(path).Equals(".tsv", StringComparison.OrdinalIgnoreCase);
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
            while (reader.ReadLine() is string line)
            {
                line = line.Trim();
                if (line.Length == 0) continue;
                string key;
                if (opbr)
                {
                    var parts = line.Split((char[])null, 2, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length != 2) throw new InvalidDataException("Expected OPBR name and flag.");
                    line = parts[0];
                    key = Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(line + "__OPBR__"))) + ".unity3d";
                }
                else key = Path.GetFileName(line.Replace('\\', '/'));
                var value = Relative(line);
                if (!index.bundles.TryAdd(key, value) && index.bundles[key] != value) index.bundles[key] = null;
            }
        }
        if (index.paths.Count + index.bundles.Count == 0) throw new InvalidDataException("Empty resource index.");
        return index;
    }

    private static JsonElement Field(JsonElement obj, string name)
    {
        foreach (var field in obj.EnumerateObject())
            if (field.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return field.Value;
        throw new InvalidDataException("Missing index field: " + name);
    }

    public string Resolve(string source, string container)
    {
        if (uint.TryParse(Path.GetFileNameWithoutExtension(source), out var id) &&
            long.TryParse(container, NumberStyles.Integer, CultureInfo.InvariantCulture, out var hash) && hash >= int.MinValue && hash <= uint.MaxValue &&
            paths.TryGetValue((id, unchecked((uint)hash)), out var restored) && restored != null) return restored;
        if (string.IsNullOrEmpty(container) && source != null && bundles.TryGetValue(Path.GetFileName(source), out var bundle) && bundle != null) return bundle;
        return container;
    }
}
#endif
