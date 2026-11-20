using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace DesktopMonitor
{
    /// <summary>池塘和星空的安静生活场景，人物动作与道具共用一个循环时间轴。</summary>
    internal sealed class QuietCatgirlAnimation : ISceneAnimation
    {
        internal enum StoryStage { Preparing, Active, Responding, Resetting, Resting }

        /// <summary>素材索引、人物锚点和可见交互目标；位置均为逻辑像素。</summary>
        internal struct FramePlan
        {
            public StoryStage Stage;
            public int Row;
            public int Frame;
            public float Center;
            public float Baseline;
            public float TargetX;
            public float TargetY;
            public bool TargetVisible;
            public double Progress;
            public double CycleTime;
        }

        internal const double CycleLength = 24;
        private readonly SceneKind kind;
        private readonly Bitmap sprites;
        private readonly Bitmap background;

        /// <summary>只加载池塘或星空的当前资源，不保留已移除场景的素材依赖。</summary>
        internal QuietCatgirlAnimation(SceneKind kind)
        {
            if (kind != SceneKind.Pond && kind != SceneKind.Terrace)
            {
                throw new ArgumentOutOfRangeException("kind");
            }
            this.kind = kind;
            sprites = LoadBitmap("CoreWatch." + kind + "Catgirl");
            try
            {
                background = LoadBitmap("CoreWatch." + kind + "Background");
            }
            catch
            {
                sprites.Dispose();
                throw;
            }
        }

        private static Bitmap LoadBitmap(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (Bitmap image = new Bitmap(stream))
            {
                return new Bitmap(image);
            }
        }

        private static float Lerp(float start, float end, double progress)
        {
            double eased = progress * progress * (3 - 2 * progress);
            return start + (float)((end - start) * eased);
        }

        /// <summary>固定锚点避免切换动作时传送；坐下与起身由过渡素材完成。</summary>
        internal static FramePlan GetFramePlan(SceneKind kind, double seconds)
        {
            double time = Math.Max(0, seconds) % CycleLength;
            FramePlan plan = new FramePlan
            {
                Baseline = 94,
                CycleTime = time,
                Center = kind == SceneKind.Pond ? 64 : 83
            };
            if (kind == SceneKind.Pond)
            {
                if (time < 4)
                {
                    plan.Stage = StoryStage.Preparing;
                    plan.Progress = time / 4;
                    plan.Frame = Math.Min(5, (int)(plan.Progress * 6));
                    plan.TargetX = Lerp(102, 140, plan.Progress);
                    plan.TargetY = Lerp(70, 82, plan.Progress);
                    plan.TargetVisible = plan.Progress > 0.15;
                }
                else if (time < 10)
                {
                    plan.Stage = StoryStage.Active;
                    plan.Row = 1;
                    plan.Progress = (time - 4) / 6;
                    plan.Frame = (int)((time - 4) * 2) % 6;
                    plan.TargetX = 140 + (float)(Math.Sin((time - 4) * Math.PI) * 1.2);
                    plan.TargetY = 82 + (float)(Math.Sin((time - 4) * Math.PI) * 0.4);
                    plan.TargetVisible = true;
                }
                else if (time < 14)
                {
                    plan.Stage = StoryStage.Responding;
                    plan.Row = 2;
                    plan.Progress = (time - 10) / 4;
                    plan.Frame = Math.Min(5, (int)(plan.Progress * 6));
                    plan.TargetX = Lerp(140, 84, plan.Progress);
                    plan.TargetY = Lerp(82, 76, plan.Progress) - (float)(10 * Math.Sin(plan.Progress * Math.PI));
                    plan.TargetVisible = true;
                }
                else if (time < 18)
                {
                    plan.Stage = StoryStage.Resetting;
                    plan.Row = 3;
                    plan.Progress = (time - 14) / 4;
                    plan.Frame = Math.Min(5, (int)(plan.Progress * 6));
                    plan.TargetX = plan.Progress < 0.5 ? 84 : Lerp(84, 140, (plan.Progress - 0.5) * 2);
                    plan.TargetY = plan.Progress < 0.5 ? Lerp(76, 88, plan.Progress * 2) :
                        Lerp(88, 82, (plan.Progress - 0.5) * 2) - (float)(7 * Math.Sin((plan.Progress - 0.5) * Math.PI * 2));
                    plan.TargetVisible = plan.Progress < 0.95;
                }
                else
                {
                    plan.Stage = StoryStage.Resting;
                    plan.Row = 1;
                    plan.Progress = (time - 18) / 6;
                    plan.Frame = (int)((time - 18) * 2) % 6;
                    plan.TargetX = 102;
                    plan.TargetY = 70;
                }
                return plan;
            }
            if (kind != SceneKind.Terrace)
            {
                throw new ArgumentOutOfRangeException("kind");
            }
            if (time < 5)
            {
                plan.Stage = StoryStage.Preparing;
                plan.Progress = time / 5;
                plan.Frame = (int)(time * 2.4) % 6;
            }
            else if (time < 13)
            {
                plan.Stage = StoryStage.Active;
                plan.Row = 1;
                plan.Progress = (time - 5) / 8;
                plan.Frame = (int)((time - 5) * 2) % 6;
            }
            else if (time < 17)
            {
                plan.Stage = StoryStage.Responding;
                plan.Row = 2;
                plan.Progress = (time - 13) / 4;
                plan.Frame = Math.Min(5, (int)(plan.Progress * 6));
            }
            else
            {
                plan.Stage = StoryStage.Resting;
                plan.Row = 3;
                plan.Progress = (time - 17) / 7;
                plan.Frame = RestFrame(plan.Progress);
            }
            return plan;
        }

        private static int RestFrame(double progress)
        {
            if (progress < 0.25)
            {
                return Math.Min(2, (int)(progress * 12));
            }
            return progress < 0.75 ? 3 : Math.Min(5, 4 + (int)((progress - 0.75) * 8));
        }

        public void Draw(Graphics graphics, double seconds)
        {
            FramePlan plan = GetFramePlan(kind, seconds);
            GraphicsState state = graphics.Save();
            try
            {
                graphics.SetClip(new RectangleF(14, 8, 272, 90), CombineMode.Intersect);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(background, new Rectangle(14, 8, 272, 90));
                if (kind == SceneKind.Terrace)
                {
                    DrawNightDetails(graphics, plan, seconds);
                }
                GraphicsState actor = graphics.Save();
                graphics.TranslateTransform(plan.Center, plan.Baseline);
                graphics.DrawImage(sprites, new RectangleF(-26, -48.75f, 52, 52),
                    new RectangleF(plan.Frame * 128, plan.Row * 128, 128, 128), GraphicsUnit.Pixel);
                graphics.Restore(actor);
                if (kind == SceneKind.Pond)
                {
                    DrawFishing(graphics, plan, seconds);
                }
            }
            finally
            {
                graphics.Restore(state);
            }
        }

        /// <summary>鱼竿、鱼线、浮漂和鱼共用目标坐标，收线与放生不会各自漂移。</summary>
        private static void DrawFishing(Graphics graphics, FramePlan plan, double seconds)
        {
            using (Pen ripple = new Pen(Color.FromArgb(130, 223, 251, 255), 0.7f))
            {
                float spread = 3 + (float)((seconds * 2) % 5);
                graphics.DrawEllipse(ripple, 140 - spread, 82 - spread / 3, spread * 2, spread * 0.65f);
            }
            if (plan.Stage != StoryStage.Resetting)
            {
                double angle = -35;
                if (plan.Stage == StoryStage.Preparing)
                {
                    angle -= 70 * Math.Sin(plan.Progress * Math.PI);
                }
                else if (plan.Stage == StoryStage.Responding)
                {
                    angle -= 25 * Math.Sin(plan.Progress * Math.PI);
                }
                float tipX = 74 + (float)(31 * Math.Cos(angle * Math.PI / 180));
                float tipY = 76 + (float)(31 * Math.Sin(angle * Math.PI / 180));
                using (Pen rod = new Pen(Color.FromArgb(66, 106, 143), 1.3f))
                using (Pen line = new Pen(Color.FromArgb(160, 91, 132, 148), 0.5f))
                using (SolidBrush bobber = new SolidBrush(Color.FromArgb(245, 204, 112)))
                {
                    graphics.DrawLine(rod, 74, 76, tipX, tipY);
                    if (plan.TargetVisible)
                    {
                        graphics.DrawLine(line, tipX, tipY, plan.TargetX, plan.TargetY);
                        graphics.FillEllipse(bobber, plan.TargetX - 1, plan.TargetY - 2, 2, 4);
                    }
                }
            }
            else
            {
                using (Pen parked = new Pen(Color.FromArgb(66, 106, 143), 1.2f))
                {
                    graphics.DrawLine(parked, 42, 94, 50, 64);
                }
            }
            if ((plan.Stage == StoryStage.Responding && plan.Progress > 0.15) ||
                (plan.Stage == StoryStage.Resetting && plan.TargetVisible))
            {
                using (SolidBrush fish = new SolidBrush(Color.FromArgb(245, 192, 108)))
                using (SolidBrush eye = new SolidBrush(Color.FromArgb(65, 97, 121)))
                {
                    graphics.FillEllipse(fish, plan.TargetX - 3, plan.TargetY - 1.5f, 6, 3);
                    graphics.FillPolygon(fish, new[] { new PointF(plan.TargetX - 3, plan.TargetY), new PointF(plan.TargetX - 5, plan.TargetY - 2), new PointF(plan.TargetX - 5, plan.TargetY + 2) });
                    graphics.FillEllipse(eye, plan.TargetX + 1, plan.TargetY - 0.5f, 0.8f, 0.8f);
                }
            }
        }

        private static void DrawNightDetails(Graphics graphics, FramePlan plan, double seconds)
        {
            using (Pen tripod = new Pen(Color.FromArgb(145, 177, 207), 1.2f))
            using (SolidBrush tube = new SolidBrush(Color.FromArgb(139, 184, 218)))
            {
                graphics.DrawLine(tripod, 114, 60, 106, 96);
                graphics.DrawLine(tripod, 114, 60, 137, 96);
                graphics.DrawLine(tripod, 114, 60, 120, 96);
                GraphicsState telescope = graphics.Save();
                graphics.TranslateTransform(92, 65);
                graphics.RotateTransform(-25);
                graphics.FillRectangle(tube, 0, -4, 42, 8);
                graphics.DrawRectangle(tripod, 0, -4, 42, 8);
                graphics.FillRectangle(tube, -5, -2, 5, 4);
                graphics.DrawEllipse(tripod, 39, -5, 3, 10);
                graphics.Restore(telescope);
            }
            PointF[] stars = { new PointF(30, 32), new PointF(64, 44), new PointF(110, 28), new PointF(166, 44), new PointF(200, 35), new PointF(247, 42) };
            for (int index = 0; index < stars.Length; index++)
            {
                using (SolidBrush star = new SolidBrush(Color.FromArgb(130 + (int)(100 * Math.Abs(Math.Sin(seconds + index))), 235, 246, 255)))
                {
                    graphics.FillEllipse(star, stars[index].X, stars[index].Y, 1.2f, 1.2f);
                }
            }
            if (plan.Stage == StoryStage.Responding && plan.Progress > 0.25 && plan.Progress < 0.65)
            {
                double progress = (plan.Progress - 0.25) / 0.4;
                float x = 165 + (float)(70 * progress);
                float y = 38 + (float)(21 * progress);
                using (Pen meteor = new Pen(Color.FromArgb(215, 221, 245, 255), 1.1f))
                {
                    graphics.DrawLine(meteor, x - 9, y - 3, x, y);
                }
            }
        }

        public void Dispose()
        {
            sprites.Dispose();
            background.Dispose();
        }
    }
}
