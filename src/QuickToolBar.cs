using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DesktopMonitor
{
    /// <summary>只保留当前十个图标标识，历史数值留空，避免复用已删除图标的身份。</summary>
    internal enum QuickToolKind
    {
        None = -1,
        PowerShell = 0,
        Wsl = 1,
        Calculator = 2,
        SystemSettings = 3,
        Workspace = 4,
        Browser = 5,
        Notepad = 8,
        TaskManager = 9,
        Explorer = 11,
        Shortcut = 13
    }

    /// <summary>四列、最多三排的紧凑无框工具区，保留图片原貌，图标留白居中、名称置下。</summary>
    internal sealed class QuickToolBar : IDisposable
    {
        private List<QuickToolDefinition> tools;
        private ToolIconStore icons;
        private readonly string directory;
        internal static readonly string[] IconIds = { "PowerShell", "Wsl", "Calculator", "Explorer", "Workspace", "Browser", "SystemSettings", "Notepad", "TaskManager", "Shortcut" };
        internal static readonly string[] IconLabels = { "终端", "Linux", "计算器", "资源管理器", "文件夹", "浏览器", "设置", "记事本", "任务管理器", "快捷方式" };
        internal const int Columns = 4;
        internal const int MaximumTools = 12;
        internal const int TileSize = 62;
        /// <summary>40 像素图标在 62 像素列中居中，避免撑满列宽后过于拥挤。</summary>
        internal const int IconSize = 40;
        /// <summary>图标和名称共占 62 像素高度，整块区域均可点击。</summary>
        internal const int TileHeight = 62;
        internal const int Gap = 8;
        internal const int Top = 251;
        internal int Count { get { return tools.Count; } }
        internal int PanelHeight { get { return GetPanelHeight(Count); } }

        internal QuickToolBar(string directory)
        {
            this.directory = directory;
            SetTools(null);
        }

        internal List<QuickToolDefinition> CloneTools()
        {
            return QuickToolDefinition.NormalizeList(tools);
        }

        internal QuickToolDefinition GetTool(int index)
        {
            return tools[index];
        }

        internal void SetTools(IList<QuickToolDefinition> definitions)
        {
            if (icons != null)
            {
                icons.Dispose();
            }
            tools = QuickToolDefinition.NormalizeList(definitions);
            icons = new ToolIconStore(directory);
        }

        /// <summary>仅为实际使用的排数增加高度，四个工具时不占用第二排空间。</summary>
        internal static int GetPanelHeight(int count)
        {
            if (count < 0 || count > MaximumTools)
            {
                throw new ArgumentOutOfRangeException("count");
            }
            int rows = Math.Max(1, (count + Columns - 1) / Columns);
            return Top + rows * TileHeight + (rows - 1) * Gap + 11;
        }

        internal static RectangleF GetBounds(int index)
        {
            if (index < 0 || index >= MaximumTools)
            {
                throw new ArgumentOutOfRangeException("index");
            }
            return new RectangleF(14 + (index % Columns) * (TileSize + Gap),
                Top + (index / Columns) * (TileHeight + Gap), TileSize, TileHeight);
        }

        /// <summary>绘制和鼠标交互共用同一组逻辑坐标，间隔区域不会触发工具。</summary>
        internal int HitTest(PointF pointer)
        {
            for (int index = 0; index < Count; index++)
            {
                if (GetBounds(index).Contains(pointer))
                {
                    return index;
                }
            }
            return -1;
        }

        internal string GetLabel(int index)
        {
            return tools[index].Name;
        }

        /// <summary>图标直接绘制在面板上，不另画按钮底框；悬停抬起、按压下移提供反馈。</summary>
        internal void Draw(Graphics graphics, Font font, int hovered, int pressed)
        {
            if (Count == 0)
            {
                using (SolidBrush hint = new SolidBrush(Color.FromArgb(199, 217, 235)))
                using (StringFormat centered = new StringFormat())
                {
                    centered.Alignment = StringAlignment.Center;
                    centered.LineAlignment = StringAlignment.Center;
                    graphics.DrawString("请从托盘配置快捷工具", font, hint, new RectangleF(14, Top, 272, TileHeight), centered);
                }
            }
            for (int index = 0; index < Count; index++)
            {
                bool isHovered = hovered == index;
                DrawTool(graphics, font, tools[index], icons, GetBounds(index), isHovered, pressed == index && isHovered);
            }
        }

        /// <summary>绘制面板工具入口；图标两侧保留留白，名称独立放在下方。</summary>
        internal static void DrawTool(Graphics graphics, Font font, QuickToolDefinition tool, ToolIconStore icons,
            RectangleF bounds, bool hovered, bool pressed)
        {
            GraphicsState state = graphics.Save();
            try
            {
                float offset = pressed ? 1 : hovered ? -1 : 0;
                graphics.TranslateTransform(bounds.X + (bounds.Width - IconSize) / 2, bounds.Y + offset);
                DrawDefinitionIcon(graphics, tool, icons, IconSize);
            }
            finally
            {
                graphics.Restore(state);
            }
            using (SolidBrush text = new SolidBrush(hovered ? Color.FromArgb(190, 235, 255) : Color.FromArgb(242, 248, 255)))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags = StringFormatFlags.NoWrap;
                format.Trimming = StringTrimming.EllipsisCharacter;
                graphics.DrawString(tool.Name, font, text,
                    new RectangleF(bounds.X, bounds.Y + IconSize + 3, bounds.Width, 18), format);
            }
        }

        /// <summary>列表缩略图默认 24 像素，面板大图直接从缓存原图采样，避免放大低清缩略图。</summary>
        internal static void DrawDefinitionIcon(Graphics graphics, QuickToolDefinition tool, ToolIconStore icons)
        {
            DrawDefinitionIcon(graphics, tool, icons, 24);
        }

        /// <summary>优先用户图片，其次内嵌图标；资源异常时才使用矢量兜底，不改写用户文件。</summary>
        internal static void DrawDefinitionIcon(Graphics graphics, QuickToolDefinition tool, ToolIconStore icons, float size)
        {
            Bitmap image = icons.Get(tool);
            QuickToolKind kind = QuickToolKind.Shortcut;
            if (image == null)
            {
                bool custom = !string.IsNullOrWhiteSpace(tool.CustomIcon) || !string.IsNullOrWhiteSpace(tool.PendingIconPath);
                if (custom || !Enum.TryParse(tool.IconId, out kind) || !Enum.IsDefined(typeof(QuickToolKind), kind) || kind == QuickToolKind.None)
                {
                    kind = QuickToolKind.Shortcut;
                }
                image = icons.GetBuiltIn(kind);
            }
            if (image != null)
            {
                GraphicsState state = graphics.Save();
                try
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(image, new RectangleF(0, 0, size, size));
                }
                finally
                {
                    graphics.Restore(state);
                }
                return;
            }
            GraphicsState vector = graphics.Save();
            try
            {
                graphics.ScaleTransform(size / 24, size / 24);
                DrawIcon(graphics, kind == QuickToolKind.Explorer ? QuickToolKind.Workspace : kind);
            }
            finally
            {
                graphics.Restore(vector);
            }
        }

        /// <summary>图标共用 24×24 坐标、蓝白配色和统一线宽。</summary>
        internal static void DrawIcon(Graphics graphics, QuickToolKind tool)
        {
            using (Pen stroke = new Pen(Color.FromArgb(190, 227, 255), 1.4f))
            using (SolidBrush accent = new SolidBrush(Color.FromArgb(135, 214, 250)))
            {
                stroke.StartCap = LineCap.Round;
                stroke.EndCap = LineCap.Round;
                stroke.LineJoin = LineJoin.Round;
                switch (tool)
                {
                    case QuickToolKind.PowerShell:
                        graphics.DrawRectangle(stroke, 1, 4, 22, 17);
                        graphics.DrawLines(stroke, new[] { new PointF(6, 9), new PointF(10, 12.5f), new PointF(6, 16) });
                        graphics.DrawLine(stroke, 13, 16, 18, 16);
                        break;
                    case QuickToolKind.Wsl:
                        graphics.DrawEllipse(stroke, 7, 1.5f, 10, 11);
                        graphics.DrawEllipse(stroke, 5, 9, 14, 13);
                        graphics.FillEllipse(accent, 4, 20, 7, 3);
                        graphics.FillEllipse(accent, 13, 20, 7, 3);
                        graphics.DrawLine(stroke, 8, 12, 3, 17);
                        graphics.DrawLine(stroke, 16, 12, 21, 17);
                        graphics.FillEllipse(accent, 9, 5, 1.5f, 1.5f);
                        graphics.FillEllipse(accent, 13.5f, 5, 1.5f, 1.5f);
                        graphics.DrawLines(stroke, new[] { new PointF(10, 8), new PointF(12, 9.5f), new PointF(14, 8) });
                        break;
                    case QuickToolKind.Calculator:
                        graphics.DrawRectangle(stroke, 4, 1, 16, 22);
                        graphics.DrawRectangle(stroke, 7, 4, 10, 5);
                        for (int row = 0; row < 2; row++)
                        {
                            for (int column = 0; column < 3; column++)
                            {
                                graphics.FillRectangle(accent, 7 + column * 4, 13 + row * 5, 2, 2);
                            }
                        }
                        break;
                    case QuickToolKind.SystemSettings:
                        PointF[] teeth = new PointF[32];
                        for (int index = 0; index < teeth.Length; index++)
                        {
                            double angle = index * Math.PI * 2 / teeth.Length;
                            float radius = index % 4 == 0 || index % 4 == 3 ? 8 : 10.5f;
                            teeth[index] = new PointF(12 + radius * (float)Math.Cos(angle), 12 + radius * (float)Math.Sin(angle));
                        }
                        graphics.DrawPolygon(stroke, teeth);
                        graphics.DrawEllipse(stroke, 8.5f, 8.5f, 7, 7);
                        break;
                    case QuickToolKind.Workspace:
                        graphics.DrawLines(stroke, new[] { new PointF(2, 20), new PointF(2, 6), new PointF(10, 6), new PointF(12, 9), new PointF(22, 9), new PointF(22, 20), new PointF(2, 20) });
                        graphics.DrawLine(stroke, 2, 11, 22, 11);
                        break;
                    case QuickToolKind.Browser:
                        graphics.DrawEllipse(stroke, 2, 2, 20, 20);
                        graphics.DrawEllipse(stroke, 7, 2, 10, 20);
                        graphics.DrawLine(stroke, 2, 12, 22, 12);
                        break;
                    case QuickToolKind.Shortcut:
                        graphics.DrawLines(stroke, new[] { new PointF(4, 19), new PointF(4, 11), new PointF(17, 11) });
                        graphics.DrawLines(stroke, new[] { new PointF(12, 5), new PointF(19, 11), new PointF(12, 17) });
                        break;
                    case QuickToolKind.Notepad:
                        graphics.DrawRectangle(stroke, 5, 2, 14, 21);
                        for (int line = 0; line < 3; line++)
                        {
                            graphics.DrawLine(stroke, 8, 8 + line * 4, 16, 8 + line * 4);
                        }
                        break;
                    case QuickToolKind.TaskManager:
                        graphics.DrawRectangle(stroke, 2, 3, 20, 18);
                        graphics.DrawLines(stroke, new[] { new PointF(4, 15), new PointF(8, 15), new PointF(11, 8), new PointF(14, 17), new PointF(17, 12), new PointF(20, 12) });
                        break;
                }
            }
        }

        public void Dispose()
        {
            icons.Dispose();
        }


    }
}
