using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopMonitor
{
    /// <summary>通过逐像素 Alpha 绘制窗口，使背景透明度独立于文字和图标。</summary>
    internal static class LayeredSurface
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize
        {
            public int Width;
            public int Height;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BlendFunction
        {
            public byte Operation;
            public byte Flags;
            public byte ConstantAlpha;
            public byte AlphaFormat;
        }

        /// <summary>只在数据或样式改变时提交图像，不使用持续重绘循环。</summary>
        public static void Present(Form window, Bitmap bitmap)
        {
            IntPtr desktop = GetDC(IntPtr.Zero);
            IntPtr memory = CreateCompatibleDC(desktop);
            IntPtr nativeBitmap = IntPtr.Zero;
            IntPtr previous = IntPtr.Zero;
            try
            {
                nativeBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                previous = SelectObject(memory, nativeBitmap);
                NativePoint destination = new NativePoint { X = window.Left, Y = window.Top };
                NativePoint source = new NativePoint();
                NativeSize size = new NativeSize { Width = bitmap.Width, Height = bitmap.Height };
                BlendFunction blend = new BlendFunction { ConstantAlpha = 255, AlphaFormat = 1 };
                if (!UpdateLayeredWindow(window.Handle, desktop, ref destination, ref size,
                    memory, ref source, 0, ref blend, 2))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
            }
            finally
            {
                if (previous != IntPtr.Zero)
                {
                    SelectObject(memory, previous);
                }
                if (nativeBitmap != IntPtr.Zero)
                {
                    DeleteObject(nativeBitmap);
                }
                DeleteDC(memory);
                ReleaseDC(IntPtr.Zero, desktop);
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr context);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr context);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr context);
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr context, IntPtr graphicObject);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr graphicObject);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destinationContext,
            ref NativePoint destination, ref NativeSize size, IntPtr sourceContext,
            ref NativePoint source, uint color, ref BlendFunction blend, uint flags);
    }
}
