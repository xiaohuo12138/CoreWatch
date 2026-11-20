using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using DesktopMonitor;

internal static class UnifiedSettingsTests
{
    private static int assertions;

    private static object Field(object target, string name)
    {
        return target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
        assertions++;
    }

    private static void VerifyDefaults()
    {
        List<QuickToolDefinition> defaults = QuickToolDefinition.CreateDefaults();
        Check(defaults.Count == 4 && defaults[0].Target == "PowerShell" && defaults[1].Target == "Wsl" &&
            defaults[2].Target == "Calculator" && defaults[3].Target == "Explorer", "默认四个入口与顺序正确");
        Check(QuickToolBar.IconIds.Length == 10 && Array.IndexOf(QuickToolBar.IconIds, "Codex") < 0 &&
            Array.IndexOf(QuickToolBar.IconIds, "Link") < 0 && Array.IndexOf(QuickToolBar.IconIds, "Screenshot") < 0 &&
            Array.IndexOf(QuickToolBar.IconIds, "Application") < 0, "只保留指定十个图标，不再提供旧图案或重复入口");
        List<QuickToolDefinition> legacy = QuickToolDefinition.CreateDefaults();
        legacy[3] = new QuickToolDefinition { Id = "default-settings", Name = "系统设置", Type = "SystemTool", Target = "SystemSettings", IconId = "SystemSettings" };
        legacy.Add(new QuickToolDefinition { Id = "default-codex", Name = "Codex目录", Type = "Folder", Target = @"%USERPROFILE%\.codex", IconId = "CodexHome" });
        List<QuickToolDefinition> migrated = QuickToolDefinition.NormalizeList(legacy);
        Check(migrated.Count == 4 && migrated[3].Target == "Explorer", "未修改旧默认项自动迁移为新四项");
        legacy[4].Name = "我自己的目录";
        migrated = QuickToolDefinition.NormalizeList(legacy);
        Check(migrated.Count == 5 && migrated[4].Name == "我自己的目录" && migrated[4].IconId == "Workspace",
            "自定义目录保留并替换已移除图标");
    }

    private static Button FindButton(Control parent, string text)
    {
        foreach (Control child in parent.Controls)
        {
            Button button = child as Button;
            if (button != null && button.Text == text)
            {
                return button;
            }
            Button found = FindButton(child, text);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    [STAThread]
    private static void Main()
    {
        try
        {
            VerifyDefaults();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "unified-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            UserPreferences saved = null;
            int opened = 0;
            UserPreferences initial = new UserPreferences();
            using (QuickToolEditorForm editor = new QuickToolEditorForm(initial.QuickTools, root, null, 0,
                initial, delegate(UserPreferences preferences) { saved = preferences; return null; }, delegate { opened++; }))
            {
                editor.Show();
                Application.DoEvents();
                TabControl tabs = (TabControl)Field(editor, "settingsTabs");
                Check(tabs.TabPages.Count == 4 && tabs.TabPages[0].Text == "常规设置" &&
                    tabs.TabPages[1].Text == "快捷工具" && tabs.TabPages[2].Text == "配置文件" &&
                    tabs.TabPages[3].Text == "面板文字", "独立面板文字页与原有三个设置页共存");
                Check(editor.ClientSize.Width >= 1000 && editor.ClientSize.Height >= 650 && editor.MaximizeBox, "设置窗口加大且支持最大化");
                ((ComboBox)Field(editor, "refreshSetting")).SelectedIndex = 3;
                ((ComboBox)Field(editor, "transparencySetting")).SelectedIndex = 6;
                ((ComboBox)Field(editor, "sceneSetting")).SelectedIndex = 2;
                ((CheckBox)Field(editor, "topmostSetting")).Checked = false;
                ((CheckBox)Field(editor, "autoHideSetting")).Checked = false;
                Check(initial.RefreshSeconds == 1 && initial.Scene == "Beach" && saved == null, "常规选择也是独立草稿");
                ((ComboBox)Field(editor, "panelFontSetting")).SelectedItem = "Consolas";
                ((NumericUpDown)Field(editor, "panelFontSizeSetting")).Value = 10.5m;
                ((CheckBox)Field(editor, "panelFontBoldSetting")).Checked = false;
                Check(editor.Font.FontFamily.Name == "Noto Sans SC" && initial.PanelFontFamily == "Microsoft YaHei UI" &&
                    initial.PanelFontBold && saved == null, "修改面板字体不改变设置窗口字体或提前改变原配置");
                tabs.SelectedIndex = 2;
                Button open = FindButton(tabs.TabPages[2], "打开配置目录");
                Check(open != null, "配置文件页提供打开目录入口");
                open.PerformClick();
                Check(opened == 1 && saved == null, "打开目录不提前应用设置");
                Check(editor.SaveDraft(), "跨页设置统一保存");
            }
            Check(saved.Scene == "Garden" && saved.RefreshSeconds == 5 && saved.TransparencyPercent == 60 &&
                !saved.AlwaysOnTop && !saved.AutoHide && saved.QuickTools.Count == 4, "保存快照包含所有选项页");
            Check(saved.PanelFontFamily == "Consolas" && saved.PanelFontSize == 10.5f && !saved.PanelFontBold,
                "跨页保存包含独立面板文字样式");
            string path = Path.Combine(root, "settings.json");
            Overlay window = new Overlay(new SettingsStore(path));
            window.Shown += delegate
            {
                try
                {
                    ContextMenuStrip menu = (ContextMenuStrip)Field(window, "menu");
                    int commands = 0;
                    foreach (ToolStripItem item in menu.Items)
                    {
                        if (item is ToolStripSeparator)
                        {
                            continue;
                        }
                        Check(item.Text == "设置" || item.Text == "隐藏 / 显示" || item.Text == "退出", "托盘仅保留管理入口");
                        commands++;
                    }
                    Check(commands == 3, "托盘共三个操作");
                    Check(window.ApplySettings(saved) == null, "看板可统一应用设置快照");
                    Check((SceneKind)Field(window, "currentScene") == SceneKind.Garden &&
                        ((Timer)Field(window, "refreshTimer")).Interval == 5000 && (int)Field(window, "backgroundTransparency") == 60,
                        "场景、刷新、透明度即时生效");
                    Check(!window.TopMost && !((EdgeAutoHide)Field(window, "edgeAutoHide")).Enabled, "窗口行为即时生效");
                    Font valueFont = (Font)Field(window, "valueFont");
                    Check(valueFont.FontFamily.Name == "Consolas" && valueFont.SizeInPoints == 10.5f && !valueFont.Bold,
                        "面板立即采用新字体、字号与字重");
                    UserPreferences loaded = new SettingsStore(path).Load();
                    Check(loaded.Scene == "Garden" && loaded.RefreshSeconds == 5 && loaded.QuickTools.Count == 4,
                        "全部设置已持久化");
                    Check(loaded.PanelFontFamily == "Consolas" && loaded.PanelFontSize == 10.5f && !loaded.PanelFontBold,
                        "实际设置保存保留独立文字样式");
                    Check(window.ApplyQuickTools(QuickToolDefinition.CreateDefaults()) == null &&
                        new SettingsStore(path).Load().PanelFontFamily == "Consolas", "只修改快捷工具不会重置面板字体");
                    using (Overlay restored = new Overlay(new SettingsStore(path)))
                    {
                        Font restoredFont = (Font)Field(restored, "valueFont");
                        Check(restoredFont.FontFamily.Name == "Consolas" && restoredFont.SizeInPoints == 10.5f && !restoredFont.Bold,
                            "重新构造窗口恢复面板文字样式");
                        restored.Show();
                        restored.Close();
                    }
                    Console.WriteLine("Passed " + assertions + " unified settings assertions.");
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
