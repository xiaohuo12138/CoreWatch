using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopMonitor
{
    /// <summary>白色设置页中的紧凑图标网格，固定两行五列，支持鼠标及方向键选择。</summary>
    internal sealed class BuiltInIconPicker : Control
    {
        private readonly ToolIconStore icons;
        private const int Columns = 5;
        private const int Rows = 2;
        private readonly ToolTip toolTip = new ToolTip { InitialDelay = 300, AutoPopDelay = 5000, ShowAlways = true };
        private readonly QuickToolDefinition[] options;
        /// <summary>只表示编辑草稿中的选中项，不执行工具，也不保存配置。</summary>
        private int selectedIndex;
        private int hoveredIndex = -1;
        private float displayScale = 1;

        internal event EventHandler SelectedIndexChanged;
        /// <summary>首次显示拿到真实 DPI 后，请父表单重新为完整网格预留高度。</summary>
        internal event EventHandler LayoutMetricsChanged;

        internal BuiltInIconPicker(ToolIconStore icons)
        {
            this.icons = icons;
            options = new QuickToolDefinition[QuickToolBar.IconIds.Length];
            for (int index = 0; index < options.Length; index++)
            {
                options[index] = new QuickToolDefinition { IconId = QuickToolBar.IconIds[index] };
            }
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = SystemColors.Window;
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "内置图标选择";
        }

        internal int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                if (value < 0 || value >= options.Length)
                {
                    throw new ArgumentOutOfRangeException("value");
                }
                if (selectedIndex == value)
                {
                    return;
                }
                selectedIndex = value;
                AccessibleDescription = "已选择：" + QuickToolBar.IconLabels[value];
                Invalidate();
                EventHandler handler = SelectedIndexChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        private int Scaled(int value)
        {
            return (int)Math.Round(value * displayScale);
        }
        private int Gap { get { return Scaled(6); } }
        private int RowHeight { get { return Scaled(44) + Font.Height + Scaled(6); } }

        internal Rectangle GetItemBounds(int index)
        {
            int cellWidth = Math.Max(1, (ClientSize.Width - (Columns - 1) * Gap) / Columns);
            return new Rectangle((index % Columns) * (cellWidth + Gap),
                (index / Columns) * (RowHeight + Gap), cellWidth, RowHeight);
        }

        /// <summary>外部表单预留全部行高，网格内部不滚动，由设置页统一负责滚动。</summary>
        public override Size GetPreferredSize(Size proposedSize)
        {
            int width = proposedSize.Width > 0 ? proposedSize.Width : Math.Max(1, Width);
            return new Size(width, Rows * (RowHeight + Gap) - Gap);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            using (Graphics graphics = CreateGraphics())
            {
                displayScale = graphics.DpiX / 96f;
            }
            EventHandler handler = LayoutMetricsChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            for (int index = 0; index < options.Length; index++)
            {
                Rectangle bounds = GetItemBounds(index);
                bool chosen = index == selectedIndex;
                if (chosen || index == hoveredIndex)
                {
                    using (SolidBrush fill = new SolidBrush(chosen ? Color.FromArgb(232, 243, 255) : Color.FromArgb(245, 247, 250)))
                    {
                        e.Graphics.FillRectangle(fill, bounds);
                    }
                }
                if (chosen)
                {
                    using (Pen outline = new Pen(Color.FromArgb(70, 139, 211), Math.Max(1, displayScale)))
                    {
                        e.Graphics.DrawRectangle(outline, bounds.X + 1, bounds.Y + 1, bounds.Width - 3, bounds.Height - 3);
                    }
                }
                GraphicsState state = e.Graphics.Save();
                try
                {
                    int iconSize = Math.Min(Scaled(32), Math.Max(1, bounds.Width - Scaled(10)));
                    e.Graphics.TranslateTransform(bounds.X + (bounds.Width - iconSize) / 2, bounds.Y + Scaled(4));
                    QuickToolBar.DrawDefinitionIcon(e.Graphics, options[index], icons, iconSize);
                }
                finally
                {
                    e.Graphics.Restore(state);
                }
                Rectangle label = new Rectangle(bounds.X + Scaled(3), bounds.Y + Scaled(39),
                    bounds.Width - Scaled(6), Font.Height + Scaled(4));
                TextRenderer.DrawText(e.Graphics, QuickToolBar.IconLabels[index], Font, label,
                    chosen ? Color.FromArgb(29, 91, 160) : SystemColors.ControlText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                if (chosen && Focused)
                {
                    bounds.Inflate(-Scaled(3), -Scaled(3));
                    ControlPaint.DrawFocusRectangle(e.Graphics, bounds);
                }
            }
        }

        private int HitTest(Point point)
        {
            for (int index = 0; index < options.Length; index++)
            {
                if (GetItemBounds(index).Contains(point))
                {
                    return index;
                }
            }
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int index = HitTest(e.Location);
            if (e.Button == MouseButtons.Left && index >= 0)
            {
                Focus();
                SelectedIndex = index;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = HitTest(e.Location);
            if (index != hoveredIndex)
            {
                hoveredIndex = index;
                toolTip.SetToolTip(this, index >= 0 ? QuickToolBar.IconLabels[index] : null);
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoveredIndex = -1;
            toolTip.SetToolTip(this, null);
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            return key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down ||
                key == Keys.Home || key == Keys.End || base.IsInputKey(keyData);
        }

        /// <summary>键盘移动同样只改变草稿；上下移动固定跨越五列。</summary>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int index = selectedIndex;
            switch (e.KeyCode)
            {
                case Keys.Left:
                    index--;
                    break;
                case Keys.Right:
                    index++;
                    break;
                case Keys.Up:
                    index -= Columns;
                    break;
                case Keys.Down:
                    index += Columns;
                    break;
                case Keys.Home:
                    index = 0;
                    break;
                case Keys.End:
                    index = options.Length - 1;
                    break;
                default:
                    return;
            }
            SelectedIndex = Math.Max(0, Math.Min(options.Length - 1, index));
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
