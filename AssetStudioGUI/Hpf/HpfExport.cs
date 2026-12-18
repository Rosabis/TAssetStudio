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
    private delegate void HpfProgress(int total, int current, string message);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport("HpfSys")]
    private static extern int ExportHpfFiles(string source, long offset, string target, HpfProgress progress, bool delete);

    private async Task ExtractHpf(string[] paths)
    {
        if (MessageBox.Show(this, "Extract HPF archives with HpfSys into new folders beside the archives?", "HPF",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            Enabled = false;
            var count = await Task.Run(() =>
            {
                int completed = 0;
                var files = paths.SelectMany(p => Directory.Exists(p) ? Directory.EnumerateFiles(p, "*.hpf", SearchOption.AllDirectories) : new[] { p }).ToList();
                foreach (var file in files)
                {
                    var dest = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), "exports", $"{Path.GetFileNameWithoutExtension(file)}-{Guid.NewGuid():N}"));
                    var result = ExportHpfFiles(Path.GetFullPath(file).Replace('\\', '/'), 0, dest.FullName.Replace('\\', '/'), ReportHpf, false);
                    if (result < 0 || !dest.EnumerateFileSystemInfos().Any()) throw new IOException($"HPF returned {result} for {file}. Check {dest.FullName}.");
                    completed++;
                }
                return completed;
            });
            StatusStripUpdate($"Extracted {count} HPF archives.");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "HPF"); }
        finally { Enabled = true; }
    }

    private static readonly HpfProgress ReportHpf = (total, current, _) =>
    {
        if (total > 0 && current >= 0 && current <= total) AssetStudio.Progress.Report(current, total);
    };
}
#endif
