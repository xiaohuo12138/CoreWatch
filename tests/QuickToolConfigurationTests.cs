using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using DesktopMonitor;

internal static class QuickToolConfigurationTests
{
    private static int assertions;

    private static object Field(object target, string name)
    {
        return target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
        assertions++;
    }

    private static QuickToolDefinition Tool(string type, string target)
    {
        return new QuickToolDefinition { Name = "测试", Type = type, Target = target, IconId = "Shortcut" };
    }

    private static void VerifyModels(string root)
    {
        string path = Path.Combine(root, "settings.json");
        File.WriteAllText(path, "{\"Scene\":\"Snow\",\"TransparencyPercent\":30}");
        UserPreferences migrated = new SettingsStore(path).Load();
        Check(migrated.QuickTools.Count == 4 && migrated.Scene == "Snow" && migrated.TransparencyPercent == 30, "旧设置补入四个入口并保留原有设置");
        File.WriteAllText(path, "{\"QuickTools\":[]}");
        Check(new SettingsStore(path).Load().QuickTools.Count == 0, "明确空列表不恢复默认");
        List<QuickToolDefinition> duplicates = QuickToolDefinition.CreateDefaults();
        duplicates[1].Id = duplicates[0].Id;
        List<QuickToolDefinition> repaired = QuickToolDefinition.NormalizeList(duplicates);
        Check(repaired[0].Id != repaired[1].Id, "重复 ID 可修复");
        Check(QuickToolBar.GetPanelHeight(0) == 324 && QuickToolBar.GetPanelHeight(1) == 324 && QuickToolBar.GetPanelHeight(4) == 324,
            "空列表与第一排布局");
        Check(QuickToolBar.GetPanelHeight(5) == 394 && QuickToolBar.GetPanelHeight(8) == 394 &&
            QuickToolBar.GetPanelHeight(9) == 464 && QuickToolBar.GetPanelHeight(12) == 464, "最多三排的边界布局");
        bool rejected = false;
        try
        {
            QuickToolBar.GetPanelHeight(13);
        }
        catch (ArgumentOutOfRangeException)
        {
            rejected = true;
        }
        Check(rejected, "第十三个入口被拒绝");
        QuickToolDefinition folder = Tool("Folder", root);
        ProcessStartInfo folderStart = QuickToolLauncher.CreateStartInfo(folder);
        Check(folderStart.Arguments == "\"" + root + "\"", "带空格和中文的目录完整引用");
        QuickToolDefinition url = Tool("Url", "https://example.com/a?q=x%20y#part");
        Check(QuickToolLauncher.CreateStartInfo(url).FileName == url.Target && QuickToolLauncher.CreateStartInfo(url).UseShellExecute,
            "网页交给默认浏览器，不发起预览网络请求");
        Check(Tool("Url", "file:///C:/Windows/notepad.exe").Validate() != null, "网页类型不混入本地执行协议");
        QuickToolDefinition executable = Tool("Executable", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "notepad.exe"));
        executable.Arguments = "\"C:\\a b\\note.txt\"";
        executable.WorkingDirectory = root;
        ProcessStartInfo program = QuickToolLauncher.CreateStartInfo(executable);
        Check(program.Arguments == executable.Arguments && program.WorkingDirectory == root && program.FileName == executable.Target,
            "EXE 参数与起始目录原样传递");
        executable.WorkingDirectory = "";
        Check(QuickToolLauncher.CreateStartInfo(executable).WorkingDirectory == Path.GetDirectoryName(executable.Target), "空起始目录使用 EXE 目录");
        Check(QuickToolLauncher.CreateStartInfo(Tool("SystemTool", "SystemSettings")).FileName == "ms-settings:", "内置工具白名单可启动");
        bool missing = false;
        try
        {
            QuickToolLauncher.CreateStartInfo(Tool("Folder", Path.Combine(root, "missing")));
        }
        catch (DirectoryNotFoundException)
        {
            missing = true;
        }
        Check(missing && folder.Validate() == null, "运行前检查目录并保留配置");

        string original = Path.Combine(root, "原图.png");
        using (Bitmap image = new Bitmap(40, 20))
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.Transparent);
            graphics.FillRectangle(Brushes.Cyan, 0, 0, 20, 20);
            image.Save(original, System.Drawing.Imaging.ImageFormat.Png);
        }
        QuickToolDefinition picture = folder.Clone();
        picture.PendingIconPath = original;
        List<QuickToolDefinition> imported = ToolIconStore.Import(new[] { picture, picture.Clone() }, root);
        Check(imported[0].CustomIcon == imported[1].CustomIcon && Directory.GetFiles(Path.Combine(root, "icons")).Length == 1,
            "图标按内容去重");
        File.Move(original, Path.Combine(root, "原图已移动.png"));
        using (ToolIconStore icons = new ToolIconStore(root))
        {
            Check(icons.Get(imported[0]) != null, "原图移动后仍能读取托管图标");
            Check(ToolIconStore.ResolveManagedPath(root, "icons/../../outside.png") == null, "托管图标路径限制在 icons 内");
            QuickToolDefinition bad = folder.Clone();
            bad.CustomIcon = "icons/bad.png";
            File.WriteAllText(Path.Combine(root, "icons", "bad.png"), "not an image");
            Check(icons.Get(bad) == null, "损坏图标可回退");
            using (Bitmap preview = new Bitmap(24, 24))
            using (Graphics graphics = Graphics.FromImage(preview))
            {
                QuickToolBar.DrawDefinitionIcon(graphics, bad, icons);
                Check(preview.GetPixel(12, 12).A > 0, "回退图标确实可绘制");
            }
        }
        UserPreferences preferences = new UserPreferences { QuickTools = imported };
        Check(new SettingsStore(path).TrySave(preferences), "按钮和图标引用可保存");
        UserPreferences restored = new SettingsStore(path).Load();
        Check(restored.QuickTools[0].Id == imported[0].Id && restored.QuickTools[0].CustomIcon == imported[0].CustomIcon,
            "按钮顺序、ID 和相对图标路径可恢复");
        Check(!File.ReadAllText(path).Contains("PendingIconPath") && !File.ReadAllText(path).Contains("原图"), "不保存原图绝对路径");
    }

    /// <summary>验证所有选择项都能从程序资源读取并复用缓存，且默认图标升级不覆盖用户图片。</summary>
    private static void VerifyBuiltInIcons(string root)
    {
        using (ToolIconStore icons = new ToolIconStore(root))
        {
            foreach (string id in QuickToolBar.IconIds)
            {
                QuickToolKind kind = (QuickToolKind)Enum.Parse(typeof(QuickToolKind), id);
                Bitmap image = icons.GetBuiltIn(kind);
                Check(image != null && image.Width == 128 && image.Height == 128 && image.GetPixel(0, 0).A == 0,
                    id + " 内嵌图标可解码且外部透明");
                Check(object.ReferenceEquals(image, icons.GetBuiltIn(kind)), id + " 重复绘制复用缓存位图");
            }
        }
        QuickToolDefinition oldExplorer = new QuickToolDefinition
        {
            Id = "default-explorer", Name = "资源管理器", Type = "SystemTool", Target = "Explorer", IconId = "Workspace"
        };
        Check(QuickToolDefinition.NormalizeList(new[] { oldExplorer })[0].IconId == "Explorer",
            "未修改的旧资源管理器默认项升级专用图标");
        oldExplorer.CustomIcon = "icons/user.png";
        QuickToolDefinition custom = QuickToolDefinition.NormalizeList(new[] { oldExplorer })[0];
        Check(custom.IconId == "Workspace" && custom.CustomIcon == "icons/user.png", "升级保留用户自定义图标引用");
        string[] retired = { "Link", "Codex", "Screenshot", "Application" };
        string[] replacements = { "Browser", "Workspace", "Shortcut", "Shortcut" };
        for (int index = 0; index < retired.Length; index++)
        {
            QuickToolDefinition legacy = Tool("Folder", root);
            legacy.IconId = retired[index];
            legacy.CustomIcon = "icons/user.png";
            QuickToolDefinition migrated = QuickToolDefinition.NormalizeList(new[] { legacy })[0];
            Check(migrated.IconId == replacements[index] && migrated.Target == root && migrated.Id == legacy.Id &&
                migrated.CustomIcon == "icons/user.png", retired[index] + " 只替换旧图案引用，保留目标、身份和用户图片");
        }
    }

    /// <summary>覆盖适中图标尺寸、周围留白与点击范围，避免图标撑满列宽或叠加旧按钮框。</summary>
    private static void VerifyLargeIcons(string root)
    {
        string iconPath = Path.Combine(root, "large-icon.png");
        Color iconColor = Color.FromArgb(70, 150, 240);
        using (Bitmap image = new Bitmap(128, 128))
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(iconColor);
            image.Save(iconPath, System.Drawing.Imaging.ImageFormat.Png);
        }
        QuickToolDefinition custom = Tool("Folder", root);
        custom.PendingIconPath = iconPath;
        List<QuickToolDefinition> tools = QuickToolDefinition.CreateDefaults();
        tools[0] = custom;
        using (QuickToolBar toolbar = new QuickToolBar(root))
        using (Bitmap canvas = new Bitmap(300, QuickToolBar.GetPanelHeight(4)))
        using (Graphics graphics = Graphics.FromImage(canvas))
        using (Font font = new Font("Noto Sans SC", 7f))
        {
            toolbar.SetTools(tools);
            Color background = Color.FromArgb(41, 55, 69);
            graphics.Clear(background);
            toolbar.Draw(graphics, font, -1, -1);
            RectangleF first = QuickToolBar.GetBounds(0);
            RectangleF second = QuickToolBar.GetBounds(1);
            Check(canvas.GetPixel((int)first.Left + 48, (int)first.Top + 36).ToArgb() == iconColor.ToArgb() &&
                canvas.GetPixel((int)first.Left + 4, (int)first.Top + 20).ToArgb() == background.ToArgb(),
                "自定义图标适度放大且两侧留白，不撑满整列");
            Check(canvas.GetPixel((int)second.Left, (int)second.Top + 40).ToArgb() == background.ToArgb(),
                "内置图标空白处保持面板背景，不绘制额外按钮底框");
            Check(toolbar.HitTest(new PointF(first.Left + 30, first.Top + 52)) == 0,
                "图标下方名称区域仍可点击同一工具");
            Check(toolbar.HitTest(new PointF(first.Right + 3, first.Top + 40)) == -1,
                "无框图标之间的间隙不会误触");
        }
    }

    private static void VerifyEditor(string root)
    {
        List<QuickToolDefinition> original = QuickToolDefinition.CreateDefaults();
        int saves = 0;
        string editorDirectory = Path.Combine(root, "editor-draft");
        using (QuickToolEditorForm editor = new QuickToolEditorForm(original, editorDirectory, delegate(List<QuickToolDefinition> tools) { saves++; return null; }, 0))
        {
            editor.Show();
            Application.DoEvents();
            ((TabControl)Field(editor, "settingsTabs")).SelectedIndex = 1;
            VerifyButtonLayout(editor);
            VerifyIconPickerLayout(editor);
            VerifyIconPickerSelection(editor, original);
            editor.Size = editor.MinimumSize;
            Application.DoEvents();
            VerifyButtonLayout(editor);
            VerifyIconPickerLayout(editor);
            ((ComboBox)Field(editor, "typeBox")).SelectedIndex = 3;
            ((ComboBox)Field(editor, "iconMode")).SelectedIndex = 1;
            Application.DoEvents();
            VerifyButtonLayout(editor);
            ((TextBox)Field(editor, "nameBox")).Text = "修改草稿";
            Check(editor.Draft[0].Name == "修改草稿" && original[0].Name == "PowerShell", "编辑器使用独立草稿");
            string id = editor.Draft[0].Id;
            editor.MoveTool(0, 3);
            Check(editor.Draft[3].Id == id, "顺序移动不改变按钮身份");
            while (editor.AddTool())
            {
                // 一直添加到容量上限。
            }
            Check(editor.Draft.Count == 12 && !editor.AddTool(), "编辑器最多十二个按钮");
            editor.RestoreDefaults();
            Check(editor.Draft.Count == 4, "恢复默认只修改草稿");
            editor.Draft[0].PendingIconPath = Path.Combine(root, "原图已移动.png");
            ((ComboBox)Field(editor, "iconMode")).SelectedIndex = 1;
            editor.DialogResult = DialogResult.Cancel;
            editor.Close();
        }
        Check(saves == 0 && original.Count == 4, "取消不会保存或改变运行列表");
        Check(!Directory.Exists(editorDirectory), "取消编辑不会创建配置目录或复制自定义图片");
        using (QuickToolEditorForm editor = new QuickToolEditorForm(original, root, delegate(List<QuickToolDefinition> tools) { saves++; return null; }, 0))
        {
            editor.Show();
            Application.DoEvents();
            for (int index = 0; index < 4; index++)
            {
                editor.DeleteSelected();
            }
            Check(editor.Draft.Count == 0, "支持删除全部按钮");
            Check(editor.SaveDraft() && saves == 1, "空列表可以通过保存回调提交");
        }
    }

    /// <summary>大窗口与最小窗口均保持两行五列，不能因宽度变化新增行或列。</summary>
    private static void VerifyIconPickerLayout(QuickToolEditorForm editor)
    {
        BuiltInIconPicker picker = (BuiltInIconPicker)Field(editor, "iconPicker");
        bool fits = true;
        for (int index = 0; index < QuickToolBar.IconIds.Length; index++)
        {
            Rectangle bounds = picker.GetItemBounds(index);
            fits &= bounds.Width > 0 && bounds.Top >= 0 && bounds.Bottom <= picker.ClientSize.Height &&
                bounds.Right <= picker.ClientSize.Width;
            for (int earlier = 0; earlier < index; earlier++)
            {
                fits &= !bounds.IntersectsWith(picker.GetItemBounds(earlier));
            }
        }
        Check(fits && QuickToolBar.IconIds.Length == 10 && picker.GetItemBounds(4).Top == picker.GetItemBounds(0).Top &&
            picker.GetItemBounds(5).Top > picker.GetItemBounds(0).Top && picker.GetItemBounds(5).Left == picker.GetItemBounds(0).Left &&
            picker.GetItemBounds(9).Top == picker.GetItemBounds(5).Top,
            "十个图标固定两行五列，完整预留行高且不重叠：" + picker.ClientSize +
            " / 末项 " + picker.GetItemBounds(QuickToolBar.IconIds.Length - 1) + " / 首选 " + picker.PreferredSize);
    }

    /// <summary>模拟实际鼠标、键盘及工具切换，选中状态只更新草稿，列表缩略图随之刷新。</summary>
    private static void VerifyIconPickerSelection(QuickToolEditorForm editor, IList<QuickToolDefinition> original)
    {
        BuiltInIconPicker picker = (BuiltInIconPicker)Field(editor, "iconPicker");
        List<Bitmap> thumbnails = (List<Bitmap>)Field(editor, "thumbnails");
        Bitmap before = thumbnails[0];
        Rectangle last = picker.GetItemBounds(QuickToolBar.IconIds.Length - 1);
        typeof(BuiltInIconPicker).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(picker,
            new object[] { new MouseEventArgs(MouseButtons.Left, 1, last.Left + last.Width / 2, last.Top + last.Height / 2, 0) });
        Check(editor.Draft[0].IconId == "Shortcut" && picker.SelectedIndex == QuickToolBar.IconIds.Length - 1 &&
            original[0].IconId == "PowerShell" && !object.ReferenceEquals(before, thumbnails[0]),
            "点击末行图标同步高亮、草稿和列表缩略图，不修改原配置");
        typeof(BuiltInIconPicker).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(picker,
            new object[] { new KeyEventArgs(Keys.Home) });
        Check(picker.SelectedIndex == 0 && editor.Draft[0].IconId == "PowerShell", "键盘选择同步更新草稿");
        typeof(BuiltInIconPicker).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(picker,
            new object[] { new KeyEventArgs(Keys.Down) });
        Check(picker.SelectedIndex == 5 && editor.Draft[0].IconId == "Browser", "向下固定跨越五列选择下一行");
        typeof(BuiltInIconPicker).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(picker,
            new object[] { new KeyEventArgs(Keys.Up) });
        Check(picker.SelectedIndex == 0, "向上固定跨越五列回到原位置");
        ListView list = (ListView)Field(editor, "list");
        list.Items[0].Selected = false;
        list.Items[1].Selected = true;
        Application.DoEvents();
        Check(picker.SelectedIndex == Array.IndexOf(QuickToolBar.IconIds, "Wsl"), "切换工具正确恢复该工具的选中图标");
        list.Items[1].Selected = false;
        list.Items[0].Selected = true;
        ComboBox mode = (ComboBox)Field(editor, "iconMode");
        mode.SelectedIndex = 1;
        Check(!picker.Parent.Visible, "自定义图片模式隐藏内置图标网格");
        mode.SelectedIndex = 0;
        Check(picker.Parent.Visible && editor.Draft[0].IconId == "PowerShell", "切回内置模式保留选中图标");
    }

    private static void VerifyButtonLayout(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            Button button = control as Button;
            if (button != null && button.Visible)
            {
                Size preferred = button.GetPreferredSize(new Size(button.Width, 0));
                Check(button.Height >= preferred.Height && button.Width >= button.MinimumSize.Width,
                    button.Text + " 在当前 DPI 与窗口尺寸下完整容纳文字");
                Check(button.Top >= 0 && button.Bottom <= button.Parent.ClientSize.Height &&
                    button.Left >= 0 && button.Right <= button.Parent.ClientSize.Width,
                    button.Text + " 未超出按钮容器：" + button.Bounds + " / " + button.Parent.ClientSize);
            }
            VerifyButtonLayout(control);
        }
    }

    private static async Task VerifyEditorEntry(Overlay window, Action open)
    {
        bool opened = false;
        bool held = false;
        using (Timer closer = new Timer { Interval = 100 })
        {
            closer.Tick += delegate
            {
                QuickToolEditorForm editor = (QuickToolEditorForm)Field(window, "quickToolEditor");
                if (editor != null)
                {
                    opened = editor.Visible;
                    held = ((EdgeAutoHide)Field(window, "edgeAutoHide")).InteractionSuspended;
                    editor.DialogResult = DialogResult.Cancel;
                    editor.Close();
                    closer.Stop();
                }
            };
            closer.Start();
            open();
            await Task.Delay(300);
            closer.Stop();
        }
        Check(opened && held, "真实入口打开配置窗口并挂起贴边收起");
        Check(!((EdgeAutoHide)Field(window, "edgeAutoHide")).InteractionSuspended, "关闭配置窗口恢复贴边检测");
    }

    [STAThread]
    private static void Main()
    {
        try
        {
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "快捷配置 test " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            VerifyModels(root);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            VerifyBuiltInIcons(root);
            VerifyLargeIcons(root);
            VerifyEditor(root);
            string settings = Path.Combine(root, "overlay", "settings.json");
            Overlay window = new Overlay(new SettingsStore(settings));
            window.Shown += async delegate
            {
                try
                {
                    await Task.Delay(1400);
                    QuickToolBar toolbar = (QuickToolBar)Field(window, "quickToolBar");
                    Check(toolbar.Count == 4, "旧看板默认入口迁移");
                    string beforeEditing = File.ReadAllText(settings);
                    float inputScale = (float)Field(window, "displayScale");
                    typeof(Overlay).GetMethod("OnMouseDown", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(window,
                        new object[] { new MouseEventArgs(MouseButtons.Right, 1, (int)(35 * inputScale), (int)(270 * inputScale), 0) });
                    await Task.Delay(150);
                    Check(Field(window, "quickToolEditor") == null, "面板右键不再打开配置窗口");
                    ToolStripMenuItem trayEntry = null;
                    foreach (ToolStripItem item in ((ContextMenuStrip)Field(window, "menu")).Items)
                    {
                        if (item.Text == "设置")
                        {
                            trayEntry = (ToolStripMenuItem)item;
                        }
                    }
                    Check(trayEntry != null, "托盘提供统一设置入口");
                    await VerifyEditorEntry(window, delegate { trayEntry.PerformClick(); });
                    Check(File.ReadAllText(settings) == beforeEditing && toolbar.Count == 4, "托盘入口取消后配置与运行列表不变");
                    List<QuickToolDefinition> list = new List<QuickToolDefinition>();
                    for (int index = 0; index < 12; index++)
                    {
                        QuickToolDefinition item = Tool("SystemTool", "Notepad");
                        item.Name = "工具" + index;
                        list.Add(item);
                    }
                    EdgeAutoHide docking = (EdgeAutoHide)Field(window, "edgeAutoHide");
                    Rectangle area = Screen.PrimaryScreen.WorkingArea;
                    docking.BeginDrag();
                    window.Location = new Point(area.Left + 70, area.Bottom - window.Height - 8);
                    docking.DockAfterDrag();
                    docking.InteractionSuspended = true;
                    Check(window.ApplyQuickTools(list) == null, "保存十二项并立即应用");
                    float scale = (float)Field(window, "displayScale");
                    Check(toolbar.Count == 12 && window.Height == (int)(464 * scale), "看板展示三排");
                    Check(window.Bottom == area.Bottom, "增加按钮排数保持底部贴边锚点");
                    docking.EvaluatePointer(new Point(area.Right, area.Top));
                    Check(!docking.IsCollapsed, "编辑期间禁止误收起");
                    Check(new SettingsStore(settings).Load().QuickTools[11].Id == list[11].Id, "提交后的顺序已持久化");
                    Check(window.ApplyQuickTools(new List<QuickToolDefinition>()) == null && toolbar.Count == 0 &&
                        window.Height == (int)(324 * scale), "空列表保留托盘配置提示区域");
                    Check(window.ApplyQuickTools(QuickToolDefinition.CreateDefaults()) == null && toolbar.Count == 4,
                        "可恢复当前四个默认入口");
                    QuickToolDefinition custom = Tool("Folder", root);
                    custom.PendingIconPath = Path.Combine(root, "原图已移动.png");
                    Check(window.ApplyQuickTools(new List<QuickToolDefinition> { custom }) == null &&
                        !string.IsNullOrEmpty(new SettingsStore(settings).Load().QuickTools[0].CustomIcon),
                        "实际看板保存时导入自定义图标并持久化相对路径");
                    Check(window.ApplyQuickTools(QuickToolDefinition.CreateDefaults()) == null, "自定义列表可以重新替换");
                    string configurationDirectory = Path.GetDirectoryName(settings);
                    string backup = configurationDirectory + "-backup";
                    Directory.Move(configurationDirectory, backup);
                    File.WriteAllText(configurationDirectory, "block writes for failure test");
                    try
                    {
                        int beforeHeight = window.Height;
                        Check(window.ApplyQuickTools(new List<QuickToolDefinition>()) != null && toolbar.Count == 4 && window.Height == beforeHeight,
                            "保存失败不改变当前按钮或面板高度");
                    }
                    finally
                    {
                        File.Delete(configurationDirectory);
                        Directory.Move(backup, configurationDirectory);
                    }
                    using (Overlay restarted = new Overlay(new SettingsStore(settings)))
                    {
                        Check(((QuickToolBar)Field(restarted, "quickToolBar")).Count == 4, "重新构造窗口恢复已保存按钮");
                        restarted.Show();
                        restarted.Close();
                    }
                    object sample = Field(window, "latestSample");
                    await Task.Delay(1200);
                    Check(!object.ReferenceEquals(sample, Field(window, "latestSample")), "配置变化不打断监控采样");
                    Check(new SettingsStore(settings).Load().Scene == "Beach", "快捷配置不改变其他设置");
                    Console.WriteLine("Passed " + assertions + " configurable tool assertions.");
                }
                catch (Exception error)
                {
                    Console.WriteLine(error);
                    Environment.ExitCode = 1;
                }
                finally
                {
                    window.Close();
                }
            };
            Application.Run(window);
        }
        catch (Exception error)
        {
            Console.WriteLine(error);
            Environment.ExitCode = 1;
        }
    }
}
