using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DesktopMonitor
{
    /// <summary>CoreWatch 资源悬浮窗：独立背景透明度、内嵌图标、后台持续采样。</summary>
    internal sealed class Overlay : Form
    {
        private readonly Timer refreshTimer = new Timer();
        // 时钟每秒更新；隐藏时只更新内存中的时间，不重绘窗口。
        private readonly Timer clockTimer = new Timer();
        // 可见时以 25 帧更新顶部效果，数据文字缓存复用，隐藏时停表。
        private readonly Timer animationTimer = new Timer();
        private readonly Stopwatch animationClock = Stopwatch.StartNew();
        private Bitmap panelCache;
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly NotifyIcon tray;
        private readonly EdgeAutoHide edgeAutoHide;
        private ISceneAnimation sceneAnimation;
        private SceneKind currentScene = SceneKind.Beach;
        /// <summary>面板四个文字区域的字体，只在用户改变面板文字设置时重建。</summary>
        private Font labelFont;
        private Font valueFont;
        private Font smallFont;
        private Font quickToolFont;
        private string panelFontFamily;
        private float panelFontSize;
        private bool panelFontBold;
        private readonly Color lavender = Color.FromArgb(201, 182, 255);
        private readonly Color mint = Color.FromArgb(225, 255, 249);
        private readonly float displayScale;
        private ResourceSampler sampler;
        private ResourceSample latestSample;
        private bool sampling;
        private bool closing;
        private bool ready;
        private readonly SettingsStore settingsStore;
        private bool applyingPreferences;
        private bool settingsSaveFailed;
        // 背景透明度取 0～100 的十整数档，0 表示不透明。
        private int backgroundTransparency = 10;
        private string clockText = FormatClock(DateTime.Now);
        // 统一管理工具入口的悬停与按压，使用逻辑坐标兼容 DPI 缩放。
        private int hoveredQuickTool = -1;
        private int pressedQuickTool = -1;
        private readonly QuickToolBar quickToolBar;
        private readonly ToolTip quickToolTip = new ToolTip { InitialDelay = 450, AutoPopDelay = 7000, ShowAlways = true };
        private QuickToolEditorForm quickToolEditor;
        private bool updatingQuickTools;

        public Overlay() : this(new SettingsStore()) { }

        internal Overlay(SettingsStore settingsStore)
        {
            this.settingsStore = settingsStore;
            quickToolBar = new QuickToolBar(settingsStore.DirectoryPath);
            Text = "CoreWatch";
            AutoScaleMode = AutoScaleMode.None;
            ApplyPanelTextPreferences(new UserPreferences());
            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            using (Graphics screen = CreateGraphics())
            {
                displayScale = screen.DpiX / 96f;
            }
            ClientSize = new Size((int)(300 * displayScale), (int)(quickToolBar.PanelHeight * displayScale));
            Rectangle desktop = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(desktop.Right - Width - 24, desktop.Top + 36);
            sceneAnimation = SceneCatalog.Create(currentScene);
            using (Stream iconStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CoreWatch.Icon"))
            using (Icon embedded = new Icon(iconStream))
            {
                Icon = (Icon)embedded.Clone();
            }
            menu.Items.Add("设置", null, delegate { ShowQuickToolEditor(-1); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("隐藏 / 显示", null, delegate { ToggleVisibility(); });
            menu.Items.Add("退出", null, delegate { Close(); });
            tray = new NotifyIcon
            {
                Icon = Icon,
                Text = "CoreWatch · 双击显示/隐藏",
                ContextMenuStrip = menu,
                Visible = true
            };
            tray.DoubleClick += delegate { ToggleVisibility(); };
            edgeAutoHide = new EdgeAutoHide(this, menu);
            edgeAutoHide.StateChanged += delegate
            {
                clockText = FormatClock(DateTime.Now);
                RenderSurface(true);
                UpdateAnimationState();
            };
            VisibleChanged += delegate
            {
                if (ready)
                {
                    clockText = FormatClock(DateTime.Now);
                    RenderSurface();
                    UpdateAnimationState();
                }
            };
            refreshTimer.Interval = 1000;
            refreshTimer.Tick += async delegate { await UpdateSample(); };
            clockTimer.Interval = 1000;
            clockTimer.Tick += delegate
            {
                clockText = FormatClock(DateTime.Now);
                RenderSurface();
            };
            animationTimer.Interval = 40;
            animationTimer.Tick += delegate { PresentAnimationFrame(); };
            Shown += async delegate
            {
                ready = true;
                SavePreferences();
                RenderSurface();
                refreshTimer.Start();
                clockTimer.Start();
                UpdateAnimationState();
                await UpdateSample();
            };
            ApplyPreferences(settingsStore.Load());
        }

        /// <summary>恢复菜单与实际属性；显示器变化时将窗口约束到当前工作区内。</summary>
        private void ApplyPreferences(UserPreferences preferences)
        {
            applyingPreferences = true;
            try
            {
                ApplyPanelTextPreferences(preferences);
                TopMost = preferences.AlwaysOnTop;
                backgroundTransparency = preferences.TransparencyPercent;
                refreshTimer.Interval = preferences.RefreshSeconds * 1000;
                quickToolBar.SetTools(preferences.QuickTools);
                ClientSize = new Size((int)(300 * displayScale), (int)(quickToolBar.PanelHeight * displayScale));
                if (preferences.WindowX.HasValue && preferences.WindowY.HasValue)
                {
                    Rectangle desired = new Rectangle(preferences.WindowX.Value, preferences.WindowY.Value, Width, Height);
                    Rectangle area = Screen.FromRectangle(desired).WorkingArea;
                    Location = new Point(Math.Max(area.Left, Math.Min(desired.Left, area.Right - Width)),
                        Math.Max(area.Top, Math.Min(desired.Top, area.Bottom - Height)));
                }
                SelectScene((SceneKind)Enum.Parse(typeof(SceneKind), preferences.Scene));
                edgeAutoHide.Enabled = preferences.AutoHide;
            }
            finally
            {
                applyingPreferences = false;
            }
        }

        /// <summary>先创建完整字体组，再释放旧字体，正常采样和动画帧不重复分配 GDI 字体。</summary>
        private void ApplyPanelTextPreferences(UserPreferences preferences)
        {
            if (panelFontFamily == preferences.PanelFontFamily && panelFontSize == preferences.PanelFontSize &&
                panelFontBold == preferences.PanelFontBold)
            {
                return;
            }
            Font[] next = PanelTextStyle.CreateFonts(preferences);
            Font[] previous = { labelFont, valueFont, smallFont, quickToolFont };
            labelFont = next[0];
            valueFont = next[1];
            smallFont = next[2];
            quickToolFont = next[3];
            Font = labelFont;
            panelFontFamily = preferences.PanelFontFamily;
            panelFontSize = preferences.PanelFontSize;
            panelFontBold = preferences.PanelFontBold;
            foreach (Font font in previous)
            {
                if (font != null)
                {
                    font.Dispose();
                }
            }
        }

        /// <summary>设置、拖动完成或退出时保存；不会随监控刷新、折叠和展开反复写盘。</summary>
        private void SavePreferences()
        {
            if (!ready || applyingPreferences || closing)
            {
                return;
            }
            bool saved = settingsStore.TrySave(CapturePreferences());
            if (!saved && !settingsSaveFailed)
            {
                MessageBox.Show(this, "无法保存设置，请检查用户配置目录的写入权限。", "CoreWatch");
            }
            settingsSaveFailed = !saved;
        }

        private UserPreferences CapturePreferences()
        {
            Rectangle bounds = edgeAutoHide.RestoredBounds;
            return new UserPreferences
            {
                Scene = currentScene.ToString(),
                TransparencyPercent = backgroundTransparency,
                RefreshSeconds = refreshTimer.Interval / 1000,
                AlwaysOnTop = TopMost,
                AutoHide = edgeAutoHide.Enabled,
                WindowX = bounds.Left,
                WindowY = bounds.Top,
                PanelFontFamily = panelFontFamily,
                PanelFontSize = panelFontSize,
                PanelFontBold = panelFontBold,
                QuickTools = quickToolBar.CloneTools()
            };
        }

        /// <summary>设置窗口使用独立草稿，取消不导入图标、不写配置、不改变当前按钮。</summary>
        private void ShowQuickToolEditor(int selected)
        {
            if (quickToolEditor != null)
            {
                quickToolEditor.Activate();
                return;
            }
            Capture = false;
            hoveredQuickTool = -1;
            pressedQuickTool = -1;
            quickToolTip.SetToolTip(this, null);
            edgeAutoHide.InteractionSuspended = true;
            try
            {
                using (QuickToolEditorForm editor = new QuickToolEditorForm(quickToolBar.CloneTools(),
                    settingsStore.DirectoryPath, ApplyQuickTools, selected, CapturePreferences(), ApplySettings, OpenSettingsDirectory))
                {
                    quickToolEditor = editor;
                    editor.TopMost = TopMost;
                    editor.ShowDialog(this);
                }
            }
            finally
            {
                quickToolEditor = null;
                if (!closing && !IsDisposed)
                {
                    edgeAutoHide.InteractionSuspended = false;
                    RenderSurface(true);
                    UpdateAnimationState();
                }
            }
        }

        /// <summary>先保存完整快照再替换运行列表，失败时编辑窗口保留草稿与当前看板。</summary>
        internal string ApplyQuickTools(List<QuickToolDefinition> definitions)
        {
            UserPreferences preferences = CapturePreferences();
            preferences.QuickTools = definitions;
            return ApplySettings(preferences);
        }

        /// <summary>常规选项与按钮统一提交，保存失败时不改变正在使用的看板设置。</summary>
        internal string ApplySettings(UserPreferences preferences)
        {
            if (preferences == null || preferences.QuickTools == null || preferences.QuickTools.Count > QuickToolBar.MaximumTools)
            {
                return "最多配置 12 个按钮。";
            }
            foreach (QuickToolDefinition tool in preferences.QuickTools)
            {
                string error = tool == null ? "按钮配置无效。" : tool.Validate();
                if (error != null)
                {
                    return error;
                }
            }
            try
            {
                SettingsStore.Normalize(preferences);
                preferences.QuickTools = ToolIconStore.Import(preferences.QuickTools, settingsStore.DirectoryPath);
                Size size = new Size(Width, (int)(QuickToolBar.GetPanelHeight(preferences.QuickTools.Count) * displayScale));
                Rectangle bounds = edgeAutoHide.GetResizedBounds(size);
                if (preferences.AutoHide)
                {
                    Rectangle area = Screen.FromRectangle(bounds).WorkingArea;
                    EdgeAutoHide.DockEdge edge = EdgeAutoHide.FindEdge(bounds, area, 16);
                    bounds = EdgeAutoHide.Snap(bounds, area, edge);
                }
                preferences.WindowX = bounds.Left;
                preferences.WindowY = bounds.Top;
                if (!settingsStore.TrySave(preferences))
                {
                    return "无法保存设置，请检查配置目录的写入权限。";
                }
                updatingQuickTools = true;
                try
                {
                    ApplyPreferences(preferences);
                    hoveredQuickTool = -1;
                    pressedQuickTool = -1;
                    quickToolTip.SetToolTip(this, null);
                    edgeAutoHide.ApplyResizedBounds(bounds);
                }
                finally
                {
                    updatingQuickTools = false;
                }
                settingsSaveFailed = false;
                RenderSurface(true);
                return null;
            }
            catch (Exception error)
            {
                return "无法保存设置：" + error.Message;
            }
        }

        /// <summary>先成功载入新场景再释放旧资源，切换只重置故事时间，不重启资源采样。</summary>
        internal void SelectScene(SceneKind scene)
        {
            if (scene == currentScene)
            {
                return;
            }
            try
            {
                ISceneAnimation replacement = SceneCatalog.Create(scene);
                ISceneAnimation previous = sceneAnimation;
                sceneAnimation = replacement;
                currentScene = scene;
                previous.Dispose();
                animationClock.Restart();
                RenderSurface(true);
                UpdateAnimationState();
                SavePreferences();
            }
            catch (Exception)
            {
                MessageBox.Show(this, "场景加载失败，请重新启动程序后再试。", "CoreWatch");
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= 0x00080000;
                return parameters;
            }
        }

        /// <summary>月日、时分秒和英文星期简称使用固定格式，不受系统语言影响。</summary>
        internal static string FormatClock(DateTime timestamp)
        {
            return timestamp.ToString("MM/dd HH:mm:ss ddd", CultureInfo.InvariantCulture);
        }

        protected override void OnMouseDown(MouseEventArgs arguments)
        {
            base.OnMouseDown(arguments);
            if (edgeAutoHide == null)
            {
                return;
            }
            PointF pointer = new PointF(arguments.X / displayScale, arguments.Y / displayScale);
            if (arguments.Button != MouseButtons.Left)
            {
                return;
            }
            pressedQuickTool = edgeAutoHide.IsCollapsed ? -1 : quickToolBar.HitTest(pointer);
            if (pressedQuickTool >= 0)
            {
                hoveredQuickTool = pressedQuickTool;
                Capture = true;
                RenderSurface();
                return;
            }
            edgeAutoHide.BeginDrag();
            NativeMethods.ReleaseCapture();
            NativeMethods.SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
            if (!closing)
            {
                edgeAutoHide.DockAfterDrag();
                SavePreferences();
            }
        }

        /// <summary>快捷按钮按下时不拖动面板，只在按钮内完成点击后启动目标程序。</summary>
        protected override void OnMouseUp(MouseEventArgs arguments)
        {
            base.OnMouseUp(arguments);
            int pressed = pressedQuickTool;
            int released = quickToolBar.HitTest(new PointF(arguments.X / displayScale, arguments.Y / displayScale));
            pressedQuickTool = -1;
            if (pressed >= 0)
            {
                Capture = false;
                RenderSurface();
                if (arguments.Button == MouseButtons.Left && pressed == released && !edgeAutoHide.IsCollapsed)
                {
                    OpenQuickTool(pressed);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs arguments)
        {
            base.OnMouseMove(arguments);
            PointF pointer = new PointF(arguments.X / displayScale, arguments.Y / displayScale);
            int hovered = edgeAutoHide.IsCollapsed ? -1 : quickToolBar.HitTest(pointer);
            Cursor = hovered >= 0 ? Cursors.Hand : Cursors.Default;
            if (hoveredQuickTool != hovered)
            {
                hoveredQuickTool = hovered;
                quickToolTip.SetToolTip(this, hovered < 0 ? null : quickToolBar.GetTool(hovered).Name + "\n" + quickToolBar.GetTool(hovered).Target);
                RenderSurface();
            }
        }

        protected override void OnMouseLeave(EventArgs arguments)
        {
            base.OnMouseLeave(arguments);
            hoveredQuickTool = -1;
            quickToolTip.SetToolTip(this, null);
            RenderSurface();
        }

        /// <summary>PowerShell 默认使用用户目录下的 CoreWatch 文件夹。</summary>
        internal static string WorkspacePath
        {
            get { return QuickToolLauncher.WorkspacePath; }
        }

        /// <summary>调用 Windows 自带计算器，使用可交互窗口启动。</summary>
        internal static ProcessStartInfo CreateCalculatorStartInfo()
        {
            return QuickToolLauncher.CreateCalculatorStartInfo();
        }

        /// <summary>通过 Windows 设置协议打开系统设置主页，不修改任何系统选项。</summary>
        internal static ProcessStartInfo CreateSystemSettingsStartInfo()
        {
            return QuickToolLauncher.CreateSystemSettingsStartInfo();
        }

        /// <summary>打开实际使用的设置目录，目录缺失时重建，不修改配置内容。</summary>
        private void OpenSettingsDirectory()
        {
            try
            {
                string directory = settingsStore.DirectoryPath;
                Directory.CreateDirectory(directory);
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                    Arguments = "\"" + directory + "\"",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Normal
                };
                using (Process explorer = Process.Start(startInfo))
                {
                    // 资源管理器独立运行，关闭句柄不会关闭目录窗口。
                }
            }
            catch (Exception)
            {
                MessageBox.Show(this, "无法打开配置文件目录，请检查目录权限。", "CoreWatch");
            }
        }

        /// <summary>根据点击入口打开系统工具，工作目录仅在点击相关入口时创建。</summary>
        private void OpenQuickTool(int index)
        {
            if (index < 0 || index >= quickToolBar.Count)
            {
                return;
            }
            QuickToolDefinition tool = quickToolBar.GetTool(index);
            try
            {
                QuickToolLauncher.Open(tool);
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "无法打开“" + tool.Name + "”：" + error.Message, "CoreWatch");
            }
        }

        /// <summary>终端固定使用用户目录下的CoreWatch文件夹，优先使用常规安装的 PowerShell 7。</summary>
        internal static ProcessStartInfo CreatePowerShellStartInfo()
        {
            return QuickToolLauncher.CreatePowerShellStartInfo();
        }

        /// <summary>打开默认 WSL 发行版并进入 Linux 用户主目录，不修改发行版设置。</summary>
        internal static ProcessStartInfo CreateWslStartInfo()
        {
            return QuickToolLauncher.CreateWslStartInfo();
        }

        protected override void OnSizeChanged(EventArgs arguments)
        {
            base.OnSizeChanged(arguments);
            RenderSurface();
        }

        private void ToggleVisibility()
        {
            if (edgeAutoHide.IsCollapsed)
            {
                edgeAutoHide.Expand();
                Show();
                Activate();
                return;
            }
            Visible = !Visible;
            if (Visible)
            {
                Activate();
            }
        }

        /// <summary>可见和隐藏状态下均持续采样，最多一次后台读取；展开直接复用最新结果。</summary>
        private async Task UpdateSample()
        {
            if (sampling || closing)
            {
                return;
            }
            sampling = true;
            try
            {
                ResourceSample sample = await Task.Run(delegate
                {
                    if (sampler == null)
                    {
                        sampler = new ResourceSampler();
                        return null;
                    }
                    return sampler.Sample();
                });
                if (closing || sample == null)
                {
                    return;
                }
                latestSample = sample;
                RenderSurface();
            }
            catch (Exception)
            {
                if (!closing)
                {
                    // 计数器暂时不可用时保留最新读数，下次刷新重试，不写日志。
                    RenderSurface();
                }
            }
            finally
            {
                sampling = false;
                if (closing && sampler != null)
                {
                    sampler.Dispose();
                    sampler = null;
                }
            }
        }

        /// <summary>后台只更新数据；状态切换时才强制绘制窄条，避免隐藏状态下无效重绘。</summary>
        private void RenderSurface(bool force = false)
        {
            if (!ready || closing || updatingQuickTools || !IsHandleCreated || Width <= 0 || Height <= 0)
            {
                return;
            }
            if (!Visible || (!force && edgeAutoHide.IsCollapsed))
            {
                return;
            }
            using (Bitmap surface = DrawSurface())
            {
                if (panelCache != null)
                {
                    panelCache.Dispose();
                    panelCache = null;
                }
                if (edgeAutoHide.IsCollapsed)
                {
                    LayeredSurface.Present(this, surface);
                }
                else
                {
                    panelCache = (Bitmap)surface.Clone();
                    PresentAnimationFrame();
                }
            }
        }

        /// <summary>隐藏或贴边收起时停止动画，监控采样和时钟仍按各自间隔更新。</summary>
        private void UpdateAnimationState()
        {
            if (ready && !closing && Visible && !edgeAutoHide.IsCollapsed)
            {
                animationTimer.Start();
                animationClock.Start();
            }
            else
            {
                animationTimer.Stop();
                animationClock.Stop();
            }
        }

        /// <summary>复用静态监控面板缓存，独立绘制宽幅沙滩故事。</summary>
        private void PresentAnimationFrame()
        {
            if (!ready || closing || !Visible || edgeAutoHide.IsCollapsed || panelCache == null)
            {
                return;
            }
            using (Bitmap frame = (Bitmap)panelCache.Clone())
            {
                using (Graphics graphics = Graphics.FromImage(frame))
                {
                    graphics.ScaleTransform(displayScale, displayScale);
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    DrawHeaderEffect(graphics, animationClock.Elapsed.TotalSeconds);
                }
                LayeredSurface.Present(this, frame);
            }
        }

        /// <summary>场景铺满顶部，深海蓝时间与清空云朵的天空保持清晰对比。</summary>
        internal void DrawHeaderEffect(Graphics graphics, double seconds)
        {
            GraphicsState header = graphics.Save();
            try
            {
                // 分层透明窗使用灰度抗锯齿；时钟与指标保持一致，避免动画帧回落到默认锯齿文字。
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (GraphicsPath outline = CreatePanelOutline())
                {
                    graphics.SetClip(outline, CombineMode.Intersect);
                }
                GraphicsState scene = graphics.Save();
                // 将原有场景坐标映射到整个顶部，保持人物与道具的相对位置。
                graphics.ScaleTransform(300f / 272f, 104f / 90f);
                graphics.TranslateTransform(-14, -8);
            sceneAnimation.Draw(graphics, seconds);
                graphics.Restore(scene);
                DrawText(graphics, clockText, smallFont, SceneCatalog.GetClockColor(currentScene), new RectangleF(144, 4, 148, 22), true);
            }
            finally
            {
                graphics.Restore(header);
            }
        }

        /// <summary>小圆角面板的背景与文字独立合成，只在数据或时钟更新时重绘。</summary>
        internal Bitmap DrawSurface()
        {
            Bitmap surface = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            surface.SetResolution(96, 96);
            using (Graphics graphics = Graphics.FromImage(surface))
            {
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                if (edgeAutoHide.IsCollapsed)
                {
                    // 唤醒条固定为黑色、20% 透明，独立于展开面板的透明度设置。
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(204, 0, 0, 0)))
                    {
                        graphics.FillRectangle(brush, 0, 0, Width, Height);
                    }
                    return surface;
                }
                graphics.ScaleTransform(displayScale, displayScale);
                int alpha = (int)Math.Round(255 * (100 - backgroundTransparency) / 100.0);
                using (GraphicsPath outline = CreatePanelOutline())
                using (LinearGradientBrush background = new LinearGradientBrush(
                    new Point(0, 0), new Point(300, quickToolBar.PanelHeight),
                    Color.FromArgb(alpha, 36, 34, 57), Color.FromArgb(alpha, 23, 36, 47)))
                using (Pen border = new Pen(Color.FromArgb(alpha / 3, lavender), 1))
                {
                    graphics.FillPath(background, outline);
                    graphics.DrawPath(border, outline);
                }
                using (Pen separator = new Pen(Color.FromArgb(alpha / 4, lavender)))
                {
                    graphics.DrawLine(separator, 14, 242, 286, 242);
                }
                string[] labels = { "CPU", "内存", "磁盘 读 / 写", "网络 ↓ / ↑", "GPU" };
                string[] content = GetValues();
                for (int index = 0; index < labels.Length; index++)
                {
                    float top = 111 + index * 25;
                    DrawText(graphics, labels[index], labelFont, Color.FromArgb(242, 246, 252),
                        new RectangleF(14, top, 95, 22), false);
                    Color valueColor = index == 0 || index == 4 ? mint : Color.White;
                    if (index == 1 && latestSample != null && latestSample.MemoryUsed * 1.0 / latestSample.MemoryTotal >= 0.85)
                    {
                        valueColor = Color.FromArgb(255, 233, 202);
                    }
                    DrawText(graphics, content[index], valueFont, valueColor,
                        new RectangleF(109, top, 177, 22), true);
                }
                quickToolBar.Draw(graphics, quickToolFont, hoveredQuickTool, pressedQuickTool);
            }
            return surface;
        }

        /// <summary>使用 6 个逻辑像素的轻微圆角，随系统 DPI 缩放。</summary>
        private GraphicsPath CreatePanelOutline()
        {
            const float diameter = 12;
            RectangleF bounds = new RectangleF(0.5f, 0.5f, 299, quickToolBar.PanelHeight - 1);
            GraphicsPath outline = new GraphicsPath();
            outline.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            outline.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            outline.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            outline.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            outline.CloseFigure();
            return outline;
        }

        private string[] GetValues()
        {
            ResourceSample sample = latestSample;
            if (sample == null)
            {
                return new[] { "—", "—", "—", "—", "—" };
            }
            return new[]
            {
                sample.CpuPercent.ToString("F0") + " %",
                string.Format("{0:F0}% · {1:F1} / {2:F1} G", sample.MemoryUsed * 100.0 / sample.MemoryTotal,
                    sample.MemoryUsed / 1073741824.0, sample.MemoryTotal / 1073741824.0),
                Rate(sample.DiskRead) + " / " + Rate(sample.DiskWrite),
                Rate(sample.NetworkReceive) + " / " + Rate(sample.NetworkSend),
                sample.GpuPercent.HasValue ? sample.GpuPercent.Value.ToString("F0") + " %" : "不可用"
            };
        }

        private static void DrawText(Graphics graphics, string text, Font font, Color color, RectangleF bounds, bool right)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = right ? StringAlignment.Far : StringAlignment.Near;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags = StringFormatFlags.NoWrap;
                format.Trimming = StringTrimming.EllipsisCharacter;
                graphics.DrawString(text, font, brush, bounds, format);
            }
        }

        private static string Rate(double? bytes)
        {
            if (!bytes.HasValue)
            {
                return "--";
            }
            return bytes.Value >= 1048576
                ? (bytes.Value / 1048576).ToString("F1") + " M/s"
                : (bytes.Value / 1024).ToString("F0") + " K/s";
        }

        protected override void OnFormClosed(FormClosedEventArgs arguments)
        {
            SavePreferences();
            closing = true;
            edgeAutoHide.Dispose();
            refreshTimer.Stop();
            refreshTimer.Dispose();
            clockTimer.Stop();
            clockTimer.Dispose();
            animationTimer.Stop();
            animationTimer.Dispose();
            if (panelCache != null)
            {
                panelCache.Dispose();
                panelCache = null;
            }
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            sceneAnimation.Dispose();
            Icon.Dispose();
            labelFont.Dispose();
            valueFont.Dispose();
            smallFont.Dispose();
            quickToolFont.Dispose();
            quickToolBar.Dispose();
            quickToolTip.Dispose();
            if (!sampling && sampler != null)
            {
                sampler.Dispose();
                sampler = null;
            }
            base.OnFormClosed(arguments);
        }
    }
}
