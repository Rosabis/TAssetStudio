#if NET10_0_OR_GREATER
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AssetStudioGUI;

partial class AssetStudioGUIForm
{
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport("HpfSys")]
    private static extern int ExportHpfFiles(string source, long offset, string target, HpfCompletion.Progress progress, bool delete);

    private async Task ExtractHpf(string[] paths)
    {
        if (MessageBox.Show(this, Local("Extract HPF archives with HpfSys into new folders beside the archives?", "使用 HpfSys 将 HPF 解压到源文件旁的新目录？"), "HPF",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            Enabled = false;
            var count = await Task.Run(async () =>
            {
                int completed = 0;
                var files = paths.SelectMany(p => Directory.Exists(p) ? Directory.EnumerateFiles(p, "*.hpf", SearchOption.AllDirectories) : new[] { p }).ToList();
                foreach (var file in files)
                {
                    var dest = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), "exports", $"{Path.GetFileNameWithoutExtension(file)}-{Guid.NewGuid():N}"));
                    try
                    {
                        await HpfCompletion.Run(callback => ExportHpfFiles(Path.GetFullPath(file).Replace('\\', '/'), 0,
                            dest.FullName.Replace('\\', '/'), callback, false), TimeSpan.FromMinutes(30));
                        if (!dest.EnumerateFiles("*", SearchOption.AllDirectories).Any()) throw new IOException("No files extracted.");
                    }
                    catch (Exception ex) { throw new IOException($"{file}: {ex.Message} Check {dest.FullName}.", ex); }
                    completed++;
                }
                return completed;
            });
            StatusStripUpdate($"Extracted {count} HPF archives.");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "HPF"); }
        finally { Enabled = true; }
    }
}
#endif
