using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using DesktopMonitor;

/// <summary>使用隔离配置验证灵动岛状态、边界和设置集成，不启动产品入口或执行快捷工具。</summary>
internal static class DynamicIslandTests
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

    /// <summary>负坐标副屏和较小工作区内，各尺寸必须可见且顶部中心不漂移。</summary>
    private static void VerifyGeometry()
    {
        foreach (Rectangle area in new[] { new Rectangle(0, 0, 1920, 1040),
            new Rectangle(-1280, -120, 1280, 680), new Rectangle(0, 40, 800, 500) })
        {
            foreach (float scale in new[] { 1f, 1.5f, 2f })
            {
                Size body = new Size((int)(300 * scale), (int)(464 * scale));
                Rectangle compact = DynamicIsland.CalculateBounds(area, body, scale, 0);
                Rectangle middle = DynamicIsland.CalculateBounds(area, body, scale, 0.5);
                Rectangle expanded = DynamicIsland.CalculateBounds(area, body, scale, 1);
                Check(area.Contains(compact) && area.Contains(middle) && area.Contains(expanded), "不同 DPI 和负坐标下均不越出工作区");
                Check(compact.Top == area.Top && compact.Top == middle.Top && middle.Top == expanded.Top &&
                    Math.Abs((compact.Left + compact.Width / 2) - (expanded.Left + expanded.Width / 2)) <= 1,
                    "收起及展开均紧贴屏幕顶部并保持中心锚点");
                Check(compact.Width <= middle.Width && middle.Width <= expanded.Width &&
                    compact.Height < middle.Height && middle.Height < expanded.Height, "展开尺寸连续增长");
                double contentScale = expanded.Width / 324.0;
                Check(expanded.Height >= (int)Math.Floor(520 * contentScale) - 2, "小工作区整体缩放后仍容纳三排工具");
            }
        }
    }

    [STAThread]
    private static void Main()
    {
        try
        {
            VerifyGeometry();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dynamic-island-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, "settings.json");
            SettingsStore store = new SettingsStore(path);
            File.WriteAllText(path, "{\"Scene\":\"Beach\",\"AutoHide\":false,\"WindowX\":200,\"WindowY\":120}");
            Check(!store.Load().DynamicIsland, "旧 JSON 缺失显示模式时仍使用经典看板");
            Overlay window = new Overlay(store);
            window.Shown += async delegate
            {
                try
                {
                    await VerifyWindow(window, store, root);
                    Console.WriteLine("Passed " + assertions + " dynamic island assertions.");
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

    /// <summary>验证模式草稿、状态切换、独立字体和隐藏采样，所有读写只发生在测试目录。</summary>
    private static async Task VerifyWindow(Overlay window, SettingsStore store, string root)
    {
        Rectangle classicBounds = window.Bounds;
        UserPreferences initial = store.Load();
        using (QuickToolEditorForm editor = new QuickToolEditorForm(initial.QuickTools, root, null, 0,
            initial, window.ApplySettings))
        {
            ComboBox mode = (ComboBox)Field(editor, "displayModeSetting");
            Check(mode.Items.Count == 2 && mode.SelectedIndex == 0, "设置页提供经典看板和灵动岛两种模式");
            mode.SelectedIndex = 1;
            Check(!((CheckBox)Field(editor, "autoHideSetting")).Enabled &&
                !((ComboBox)Field(editor, "transparencySetting")).Enabled, "岛模式禁用经典专属控件但不重置其值");
            Check(!initial.DynamicIsland && !((DynamicIsland)Field(window, "island")).Enabled && !store.Load().DynamicIsland,
                "编辑模式仍为草稿，尚不改变窗口或配置");
            Check(editor.SaveDraft(), "显示模式与其余设置统一保存");
        }
        DynamicIsland island = (DynamicIsland)Field(window, "island");
        Timer sceneTimer = (Timer)Field(window, "animationTimer");
        Check(island.Enabled && !island.Expanded && !island.IsAnimating, "切换后为静止时间缺口");
        Check(store.Load().DynamicIsland && !((EdgeAutoHide)Field(window, "edgeAutoHide")).Enabled,
            "模式已持久化且经典贴边不会争用窗口");
        Check(island.ClassicBounds == classicBounds, "保留经典看板位置和尺寸");
        Check(!sceneTimer.Enabled && ((Timer)Field(window, "refreshTimer")).Enabled, "时间缺口停止场景动画但保持采样");
        Rectangle compactBounds = window.Bounds;
        using (Bitmap compact = window.DrawSurface())
        {
            Check(compact.Size == compactBounds.Size && compact.GetPixel(1, 1).A > 0 &&
                compact.GetPixel(0, compact.Height - 1).A == 0 && compact.GetPixel(compact.Width / 2, compact.Height / 2).A > 0,
                "缺口顶部平直填充，底角外透明、中心可见");
            Check(compactBounds.Width <= Math.Ceiling(144 * island.LayoutScale) &&
                compactBounds.Height <= Math.Ceiling(26 * island.LayoutScale), "默认收起态缩小为 144×26 的时间缺口");
        }
        Check(((Font)Field(window, "smallFont")).SizeInPoints < ((Font)Field(window, "valueFont")).SizeInPoints,
            "时间文字复用较小的时钟字体，不缩小监控数值");
        string configurationBeforeFeedback = File.ReadAllText(Path.Combine(root, "settings.json"));
        island.SetHovered(true);
        island.AdvanceFeedback(60);
        Check(island.HoverProgress > 0 && island.HoverProgress < 1 && island.IsFeedbackAnimating,
            "悬浮渐变连续推进而非瞬间变色");
        Check(window.Bounds == compactBounds && !sceneTimer.Enabled && !island.IsAnimating,
            "悬浮不移动窗口、不启动场景或展开计时器");
        double hoverBeforeLeave = island.HoverProgress;
        island.SetHovered(false);
        Check(island.HoverProgress == hoverBeforeLeave, "悬浮中途离开从当前亮度淡出");
        island.AdvanceFeedback(160);
        Check(island.HoverProgress == 0 && !island.IsFeedbackAnimating, "离开后归位并停止反馈计时器");
        island.SetHovered(true);
        island.AdvanceFeedback(160);
        Check(island.HoverProgress == 1 && !island.IsFeedbackAnimating, "静止悬浮不持续高频刷新");
        island.SetPressed(true);
        island.AdvanceFeedback(80);
        Check(island.PressProgress == 1, "按下时产生轻微压缩反馈");
        island.SetPressed(false);
        island.AdvanceFeedback(80);
        Check(island.PressProgress > 0 && island.PressProgress < 1, "松开按压后平滑回弹");
        island.AdvanceFeedback(160);
        Check(island.PressProgress == 0 && !island.IsFeedbackAnimating, "按压回弹结束后停止反馈计时器");
        island.SetHovered(false);
        island.AdvanceFeedback(160);
        Check(File.ReadAllText(Path.Combine(root, "settings.json")) == configurationBeforeFeedback,
            "悬浮和点击反馈不写入设置文件");

        island.InteractionSuspended = true;
        MouseEventArgs click = new MouseEventArgs(MouseButtons.Left, 1, window.Width / 2, window.Height / 2, 0);
        typeof(Overlay).GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { click });
        island.AdvanceFeedback(80);
        Check(island.PressProgress == 1 && window.Capture, "实际按下入口启动反馈并捕获鼠标");
        typeof(Overlay).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { click });
        Check(island.Expanded && !window.Capture, "实际时间缺口点击入口展开且释放鼠标捕获");
        island.InteractionSuspended = false;
        island.Advance(100);
        Check(island.IsAnimating && !island.CanInteract && window.Height > compactBounds.Height, "动画中禁止工具交互");
        double reversingProgress = island.Progress;
        island.SetExpanded(false);
        Check(island.Progress == reversingProgress, "反向操作沿用当前动画位置");
        island.Advance(240);
        Check(!island.IsAnimating && window.Bounds == compactBounds, "收起完成停止高频计时器并恢复时间缺口");

        island.SetExpanded(true);
        island.Advance(240);
        Check(island.CanInteract && sceneTimer.Enabled, "展开完成后恢复场景动画和工具交互");
        island.SetHovered(true);
        island.AdvanceFeedback(80);
        Check(island.CanInteract && sceneTimer.Enabled, "展开后的悬浮反馈不锁住工具或暂停场景");
        island.SetHovered(false);
        island.AdvanceFeedback(160);
        using (Bitmap expanded = window.DrawSurface())
        {
            Check(expanded.Size == window.Size && expanded.Height > compactBounds.Height, "展开表面与实际窗口一致");
        }
        PointF bodyPointer = (PointF)typeof(Overlay).GetMethod("GetBodyPointer", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(window, new object[] { new PointF((window.Width / island.LayoutScale - 300) / 2 + 45, DynamicIsland.BodyTop + 270) });
        Check(Math.Abs(bodyPointer.X - 45) < 0.01 && bodyPointer.Y == 270, "展开后的工具命中还原为原内容坐标");
        Point outside = new Point(window.Right + 50, window.Bottom + 50);
        island.TogglePinned();
        island.EvaluatePointer(outside);
        Check(island.Pinned && island.Expanded, "固定展开时鼠标移出不收起");
        island.TogglePinned();
        island.InteractionSuspended = true;
        island.EvaluatePointer(outside);
        Check(island.Expanded, "设置或菜单交互期间不收起");
        island.InteractionSuspended = false;
        island.EvaluatePointer(outside);
        Check(!island.Expanded && island.IsAnimating && !sceneTimer.Enabled, "移出立即开始收起并暂停场景");
        island.Advance(240);
        island.SetExpanded(true);
        island.Advance(100);
        island.SetHovered(true);
        window.Hide();
        Check(!island.IsAnimating && !sceneTimer.Enabled && ((Timer)Field(window, "refreshTimer")).Enabled,
            "隐藏窗口停止全部视觉动画但继续采样");
        Check(!island.IsFeedbackAnimating && island.HoverProgress == 0 && island.PressProgress == 0,
            "隐藏时反馈计时器停止且不残留按压或悬浮状态");
        window.Show();
        Check(island.CanInteract && sceneTimer.Enabled, "显示窗口后恢复已确定的展开状态");
        island.SetExpanded(false);
        island.Advance(240);
        await Task.Delay(1600);
        object firstSample = Field(window, "latestSample");
        await Task.Delay(1200);
        Check(firstSample != null && !object.ReferenceEquals(firstSample, Field(window, "latestSample")),
            "时间缺口收起期间持续产生新采样");

        UserPreferences modified = store.Load();
        modified.PanelFontFamily = "Consolas";
        modified.PanelFontSize = 10;
        modified.QuickTools.Add(new QuickToolDefinition { Id = "test-folder", Name = "测试目录", Type = "Folder", Target = root, IconId = "Workspace" });
        Check(window.ApplySettings(modified) == null && island.Enabled && window.ApplyQuickTools(modified.QuickTools) == null,
            "修改字体和工具不退出灵动岛或执行目标");
        Check(store.Load().DynamicIsland && store.Load().PanelFontFamily == "Consolas" && store.Load().QuickTools.Count == 5,
            "独立保存工具不丢失模式、字体和工具顺序");
        using (Overlay restored = new Overlay(store))
        {
            Check(((DynamicIsland)Field(restored, "island")).Enabled &&
                ((Font)Field(restored, "valueFont")).FontFamily.Name == "Consolas", "重新构造窗口恢复模式和字体");
            restored.Show();
            restored.Close();
        }

        UserPreferences classic = store.Load();
        classic.DynamicIsland = false;
        Check(window.ApplySettings(classic) == null && !island.Enabled && window.Location == classicBounds.Location,
            "切回经典模式恢复原位置");
        Check(window.Width == classicBounds.Width && !store.Load().DynamicIsland && !store.Load().AutoHide,
            "经典模式恢复原宽度和贴边偏好");
        Check(!File.Exists(Path.Combine(root, "settings.json.tmp")), "保存后无临时配置残留");
    }
}
