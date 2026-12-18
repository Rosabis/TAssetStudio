#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AssetStudioGUI;

partial class AssetStudioGUIForm
{
    private readonly ToolStripMenuItem miscToolStripMenuItem = new("Tools");

    private void AddDesktopCommands()
    {
        menuStrip1.Items.Add(miscToolStripMenuItem);
        modelToolStripMenuItem.DropDownItems.Add("Export checked models as OBJ", null, ExportCheckedObj);
        modelToolStripMenuItem.DropDownItems.Add("Export to Blender", null, ExportToBlender);
        void Related(string title, bool scene)
        {
            var menu = new ToolStripMenuItem(title);
            menu.DropDownItems.Add("All assets", null, (_, _) => ExportRelatedAssets(scene, false));
            menu.DropDownItems.Add("Selected assets", null, (_, _) => ExportRelatedAssets(scene, true));
            exportToolStripMenuItem.DropDownItems.Add(menu);
        }
        Related("Arknights character art / Spine", false);
        Related("Scene lightmaps", true);
        void Manifest(string label, AssetStudio.ManifestFormat format, bool listOnly = false)
        {
            var menu = new ToolStripMenuItem(label);
            foreach (var scope in new[] { "All assets", "Selected assets", "Filtered assets" })
                menu.DropDownItems.Add(scope, null, async (_, _) =>
                {
                    var assets = scope == "Selected assets" ? GetSelectedAssets() :
                        (scope == "Filtered assets" ? Studio.visibleAssets : Studio.exportableAssets).ToList();
                    if (assets.Count == 0) { StatusStripUpdate("No assets in selection."); return; }
                    var dialog = new OpenFolderDialog { InitialFolder = saveDirectoryBackup };
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    saveDirectoryBackup = dialog.Folder;
                    try
                    {
                        Enabled = false;
                        var result = await System.Threading.Tasks.Task.Run(() => StructuredExport.Write(dialog.Folder, assets, format, listOnly));
                        StatusStripUpdate(result);
                        if (Properties.Settings.Default.openAfterExport) Studio.OpenFolderInExplorer(result);
                    }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
                    finally { Enabled = true; }
                });
            exportToolStripMenuItem.DropDownItems.Add(menu);
        }
        Manifest("Structured + JSON", AssetStudio.ManifestFormat.JSON);
        Manifest("Structured + XML", AssetStudio.ManifestFormat.XML);
        Manifest("Asset list to JSON", AssetStudio.ManifestFormat.JSON, true);
        if (Environment.Is64BitProcess && File.Exists(Path.Combine(AppContext.BaseDirectory, "HpfSys.dll")))
        {
            fileToolStripMenuItem.DropDownItems.Add("Extract HPF…", null, async (_, _) =>
            {
                using var dialog = new OpenFileDialog { Filter = "HPF|*.hpf", Multiselect = true };
                if (dialog.ShowDialog(this) == DialogResult.OK) await ExtractHpf(dialog.FileNames);
            });
            fileToolStripMenuItem.DropDownItems.Add("Extract HPF folder…", null, async (_, _) =>
            {
                var dialog = new OpenFolderDialog();
                if (dialog.ShowDialog(this) == DialogResult.OK) await ExtractHpf(new[] { dialog.Folder });
            });
        }
        AddAssetTools();
        AddWorkspaceTools();
        var profile = new ToolStripMenuItem("Game profile");
        foreach (var game in Enum.GetValues<AssetStudio.GameProfile>())
        {
            var item = new ToolStripMenuItem(game.ToString()) { Checked = game == Studio.assetsManager.Options.Profile };
            item.Click += (_, _) =>
            {
                Studio.assetsManager.Options.Profile = game;
                foreach (ToolStripMenuItem option in profile.DropDownItems) option.Checked = option == item;
                StatusStripUpdate($"{game}: reload files to apply.");
            };
            profile.DropDownItems.Add(item);
        }
        optionsToolStripMenuItem.DropDownItems.Add(profile);
        var decryptGame = new ToolStripMenuItem("Decrypt game");
        var currentGame = Studio.assetsManager.Options.GetGame();
        foreach (var game in AssetStudio.GameManager.GetGames())
        {
            var item = new ToolStripMenuItem(game.Name) { Checked = game.Name == currentGame.Name };
            item.Click += (_, _) =>
            {
                Studio.assetsManager.Options.Game = game;
                foreach (ToolStripMenuItem option in decryptGame.DropDownItems) option.Checked = option == item;
                StatusStripUpdate($"{game.Name}: reload files to apply.");
            };
            decryptGame.DropDownItems.Add(item);
        }
        optionsToolStripMenuItem.DropDownItems.Add(decryptGame);
        var bindPose = new ToolStripMenuItem("Repair skin bind poses") { CheckOnClick = true };
        bindPose.CheckedChanged += (_, _) => AssetStudio.ModelConverter.RepairBindPoses = bindPose.Checked;
        optionsToolStripMenuItem.DropDownItems.Add(bindPose);
        AddUpdateMenu();
        AddLanguageMenu();
        var paths = Environment.GetCommandLineArgs().Skip(1).Where(p => File.Exists(p) || Directory.Exists(p)).ToArray();
        if (paths.Length > 0) Shown += async (_, _) =>
        {
            try { await LoadPaths(paths); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
        };
    }

    private static readonly Dictionary<string, string> translations = new()
    {
        ["Logged events"] = "日志事件", ["Max: "] = "最大值：", ["Available space:"] = "可用空间：",
        ["Cache directory: <program folder>"] = "缓存目录：<程序目录>", ["MonoBehaviour (Fade motion)"] = "MonoBehaviour（淡入淡出动作）",
        ["Scan folder for maps…"] = "扫描文件夹并建立索引…",
        ["Save asset map…"] = "保存资源索引…",
        ["Asset browser…"] = "资源浏览器…",
        ["Reset loaded assets"] = "重置已加载资源",
        ["Export loaded paths…"] = "导出加载路径…",
        ["Scene hierarchy JSON…"] = "场景层级 JSON…",
        ["Export selected GO as scene…"] = "导出选中对象所在场景…",
        ["Export checked nodes separately…"] = "按勾选根节点分别导出…",
        ["Export nodes with selected clips…"] = "按根节点导出并附加所选动画…",
        ["Filter models only"] = "仅显示模型",
        ["Type settings…"] = "类型解析与导出设置…",
        ["Texture mappings…"] = "材质贴图映射…",
        ["Recent GUI messages"] = "最近界面消息",
        ["Clear messages"] = "清空消息和控制台",
        ["Verbose"] = "详细", ["Info"] = "信息", ["Warning"] = "警告", ["Error"] = "错误",
        ["Abort loading"] = "中止加载",
        ["Save CAB map…"] = "保存 CAB 索引…",
        ["Load CAB map…"] = "加载 CAB 索引…",
        ["Save both maps…"] = "同时保存两种索引…",
        ["Show errors only"] = "只显示错误消息",
        ["Force garbage collection"] = "强制垃圾回收",
        ["Enable model preview"] = "启用模型预览",
        ["Collect animations"] = "自动收集动画",
        ["File"] = "文件",
        ["Load file..."] = "加载文件…",
        ["Load folder..."] = "加载文件夹…",
        ["Extract file..."] = "解压文件…",
        ["Extract folder..."] = "解压文件夹…",
        ["Options"] = "选项",
        ["Display all assets"] = "显示全部资源",
        ["Parse assets using their typetree"] = "按类型树解析资源",
        ["Decompress bundles to disk"] = "解压资源包到磁盘",
        ["Build scene hierarchy"] = "构建场景层级",
        ["More options..."] = "更多选项…",
        ["Enable preview"] = "启用预览",
        ["Display asset information"] = "显示资源信息",
        ["Autoplay audio assets"] = "自动播放音频",
        ["Use tree view to display dump"] = "以树状显示转储",
        ["Game-specific options"] = "游戏专用设置",
        ["Custom Unity version"] = "自定义 Unity 版本",
        ["Save current options to disk..."] = "保存当前设置…",
        ["Export options..."] = "导出选项…",
        ["Model"] = "模型",
        ["Export all objects (split)"] = "分开导出全部对象",
        ["Export selected objects (split)"] = "分开导出所选对象",
        ["Export selected objects (split) + selected AnimationClips"] = "分开导出所选对象和动画",
        ["Export selected objects (merge)"] = "合并导出所选对象",
        ["Export selected objects (merge) + selected AnimationClips"] = "合并导出所选对象和动画",
        ["Export"] = "导出",
        ["All assets"] = "全部资源",
        ["Selected assets"] = "所选资源",
        ["Filtered assets"] = "筛选结果",
        ["Animator + selected AnimationClips"] = "动画控制器与所选动画",
        ["Raw"] = "原始数据",
        ["Dump"] = "结构文本",
        ["JSON Dump"] = "JSON 转储",
        ["Live2D Cubism models"] = "Live2D Cubism 模型",
        ["All models"] = "全部模型",
        ["Selected models"] = "选中模型",
        ["Model + selected Fade Motion List"] = "模型与选中淡入淡出动作列表",
        ["Model + selected Fade motions"] = "模型与选中淡入淡出动作",
        ["Model + selected AnimationClip motions"] = "模型与选中动画片段",
        ["Asset list to XML"] = "导出资源列表为 XML",
        ["Filter Type"] = "类型筛选",
        ["All"] = "全部",
        ["Debug"] = "调试",
        ["Show console logger"] = "显示控制台日志",
        ["Show debug messages in console logger"] = "在控制台显示调试消息",
        ["Write log to file"] = "写入日志文件",
        ["Display asset debug info"] = "显示资源调试信息",
        ["Export class structures..."] = "导出类结构…",
        ["About"] = "关于",
        ["Color Theme"] = "配色主题",
        ["Use system setting"] = "跟随系统",
        ["Light"] = "浅色",
        ["Dark"] = "深色",
        ["Scene Hierarchy"] = "场景层级",
        ["Exact search"] = "精确搜索",
        ["Asset List"] = "资源列表",
        ["Name"] = "名称",
        ["Container"] = "容器",
        ["Type"] = "类型",
        ["Size"] = "大小",
        ["Asset Classes"] = "资源类型",
        ["Preview"] = "预览",
        ["Loop"] = "循环",
        ["Stop"] = "停止",
        ["Pause"] = "暂停",
        ["Play"] = "播放",
        ["Related assets"] = "关联资源",
        ["Select all"] = "全选",
        ["Clear selection"] = "清除选择",
        ["Expand all"] = "全部展开",
        ["Collapse all"] = "全部折叠",
        ["Copy text"] = "复制文本",
        ["Export selected assets"] = "导出所选资源",
        ["Dump selected assets"] = "转储所选资源",
        ["Export Animator + selected AnimationClips"] = "导出动画控制器与选中片段",
        ["Export as Live2D model(s)"] = "导出为 Live2D 模型",
        ["Export Live2D model + selected Fade Motion List"] = "导出 Live2D 模型与选中淡入淡出动作列表",
        ["Export Live2D model + selected Fade motions"] = "导出 Live2D 模型与选中淡入淡出动作",
        ["Export Live2D model + selected AnimationClips"] = "导出 Live2D 模型与选中动画片段",
        ["Show parent Texture2D asset"] = "显示所属纹理",
        ["Go to scene hierarchy"] = "定位场景层级",
        ["Show original file"] = "显示原始文件",
        ["Copy name"] = "复制名称",
        ["Copy value"] = "复制值",
        ["Open preview window"] = "独立预览窗口",
        ["Save serialized file as…"] = "序列化文件另存为…",
        ["Replace raw object and save as…"] = "替换原始对象并另存为…",
        ["Load plugin…"] = "加载插件…",
        ["Disable plugins"] = "禁用插件",
        ["Install Lua tools…"] = "安装 Lua 工具…",
        ["Save type trees"] = "保存类型树",
        ["Load type trees"] = "加载类型树",
        ["Save object hashes"] = "保存对象哈希",
        ["Compare object hashes"] = "比较对象哈希",
        ["Extract HPF…"] = "解压 HPF…",
        ["Extract HPF folder…"] = "解压 HPF 文件夹…",
        ["OK"] = "确定",
        ["ExportRaw: Extract raw byte array from MonoBehaviour assets"] = "原始导出：提取脚本字节数组",
        ["Overwrite existing files"] = "覆盖已有文件",
        ["Export in parallel with number of tasks"] = "并行导出任务数",
        ["File name format"] = "文件命名格式",
        ["Export sprites with alpha mask applied (if exists)"] = "导出精灵时应用透明蒙版（如有）",
        ["Open folder after export"] = "导出后打开文件夹",
        ["Try to restore/Use original TextAsset extension name"] = "恢复文本资源的原始扩展名",
        ["Group exported assets by"] = "资源分组依据",
        ["Convert FMOD AudioClip to WAV(PCM)"] = "将 FMOD 音频转换为 WAV (PCM)",
        ["Convert Texture2D"] = "转换二维纹理",
        ["Search for model-related Live2D assets by file name"] = "按文件名查找模型关联的 Live2D 资源",
        ["Group exported models by"] = "模型分组依据",
        ["Motion export method"] = "动作导出方式",
        ["Smooth motions (calc Linear segments as Bezier segments)"] = "平滑动作（将线性段转为贝塞尔曲线）",
        ["Reset"] = "重置",
        ["UV type bindings"] = "UV 类型绑定",
        ["Export all UVs as diffuse maps"] = "将所有 UV 导出为漫反射贴图",
        ["Export blendshape"] = "导出形态键",
        ["Export animations"] = "导出动画",
        ["ScaleFactor"] = "缩放比例",
        ["FBXFormat"] = "FBX 格式",
        ["FBXVersion"] = "FBX 版本",
        ["BoneSize"] = "骨骼大小",
        ["Export skins"] = "导出蒙皮",
        ["FilterPrecision"] = "过滤精度",
        ["All nodes cast to bone"] = "节点转骨骼",
        ["Export all nodes"] = "导出全部节点",
        ["EulerFilter"] = "欧拉角过滤",
        ["Filter textures by name"] = "按名称筛选纹理",
        ["General"] = "通用",
        ["Images"] = "图片",
        ["Keep original sprite sizes"] = "保留精灵原始尺寸",
        ["Dump materials"] = "导出材质数据",
        ["Cancel"] = "取消",
        ["Export options"] = "导出选项",
        ["GUI components"] = "界面组件",
        ["Disk cache"] = "磁盘缓存",
        ["Decompress asset bundles to disk (cache dir)"] = "将资源包解压至磁盘缓存目录",
        ["Select"] = "选择",
        ["Assets"] = "资源",
        ["Asset parsing"] = "资源解析",
        ["Pre-process Mesh assets during loading"] = "加载时预处理网格",
        ["Studio options"] = "工作室设置",
        ["Unity version"] = "Unity 版本",
        ["Custom legacy Unity version:"] = "旧版 Unity 版本：",
        ["Custom Unity version:"] = "指定 Unity 版本：",
        ["Decompression options"] = "解压设置",
        ["Block compression type"] = "数据块压缩类型",
        ["BlockInfo compression type"] = "块信息压缩类型",
        ["Close"] = "关闭",
        ["Save to disk"] = "保存到磁盘",
        ["Apply"] = "应用",
        ["Asset Bundles"] = "资源包",
        ["Meshes"] = "网格",
        ["Tuanjie engine"] = "团结引擎",
        ["Unity mesh"] = "Unity 网格",
        ["Tuanjie mesh"] = "团结网格",
        ["Auto"] = "自动",
        ["Parsing mode"] = "解析方式",
        ["Tools"] = "工具",
        ["Save dependency index"] = "保存依赖索引",
        ["Load resource index"] = "加载资源路径索引",
        ["Disable resource index"] = "停用资源路径索引",
        ["Load dependency index"] = "加载依赖索引",
        ["Disable dependency index"] = "禁用依赖索引",
        ["Repair skin bind poses"] = "修复蒙皮绑定姿势",
        ["Game profile"] = "游戏布局",
        ["Decrypt game"] = "解密游戏",
        ["Check for updates at startup"] = "启动时检查更新",
        ["Check for updates"] = "检查更新",
        ["Asset list to JSON"] = "资源列表导出为 JSON",
        ["Structured + JSON"] = "结构化导出 + JSON",
        ["Structured + XML"] = "结构化导出 + XML",
        ["Arknights character art / Spine"] = "明日方舟立绘 / Spine",
        ["Scene lightmaps"] = "场景光照贴图",
        ["Export checked models as OBJ"] = "导出勾选模型为 OBJ",
        ["Export to Blender"] = "发送到 Blender",
    };

    internal static void TranslateOptions(Control parent)
    {
        if (!Properties.Settings.Default.ChineseUI) return;
        if (parent is Form or TabPage or Label or ButtonBase or GroupBox && translations.TryGetValue(parent.Text, out var text))
            parent.Text = text;
        foreach (Control child in parent.Controls) TranslateOptions(child);
    }

    private void AddLanguageMenu()
    {
        var originals = new Dictionary<ToolStripItem, string>();
        void Collect(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                if (item.Text != null && translations.ContainsKey(item.Text)) originals[item] = item.Text;
                if (item is ToolStripMenuItem menu && menu.HasDropDownItems && menu != filterTypeToolStripMenuItem)
                    Collect(menu.DropDownItems);
            }
        }
        Collect(menuStrip1.Items);
        Collect(contextMenuStrip1.Items);
        Collect(sceneContextMenuStrip.Items);
        Collect(dumpTreeViewContextMenuStrip.Items);
        var columns = assetListView.Columns.Cast<ColumnHeader>().Concat(classesListView.Columns.Cast<ColumnHeader>())
            .ToDictionary(c => c, c => c.Text);
        var tabs = new[] { tabPage1, tabPage2, tabPage3, tabPage4, tabPage5 }.ToDictionary(t => t, t => t.Text);
        var toggle = new ToolStripMenuItem("简体中文 / Chinese") { Checked = Properties.Settings.Default.ChineseUI, CheckOnClick = true };
        optionsToolStripMenuItem.DropDownItems.Add(toggle);
        void Apply()
        {
            string Translate(string text) => toggle.Checked ? translations.GetValueOrDefault(text, text) : text;
            foreach (var (item, original) in originals) item.Text = Translate(original);
            foreach (var (column, original) in columns) column.Text = Translate(original);
            foreach (var (tab, original) in tabs) tab.Text = Translate(original);
            sceneExactSearchCheckBox.Text = Translate("Exact search");
        }
        toggle.CheckedChanged += (_, _) =>
        {
            Properties.Settings.Default.ChineseUI = toggle.Checked;
            Properties.Settings.Default.Save();
            Apply();
        };
        Apply();
    }
}
#endif
