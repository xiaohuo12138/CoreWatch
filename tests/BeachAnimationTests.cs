using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using DesktopMonitor;

internal static class BeachAnimationTests
{
    private static int assertions;

    private static object Field(object target, string name)
    {
        return target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);
    }

    private static void Check(bool condition, string name)
    {
        if (!condition)
        {
            throw new Exception(name);
        }
        assertions++;
    }

    private static void VerifyStory()
    {
        double[] starts = { 0, 7.2, 9.2, 10.7, 16.7, 18.2 };
        BeachCatgirlAnimation.SceneStage[] stages = {
            BeachCatgirlAnimation.SceneStage.Digging, BeachCatgirlAnimation.SceneStage.WalkingToChair,
            BeachCatgirlAnimation.SceneStage.Sitting, BeachCatgirlAnimation.SceneStage.Relaxing,
            BeachCatgirlAnimation.SceneStage.Standing, BeachCatgirlAnimation.SceneStage.WalkingBack
        };
        for (int index = 0; index < starts.Length; index++)
        {
            Check(BeachCatgirlAnimation.GetFramePlan(starts[index] + 0.001).Stage == stages[index], "故事阶段 " + stages[index]);
        }
        Check(BeachCatgirlAnimation.GetFramePlan(20.2).Stage == BeachCatgirlAnimation.SceneStage.Digging, "完整循环后返回铲沙");
        foreach (double boundary in new[] { 7.2, 9.2, 10.7, 16.7, 18.2, 20.2 })
        {
            BeachCatgirlAnimation.FramePlan before = BeachCatgirlAnimation.GetFramePlan(boundary - 0.00001);
            BeachCatgirlAnimation.FramePlan after = BeachCatgirlAnimation.GetFramePlan(boundary + 0.00001);
            Check(Math.Abs(before.Center - after.Center) < 0.01 && Math.Abs(before.Baseline - after.Baseline) < 0.01 &&
                Math.Abs(before.Rotation - after.Rotation) < 0.01 && before.Size == after.Size,
                boundary + " 秒交界无位置、体型和倾角跳变");
        }
        int stagesSeen = 0;
        bool valid = true;
        for (double seconds = 0; seconds < BeachCatgirlAnimation.CycleLength; seconds += 0.025)
        {
            BeachCatgirlAnimation.FramePlan pose = BeachCatgirlAnimation.GetFramePlan(seconds);
            stagesSeen |= 1 << (int)pose.Stage;
            valid &= pose.Frame >= 0 && pose.Frame < 6 && pose.Row >= 0 && pose.Row < 4 &&
                pose.Center >= 64 && pose.Center <= 221 && pose.Baseline >= 89 && pose.Baseline <= 94;
        }
        Check(valid && stagesSeen == 63, "所有阶段的素材索引和场景范围有效");
        for (int shovel = 0; shovel < 4; shovel++)
        {
            Check(BeachCatgirlAnimation.GetFramePlan(shovel * 1.8 + 0.75).Stage == BeachCatgirlAnimation.SceneStage.Digging,
                "第 " + (shovel + 1) + " 铲完整播放");
        }
        BeachCatgirlAnimation.FramePlan rest = BeachCatgirlAnimation.GetFramePlan(13);
        Check(rest.Rotation < -10 && rest.Baseline < 94 && rest.Row == 3, "休息时在躺椅高度后仰喝饮料");
        foreach (double progress in new[] { 0.15, 0.35, 0.65, 0.85 })
        {
            BeachCatgirlAnimation.FramePlan sitting = BeachCatgirlAnimation.GetFramePlan(9.2 + progress * 1.5);
            BeachCatgirlAnimation.FramePlan rising = BeachCatgirlAnimation.GetFramePlan(16.7 + (1 - progress) * 1.5);
            Check(sitting.Frame == rising.Frame && Math.Abs(sitting.Center - rising.Center) < 0.001,
                "坐下和起身共用姿势 " + progress);
        }
    }

    private static void VerifySeasonalStories()
    {
        foreach (SceneKind kind in new[] { SceneKind.Snow, SceneKind.Garden })
        {
            bool valid = true;
            int stages = 0;
            for (double seconds = 0; seconds < 24; seconds += 0.025)
            {
                SeasonalCatgirlAnimation.FramePlan plan = SeasonalCatgirlAnimation.GetFramePlan(kind, seconds);
                stages |= 1 << (int)plan.Stage;
                valid &= plan.Row >= 0 && plan.Row < 4 && plan.Frame >= 0 && plan.Frame < 6 &&
                    plan.Center >= 50 && plan.Center <= 220 && plan.TargetX >= 60 && plan.TargetX <= 250;
            }
            Check(valid && stages == (kind == SceneKind.Snow ? 63 : 31), kind + " 全部剧情阶段、素材和位置有效");
            double[] boundaries = kind == SceneKind.Snow ? new[] { 8.0, 12, 14, 18, 22, 24 } : new[] { 8.0, 12, 16, 20, 24 };
            foreach (double boundary in boundaries)
            {
                SeasonalCatgirlAnimation.FramePlan before = SeasonalCatgirlAnimation.GetFramePlan(kind, boundary - 0.00001);
                SeasonalCatgirlAnimation.FramePlan after = SeasonalCatgirlAnimation.GetFramePlan(kind, boundary + 0.00001);
                Check(Math.Abs(before.Center - after.Center) < 0.01 && Math.Abs(before.Baseline - after.Baseline) < 0.01 &&
                    Math.Abs(before.TargetX - after.TargetX) < 0.01 && Math.Abs(before.TargetY - after.TargetY) < 0.01,
                    kind + " " + boundary + " 秒人物与交互目标连续");
            }
        }
        Check(SeasonalCatgirlAnimation.GetFramePlan(SceneKind.Snow, 2).TargetX > SeasonalCatgirlAnimation.GetFramePlan(SceneKind.Snow, 2).Center,
            "向右推雪球时雪球位于手前");
        Check(SeasonalCatgirlAnimation.GetFramePlan(SceneKind.Snow, 20).TargetX < SeasonalCatgirlAnimation.GetFramePlan(SceneKind.Snow, 20).Center,
            "折返推雪球时雪球随方向换边");
        Check(SeasonalCatgirlAnimation.GetFramePlan(SceneKind.Garden, 14).TargetY > 80, "蝴蝶在蹲下阶段落近花朵");
        Check(SeasonalCatgirlAnimation.GetFramePlan(SceneKind.Garden, 18).TargetX == 233, "休息阶段蝴蝶停到伸出的手边");
    }

    [STAThread]
    private static void Main()
    {
        try
        {
            VerifyStory();
            VerifySeasonalStories();
        }
        catch (Exception error)
        {
            Console.WriteLine(error);
            Environment.ExitCode = 1;
            return;
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string settingsPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "beach-test-" + Guid.NewGuid().ToString("N"), "settings.json");
        Overlay window = new Overlay(new SettingsStore(settingsPath));
        window.Shown += async delegate
        {
            try
            {
                await Task.Delay(1500);
                float scale = (float)Field(window, "displayScale");
                QuickToolBar toolbar = (QuickToolBar)Field(window, "quickToolBar");
                Check(window.ClientSize == new Size((int)(300 * scale), (int)(324 * scale)), "面板适配单排紧凑图标工具区");
                Check(Field(window, "latestSample") != null, "持续获取真实监控数据");
                Check(window.ContextMenuStrip == null, "面板仍无右键设置菜单");
                Check(Overlay.FormatClock(new DateTime(2026, 11, 19, 13, 4, 5)) == "11/19 13:04:05 Thu", "保留单行英文时间格式");
                using (Bitmap before = window.DrawSurface())
                using (Bitmap after = window.DrawSurface())
                using (Graphics graphics = Graphics.FromImage(after))
                {
                    graphics.ScaleTransform(scale, scale);
                    window.DrawHeaderEffect(graphics, 13);
                    Check(before.GetPixel((int)(20 * scale), (int)(120 * scale)) == after.GetPixel((int)(20 * scale), (int)(120 * scale)),
                        "宽幅动画不覆盖监控数据");
                    Check(before.GetPixel((int)(20 * scale), (int)(260 * scale)) == after.GetPixel((int)(20 * scale), (int)(260 * scale)),
                        "宽幅动画不覆盖快捷工具");
                }
                Check(toolbar.Count == 4 && QuickToolBar.GetPanelHeight(4) == 324 && QuickToolBar.GetPanelHeight(12) == 464,
                    "四个默认工具占一排，保留三排上限");
                bool overflowRejected = false;
                try
                {
                    QuickToolBar.GetPanelHeight(13);
                }
                catch (ArgumentOutOfRangeException)
                {
                    overflowRejected = true;
                }
                Check(overflowRejected, "拒绝超出三排的工具数量");
                using (Bitmap measureSurface = window.DrawSurface())
                using (Graphics measure = Graphics.FromImage(measureSurface))
                {
                    for (int index = 0; index < toolbar.Count; index++)
                    {
                        int tool = index;
                        RectangleF bounds = QuickToolBar.GetBounds(index);
                        Check(bounds.Width == 62 && bounds.Height == 62 && bounds.Left >= 14 && bounds.Right <= 286,
                            tool + " 方形图标和下方名称不越界");
                        Check(measure.MeasureString(toolbar.GetLabel(tool), (Font)Field(window, "quickToolFont")).Width <= bounds.Width,
                            tool + " 名称完整容纳");
                        typeof(Overlay).GetMethod("OnMouseDown", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(window,
                            new object[] { new MouseEventArgs(MouseButtons.Left, 1, (int)((bounds.Left + 20) * scale), (int)((bounds.Top + 20) * scale), 0) });
                        Check((int)Field(window, "pressedQuickTool") == tool, tool + " 按钮准确命中");
                        typeof(Overlay).GetMethod("OnMouseUp", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(window,
                            new object[] { new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });
                        Check((int)Field(window, "pressedQuickTool") == -1, tool + " 移出后松开取消点击");
                    }
                }
                Check(toolbar.HitTest(new PointF(79, 270)) == -1, "按钮间隔不会误触");
                Check(System.IO.File.Exists(Overlay.CreateCalculatorStartInfo().FileName), "计算器启动目标存在");
                Check(Overlay.CreateSystemSettingsStartInfo().FileName == "ms-settings:" &&
                    Overlay.CreateSystemSettingsStartInfo().UseShellExecute, "系统设置入口通过 Windows 协议打开主页");
                Check(Overlay.CreatePowerShellStartInfo().WorkingDirectory == Overlay.WorkspacePath, "PowerShell 保持原有工作文件夹");
                object sampler = Field(window, "sampler");
                foreach (SceneKind kind in new[] { SceneKind.Snow, SceneKind.Garden, SceneKind.Beach })
                {
                    window.SelectScene(kind);
                    Check((SceneKind)Field(window, "currentScene") == kind, kind + " 场景立即切换");
                    using (QuickToolEditorForm settings = new QuickToolEditorForm(toolbar.CloneTools(),
                        AppDomain.CurrentDomain.BaseDirectory, delegate { return null; }, 0, new UserPreferences { Scene = kind.ToString() }))
                    {
                        Check(settings.GetPreferencesDraft().Scene == kind.ToString(), kind + " 在统一设置中正确恢复");
                    }
                    Check(object.ReferenceEquals(sampler, Field(window, "sampler")), kind + " 切换不重建监控采样器");
                    object scene = Field(window, "sceneAnimation");
                    window.SelectScene(kind);
                    Check(object.ReferenceEquals(scene, Field(window, "sceneAnimation")), kind + " 重复选择不重置故事");
                }
                EdgeAutoHide docking = (EdgeAutoHide)Field(window, "edgeAutoHide");
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                bool useRight = Cursor.Position.X < area.Left + area.Width / 2;
                window.Location = new Point(useRight ? area.Right - window.Width - 8 : area.Left + 8, area.Top + 36);
                docking.DockAfterDrag();
                docking.EvaluatePointer(new Point(area.Left + area.Width / 2, area.Bottom - 20));
                Check(docking.IsCollapsed && window.Width == 3, "加高面板仍立即贴边收起");
                Check(!((Timer)Field(window, "animationTimer")).Enabled && ((Timer)Field(window, "refreshTimer")).Enabled,
                    "收起暂停故事但继续采样");
                window.SelectScene(SceneKind.Snow);
                Check(!((Timer)Field(window, "animationTimer")).Enabled && ((Timer)Field(window, "refreshTimer")).Enabled,
                    "隐藏时切换场景仍保持动画暂停和后台采样");
                Stopwatch storyClock = (Stopwatch)Field(window, "animationClock");
                double paused = storyClock.Elapsed.TotalSeconds;
                object sample = Field(window, "latestSample");
                await Task.Delay(1200);
                Check(Math.Abs(storyClock.Elapsed.TotalSeconds - paused) < 0.01, "隐藏时故事相位冻结，不跳过休息或行走");
                Check(!object.ReferenceEquals(sample, Field(window, "latestSample")), "故事暂停期间监控仍实时更新");
                docking.Expand();
                docking.BeginDrag();
                Check(((Timer)Field(window, "animationTimer")).Enabled, "展开从暂停处继续故事");
                Console.WriteLine("Passed " + assertions + " beach story assertions.");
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
}
