#if NET10_0_OR_GREATER
using AssetStudio;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using static AssetStudioGUI.Studio;

namespace AssetStudioGUI;

partial class AssetStudioGUIForm
{
    private void BrowseMap()
    {
        using var picker = new OpenFileDialog { Filter = MapFilter };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        var all = AssetMap.Load(picker.FileName);
        var rows = all;
        var initialFolder = Path.GetDirectoryName(picker.FileName);
        var form = new Form { Width = 1080, Height = 660, Text = Local("Asset browser", "资源浏览器"), StartPosition = FormStartPosition.CenterParent };
        var grid = new DataGridView { Dock = DockStyle.Fill, VirtualMode = true, ReadOnly = true, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        var filters = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 5, Height = 36 };
        string[] labels = [Local("Name", "名称"), Local("Container", "容器"), Local("Source", "来源"), "PathID", Local("Type", "类型")];
        var inputs = new List<TextBox>();
        string Cell(AssetEntry row, int i) => i switch { 0 => row.Name ?? "", 1 => row.Container ?? "", 2 => row.Source, 3 => row.PathID.ToString(), _ => row.Type.ToString() };
        foreach (var label in labels)
        {
            grid.Columns.Add(label, label);
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            var box = new TextBox { Dock = DockStyle.Fill, AccessibleName = label, PlaceholderText = label };
            inputs.Add(box); filters.Controls.Add(box);
            box.KeyDown += (_, args) =>
            {
                if (args.KeyCode != Keys.Enter) return;
                args.SuppressKeyPress = true;
                var terms = inputs.Select(x => x.Text.Trim()).ToArray();
                rows = all.Where(row =>
                {
                    for (int i = 0; i < terms.Length; i++)
                        if (terms[i].Length != 0 && !Cell(row, i).Contains(terms[i], StringComparison.OrdinalIgnoreCase)) return false;
                    return true;
                }).ToList();
                grid.RowCount = rows.Count;
                grid.ClearSelection(); grid.Invalidate();
            };
        }
        grid.CellValueNeeded += (_, e) => { if ((uint)e.RowIndex < rows.Count) e.Value = Cell(rows[e.RowIndex], e.ColumnIndex); };
        grid.RowCount = rows.Count;
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
        string[] buttons = [Local("Load selected", "加载选中项"), Local("Export selected", "导出选中项"), Local("Export scenes", "导出场景")];
        foreach (var title in buttons)
        {
            var button = new Button { AutoSize = true, Text = title };
            actions.Controls.Add(button);
            button.Click += async (_, _) =>
            {
                if (grid.SelectedRows.Count == 0 || loading) return;
                var selection = grid.SelectedRows.Cast<DataGridViewRow>().Select(r => rows[r.Index]).ToArray();
                using var root = new FolderBrowserDialog { Description = Local("Confirm the local source folder. This replaces loaded assets.", "选择本地资源根目录，将替换当前加载的资源。"), SelectedPath = initialFolder };
                if (root.ShowDialog(form) != DialogResult.OK) return;
                try
                {
                    var paths = selection.Select(entry =>
                    {
                        var path = DependencyMap.LocalSource(root.SelectedPath, entry.Source);
                        if (!File.Exists(path)) throw new FileNotFoundException(path);
                        return path;
                    }).ToArray();
                    form.Hide();
                    await LoadPaths(paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
                    if (assetsManager.AbortRequested || title == buttons[0]) return;
                    var selectedObjects = AssetMap.SelectEntries(selection, root.SelectedPath,
                        assetsManager.AssetsFileList.SelectMany(file => file.Objects), x => x, true);
                    if (selectedObjects.Any(obj => assetsManager.SkipExport.Contains(obj.type)))
                        throw new InvalidDataException(Local("Export disabled by type settings.", "该类型已禁止导出。"));
                    var known = exportableAssets.ToDictionary(x => x.Asset);
                    var matches = selectedObjects.Select(obj => known.TryGetValue(obj, out var item) ? item :
                        new AssetItem(obj) { Text = string.IsNullOrEmpty(obj.Name) ? $"{obj.type} #{obj.m_PathID}" : obj.Name }).ToList();
                    if (title == buttons[2]) ExportScenes(matches);
                    else
                    {
                        using var dest = new FolderBrowserDialog();
                        if (dest.ShowDialog(this) == DialogResult.OK) Studio.ExportAssets(dest.SelectedPath, matches, ExportType.Convert);
                    }
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message); }
                finally { form.Close(); }
            };
        }
        actions.Controls.Add(new Label { AutoSize = true, Text = Local("Enter to filter", "回车筛选") });
        form.Controls.Add(grid); form.Controls.Add(filters); form.Controls.Add(actions);
        form.Show(this);
    }
}
#endif
