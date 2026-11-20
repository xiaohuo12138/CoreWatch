using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using DesktopMonitor;

internal static class QuietScenesTests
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

    private static void VerifyStories()
    {
        Check(SceneCatalog.Kinds.Length == 5 && SceneCatalog.GetLabel(SceneKind.Pond) == "池塘" &&
            SceneCatalog.GetLabel(SceneKind.Terrace) == "星空", "五个场景名称与入口正确");
        foreach (SceneKind kind in new[] { SceneKind.Pond, SceneKind.Terrace })
        {
            bool valid = true;
            int stages = 0;
            int rows = 0;
            for (double seconds = 0; seconds < 24; seconds += 0.025)
            {
                QuietCatgirlAnimation.FramePlan plan = QuietCatgirlAnimation.GetFramePlan(kind, seconds);
                valid &= plan.Frame >= 0 && plan.Frame < 6 && plan.Row >= 0 && plan.Row < 4 && plan.Baseline == 94 &&
                    plan.Center >= 50 && plan.Center <= 110 && plan.Progress >= 0 && plan.Progress < 1;
                stages |= 1 << (int)plan.Stage;
                rows |= 1 << plan.Row;
            }
            Check(valid && rows == 15 && stages == (kind == SceneKind.Pond ? 31 : 23), kind + " 全周期姿势、素材与动作覆盖有效");
            QuietCatgirlAnimation.FramePlan before = QuietCatgirlAnimation.GetFramePlan(kind, 23.99999);
            QuietCatgirlAnimation.FramePlan after = QuietCatgirlAnimation.GetFramePlan(kind, 24);
            Check(before.Center == after.Center && before.Baseline == after.Baseline, kind + " 循环人物不传送");
            using (ISceneAnimation scene = SceneCatalog.Create(kind))
            using (Bitmap image = new Bitmap(300, 120))
            using (Graphics graphics = Graphics.FromImage(image))
            {
                Color outside = Color.FromArgb(41, 55, 69);
                graphics.Clear(outside);
                scene.Draw(graphics, 15);
                Check(image.GetPixel(20, 110) == outside && image.GetPixel(20, 20) != outside,
                    kind + " 真实素材可解码绘制，且不越过场景范围");
            }
        }
        foreach (double boundary in new[] { 4.0, 10, 14 })
        {
            QuietCatgirlAnimation.FramePlan before = QuietCatgirlAnimation.GetFramePlan(SceneKind.Pond, boundary - 0.00001);
            QuietCatgirlAnimation.FramePlan after = QuietCatgirlAnimation.GetFramePlan(SceneKind.Pond, boundary + 0.00001);
            Check(Math.Abs(before.TargetX - after.TargetX) < 0.01 && Math.Abs(before.TargetY - after.TargetY) < 0.01,
                "钓鱼交互目标在 " + boundary + " 秒动作交界连续");
        }
        Check(QuietCatgirlAnimation.GetFramePlan(SceneKind.Pond, 17).TargetX > QuietCatgirlAnimation.GetFramePlan(SceneKind.Pond, 14).TargetX,
            "小鱼从手边返回池塘");
        Check(QuietCatgirlAnimation.GetFramePlan(SceneKind.Terrace, 14.8).Stage == QuietCatgirlAnimation.StoryStage.Responding,
            "流星对应许愿片段");
        Check(SceneCatalog.GetClockColor(SceneKind.Terrace).R > 220 && SceneCatalog.GetClockColor(SceneKind.Pond).R < 60,
            "夜景浅色时钟与日景深色时钟区分");
    }

    [STAThread]
    private static void Main()
    {
        try
        {
            VerifyStories();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "quiet-scene-test-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(root, "settings.json");
            Overlay window = new Overlay(new SettingsStore(path));
            window.Shown += async delegate
            {
                try
                {
                    await Task.Delay(1400);
                    object sampler = Field(window, "sampler");
                    foreach (SceneKind kind in new[] { SceneKind.Pond, SceneKind.Terrace })
                    {
                        UserPreferences preferences = new SettingsStore(path).Load();
                        using (QuickToolEditorForm settings = new QuickToolEditorForm(preferences.QuickTools, root, null, 0,
                            preferences, window.ApplySettings))
                        {
                            settings.Show();
                            Application.DoEvents();
                            ComboBox scenes = (ComboBox)Field(settings, "sceneSetting");
                            Check(scenes.Items.Count == 5, "统一设置可选择五个场景");
                            scenes.SelectedIndex = Array.IndexOf(SceneCatalog.Kinds, kind);
                            Check(settings.SaveDraft(), kind + " 从设置页保存成功");
                        }
                        Check((SceneKind)Field(window, "currentScene") == kind && new SettingsStore(path).Load().Scene == kind.ToString(),
                            kind + " 立即生效并持久化");
                        Check(object.ReferenceEquals(sampler, Field(window, "sampler")), kind + " 切换不重建采样器");
                    }
                    using (Overlay restored = new Overlay(new SettingsStore(path)))
                    {
                        Check((SceneKind)Field(restored, "currentScene") == SceneKind.Terrace, "下次构造窗口恢复星空");
                        UserPreferences preferences = new SettingsStore(path).Load();
                        using (QuickToolEditorForm settings = new QuickToolEditorForm(preferences.QuickTools, root, null, 0,
                            preferences, restored.ApplySettings))
                        {
                            ComboBox scenes = (ComboBox)Field(settings, "sceneSetting");
                            Check(scenes.SelectedIndex == 4 && scenes.SelectedItem.ToString() == "星空",
                                "旧 Terrace 标识在删除书房后的设置列表中仍正确选中星空");
                        }
                        restored.Show();
                        restored.Close();
                    }
                    EdgeAutoHide docking = (EdgeAutoHide)Field(window, "edgeAutoHide");
                    Rectangle area = Screen.PrimaryScreen.WorkingArea;
                    bool useRight = Cursor.Position.X < area.Left + area.Width / 2;
                    window.Location = new Point(useRight ? area.Right - window.Width - 8 : area.Left + 8, area.Top + 36);
                    docking.DockAfterDrag();
                    docking.EvaluatePointer(new Point(area.Left + area.Width / 2, area.Bottom - 20));
                    Check(docking.IsCollapsed && !((Timer)Field(window, "animationTimer")).Enabled &&
                        ((Timer)Field(window, "refreshTimer")).Enabled, "新场景隐藏仍暂停动画并继续监控");
                    object sample = Field(window, "latestSample");
                    await Task.Delay(1200);
                    Check(!object.ReferenceEquals(sample, Field(window, "latestSample")), "夜景暂停时数据仍持续更新");
                    Console.WriteLine("Passed " + assertions + " quiet scene assertions.");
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
