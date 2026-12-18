#if NET10_0_OR_GREATER
using AssetStudio;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AssetStudioCLI.Options;

internal static class LegacyOptions
{
    public static bool Silent;
    public static HashSet<LoggerEvent> Events;
    public static string MapName = "assets_map";
    public static string MapFormat = "map";
    public static bool SaveCab, SaveAssets, LoadCab, LoadAssets, MapOnly;
    public static string SourceRoot => Directory.Exists(CLIOptions.inputPathList[0]) ? CLIOptions.inputPathList[0] : Path.GetDirectoryName(CLIOptions.inputPathList[0]);
    public static string MapPath(string extension) => Path.Combine(CLIOptions.o_outputFolder.Value, MapName + "." + extension);

    public static string[] Normalize(string[] args)
    {
        var result = new List<string> { args[0] };
        int i = 1;
        if (i < args.Length && !args[i].StartsWith('-')) result.AddRange(["-o", args[i++]]);
        string Next() => i < args.Length && !args[i].StartsWith('-') ? args[i++] : throw new ArgumentException("Missing option value.");
        var format = "json";
        var structured = false;
        while (i < args.Length)
        {
            var token = args[i++];
            var option = token.ToLowerInvariant();
            switch (option)
            {
                case "--types": case "--names": case "--containers": case "--logger_flags":
                    var values = new List<string> { Next() };
                    while (i < args.Length && !args[i].StartsWith('-')) values.Add(args[i++]);
                    if (option == "--types") result.AddRange(["-t", string.Join(',', values)]);
                    else if (option == "--logger_flags")
                    {
                        Events = new();
                        foreach (var name in values.SelectMany(v => v.Split(',')))
                        {
                            if (name.Equals("All", StringComparison.OrdinalIgnoreCase)) { Events.UnionWith(Enum.GetValues<LoggerEvent>()); continue; }
                            if (!Enum.TryParse<LoggerEvent>(name, true, out var level) || !Enum.IsDefined(level)) throw new ArgumentException(name);
                            Events.Add(level);
                        }
                        result.AddRange(["--log-level", "verbose"]);
                    }
                    else
                    {
                        if (!result.Contains("--filter-with-regex")) result.Add("--filter-with-regex");
                        foreach (var value in values) result.AddRange([option == "--names" ? "--filter-by-name" : "--filter-by-container", value]);
                    }
                    break;
                case "--map_type":
                    format = Next().ToLowerInvariant();
                    MapFormat = format switch { "messagepack" => "map", "json" or "xml" => format, _ => throw new ArgumentException(format) };
                    break;
                case "--map_name":
                    MapName = Next();
                    if (MapName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || MapName is "." or ".." || MapName.Contains('\\')) throw new ArgumentException(MapName);
                    break;
                case "--map_op":
                    var ops = Next().ToLowerInvariant().Split(',', StringSplitOptions.TrimEntries);
                    if (ops.Any(o => o is not ("cabmap" or "assetmap" or "both" or "all" or "load" or "none"))) throw new ArgumentException("Unknown map operation.");
                    bool load = ops.Contains("load") || ops.Contains("all");
                    SaveCab = ops.Contains("both") || ops.Contains("all") || ops.Contains("cabmap") && load;
                    SaveAssets = ops.Contains("both") || ops.Contains("all") || ops.Contains("assetmap") && !load;
                    LoadCab = ops.Contains("cabmap") && !load;
                    LoadAssets = ops.Contains("assetmap") && load;
                    MapOnly = !load && (SaveAssets || SaveCab);
                    break;
                case "--structured" when i == args.Length || args[i].StartsWith('-'): structured = true; break;
                case "--silent": Silent = true; break;
                case "--model_obj": result.AddRange(["-m", "obj"]); break;
                case "--keep_sprite_size": result.AddRange(["--sprite-cropping", "spriteRect"]); break;
                case "--ai_file": result.AddRange(["--resource-index", Next()]); break;
                case "--type_trees": result.AddRange(["--type-trees", Next()]); break;
                case "--unity_version": result.AddRange(["--unity-version", Next()]); break;
                case "--dummy_dlls": result.AddRange(["--assembly-folder", Next()]); break;
                case "--export_type":
                    result.AddRange(["-m", Next().ToLowerInvariant() switch { "convert" => "export", "json" => "jsondump", var mode => mode }]); break;
                case "--group_assets":
                    result.AddRange(["-g", Next().ToLowerInvariant() switch { "bytype" => "type", "bycontainer" => "container", "bysource" => "filename", var group => group }]); break;
                case "--query" when i < args.Length: result.AddRange([token, args[i++]]); break;
                default: result.Add(token); break;
            }
        }
        if (structured) result.AddRange(["--structured", format]);
        return result.ToArray();
    }
}
#endif
