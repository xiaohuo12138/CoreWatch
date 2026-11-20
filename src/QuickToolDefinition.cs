using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace DesktopMonitor
{
    /// <summary>一个可排序的快捷按钮；类型和图标使用稳定标识，避免依赖当前列表位置。</summary>
    public sealed class QuickToolDefinition
    {
        /// <summary>按钮稳定身份，排序和重命名不改变此值。</summary>
        public string Id { get; set; }
        /// <summary>按钮名称，超长时省略显示但保留完整悬停提示。</summary>
        public string Name { get; set; }
        /// <summary>Folder、Url、SystemTool 或 Executable。</summary>
        public string Type { get; set; }
        /// <summary>目录、网址、EXE 路径或内置系统工具标识。</summary>
        public string Target { get; set; }
        /// <summary>仅 EXE 类型使用的启动参数，直接传递，不额外套命令解释器。</summary>
        public string Arguments { get; set; }
        /// <summary>EXE 起始目录；空值使用目标程序所在目录。</summary>
        public string WorkingDirectory { get; set; }
        /// <summary>内置线条图标标识，自定义图片有效时优先使用图片。</summary>
        public string IconId { get; set; }
        /// <summary>配置目录下的托管图标相对路径；空值使用内置图标。</summary>
        public string CustomIcon { get; set; }
        /// <summary>仅供编辑草稿预览，保存后导入图标，不将原文件路径写入 JSON。</summary>
        [ScriptIgnore]
        public string PendingIconPath { get; set; }

        public QuickToolDefinition()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "新工具";
            Type = "Folder";
            Target = "";
            Arguments = "";
            WorkingDirectory = "";
            IconId = "Workspace";
        }

        public QuickToolDefinition Clone()
        {
            return (QuickToolDefinition)MemberwiseClone();
        }

        internal static List<QuickToolDefinition> CreateDefaults()
        {
            return new List<QuickToolDefinition>
            {
                Preset("powershell", "PowerShell", "SystemTool", "PowerShell", "PowerShell"),
                Preset("wsl", "WSL", "SystemTool", "Wsl", "Wsl"),
                Preset("calculator", "计算器", "SystemTool", "Calculator", "Calculator"),
                Preset("explorer", "资源管理器", "SystemTool", "Explorer", "Explorer")
            };
        }

        private static QuickToolDefinition Preset(string id, string name, string type, string target, string icon)
        {
            return new QuickToolDefinition { Id = "default-" + id, Name = name, Type = type, Target = target, IconId = icon };
        }

        /// <summary>空列表表示用户清空；缺失列表才迁移默认入口，重复或缺失 ID 自动修复。</summary>
        internal static List<QuickToolDefinition> NormalizeList(IList<QuickToolDefinition> source)
        {
            if (source == null)
            {
                return CreateDefaults();
            }
            List<QuickToolDefinition> result = new List<QuickToolDefinition>();
            HashSet<string> ids = new HashSet<string>();
            foreach (QuickToolDefinition item in source)
            {
                if (item == null || result.Count >= 12)
                {
                    continue;
                }
                QuickToolDefinition copy = item.Clone();
                // 只迁移未修改的旧默认项，用户自己添加或修改过的工具继续保留。
                if (IsLegacyPreset(copy, "default-codex", "Codex目录", "Folder", @"%USERPROFILE%\.codex", "CodexHome"))
                {
                    continue;
                }
                if (IsLegacyPreset(copy, "default-settings", "系统设置", "SystemTool", "SystemSettings", "SystemSettings"))
                {
                    copy = Preset("explorer", "资源管理器", "SystemTool", "Explorer", "Explorer");
                }
                // 只给未改过的旧资源管理器默认项升级蓝色图标，普通文件夹和自定义图片不变。
                if (IsLegacyPreset(copy, "default-explorer", "资源管理器", "SystemTool", "Explorer", "Workspace"))
                {
                    copy.IconId = "Explorer";
                }
                if (string.IsNullOrWhiteSpace(copy.Id) || !ids.Add(copy.Id))
                {
                    copy.Id = Guid.NewGuid().ToString("N");
                    ids.Add(copy.Id);
                }
                copy.Name = string.IsNullOrWhiteSpace(copy.Name) ? "未命名" : copy.Name;
                copy.Target = copy.Target ?? "";
                copy.Arguments = copy.Arguments ?? "";
                copy.WorkingDirectory = copy.WorkingDirectory ?? "";
                if (copy.IconId == "CodexHome" || copy.IconId == "Codex")
                {
                    copy.IconId = "Workspace";
                }
                else if (copy.IconId == "Link")
                {
                    copy.IconId = "Browser";
                }
                else if (string.IsNullOrWhiteSpace(copy.IconId) || copy.IconId == "Application" || copy.IconId == "Screenshot")
                {
                    // 仅替换旧图案引用，按钮目标、顺序和用户图片继续保留。
                    copy.IconId = "Shortcut";
                }
                result.Add(copy);
            }
            return result;
        }

        private static bool IsLegacyPreset(QuickToolDefinition tool, string id, string name, string type, string target, string icon)
        {
            return tool.Id == id && tool.Name == name && tool.Type == type && tool.Target == target && tool.IconId == icon &&
                string.IsNullOrEmpty(tool.Arguments) && string.IsNullOrEmpty(tool.WorkingDirectory) &&
                string.IsNullOrEmpty(tool.CustomIcon) && string.IsNullOrEmpty(tool.PendingIconPath);
        }

        /// <summary>只检查配置格式，暂时离线的目录或程序不会因此丢失；执行时再检查可用性。</summary>
        internal string Validate()
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                return "请填写按钮名称。";
            }
            if (string.IsNullOrWhiteSpace(Target))
            {
                return "请填写或选择目标。";
            }
            if (Type == "Url")
            {
                Uri url;
                return Uri.TryCreate(Target.Trim(), UriKind.Absolute, out url) &&
                    (url.Scheme == "http" || url.Scheme == "https") ? null : "请输入完整的 HTTP 或 HTTPS 网址。";
            }
            if (Type == "SystemTool")
            {
                return QuickToolLauncher.IsSystemTool(Target) ? null : "请选择受支持的系统工具。";
            }
            if (Type != "Folder" && Type != "Executable")
            {
                return "请选择正确的按钮类型。";
            }
            try
            {
                if (!Path.IsPathRooted(Environment.ExpandEnvironmentVariables(Target.Trim())))
                {
                    return "请输入完整路径，可使用 %USERPROFILE% 等环境变量。";
                }
                if (Type == "Executable")
                {
                    if (!string.Equals(Path.GetExtension(Environment.ExpandEnvironmentVariables(Target.Trim())), ".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        return "请选择 EXE 程序。";
                    }
                    if (!string.IsNullOrWhiteSpace(WorkingDirectory) &&
                        !Path.IsPathRooted(Environment.ExpandEnvironmentVariables(WorkingDirectory.Trim())))
                    {
                        return "起始目录必须是完整路径。";
                    }
                }
            }
            catch (ArgumentException)
            {
                return "路径格式不正确。";
            }
            return null;
        }
    }
}
