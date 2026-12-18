#if NET10_0_OR_GREATER
using AssetStudio;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using static AssetStudioGUI.Studio;

namespace AssetStudioGUI;

partial class AssetStudioGUIForm
{
    private bool loading;
    private readonly Queue<string> recentMessages = new();
    private readonly ToolStripMenuItem abortLoad = new("Abort loading") { Enabled = false };
    private readonly ToolStripMenuItem modelsOnly = new("Filter models only") { CheckOnClick = true };
    private readonly ToolStripMenuItem modelPreview = new("Enable model preview") { CheckOnClick = true, Checked = true };
    private static string Local(string english, string chinese) => Properties.Settings.Default.ChineseUI ? chinese : english;
    private const string MapFilter = "MessagePack|*.map|JSON|*.json|XML|*.xml";

    private ToolStripItem[] BeginLoading()
    {
        loading = true;
        assetsManager.AbortRequested = false;
        var enabled = menuStrip1.Items.Cast<ToolStripItem>().Where(x => x.Enabled).ToArray();
        foreach (var item in enabled) item.Enabled = false;
        abortLoad.Enabled = true;
        return enabled;
    }

    private void EndLoading(ToolStripItem[] enabled)
    {
        loading = false;
        abortLoad.Enabled = false;
        foreach (var item in enabled) item.Enabled = true;
    }

    private void AddWorkspaceTools()
    {
        void Command(ToolStripItemCollection items, string title, Action run) => items.Add(title, null, (_, _) =>
        {
            if (loading) return;
            try { run(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        });
        var tools = miscToolStripMenuItem.DropDownItems;
        menuStrip1.Items.Add(abortLoad);
        abortLoad.Click += (_, _) => assetsManager.AbortRequested = true;
        Command(fileToolStripMenuItem.DropDownItems, "Reset loaded assets", ResetForm);
        Command(fileToolStripMenuItem.DropDownItems, "Export loaded paths…", () => SaveWorkspace("exported_paths.txt", "Text|*.txt", stream =>
        {
            using var writer = new StreamWriter(stream);
            foreach (var p in assetsManager.AssetsFileList.Select(x => x.originalPath ?? x.fullName).Distinct().Order()) writer.WriteLine(p);
        }));
        Command(exportToolStripMenuItem.DropDownItems, "Scene hierarchy JSON…", () => SaveWorkspace("scene.json", "JSON|*.json", stream =>
        {
            static Dictionary<string, object> Children(TreeNodeCollection nodes, int depth)
            {
                if (depth > 256) throw new InvalidDataException("Scene too deep.");
                var result = new Dictionary<string, object>();
                foreach (TreeNode node in nodes)
                {
                    var name = node.Text;
                    for (int i = 2; result.ContainsKey(name); i++) name = $"{node.Text} ({i})";
                    result.Add(name, node.Nodes.Count == 0 ? "" : Children(node.Nodes, depth + 1));
                }
                return result;
            }
            JsonSerializer.Serialize(stream, Children(sceneTreeView.Nodes, 0), new JsonSerializerOptions { WriteIndented = true, MaxDepth = 260 });
        }));
        Command(contextMenuStrip1.Items, "Export selected GO as scene…", () => ExportScenes(GetSelectedAssets()));
        Command(modelToolStripMenuItem.DropDownItems, "Export checked nodes separately…", () => ExportNodes(false));
        Command(modelToolStripMenuItem.DropDownItems, "Export nodes with selected clips…", () => ExportNodes(true));
        Command(tools, "Save asset map…", () => SaveMaps(false));
        Command(tools, "Save both maps…", () => SaveMaps(true));
        Command(tools, "Save CAB map…", () =>
        {
            using var dialog = new SaveFileDialog { Filter = "CAB Map|*.bin", FileName = "cab.bin" };
            if (dialog.ShowDialog(this) == DialogResult.OK) DependencyMap.Save(dialog.FileName, assetsManager.AssetsFileList);
        });
        Command(tools, "Load CAB map…", () =>
        {
            using var dialog = new OpenFileDialog { Filter = "CAB Map|*.bin" };
            using var folder = new FolderBrowserDialog { Description = Local("Select the source root", "请选择资源根目录") };
            if (dialog.ShowDialog(this) == DialogResult.OK && folder.ShowDialog(this) == DialogResult.OK)
                assetsManager.Dependencies = DependencyMap.Load(dialog.FileName, folder.SelectedPath);
            if (dialog.FileName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                assetsManager.CabOffsets = CabMap.FromDependencyMap(dialog.FileName, folder.SelectedPath);
        });
        Command(tools, "Asset browser…", BrowseMap);
        tools.Add("Scan folder for maps…", null, async (_, _) =>
        {
            using var folder = new FolderBrowserDialog();
            using var target = new SaveFileDialog { Filter = MapFilter, FileName = "assets" };
            if (loading || folder.ShowDialog(this) != DialogResult.OK || target.ShowDialog(this) != DialogResult.OK) return;
            var enabled = BeginLoading();
            try
            {
                var source = folder.SelectedPath;
                var output = target.FileName;
                await System.Threading.Tasks.Task.Run(() => AssetMap.ScanFolder(source, output, assetsManager));
                StatusStripUpdate(assetsManager.AbortRequested ? Local("Cancelled", "已取消") : output);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
            finally { EndLoading(enabled); }
        });
        Command(debugMenuItem.DropDownItems, "Recent GUI messages", () =>
        {
            using var window = new Form { Text = Local("Recent GUI messages", "最近界面消息"), Width = 820, Height = 470 };
            lock (recentMessages) window.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, Dock = DockStyle.Fill, Lines = recentMessages.ToArray() });
            window.ShowDialog(this);
        });
        Command(debugMenuItem.DropDownItems, "Clear messages", () =>
        {
            lock (recentMessages) recentMessages.Clear();
            if (!Console.IsOutputRedirected) Console.Clear();
        });
        Command(tools, "Force garbage collection", GC.Collect);
        var events = new ToolStripMenuItem("Logged events");
        debugMenuItem.DropDownItems.Add(events);
        foreach (var level in Enum.GetValues<LoggerEvent>())
        {
            var item = new ToolStripMenuItem(level.ToString()) { Checked = true, CheckOnClick = true };
            item.CheckedChanged += (_, _) => GUILogger.MutedEvents ^= 1 << (int)level;
            events.DropDownItems.Add(item);
        }
        var options = optionsToolStripMenuItem.DropDownItems;
        options.Add(modelsOnly);
        options.Add(modelPreview);
        modelsOnly.CheckedChanged += (_, _) => FilterAssetList();
        var animations = new ToolStripMenuItem("Collect animations") { CheckOnClick = true, Checked = true };
        options.Add(animations);
        var settings = Properties.Settings.Default;
        if (!string.IsNullOrEmpty(settings.WorkspaceOptions))
        {
            try
            {
                var config = JsonSerializer.Deserialize<WorkspaceConfig>(settings.WorkspaceOptions);
                assetsManager.SkipParsing.UnionWith(config.NoParse);
                assetsManager.SkipExport.UnionWith(config.NoExport);
                foreach (var pair in config.Slots) ModelConverter.TextureSlots[pair.Key] = pair.Value;
                foreach (ToolStripMenuItem level in events.DropDownItems)
                    level.Checked = (config.Muted & (1 << (int)Enum.Parse<LoggerEvent>(level.Text))) == 0;
                animations.Checked = ModelConverter.CollectAnimations = config.Animations;
                modelPreview.Checked = config.Preview;
                modelsOnly.Checked = config.Models;
            }
            catch (Exception ex) { Logger.Warning(ex.Message); }
        }
        void SaveOptions()
        {
            settings.WorkspaceOptions = JsonSerializer.Serialize(new WorkspaceConfig(assetsManager.SkipParsing, assetsManager.SkipExport,
                ModelConverter.TextureSlots, animations.Checked, modelPreview.Checked, modelsOnly.Checked, GUILogger.MutedEvents));
            settings.Save();
        }
        foreach (ToolStripMenuItem level in events.DropDownItems) level.CheckedChanged += (_, _) => SaveOptions();
        animations.CheckedChanged += (_, _) => { ModelConverter.CollectAnimations = animations.Checked; SaveOptions(); };
        modelsOnly.CheckedChanged += (_, _) => SaveOptions();
        modelPreview.CheckedChanged += (_, _) => SaveOptions();
        Command(options, "Type settings…", () => { if (ConfigureObjects(false)) SaveOptions(); });
        Command(options, "Texture mappings…", () => { if (ConfigureObjects(true)) SaveOptions(); });
    }

    private record WorkspaceConfig(HashSet<ClassIDType> NoParse, HashSet<ClassIDType> NoExport, Dictionary<string,int> Slots,
        bool Animations, bool Preview, bool Models, int Muted);

    private bool ConfigureObjects(bool textures)
    {
        using var form = new Form { Width = 580, Height = 590, Text = textures ? Local("Texture mappings", "贴图映射") : Local("Type settings (reload required)", "类型设置（重新加载生效）") };
        var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = textures, AllowUserToDeleteRows = textures,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = textures };
        grid.Columns.Add("key", textures ? Local("Property", "材质属性") : Local("Type", "类型"));
        grid.Columns[0].ReadOnly = !textures;
        if (textures)
        {
            string[] slots = ["Diffuse", "Normal", "Specular", "Bump"];
            grid.Columns.Add(new DataGridViewComboBoxColumn { HeaderText = Local("Slot", "贴图用途"), DataSource = slots });
            foreach (var (key, slot) in ModelConverter.TextureSlots) grid.Rows.Add(key, slots[slot]);
        }
        else
        {
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = Local("Parse", "解析") });
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = Local("Export", "导出") });
            foreach (var id in Enum.GetValues<ClassIDType>().Distinct().OrderBy(x => x.ToString()))
                grid.Rows.Add(id, !assetsManager.SkipParsing.Contains(id), !assetsManager.SkipExport.Contains(id));
        }
        var ok = new Button { Dock = DockStyle.Bottom, Text = Local("Apply", "应用"), DialogResult = DialogResult.OK };
        form.Controls.Add(grid); form.Controls.Add(ok);
        if (form.ShowDialog(this) != DialogResult.OK) return false;
        grid.EndEdit();
        if (textures)
        {
            var slots = (string[])((DataGridViewComboBoxColumn)grid.Columns[1]).DataSource;
            var mappings = new Dictionary<string,int>();
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                var key = row.Cells[0].Value?.ToString()?.Trim();
                int slot = Array.IndexOf(slots, row.Cells[1].Value as string);
                if (string.IsNullOrEmpty(key) || slot < 0 || !mappings.TryAdd(key, slot)) throw new InvalidDataException(Local("Invalid or duplicate property.", "属性重复或无效。"));
            }
            ModelConverter.TextureSlots.Clear();
            foreach (var pair in mappings) ModelConverter.TextureSlots.Add(pair.Key, pair.Value);
        }
        else
        {
            assetsManager.SkipParsing.Clear(); assetsManager.SkipExport.Clear();
            foreach (DataGridViewRow row in grid.Rows)
            {
                var id = (ClassIDType)row.Cells[0].Value;
                if (!(bool)row.Cells[1].Value) assetsManager.SkipParsing.Add(id);
                if (!(bool)row.Cells[2].Value) assetsManager.SkipExport.Add(id);
            }
        }
        return true;
    }

    private void SaveWorkspace(string name, string filter, Action<Stream> write)
    {
        using var dialog = new SaveFileDialog { FileName = name, Filter = filter, OverwritePrompt = false };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        using var buffer = new MemoryStream();
        write(buffer);
        using var file = new FileStream(dialog.FileName, FileMode.CreateNew, FileAccess.Write);
        buffer.WriteTo(file);
    }

    private void ExportScenes(IEnumerable<AssetItem> selected)
    {
        var roots = new HashSet<GameObject>();
        foreach (var go in selected.Select(x => x.Asset).OfType<GameObject>())
        {
            var current = go;
            var visited = new HashSet<GameObject>();
            while (current.m_Transform?.m_Father?.TryGet(out var parent) == true && parent.m_GameObject.TryGet(out var next))
            {
                if (!visited.Add(current)) throw new InvalidDataException("Cyclic scene hierarchy.");
                current = next;
            }
            roots.Add(current);
        }
        ExportGroups(roots.Select(root => (root.m_Name, new List<GameObject> { root })), null);
    }

    private void ExportNodes(bool animations)
    {
        var clips = animations ? GetSelectedAssets().Where(x => x.Asset is AnimationClip).ToList() : null;
        if (animations && clips.Count == 0) throw new InvalidOperationException(Local("Select animation clips first.", "请先选择动画。"));
        var groups = new List<(string, List<GameObject>)>();
        foreach (TreeNode node in sceneTreeView.Nodes)
        {
            var objects = new List<GameObject>();
            if (node is GameObjectTreeNode go && go.Checked) objects.Add(go.gameObject);
            else GetSelectedParentNode(node.Nodes, objects);
            if (objects.Count != 0) groups.Add((node.Text, objects));
        }
        ExportGroups(groups, clips);
    }

    private void ExportGroups(IEnumerable<(string Name, List<GameObject> Objects)> groups, List<AssetItem> clips)
    {
        if (!groups.Any()) throw new InvalidOperationException(Local("Select scene objects first.", "请先选择场景对象。"));
        using var dialog = new FolderBrowserDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var folder = Directory.CreateDirectory(Path.Combine(dialog.SelectedPath, $"Scenes-{Guid.NewGuid():N}"));
        int index = 0;
        foreach (var (name, objects) in groups)
        {
            var target = Directory.CreateDirectory(Path.Combine(folder.FullName, (++index).ToString("D4")));
            Exporter.ExportGameObjectMerge(objects, Path.Combine(target.FullName, Exporter.SafeFileName(name) + ".fbx"), clips);
        }
        StatusStripUpdate(folder.FullName);
    }

    private void SaveMaps(bool both)
    {
        using var dialog = new SaveFileDialog { Filter = MapFilter, FileName = "assets" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var rows = visibleAssets.Where(x => x.Asset.reader != null).Select(x => AssetEntry.From(x.Asset, x.Text, x.Container));
        if (both) AssetMap.SaveBoth(dialog.FileName, assetsManager.Options.Profile, rows, assetsManager.AssetsFileList);
        else AssetMap.Save(dialog.FileName, assetsManager.Options.Profile, rows);
    }
}
#endif
