using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using System.Web.Script.Serialization;

namespace DesktopMonitor
{
    /// <summary>保存用户选择，不包含监控数据、动画相位或临时隐藏状态。</summary>
    public sealed class UserPreferences
    {
        /// <summary>稳定场景标识：Beach、Snow、Garden、Pond、Terrace；已移除的 Study 回退海滩。</summary>
        public string Scene { get; set; }
        /// <summary>背景透明度为 0～100 的十整数档，0 表示不透明。</summary>
        public int TransparencyPercent { get; set; }
        /// <summary>采样间隔，单位秒，允许 1、2、3、5。</summary>
        public int RefreshSeconds { get; set; }
        /// <summary>窗口是否保持置顶。</summary>
        public bool AlwaysOnTop { get; set; }
        /// <summary>是否允许靠边吸附并在鼠标移出后收起。</summary>
        public bool AutoHide { get; set; }
        /// <summary>启用顶部灵动岛；默认关闭，旧配置继续使用经典看板。</summary>
        public bool DynamicIsland { get; set; }
        /// <summary>展开窗口的屏幕像素坐标；空值使用默认右上角位置。</summary>
        public int? WindowX { get; set; }
        public int? WindowY { get; set; }
        /// <summary>仅影响悬浮面板；字体缺失时回退微软雅黑 UI，设置窗口不受影响。</summary>
        public string PanelFontFamily { get; set; }
        /// <summary>监控数值基准字号，单位 pt，允许 8～10.5，按 0.5 递增。</summary>
        public float PanelFontSize { get; set; }
        /// <summary>是否加粗面板文字；默认开启以改善透明背景下的小字清晰度。</summary>
        public bool PanelFontBold { get; set; }
        /// <summary>按钮顺序即列表顺序；空列表表示清空，旧配置缺失时采用四个默认入口。</summary>
        public List<QuickToolDefinition> QuickTools { get; set; }

        public UserPreferences()
        {
            Scene = "Beach";
            TransparencyPercent = 10;
            RefreshSeconds = 1;
            AlwaysOnTop = true;
            AutoHide = true;
            PanelFontFamily = PanelTextStyle.DefaultFamily;
            PanelFontSize = PanelTextStyle.DefaultSize;
            PanelFontBold = true;
            QuickTools = QuickToolDefinition.CreateDefaults();
        }
    }

    /// <summary>仅在用户配置目录保存设置，先写临时文件再替换，避免中途退出损坏配置。</summary>
    internal sealed class SettingsStore
    {
        private readonly string filePath;
        private string lastSavedJson;

        /// <summary>当前配置文件所在目录，供设置菜单打开；与工作目录入口区分。</summary>
        internal string DirectoryPath { get { return Path.GetDirectoryName(filePath); } }

        internal static string DefaultPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CoreWatch", "settings.json"); }
        }

        public SettingsStore() : this(DefaultPath) { }

        internal SettingsStore(string filePath)
        {
            this.filePath = filePath;
        }

        /// <summary>配置缺失或格式损坏时采用默认值，不影响看板启动。</summary>
        internal UserPreferences Load()
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return new UserPreferences();
                }
                UserPreferences preferences = new JavaScriptSerializer().Deserialize<UserPreferences>(File.ReadAllText(filePath, Encoding.UTF8));
                return Normalize(preferences ?? new UserPreferences());
            }
            catch (Exception error)
            {
                if (IsStorageError(error) || error is ArgumentException || error is InvalidOperationException)
                {
                    return new UserPreferences();
                }
                throw;
            }
        }

        /// <summary>非法档位和已移除场景回落到受支持值，避免启动后设置与实际行为不一致。</summary>
        internal static UserPreferences Normalize(UserPreferences preferences)
        {
            SceneKind scene;
            if (!Enum.TryParse(preferences.Scene, true, out scene) || !Enum.IsDefined(typeof(SceneKind), scene))
            {
                scene = SceneKind.Beach;
            }
            preferences.Scene = scene.ToString();
            preferences.QuickTools = QuickToolDefinition.NormalizeList(preferences.QuickTools);
            preferences.PanelFontFamily = PanelTextStyle.ResolveFamily(preferences.PanelFontFamily, preferences.PanelFontBold);
            preferences.PanelFontSize = PanelTextStyle.NormalizeSize(preferences.PanelFontSize);
            preferences.TransparencyPercent = ((Math.Max(0, Math.Min(100, preferences.TransparencyPercent)) + 5) / 10) * 10;
            if (preferences.RefreshSeconds != 1 && preferences.RefreshSeconds != 2 && preferences.RefreshSeconds != 3 && preferences.RefreshSeconds != 5)
            {
                preferences.RefreshSeconds = 1;
            }
            return preferences;
        }

        /// <summary>只有设置内容变化时才落盘，正常采样和动画帧不触发写入。</summary>
        internal bool TrySave(UserPreferences preferences)
        {
            string temporaryPath = filePath + ".tmp";
            try
            {
                string json = new JavaScriptSerializer().Serialize(Normalize(preferences));
                if (json == lastSavedJson && File.Exists(filePath))
                {
                    return true;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));
                if (File.Exists(filePath))
                {
                    File.Replace(temporaryPath, filePath, null);
                }
                else
                {
                    File.Move(temporaryPath, filePath);
                }
                lastSavedJson = json;
                return true;
            }
            catch (Exception error)
            {
                if (!IsStorageError(error))
                {
                    throw;
                }
                return false;
            }
            finally
            {
                try
                {
                    if (File.Exists(temporaryPath))
                    {
                        File.Delete(temporaryPath);
                    }
                }
                catch (Exception error)
                {
                    if (!IsStorageError(error))
                    {
                        throw;
                    }
                }
            }
        }

        private static bool IsStorageError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is SecurityException;
        }
    }
}
