#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using AssetStudio;
#if WINDOWS
namespace AssetStudioGUI;
#else
namespace AssetStudioCLI;
#endif

internal static class StructuredExport
{
    public static string Write(string parent, List<AssetItem> assets, ManifestFormat format, bool listOnly = false)
    {
        if (assets.Count == 0) throw new InvalidOperationException("Select assets first.");
        var root = Directory.CreateDirectory(Path.Combine(parent, $"Assets-{Guid.NewGuid():N}")).FullName;
        var rows = new List<ExportManifest>(assets.Count);
        Progress.Reset();
        try
        {
            foreach (var item in assets)
            {
                var relative = listOnly ? null : ExportManifest.RelativeFolder(item.Type, rows.Count + 1);
                var status = "Listed";
                if (!listOnly)
                {
                    var folder = Directory.CreateDirectory(Path.Combine(root, relative)).FullName;
                    try { status = ConvertAsset(item, folder) ? "Exported" : "Skipped"; }
                    catch (Exception ex)
                    {
                        status = "Failed";
                        Logger.Error($"{item.Text} ({item.m_PathID}): {ex.Message}");
                    }
                }
                rows.Add(new ExportManifest(item.Text, item.Container, item.Type, item.m_PathID,
                    item.SourceFile?.originalPath ?? item.SourceFile?.fullName, item.FullSize, relative, status));
                Progress.Report(rows.Count, assets.Count);
            }
            ExportManifest.Write(root, format, rows);
            return root;
        }
        finally
        {
            Exporter.ClearHash();
            ParallelExporter.ClearHash();
        }
    }

    private static bool ConvertAsset(AssetItem item, string folder)
    {
        if (item.Asset.GetType() == typeof(AssetStudio.Object)) return Exporter.ExportConvertFile(item, folder);
        if (item.Asset is Texture2DArray array)
        {
            bool exported = array.TextureList.Count != 0;
            foreach (var layer in array.TextureList)
                exported &= ParallelExporter.ExportTexture2D(new AssetItem(layer) { Text = layer.m_Name, Container = item.Container }, folder, out _);
            return exported;
        }
        return item.Type is ClassIDType.Texture2D or ClassIDType.Texture2DArrayImage or ClassIDType.AudioClip or ClassIDType.Sprite
            ? ParallelExporter.ParallelExportConvertFile(item, folder, out _)
            : Exporter.ExportConvertFile(item, folder);
    }
}
#endif
