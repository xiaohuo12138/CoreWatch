using System;
using System.Drawing;

namespace DesktopMonitor
{
    /// <summary>场景身份不依赖选项位置；4 为已移除书房保留，不复用旧值。</summary>
    internal enum SceneKind
    {
        Beach = 0,
        Snow = 1,
        Garden = 2,
        Pond = 3,
        Terrace = 5
    }

    /// <summary>场景只负责绘制，生命周期由悬浮窗管理，监控采样不受切换影响。</summary>
    internal interface ISceneAnimation : IDisposable
    {
        void Draw(Graphics graphics, double seconds);
    }

    /// <summary>提供设置页显示名称，并按所选主题创建独立场景实例。</summary>
    internal static class SceneCatalog
    {
        internal static readonly SceneKind[] Kinds = { SceneKind.Beach, SceneKind.Snow, SceneKind.Garden, SceneKind.Pond, SceneKind.Terrace };
        /// <summary>场景选项使用简短的地点名称。</summary>
        internal static string GetLabel(SceneKind scene)
        {
            switch (scene)
            {
                case SceneKind.Snow:
                    return "雪地";
                case SceneKind.Garden:
                    return "花园";
                case SceneKind.Pond:
                    return "池塘";
                case SceneKind.Terrace:
                    return "星空";
                default:
                    return "海滩";
            }
        }

        /// <summary>只解码当前场景资源，避免同时驻留所有动作图和背景。</summary>
        internal static ISceneAnimation Create(SceneKind scene)
        {
            if (scene == SceneKind.Beach)
            {
                return new BeachCatgirlAnimation();
            }
            if (scene == SceneKind.Pond || scene == SceneKind.Terrace)
            {
                return new QuietCatgirlAnimation(scene);
            }
            if (scene != SceneKind.Snow && scene != SceneKind.Garden)
            {
                throw new ArgumentOutOfRangeException("scene");
            }
            return new SeasonalCatgirlAnimation(scene);
        }

        /// <summary>星空使用浅色时间，其余浅色背景使用深海蓝，不加底色框。</summary>
        internal static Color GetClockColor(SceneKind scene)
        {
            return scene == SceneKind.Terrace ? Color.FromArgb(239, 248, 255) : Color.FromArgb(24, 62, 86);
        }
    }
}
