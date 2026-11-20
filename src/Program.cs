using System;
using System.Threading;
using System.Windows.Forms;

namespace DesktopMonitor
{
    /// <summary>启动单实例悬浮窗；用户设置保存到 LocalAppData，不写监控日志。</summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] arguments)
        {
            bool created;
            using (Mutex instance = new Mutex(true, @"Local\CodexDesktopMonitor", out created))
            {
                if (!created)
                {
                    MessageBox.Show("CoreWatch 已在运行，请在系统托盘中双击图标显示窗口。", "CoreWatch");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Overlay());
            }
        }

    }
}
