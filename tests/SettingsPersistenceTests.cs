using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using DesktopMonitor;

internal static class SettingsPersistenceTests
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

    private static void VerifyStorage(string directory)
    {
        string path = Path.Combine(directory, "storage", "settings.json");
        SettingsStore store = new SettingsStore(path);
        UserPreferences defaults = store.Load();
        Check(defaults.Scene == "Beach" && defaults.TransparencyPercent == 10 && defaults.RefreshSeconds == 1,
            "缺失配置使用默认档位");
        Check(defaults.AlwaysOnTop && defaults.AutoHide && !defaults.WindowX.HasValue, "缺失配置保留默认开关与位置");
        Check(defaults.PanelFontFamily == "Microsoft YaHei UI" && defaults.PanelFontSize == 9 && defaults.PanelFontBold,
            "缺失字体配置默认采用面板专用微软雅黑加粗");
        Check(!File.Exists(path), "只读取缺失配置不会创建文件");
        UserPreferences expected = new UserPreferences
        {
            Scene = "Garden", TransparencyPercent = 40, RefreshSeconds = 5,
            AlwaysOnTop = false, AutoHide = false, WindowX = -500, WindowY = 80,
            PanelFontFamily = "Noto Sans SC", PanelFontSize = 10, PanelFontBold = false
        };
        Check(store.TrySave(expected), "首次创建设置文件成功");
        UserPreferences loaded = new SettingsStore(path).Load();
        Check(loaded.Scene == "Garden" && loaded.TransparencyPercent == 40 && loaded.RefreshSeconds == 5,
            "新实例恢复全部档位");
        Check(!loaded.AlwaysOnTop && !loaded.AutoHide && loaded.WindowX == -500 && loaded.WindowY == 80,
            "新实例恢复开关及负坐标");
        Check(loaded.PanelFontFamily == "Noto Sans SC" && loaded.PanelFontSize == 10 && !loaded.PanelFontBold,
            "字体、字号和字重均可单独恢复");
        Check(!File.Exists(path + ".tmp"), "保存完成不残留临时文件");
        DateTime sentinel = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, sentinel);
        Check(store.TrySave(expected) && File.GetLastWriteTimeUtc(path) == sentinel, "设置未变化时不重复写盘");
        expected.TransparencyPercent = 50;
        Check(store.TrySave(expected) && new SettingsStore(path).Load().TransparencyPercent == 50, "已有文件安全替换成功");
        File.WriteAllText(path, "{bad json");
        Check(store.Load().Scene == "Beach", "损坏配置可回退默认值");
        File.WriteAllText(path, "{\"Scene\":\"Unknown\",\"RefreshSeconds\":17,\"TransparencyPercent\":133}");
        loaded = store.Load();
        Check(loaded.Scene == "Beach" && loaded.RefreshSeconds == 1 && loaded.TransparencyPercent == 100,
            "非法场景与档位被规范化");
        File.WriteAllText(path, "{\"Scene\":\"Snow\"}");
        loaded = store.Load();
        Check(loaded.Scene == "Snow" && loaded.AlwaysOnTop && loaded.AutoHide && loaded.TransparencyPercent == 10,
            "部分配置缺失字段仍有正确默认值");
        File.WriteAllText(path, "{\"Scene\":\"Study\",\"TransparencyPercent\":40,\"RefreshSeconds\":5,\"QuickTools\":[]}");
        loaded = store.Load();
        Check(loaded.Scene == "Beach" && loaded.TransparencyPercent == 40 && loaded.RefreshSeconds == 5 && loaded.QuickTools.Count == 0,
            "旧书房配置回退海滩且保留其他设置和空工具列表");
        File.WriteAllText(path, "{\"Scene\":\"4\"}");
        Check(store.Load().Scene == "Beach", "旧书房数值不复用为其他场景");
        File.WriteAllText(path, "{\"Scene\":\"Terrace\"}");
        Check(store.Load().Scene == "Terrace", "星空沿用旧 Terrace 标识，无需重新选择");
        File.WriteAllText(path, "{\"PanelFontFamily\":\"CoreWatch-Missing-Font\",\"PanelFontSize\":100,\"PanelFontBold\":true}");
        loaded = store.Load();
        Check(loaded.PanelFontFamily == "Microsoft YaHei UI" && loaded.PanelFontSize == 10.5f && loaded.PanelFontBold,
            "缺失字体和超大字号安全回退，不影响其他设置");
        Check(PanelTextStyle.NormalizeSize(float.NaN) == 9 && PanelTextStyle.NormalizeSize(float.PositiveInfinity) == 9 &&
            PanelTextStyle.NormalizeSize(7) == 8 && PanelTextStyle.NormalizeSize(9.3f) == 9.5f,
            "非法浮点值回退且字号规范为允许的半磅档位");
        string blocked = Path.Combine(directory, "blocked");
        File.WriteAllText(blocked, "a file blocks the directory");
        Check(!new SettingsStore(Path.Combine(blocked, "settings.json")).TrySave(expected), "写入失败可报告且不崩溃");
        Check(SettingsStore.DefaultPath == Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CoreWatch", "settings.json"), "默认路径为用户指定的 LocalAppData 位置");
    }

    [STAThread]
    private static void Main()
    {
        try
        {
            string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            VerifyStorage(directory);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string path = Path.Combine(directory, "ui", "settings.json");
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Point expectedPosition = new Point(area.Left + 70, area.Top + 85);
            Overlay first = new Overlay(new SettingsStore(path));
            first.Shown += delegate
            {
                first.ApplySettings(new UserPreferences
                {
                    AutoHide = false, AlwaysOnTop = false, RefreshSeconds = 5,
                    TransparencyPercent = 40, Scene = "Snow"
                });
                first.Location = expectedPosition;
                first.Close();
            };
            Application.Run(first);

            Overlay second = new Overlay(new SettingsStore(path));
            Check((SceneKind)Field(second, "currentScene") == SceneKind.Snow, "关闭重开恢复雪地场景");
            Check((int)Field(second, "backgroundTransparency") == 40 && ((Timer)Field(second, "refreshTimer")).Interval == 5000,
                "关闭重开恢复透明度和刷新间隔");
            Check(!second.TopMost && !((EdgeAutoHide)Field(second, "edgeAutoHide")).Enabled,
                "关闭重开恢复置顶和自动贴边开关");
            Check(second.Location == expectedPosition, "关闭重开恢复窗口位置");
            Point expandedPosition = Point.Empty;
            second.Shown += delegate
            {
                UserPreferences preferences = new SettingsStore(path).Load();
                preferences.AutoHide = true;
                second.ApplySettings(preferences);
                bool useRight = Cursor.Position.X < area.Left + area.Width / 2;
                second.Location = new Point(useRight ? area.Right - second.Width - 8 : area.Left + 8, area.Top + 85);
                EdgeAutoHide docking = (EdgeAutoHide)Field(second, "edgeAutoHide");
                docking.DockAfterDrag();
                expandedPosition = second.Location;
                docking.EvaluatePointer(new Point(area.Left + area.Width / 2, area.Bottom - 20));
                Check(docking.IsCollapsed && second.Width == 3, "退出前确实处于窄条状态");
                second.Close();
            };
            Application.Run(second);
            UserPreferences hidden = new SettingsStore(path).Load();
            Check(hidden.WindowX == expandedPosition.X && hidden.WindowY == expandedPosition.Y, "收起退出保存展开位置");
            Overlay third = new Overlay(new SettingsStore(path));
            Check(third.Location == expandedPosition && third.Width > 3, "重新启动从展开位置恢复而非窄条坐标");
            third.Shown += delegate { third.Close(); };
            Application.Run(third);
            Console.WriteLine("Passed " + assertions + " settings persistence assertions.");
        }
        catch (Exception error)
        {
            Console.WriteLine(error);
            Environment.ExitCode = 1;
        }
    }
}
