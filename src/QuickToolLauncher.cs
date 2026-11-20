using System;
using System.Diagnostics;
using System.IO;

namespace DesktopMonitor
{
    /// <summary>按配置构建启动请求，不在打开编辑器、保存或预览时执行目标。</summary>
    internal static class QuickToolLauncher
    {
        internal static readonly string[] SystemToolIds =
            { "PowerShell", "Wsl", "Calculator", "SystemSettings", "TaskManager", "Notepad", "Explorer" };
        internal static readonly string[] SystemToolLabels =
            { "PowerShell", "WSL", "计算器", "系统设置", "任务管理器", "记事本", "资源管理器" };

        /// <summary>PowerShell 默认工作文件夹。</summary>
        internal static string WorkspacePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "CoreWatch"); }
        }

        /// <summary>Windows 自带计算器的启动请求。</summary>
        internal static ProcessStartInfo CreateCalculatorStartInfo()
        {
            return new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "calc.exe"),
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal
            };
        }

        /// <summary>Windows 设置主页的启动请求。</summary>
        internal static ProcessStartInfo CreateSystemSettingsStartInfo()
        {
            return new ProcessStartInfo
            {
                FileName = "ms-settings:",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal
            };
        }

        /// <summary>优先选择 PowerShell 7，保留用户工作目录。</summary>
        internal static ProcessStartInfo CreatePowerShellStartInfo()
        {
            string modernShell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "PowerShell", "7", "pwsh.exe");
            string builtInShell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
            return new ProcessStartInfo
            {
                FileName = File.Exists(modernShell) ? modernShell : builtInShell,
                Arguments = "-NoLogo -NoProfile",
                WorkingDirectory = WorkspacePath,
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal
            };
        }

        /// <summary>进入默认 WSL 发行版的 Linux 用户主目录。</summary>
        internal static ProcessStartInfo CreateWslStartInfo()
        {
            return new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "wsl.exe"),
                Arguments = "--cd ~",
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal
            };
        }

        internal static bool IsSystemTool(string id)
        {
            return Array.IndexOf(SystemToolIds, id) >= 0;
        }

        internal static string TypeLabel(string type)
        {
            switch (type)
            {
                case "Folder": return "文件夹";
                case "Url": return "网页链接";
                case "SystemTool": return "系统工具";
                case "Executable": return "EXE 程序";
                default: return "未知类型";
            }
        }

        internal static ProcessStartInfo CreateStartInfo(QuickToolDefinition tool)
        {
            string validation = tool.Validate();
            if (validation != null)
            {
                throw new ArgumentException(validation);
            }
            string target = Environment.ExpandEnvironmentVariables(tool.Target.Trim());
            if (tool.Type == "Url")
            {
                return Normal(target);
            }
            if (tool.Type == "SystemTool")
            {
                return CreateSystemTool(tool.Target);
            }
            if (tool.Type == "Folder")
            {
                if (!Directory.Exists(target))
                {
                    throw new DirectoryNotFoundException("目录不存在或暂时不可用：" + target);
                }
                ProcessStartInfo folder = Normal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
                folder.Arguments = "\"" + target + "\"";
                return folder;
            }
            if (!File.Exists(target))
            {
                throw new FileNotFoundException("程序不存在或暂时不可用：" + target);
            }
            string directory = string.IsNullOrWhiteSpace(tool.WorkingDirectory) ? Path.GetDirectoryName(target) :
                Environment.ExpandEnvironmentVariables(tool.WorkingDirectory.Trim());
            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException("起始目录不存在或暂时不可用：" + directory);
            }
            ProcessStartInfo executable = Normal(target);
            executable.Arguments = tool.Arguments ?? "";
            executable.WorkingDirectory = directory;
            return executable;
        }

        /// <summary>保留原有 PowerShell 工作目录和 WSL 默认用户目录的启动行为。</summary>
        private static ProcessStartInfo CreateSystemTool(string id)
        {
            if (id == "PowerShell")
            {
                return CreatePowerShellStartInfo();
            }
            if (id == "Wsl")
            {
                return CreateWslStartInfo();
            }
            if (id == "SystemSettings")
            {
                return CreateSystemSettingsStartInfo();
            }
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (id == "Explorer")
            {
                return Normal(Path.Combine(windows, "explorer.exe"));
            }
            string executable = id == "Calculator" ? "calc.exe" : id == "TaskManager" ? "Taskmgr.exe" : "notepad.exe";
            return Normal(Path.Combine(windows, "System32", executable));
        }

        private static ProcessStartInfo Normal(string fileName)
        {
            return new ProcessStartInfo { FileName = fileName, UseShellExecute = true, WindowStyle = ProcessWindowStyle.Normal };
        }

        internal static void Open(QuickToolDefinition tool)
        {
            ProcessStartInfo startInfo = CreateStartInfo(tool);
            if (tool.Type == "SystemTool" && tool.Target == "PowerShell")
            {
                Directory.CreateDirectory(startInfo.WorkingDirectory);
            }
            using (Process process = Process.Start(startInfo))
            {
                // 仅释放句柄，目标应用独立运行。
            }
        }
    }
}
