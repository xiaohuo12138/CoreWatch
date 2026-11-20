using System;
using System.Drawing;

namespace DesktopMonitor
{
    /// <summary>悬浮面板专用文字样式，独立于设置窗口的字体、DPI 和控件布局。</summary>
    internal static class PanelTextStyle
    {
        internal const string DefaultFamily = "Microsoft YaHei UI";
        internal const float DefaultSize = 9f;
        internal static readonly string[] Families =
        {
            DefaultFamily, "Noto Sans SC", "等线", "Segoe UI", "Bahnschrift", "Cascadia Mono", "Consolas"
        };

        /// <summary>限制基准字号并规整为半磅档位，防止手改配置使固定行高中的文字裁切。</summary>
        internal static float NormalizeSize(float requested)
        {
            if (float.IsNaN(requested) || float.IsInfinity(requested))
            {
                return DefaultSize;
            }
            double bounded = Math.Max(8, Math.Min(10.5, requested));
            return (float)(Math.Round(bounded * 2, MidpointRounding.AwayFromZero) / 2);
        }

        /// <summary>字体缺失或不支持指定字重时使用微软雅黑，避免导入配置后启动失败。</summary>
        internal static string ResolveFamily(string requested, bool bold)
        {
            if (!string.IsNullOrWhiteSpace(requested) && requested.Length <= 128)
            {
                try
                {
                    using (FontFamily family = new FontFamily(requested.Trim()))
                    {
                        if (family.IsStyleAvailable(bold ? FontStyle.Bold : FontStyle.Regular))
                        {
                            return family.Name;
                        }
                    }
                }
                catch (ArgumentException)
                {
                    // 别的电脑可能没有同名字体，保留其余设置并回退到系统中文字体。
                }
            }
            return DefaultFamily;
        }

        /// <summary>以数值字号为基准，标签、时钟和工具名称保持原有字号差，避免紧凑区域重叠。</summary>
        internal static Font[] CreateFonts(UserPreferences preferences)
        {
            string family = ResolveFamily(preferences.PanelFontFamily, preferences.PanelFontBold);
            FontStyle style = preferences.PanelFontBold ? FontStyle.Bold : FontStyle.Regular;
            Font[] fonts = new Font[4];
            float size = NormalizeSize(preferences.PanelFontSize);
            float[] sizes = { size - 0.5f, size, size - 1f, size - 2f };
            try
            {
                for (int index = 0; index < fonts.Length; index++)
                {
                    fonts[index] = new Font(family, sizes[index], style, GraphicsUnit.Point);
                }
                return fonts;
            }
            catch
            {
                foreach (Font font in fonts)
                {
                    if (font != null)
                    {
                        font.Dispose();
                    }
                }
                throw;
            }
        }
    }
}
