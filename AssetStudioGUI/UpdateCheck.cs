#if NET10_0_OR_GREATER
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Text.Json.Nodes;
using AssetStudio;

namespace AssetStudioGUI;

partial class AssetStudioGUIForm
{
    private static readonly HttpClient Updates = new() { Timeout = TimeSpan.FromSeconds(12) };
    private bool checkingUpdates;

    private void AddUpdateMenu()
    {
        var automatic = new ToolStripMenuItem("Check for updates at startup")
        {
            CheckOnClick = true, Checked = Properties.Settings.Default.CheckForUpdates
        };
        automatic.CheckedChanged += (_, _) =>
        {
            Properties.Settings.Default.CheckForUpdates = automatic.Checked;
            Properties.Settings.Default.Save();
        };
        optionsToolStripMenuItem.DropDownItems.Add(automatic);
        miscToolStripMenuItem.DropDownItems.Add("Check for updates", null, async (_, _) => await CheckUpdates(false));
        if (automatic.Checked) Shown += async (_, _) => await CheckUpdates(true);
    }

    private async Task CheckUpdates(bool silent)
    {
        if (checkingUpdates) return;
        checkingUpdates = true;
        try
        {
            var build = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "build-info.json")));
            string repo = (string)build["repository"];
            long current = (long)build["run"];
            if (current <= 0 || repo == null || !Regex.IsMatch(repo, @"\A[A-Za-z0-9_-]+/[A-Za-z0-9_.-]+\z"))
                throw new InvalidDataException("Invalid GitHub Actions build information.");
            var branch = (string)build["branch"] == "master" ? "master" : "main";
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://api.github.com/repos/{repo}/actions/workflows/build.yml/runs?branch={branch}&event=push&status=success&per_page=1");
            request.Headers.UserAgent.ParseAdd("TAssetStudio/1.0");
            using var response = await Updates.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var runs = JsonNode.Parse(await response.Content.ReadAsStringAsync())["workflow_runs"] as JsonArray;
            if (runs == null || runs.Count == 0) throw new InvalidDataException("No successful build found.");
            long latest = (long)runs[0]["run_number"];
            long id = (long)runs[0]["id"];
            if (latest <= 0 || id <= 0) throw new InvalidDataException("Invalid workflow response.");
            if (latest <= current)
            {
                if (!silent) StatusStripUpdate($"No newer build found (#{current}).");
                return;
            }
            string question = Properties.Settings.Default.ChineseUI ? $"发现新版 #{latest}，打开下载页面？" : $"Build #{latest} is available. Open the download page?";
            if (!IsDisposed && MessageBox.Show(this, question, "TAssetStudio", MessageBoxButtons.YesNo) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo($"https://github.com/{repo}/actions/runs/{id}") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            if (!silent && !IsDisposed) MessageBox.Show(this, ex.Message, "TAssetStudio");
            else Logger.Verbose(ex.Message);
        }
        finally { checkingUpdates = false; }
    }
}
#endif
