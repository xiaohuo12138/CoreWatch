using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace DesktopMonitor
{
    /// <summary>按需缓存内嵌图标和用户图片；只有保存自定义图片时才复制文件。</summary>
    internal sealed class ToolIconStore : IDisposable
    {
        private readonly string directory;
        private readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>();

        internal ToolIconStore(string directory)
        {
            this.directory = directory;
        }

        internal static string ResolveManagedPath(string directory, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative))
            {
                return null;
            }
            try
            {
                if (Path.IsPathRooted(relative))
                {
                    return null;
                }
                string root = Path.GetFullPath(Path.Combine(directory, "icons")) + Path.DirectorySeparatorChar;
                string path = Path.GetFullPath(Path.Combine(directory, relative));
                return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
            catch (PathTooLongException)
            {
                return null;
            }
        }

        internal Bitmap Get(QuickToolDefinition tool)
        {
            string path = !string.IsNullOrWhiteSpace(tool.PendingIconPath) ? tool.PendingIconPath : ResolveManagedPath(directory, tool.CustomIcon);
            if (path == null)
            {
                return null;
            }
            Bitmap bitmap;
            if (images.TryGetValue(path, out bitmap))
            {
                return bitmap;
            }
            try
            {
                bitmap = Decode(path);
            }
            catch (Exception error)
            {
                if (!(error is IOException) && !(error is UnauthorizedAccessException) && !(error is ArgumentException) &&
                    !(error is OutOfMemoryException) && !(error is System.Runtime.InteropServices.ExternalException))
                {
                    throw;
                }
                bitmap = null;
            }
            images[path] = bitmap;
            return bitmap;
        }

        /// <summary>直接读取 EXE 内嵌图标并缓存缩略图，不依赖素材原目录或写入磁盘。</summary>
        internal Bitmap GetBuiltIn(QuickToolKind kind)
        {
            string resource = "CoreWatch.Tool." + kind.ToString();
            string key = "resource:" + resource;
            Bitmap bitmap;
            if (images.TryGetValue(key, out bitmap))
            {
                return bitmap;
            }
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (stream == null)
                {
                    images[key] = null;
                    return null;
                }
                using (Image source = Image.FromStream(stream))
                {
                    bitmap = Resize(source);
                }
            }
            images[key] = bitmap;
            return bitmap;
        }

        /// <summary>释放文件句柄后只保留小尺寸位图，原图可移动或删除。</summary>
        private static Bitmap Decode(string path)
        {
            string extension = Path.GetExtension(path);
            if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".ico", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("图标仅支持 PNG 或 ICO。");
            }
            using (Stream stream = File.OpenRead(path))
            {
                if (extension.Equals(".ico", StringComparison.OrdinalIgnoreCase))
                {
                    using (Icon icon = new Icon(stream, 64, 64))
                    using (Bitmap source = icon.ToBitmap())
                    {
                        return Resize(source);
                    }
                }
                using (Image source = Image.FromStream(stream))
                {
                    return Resize(source);
                }
            }
        }

        private static Bitmap Resize(Image source)
        {
            Bitmap result = new Bitmap(128, 128, PixelFormat.Format32bppPArgb);
            result.SetResolution(96, 96);
            using (Graphics graphics = Graphics.FromImage(result))
            {
                graphics.Clear(Color.Transparent);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float scale = Math.Min(128f / source.Width, 128f / source.Height);
                float width = source.Width * scale;
                float height = source.Height * scale;
                graphics.DrawImage(source, (128 - width) / 2, (128 - height) / 2, width, height);
            }
            return result;
        }

        /// <summary>内容哈希去重，同目录保存过的图片不重复复制，不自动删除历史图标。</summary>
        internal static List<QuickToolDefinition> Import(IList<QuickToolDefinition> tools, string directory)
        {
            List<QuickToolDefinition> result = QuickToolDefinition.NormalizeList(tools);
            foreach (QuickToolDefinition tool in result)
            {
                if (string.IsNullOrWhiteSpace(tool.PendingIconPath))
                {
                    continue;
                }
                using (Bitmap image = Decode(tool.PendingIconPath))
                using (MemoryStream buffer = new MemoryStream())
                using (SHA256 hash = SHA256.Create())
                {
                    image.Save(buffer, ImageFormat.Png);
                    byte[] bytes = buffer.ToArray();
                    string name = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant() + ".png";
                    string icons = Path.Combine(directory, "icons");
                    Directory.CreateDirectory(icons);
                    string destination = Path.Combine(icons, name);
                    if (!File.Exists(destination))
                    {
                        File.WriteAllBytes(destination, bytes);
                    }
                    tool.CustomIcon = "icons/" + name;
                    tool.PendingIconPath = null;
                }
            }
            return result;
        }

        public void Dispose()
        {
            foreach (Bitmap bitmap in images.Values)
            {
                if (bitmap != null)
                {
                    bitmap.Dispose();
                }
            }
            images.Clear();
        }
    }
}
