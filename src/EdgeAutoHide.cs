using System;
using System.Drawing;
using System.Windows.Forms;

namespace DesktopMonitor
{
    /// <summary>管理四边吸附和移出即收起；缩为窄条以避免窗口溢出到相邻显示器。</summary>
    internal sealed class EdgeAutoHide : IDisposable
    {
        internal enum DockEdge { None, Left, Right, Top, Bottom }

        private readonly Form window;
        private readonly ContextMenuStrip menu;
        private readonly Timer hoverTimer = new Timer();
        private Rectangle expandedBounds;
        private DockEdge edge;
        // 窄条厚度使用物理像素，保持为旧版 6 像素的一半。
        private const int StripThickness = 3;
        private bool collapsed;
        private bool enabled = true;
        private bool interactionSuspended;

        /// <summary>配置窗口打开时保持展开，关闭后恢复边缘检测。</summary>
        public bool InteractionSuspended
        {
            get { return interactionSuspended; }
            set
            {
                interactionSuspended = value;
                if (value)
                {
                    Expand();
                    hoverTimer.Stop();
                }
                else if (enabled && edge != DockEdge.None && window.Visible)
                {
                    hoverTimer.Start();
                }
            }
        }

        /// <summary>通知绘制层更新展开或收起外观；收起后不再轮询鼠标。</summary>
        public event EventHandler StateChanged;
        public bool IsCollapsed { get { return collapsed; } }
        /// <summary>保存位置时使用展开矩形，避免把窄条的偏移坐标当作窗口位置。</summary>
        public Rectangle RestoredBounds { get { return collapsed ? expandedBounds : window.Bounds; } }

        /// <summary>关闭功能时立即展开并停止边缘检测，不影响正常资源刷新。</summary>
        public bool Enabled
        {
            get { return enabled; }
            set
            {
                enabled = value;
                Expand();
                if (enabled)
                {
                    DockAfterDrag();
                }
                else
                {
                    edge = DockEdge.None;
                    hoverTimer.Stop();
                }
            }
        }

        public EdgeAutoHide(Form window, ContextMenuStrip menu)
        {
            this.window = window;
            this.menu = menu;
            window.MouseEnter += delegate { Expand(); };
            window.MouseLeave += delegate
            {
                if (window.Visible && !window.IsDisposed)
                {
                    EvaluatePointer(Cursor.Position);
                }
            };
            menu.Opening += delegate { Expand(); };
            menu.Closed += delegate
            {
                if (window.Visible && !window.IsDisposed)
                {
                    EvaluatePointer(Cursor.Position);
                }
            };
            window.VisibleChanged += delegate
            {
                if (window.Visible && edge != DockEdge.None && !collapsed)
                {
                    hoverTimer.Start();
                }
                else
                {
                    hoverTimer.Stop();
                }
            };
            hoverTimer.Interval = 250;
            hoverTimer.Tick += delegate
            {
                if (!window.Visible || window.IsDisposed)
                {
                    return;
                }
                // 作为系统移动窗口、屏幕工作区变化等情况下的兜底检查。
                EvaluatePointer(Cursor.Position);
            };
        }

        /// <summary>拖动开始时先展开并解除吸附，防止系统移动循环中途收起。</summary>
        public void BeginDrag()
        {
            Expand();
            edge = DockEdge.None;
            hoverTimer.Stop();
        }

        /// <summary>拖动结束后，距最近工作区边缘不超过 16 像素时吸附。</summary>
        public void DockAfterDrag()
        {
            if (!enabled || window.IsDisposed)
            {
                return;
            }
            Rectangle area = Screen.FromRectangle(window.Bounds).WorkingArea;
            edge = FindEdge(window.Bounds, area, 16);
            if (edge == DockEdge.None)
            {
                hoverTimer.Stop();
                return;
            }
            expandedBounds = Snap(window.Bounds, area, edge);
            window.Bounds = expandedBounds;
            hoverTimer.Start();
        }

        /// <summary>已吸附时鼠标移出立即收起；菜单打开时仍保持展开。</summary>
        internal void EvaluatePointer(Point pointer)
        {
            if (!enabled || edge == DockEdge.None || interactionSuspended)
            {
                return;
            }
            // 重新计算工作区，兼容任务栏位置改变或显示器断开。
            Rectangle area = Screen.FromRectangle(expandedBounds).WorkingArea;
            expandedBounds = Snap(expandedBounds, area, edge);
            Rectangle expected = collapsed ? CollapsedBounds(expandedBounds, edge, StripThickness) : expandedBounds;
            if (window.Bounds != expected)
            {
                window.Bounds = expected;
            }
            if (menu.Visible || window.Bounds.Contains(pointer))
            {
                Expand();
                return;
            }
            if (!collapsed)
            {
                collapsed = true;
                window.SuspendLayout();
                foreach (Control control in window.Controls)
                {
                    control.Visible = false;
                }
                window.Bounds = CollapsedBounds(expandedBounds, edge, StripThickness);
                window.ResumeLayout();
                hoverTimer.Stop();
                NotifyStateChanged();
            }
        }

        /// <summary>鼠标触及窄条、托盘恢复或禁用功能时恢复完整窗口。</summary>
        public void Expand()
        {
            if (!collapsed)
            {
                return;
            }
            collapsed = false;
            window.SuspendLayout();
            expandedBounds = Snap(expandedBounds, Screen.FromRectangle(expandedBounds).WorkingArea, edge);
            window.Bounds = expandedBounds;
            foreach (Control control in window.Controls)
            {
                control.Visible = true;
            }
            window.ResumeLayout();
            if (enabled && edge != DockEdge.None && window.Visible)
            {
                hoverTimer.Start();
            }
            NotifyStateChanged();
        }

        /// <summary>按钮排数改变时保持原贴边锚点，普通浮窗则约束到当前可见工作区。</summary>
        internal Rectangle GetResizedBounds(Size size)
        {
            Rectangle current = RestoredBounds;
            Rectangle area = Screen.FromRectangle(current).WorkingArea;
            int left = edge == DockEdge.Right ? area.Right - size.Width : current.Left;
            int top = edge == DockEdge.Bottom ? area.Bottom - size.Height : current.Top;
            left = Math.Max(area.Left, Math.Min(left, area.Right - size.Width));
            top = Math.Max(area.Top, Math.Min(top, area.Bottom - size.Height));
            return new Rectangle(left, top, size.Width, size.Height);
        }

        internal void ApplyResizedBounds(Rectangle bounds)
        {
            Expand();
            expandedBounds = bounds;
            window.Bounds = bounds;
        }

        private void NotifyStateChanged()
        {
            if (StateChanged != null)
            {
                StateChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>选择最近的边；角落同时接近两边时采用固定顺序，避免来回切换。</summary>
        internal static DockEdge FindEdge(Rectangle bounds, Rectangle area, int threshold)
        {
            int[] distances =
            {
                Math.Abs(bounds.Left - area.Left), Math.Abs(bounds.Right - area.Right),
                Math.Abs(bounds.Top - area.Top), Math.Abs(bounds.Bottom - area.Bottom)
            };
            int nearest = 0;
            for (int index = 1; index < distances.Length; index++)
            {
                if (distances[index] < distances[nearest])
                {
                    nearest = index;
                }
            }
            return distances[nearest] <= threshold ? (DockEdge)(nearest + 1) : DockEdge.None;
        }

        /// <summary>将展开窗口限制在目标工作区，支持副屏的负坐标。</summary>
        internal static Rectangle Snap(Rectangle bounds, Rectangle area, DockEdge edge)
        {
            int left = Math.Max(area.Left, Math.Min(bounds.Left, area.Right - bounds.Width));
            int top = Math.Max(area.Top, Math.Min(bounds.Top, area.Bottom - bounds.Height));
            if (edge == DockEdge.Left)
            {
                left = area.Left;
            }
            else if (edge == DockEdge.Right)
            {
                left = area.Right - bounds.Width;
            }
            else if (edge == DockEdge.Top)
            {
                top = area.Top;
            }
            else if (edge == DockEdge.Bottom)
            {
                top = area.Bottom - bounds.Height;
            }
            return new Rectangle(left, top, bounds.Width, bounds.Height);
        }

        /// <summary>仅保留指定厚度的工作区内窄条，不跨屏显示隐藏部分。</summary>
        internal static Rectangle CollapsedBounds(Rectangle bounds, DockEdge edge, int thickness)
        {
            switch (edge)
            {
                case DockEdge.Left:
                    return new Rectangle(bounds.Left, bounds.Top, thickness, bounds.Height);
                case DockEdge.Right:
                    return new Rectangle(bounds.Right - thickness, bounds.Top, thickness, bounds.Height);
                case DockEdge.Top:
                    return new Rectangle(bounds.Left, bounds.Top, bounds.Width, thickness);
                case DockEdge.Bottom:
                    return new Rectangle(bounds.Left, bounds.Bottom - thickness, bounds.Width, thickness);
                default:
                    return bounds;
            }
        }

        public void Dispose()
        {
            hoverTimer.Stop();
            hoverTimer.Dispose();
        }
    }
}
