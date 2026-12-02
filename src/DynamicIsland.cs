using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopMonitor
{
    /// <summary>管理顶部灵动岛的尺寸过渡、点击展开及固定状态；不负责采样或保存用户配置。</summary>
    internal sealed class DynamicIsland : IDisposable
    {
        // 使用逻辑像素布局；经典看板在展开面板内保留原尺寸和命中坐标。
        internal const int BodyLeft = 12;
        internal const int BodyTop = 44;
        private const int CompactWidth = 144;
        private const int CompactHeight = 26;
        private const double DurationMilliseconds = 240;
        private readonly Form window;
        private readonly float scale;
        private readonly Timer transitionTimer = new Timer();
        private readonly Stopwatch transitionClock = new Stopwatch();
        // 交互反馈独立于展开状态，不因悬浮渐变锁住按钮或重启场景动画。
        private readonly Timer feedbackTimer = new Timer();
        private readonly Stopwatch feedbackClock = new Stopwatch();
        private double hoverProgress;
        private double pressProgress;
        private double hoverStart;
        private double pressStart;
        private bool hoverTarget;
        private bool pressTarget;
        private Rectangle classicBounds;
        private Rectangle workArea;
        private double transitionStart;
        private double transitionTarget;
        private double progress;
        private bool enabled;
        private bool expanded;
        private bool pinned;

        /// <summary>过渡或状态改变时请求重绘；尺寸与交互反馈各自在动画结束后停止高频计时器。</summary>
        internal event EventHandler Changed;
        internal bool Enabled { get { return enabled; } }
        internal bool Expanded { get { return expanded; } }
        internal bool Pinned { get { return pinned; } }
        internal bool IsAnimating { get { return transitionTimer.Enabled; } }
        internal bool CanInteract { get { return enabled && expanded && progress == 1 && !IsAnimating; } }
        internal bool InteractionSuspended { get; set; }
        internal Rectangle ClassicBounds { get { return classicBounds; } }
        internal double Progress { get { return progress; } }
        internal bool IsFeedbackAnimating { get { return feedbackTimer.Enabled; } }
        internal double HoverProgress { get { return hoverProgress; } }
        internal double PressProgress { get { return pressProgress; } }
        /// <summary>小工作区下整体缩放，确保最多三排工具也能完整显示和点击。</summary>
        internal float LayoutScale { get { return GetLayoutScale(workArea, classicBounds.Size, scale); } }

        internal DynamicIsland(Form window, float scale)
        {
            this.window = window;
            this.scale = scale;
            transitionTimer.Interval = 16;
            transitionTimer.Tick += delegate { Advance(transitionClock.Elapsed.TotalMilliseconds); };
            feedbackTimer.Interval = 16;
            feedbackTimer.Tick += delegate { AdvanceFeedback(feedbackClock.Elapsed.TotalMilliseconds); };
            window.VisibleChanged += OnVisibilityChanged;
        }

        /// <summary>切换模式时保存经典看板位置；改变工具排数时保留岛的展开、固定状态。</summary>
        internal void Configure(bool useIsland, Rectangle restoredClassicBounds)
        {
            bool wasEnabled = enabled;
            classicBounds = restoredClassicBounds;
            enabled = useIsland;
            if (!enabled)
            {
                transitionTimer.Stop();
                transitionClock.Reset();
                ResetFeedback();
                expanded = false;
                pinned = false;
                progress = 0;
                if (wasEnabled)
                {
                    window.Bounds = classicBounds;
                }
                return;
            }
            if (!wasEnabled)
            {
                workArea = GetPlacementArea(Screen.FromRectangle(classicBounds));
                expanded = false;
                pinned = false;
                progress = 0;
            }
            RefreshPlacement();
        }

        /// <summary>以原显示器为锚点重新计算工作区，兼容任务栏变化和显示器断开。</summary>
        internal void RefreshPlacement()
        {
            if (!enabled || window.IsDisposed)
            {
                return;
            }
            workArea = GetPlacementArea(Screen.FromRectangle(workArea));
            ApplyBounds();
        }

        /// <summary>缺口上沿贴住显示器物理顶部，展开下沿避开任务栏，不留悬浮间隙。</summary>
        private static Rectangle GetPlacementArea(Screen screen)
        {
            return Rectangle.FromLTRB(screen.Bounds.Left, screen.Bounds.Top, screen.Bounds.Right,
                Math.Max(screen.Bounds.Top + 1, screen.WorkingArea.Bottom));
        }

        /// <summary>允许动画中反向操作，从当前形态继续，不跳回动画起点。</summary>
        internal void SetExpanded(bool value)
        {
            if (!enabled || expanded == value)
            {
                return;
            }
            expanded = value;
            if (!value)
            {
                pinned = false;
            }
            transitionStart = progress;
            transitionTarget = value ? 1 : 0;
            transitionClock.Restart();
            if (window.Visible)
            {
                transitionTimer.Start();
            }
            else
            {
                progress = transitionTarget;
                transitionClock.Stop();
            }
            NotifyChanged();
        }

        /// <summary>固定后鼠标移出不收起；取消固定只解除锁定，仍可正常操作内容。</summary>
        internal void TogglePinned()
        {
            if (CanInteract)
            {
                pinned = !pinned;
                NotifyChanged();
            }
        }

        /// <summary>设置窗口、托盘菜单或鼠标捕获期间不收起，避免打断点击及编辑。</summary>
        internal void EvaluatePointer(Point pointer)
        {
            if (enabled && expanded && !pinned && !InteractionSuspended && !window.Capture &&
                !window.Bounds.Contains(pointer))
            {
                SetExpanded(false);
            }
        }

        /// <summary>以经过时间推进缓出动画；测试可直接给定时间，不依赖真实鼠标或计时误差。</summary>
        internal void Advance(double elapsedMilliseconds)
        {
            double fraction = Math.Max(0, Math.Min(1, elapsedMilliseconds / DurationMilliseconds));
            double eased = 1 - Math.Pow(1 - fraction, 3);
            progress = transitionStart + (transitionTarget - transitionStart) * eased;
            if (fraction >= 1)
            {
                progress = transitionTarget;
                transitionTimer.Stop();
                transitionClock.Stop();
            }
            ApplyBounds();
            NotifyChanged();
        }

        /// <summary>悬浮仅做轻微渐亮；重复鼠标移动不重启动画，离开时从当前亮度平滑淡出。</summary>
        internal void SetHovered(bool value)
        {
            if (enabled && hoverTarget != value)
            {
                hoverTarget = value;
                StartFeedback();
            }
        }

        /// <summary>按下轻微压缩时间缺口，松开平滑回弹；不改变窗口锚点和工具命中区域。</summary>
        internal void SetPressed(bool value)
        {
            if (enabled && pressTarget != value)
            {
                pressTarget = value;
                StartFeedback();
            }
        }

        private void StartFeedback()
        {
            hoverStart = hoverProgress;
            pressStart = pressProgress;
            feedbackClock.Restart();
            if (window.Visible)
            {
                feedbackTimer.Start();
            }
            else
            {
                ResetFeedback();
            }
        }

        /// <summary>悬浮在 160ms 内渐变，按下 80ms、松开 160ms；归位后停止高频刷新。</summary>
        internal void AdvanceFeedback(double elapsedMilliseconds)
        {
            double hoverFraction = Math.Max(0, Math.Min(1, elapsedMilliseconds / 160));
            double pressFraction = Math.Max(0, Math.Min(1, elapsedMilliseconds / (pressTarget ? 80 : 160)));
            hoverProgress = hoverStart + ((hoverTarget ? 1 : 0) - hoverStart) * (1 - Math.Pow(1 - hoverFraction, 3));
            pressProgress = pressStart + ((pressTarget ? 1 : 0) - pressStart) * (1 - Math.Pow(1 - pressFraction, 3));
            if (hoverFraction >= 1 && pressFraction >= 1)
            {
                feedbackTimer.Stop();
                feedbackClock.Stop();
            }
            NotifyChanged();
        }

        private void ResetFeedback()
        {
            feedbackTimer.Stop();
            feedbackClock.Reset();
            hoverProgress = 0;
            pressProgress = 0;
            hoverTarget = false;
            pressTarget = false;
        }

        /// <summary>窗口只覆盖当前形态，始终在工作区内，避免透明大矩形拦截其他应用的点击。</summary>
        internal static Rectangle CalculateBounds(Rectangle area, Size bodySize, float scale, double expansion)
        {
            double amount = Math.Max(0, Math.Min(1, expansion));
            float layoutScale = GetLayoutScale(area, bodySize, scale);
            int compactWidth = (int)Math.Round(CompactWidth * layoutScale);
            int compactHeight = (int)Math.Round(CompactHeight * layoutScale);
            int expandedWidth = (int)Math.Round((bodySize.Width / scale + BodyLeft * 2) * layoutScale);
            int expandedHeight = (int)Math.Round((bodySize.Height / scale + BodyTop + 12) * layoutScale);
            int width = Math.Max(1, Math.Min(area.Width,
                (int)Math.Round(compactWidth + (expandedWidth - compactWidth) * amount)));
            int height = Math.Max(1, Math.Min(area.Height,
                (int)Math.Round(compactHeight + (expandedHeight - compactHeight) * amount)));
            return new Rectangle(area.Left + (area.Width - width) / 2, area.Top, width, height);
        }

        private static float GetLayoutScale(Rectangle area, Size bodySize, float scale)
        {
            return Math.Max(0.01f, Math.Min(scale, Math.Min(
                area.Width / (bodySize.Width / scale + BodyLeft * 2),
                area.Height / (bodySize.Height / scale + BodyTop + 12))));
        }

        private void ApplyBounds()
        {
            Rectangle desired = CalculateBounds(workArea, classicBounds.Size, scale, progress);
            if (window.Bounds != desired)
            {
                window.Bounds = desired;
            }
        }

        private void OnVisibilityChanged(object sender, EventArgs arguments)
        {
            if (!enabled)
            {
                return;
            }
            // 隐藏时完成尺寸状态但不继续动画；监控采样仍由主窗调度。
            transitionTimer.Stop();
            transitionClock.Stop();
            ResetFeedback();
            progress = expanded ? 1 : 0;
            RefreshPlacement();
            NotifyChanged();
        }

        private void NotifyChanged()
        {
            if (Changed != null)
            {
                Changed(this, EventArgs.Empty);
            }
        }

        /// <summary>按当前形态生成透明圆角表面；展开内容保持原尺寸，过渡时通过轮廓裁切显现。</summary>
        internal Bitmap Draw(Bitmap body, Font font, Font labelFont, Font clockFont, string timeText)
        {
            Bitmap surface = new Bitmap(window.Width, window.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics graphics = Graphics.FromImage(surface))
            {
                graphics.Clear(Color.Transparent);
                float layoutScale = LayoutScale;
                graphics.ScaleTransform(layoutScale, layoutScale);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                float width = surface.Width / layoutScale;
                float height = surface.Height / layoutScale;
                // 收起态的按压幅度最多左右各 1.2px、底部 0.8px，保持贴顶且不做夸张弹跳。
                float inset = (float)(1.2 * pressProgress * (1 - progress));
                float bottom = height - (float)(0.8 * pressProgress * (1 - progress));
                float radius = (float)(12 + 12 * progress);
                float diameter = Math.Min(radius * 2, Math.Min(width - 1, height - 1));
                using (GraphicsPath outline = new GraphicsPath())
                {
                    // 顶部平直地接到屏幕边缘，仅下方两角做圆角，形成附着式缺口。
                    outline.AddLine(inset, 0, width - inset, 0);
                    outline.AddLine(width - inset, 0, width - inset, bottom - diameter / 2);
                    outline.AddArc(width - inset - diameter - 0.5f, bottom - diameter - 0.5f, diameter, diameter, 0, 90);
                    outline.AddArc(inset + 0.5f, bottom - diameter - 0.5f, diameter, diameter, 90, 90);
                    outline.CloseFigure();
                    int shade = (int)Math.Round(14 * hoverProgress + 4 * pressProgress);
                    using (SolidBrush background = new SolidBrush(Color.FromArgb(shade, shade, shade)))
                    {
                        graphics.FillPath(background, outline);
                    }
                    graphics.SetClip(outline);
                    if (progress > 0.65 && body != null)
                    {
                        graphics.DrawImage(body, (width - body.Width / scale) / 2, BodyTop,
                            body.Width / scale, body.Height / scale);
                    }
                    if (progress > 0.85)
                    {
                        DrawLabel(graphics, pinned ? "●" : "○", font, pinned ? Color.Aquamarine : Color.Silver,
                            new RectangleF(10, 3, 32, 35));
                        DrawLabel(graphics, "CoreWatch", labelFont, Color.WhiteSmoke, new RectangleF(44, 3, width - 88, 35));
                        DrawLabel(graphics, "⌃", font, Color.Silver, new RectangleF(width - 42, 3, 32, 35));
                    }
                    else if (progress < 0.15)
                    {
                        int brightness = (int)Math.Round(225 + 20 * hoverProgress);
                        DrawLabel(graphics, timeText, clockFont, Color.FromArgb(brightness, brightness, brightness),
                            new RectangleF(12, (float)(0.6 * pressProgress), width - 24, CompactHeight));
                    }
                }
            }
            return surface;
        }

        private static void DrawLabel(Graphics graphics, string text, Font font, Color color, RectangleF bounds)
        {
            using (SolidBrush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            {
                graphics.DrawString(text, font, brush, bounds, format);
            }
        }

        public void Dispose()
        {
            enabled = false;
            window.VisibleChanged -= OnVisibilityChanged;
            transitionTimer.Stop();
            transitionTimer.Dispose();
            transitionClock.Stop();
            feedbackTimer.Stop();
            feedbackTimer.Dispose();
            feedbackClock.Stop();
        }
    }
}
