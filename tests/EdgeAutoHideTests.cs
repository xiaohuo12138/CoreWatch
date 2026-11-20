using System;
using System.Drawing;
using System.Windows.Forms;
using DesktopMonitor;

internal static class EdgeAutoHideTests
{
    private static int assertions;

    private static void Check(bool condition, string name)
    {
        if (!condition)
        {
            throw new Exception(name);
        }
        assertions++;
    }

    [STAThread]
    private static void Main()
    {
        Rectangle negativeScreen = new Rectangle(-1920, -200, 1920, 1080);
        Check(EdgeAutoHide.FindEdge(new Rectangle(-1910, 100, 320, 294), negativeScreen, 16)
            == EdgeAutoHide.DockEdge.Left, "副屏负坐标左侧吸附");
        Check(EdgeAutoHide.FindEdge(new Rectangle(-1903, 100, 320, 294), negativeScreen, 16)
            == EdgeAutoHide.DockEdge.None, "17 像素不应吸附");
        Check(EdgeAutoHide.FindEdge(new Rectangle(-1904, 100, 320, 294), negativeScreen, 16)
            == EdgeAutoHide.DockEdge.Left, "16 像素应吸附");

        foreach (EdgeAutoHide.DockEdge edge in new[]
        {
            EdgeAutoHide.DockEdge.Left, EdgeAutoHide.DockEdge.Right,
            EdgeAutoHide.DockEdge.Top, EdgeAutoHide.DockEdge.Bottom
        })
        {
            Rectangle snapped = EdgeAutoHide.Snap(new Rectangle(-1500, 30, 320, 294), negativeScreen, edge);
            Rectangle strip = EdgeAutoHide.CollapsedBounds(snapped, edge, 3);
            Check(negativeScreen.Contains(snapped), edge + " 展开不越界");
            Check(negativeScreen.Contains(strip), edge + " 窄条不越界或跨屏");
            Check(edge == EdgeAutoHide.DockEdge.Left || edge == EdgeAutoHide.DockEdge.Right
                ? strip.Width == 3 : strip.Height == 3, edge + " 窄条厚度减半");
        }

        using (Form window = new Form())
        using (ContextMenuStrip menu = new ContextMenuStrip())
        {
            window.FormBorderStyle = FormBorderStyle.None;
            window.StartPosition = FormStartPosition.Manual;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            window.Bounds = new Rectangle(area.Right - 320 - 8, area.Top + 100, 320, 294);
            window.Controls.Add(new Label { Text = "测试数据" });
            using (EdgeAutoHide docking = new EdgeAutoHide(window, menu))
            {
                docking.DockAfterDrag();
                Rectangle expanded = window.Bounds;
                Check(expanded.Right == area.Right, "实际窗体吸附到右边缘");
                Point away = new Point(area.Left + 20, area.Top + 20);
                docking.EvaluatePointer(new Point(window.Left + 20, window.Top + 20));
                Check(window.Bounds == expanded, "鼠标在窗口内保持展开");
                docking.EvaluatePointer(away);
                Check(window.Width == 3 && window.Right == area.Right, "首次移出即收起为 3 像素");
                docking.EvaluatePointer(new Point(window.Left + 1, window.Top + 2));
                Check(window.Bounds == expanded, "鼠标进入窄条恢复原始尺寸");
                docking.EvaluatePointer(away);
                docking.Enabled = false;
                Check(window.Bounds == expanded, "关闭功能立即展开");
                docking.EvaluatePointer(away);
                Check(window.Bounds == expanded, "关闭功能后不再收起");
                docking.Enabled = true;
                docking.BeginDrag();
                docking.EvaluatePointer(away);
                Check(window.Bounds == expanded, "拖动期间不自动收起");
                window.Left = area.Left + 100;
                window.Top = area.Top + 100;
                docking.DockAfterDrag();
                Rectangle floating = window.Bounds;
                docking.EvaluatePointer(away);
                Check(window.Bounds == floating, "拖离边缘后保持浮动");
            }
        }
        Console.WriteLine("Passed " + assertions + " assertions.");
    }
}
