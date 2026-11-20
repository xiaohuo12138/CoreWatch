using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace DesktopMonitor
{
    /// <summary>在宽幅沙滩里连续播放铲沙、走向躺椅、喝饮料休息和返回工作的故事。</summary>
    internal sealed class BeachCatgirlAnimation : ISceneAnimation
    {
        internal enum SceneStage { Digging, WalkingToChair, Sitting, Relaxing, Standing, WalkingBack }

        /// <summary>人物位置与坐下、起身共享同一时间轴，阶段交界处不重置世界坐标。</summary>
        internal struct FramePlan
        {
            public SceneStage Stage;
            public int Row;
            public int Frame;
            public float Center;
            public float Size;
            public float Baseline;
            public float Rotation;
            public bool FacingRight;
            public double Progress;
            public double CycleTime;
        }

        internal const double CycleLength = 20.2;
        private readonly Bitmap sprites;
        private readonly Bitmap background;

        public BeachCatgirlAnimation()
        {
            sprites = LoadBitmap("CoreWatch.BeachCatgirl");
            background = LoadBitmap("CoreWatch.BeachBackground");
        }

        private static Bitmap LoadBitmap(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (Bitmap image = new Bitmap(stream))
            {
                return new Bitmap(image);
            }
        }

        private static float SmoothPosition(float start, float end, double progress)
        {
            double eased = progress * progress * (3 - 2 * progress);
            return start + (float)((end - start) * eased);
        }

        /// <summary>铲四次后休息；坐下和起身使用同一组过渡帧的正反播放，保持姿态衔接。</summary>
        internal static FramePlan GetFramePlan(double seconds)
        {
            double cycle = Math.Max(0, seconds) % CycleLength;
            FramePlan plan = new FramePlan
            {
                Stage = SceneStage.Digging,
                Row = 0,
                Center = 64,
                Size = 52,
                Baseline = 94,
                FacingRight = true,
                CycleTime = cycle
            };
            if (cycle < 7.2)
            {
                plan.Progress = cycle % 1.8 / 1.8;
                plan.Frame = Math.Min(5, (int)(plan.Progress * 6));
            }
            else if (cycle < 9.2)
            {
                plan.Stage = SceneStage.WalkingToChair;
                plan.Row = 1;
                plan.Progress = (cycle - 7.2) / 2;
                plan.Frame = (int)((cycle - 7.2) * 6) % 6;
                plan.Center = SmoothPosition(64, 221, plan.Progress);
            }
            else if (cycle < 10.7)
            {
                plan.Stage = SceneStage.Sitting;
                plan.Row = 2;
                plan.Progress = (cycle - 9.2) / 1.5;
                plan.Frame = Math.Min(5, (int)(plan.Progress * 6));
                plan.Center = SmoothPosition(221, 218, plan.Progress);
                plan.Baseline = SmoothPosition(94, 89, plan.Progress);
                plan.Rotation = SmoothPosition(0, -15, plan.Progress);
            }
            else if (cycle < 16.7)
            {
                plan.Stage = SceneStage.Relaxing;
                plan.Row = 3;
                plan.Progress = (cycle - 10.7) / 6;
                plan.Frame = (int)((cycle - 10.7) * 2) % 6;
                plan.Center = 218;
                plan.Baseline = 89;
                plan.Rotation = -15;
            }
            else if (cycle < 18.2)
            {
                plan.Stage = SceneStage.Standing;
                plan.Row = 2;
                plan.Progress = (cycle - 16.7) / 1.5;
                plan.Frame = 5 - Math.Min(5, (int)(plan.Progress * 6));
                plan.Center = SmoothPosition(218, 221, plan.Progress);
                plan.Baseline = SmoothPosition(89, 94, plan.Progress);
                plan.Rotation = SmoothPosition(-15, 0, plan.Progress);
            }
            else
            {
                plan.Stage = SceneStage.WalkingBack;
                plan.Row = 1;
                plan.Progress = (cycle - 18.2) / 2;
                plan.Frame = (int)((cycle - 18.2) * 6) % 6;
                plan.Center = SmoothPosition(221, 64, plan.Progress);
                plan.FacingRight = false;
            }
            return plan;
        }

        /// <summary>所有道具固定在场景坐标，人物只在沙堆和躺椅之间走动，不切换背景。</summary>
        public void Draw(Graphics graphics, double seconds)
        {
            FramePlan plan = GetFramePlan(seconds);
            GraphicsState scene = graphics.Save();
            try
            {
                graphics.SetClip(new RectangleF(14, 8, 272, 90), CombineMode.Intersect);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(background, new Rectangle(14, 8, 272, 90));
                DrawSea(graphics, seconds);
                DrawLounge(graphics);
                DrawSand(graphics, plan);
                DrawCup(graphics, plan);
                if (plan.Stage != SceneStage.Digging)
                {
                    DrawParkedShovel(graphics);
                }
                GraphicsState actor = graphics.Save();
                graphics.TranslateTransform(plan.Center, plan.Baseline);
                graphics.RotateTransform(plan.Rotation);
                float breathing = plan.Stage == SceneStage.Relaxing ? 1 + (float)(0.008 * Math.Sin(seconds * 2)) : 1;
                graphics.ScaleTransform(plan.FacingRight ? 1 : -1, breathing);
                graphics.DrawImage(sprites, new RectangleF(-plan.Size / 2, -plan.Size * 120 / 128, plan.Size, plan.Size),
                    new RectangleF(plan.Frame * 128, plan.Row * 128, 128, 128), GraphicsUnit.Pixel);
                graphics.Restore(actor);
            }
            finally
            {
                graphics.Restore(scene);
            }
        }

        private static void DrawSea(Graphics graphics, double seconds)
        {
            using (Pen foam = new Pen(Color.FromArgb(100, 255, 255, 255), 0.7f))
            {
                for (int index = 0; index < 3; index++)
                {
                    float left = 24 + index * 83;
                    float top = 42 + (float)Math.Sin(seconds * 0.7 + index);
                    graphics.DrawBezier(foam, left, top, left + 12, top - 2, left + 24, top + 2, left + 38, top);
                }
            }
        }

        private static void DrawLounge(Graphics graphics)
        {
            using (SolidBrush blue = new SolidBrush(Color.FromArgb(113, 190, 236)))
            using (SolidBrush white = new SolidBrush(Color.FromArgb(236, 250, 255)))
            using (Pen frame = new Pen(Color.FromArgb(247, 252, 255), 1.8f))
            using (Pen rim = new Pen(Color.FromArgb(74, 134, 175), 0.8f))
            {
                graphics.DrawLine(rim, 230, 47, 230, 96);
                PointF[] canopy = { new PointF(198, 54), new PointF(229, 36), new PointF(269, 54) };
                graphics.FillPolygon(blue, canopy);
                graphics.FillPolygon(white, new[] { canopy[0], canopy[1], new PointF(220, 54) });
                graphics.FillPolygon(white, new[] { canopy[1], new PointF(240, 54), new PointF(254, 54) });
                graphics.DrawPolygon(rim, canopy);
                PointF[] canvas = { new PointF(204, 62), new PointF(209, 60), new PointF(224, 82),
                    new PointF(250, 88), new PointF(248, 92), new PointF(220, 87) };
                graphics.FillPolygon(blue, canvas);
                graphics.DrawLine(frame, 204, 61, 221, 86);
                graphics.DrawLine(frame, 221, 86, 250, 91);
                graphics.DrawLine(frame, 224, 85, 215, 96);
                graphics.DrawLine(frame, 245, 90, 253, 96);
                graphics.DrawLine(rim, 244, 80, 244, 95);
                graphics.FillEllipse(white, 235, 77, 18, 5);
                graphics.DrawEllipse(rim, 235, 77, 18, 5);
            }
        }

        private static void DrawSand(Graphics graphics, FramePlan plan)
        {
            using (SolidBrush sand = new SolidBrush(Color.FromArgb(230, 191, 118)))
            using (SolidBrush sparkle = new SolidBrush(Color.FromArgb(255, 221, 158)))
            {
                graphics.FillPolygon(sand, new[] { new PointF(70, 95), new PointF(82, 87), new PointF(96, 95) });
                graphics.FillPolygon(sparkle, new[] { new PointF(70, 95), new PointF(82, 87), new PointF(85, 95) });
                graphics.FillEllipse(sand, 105, 92, 20, 4);
                if (plan.Stage == SceneStage.Digging && plan.Progress > 0.64 && plan.Progress < 0.96)
                {
                    double flight = (plan.Progress - 0.64) / 0.32;
                    for (int index = 0; index < 6; index++)
                    {
                        float left = 85 + (float)(31 * flight) + index * 0.65f;
                        float top = 82 - (float)(9 * Math.Sin(flight * Math.PI)) + (float)(10 * flight) + index * 0.4f;
                        graphics.FillEllipse(sand, left, top, 1.2f, 1.2f);
                    }
                }
            }
        }

        private static void DrawParkedShovel(Graphics graphics)
        {
            using (Pen handle = new Pen(Color.FromArgb(79, 137, 181), 1.5f))
            using (SolidBrush blade = new SolidBrush(Color.FromArgb(68, 137, 197)))
            {
                graphics.DrawLine(handle, 69, 74, 80, 92);
                graphics.DrawEllipse(handle, 66, 70, 5, 5);
                graphics.FillPolygon(blade, new[] { new PointF(76, 91), new PointF(81, 89),
                    new PointF(85, 95), new PointF(79, 96) });
            }
        }

        /// <summary>杯子在侧桌和手之间转移，与坐下、起身的持杯素材帧同步。</summary>
        private static void DrawCup(Graphics graphics, FramePlan plan)
        {
            float left = 241;
            float top = 71;
            bool show = true;
            if (plan.Stage == SceneStage.Sitting)
            {
                if (plan.Progress >= 2.0 / 3)
                {
                    show = false;
                }
                else if (plan.Progress > 0.5)
                {
                    double transfer = (plan.Progress - 0.5) * 6;
                    left = SmoothPosition(241, 222, transfer);
                }
            }
            else if (plan.Stage == SceneStage.Relaxing)
            {
                show = false;
            }
            else if (plan.Stage == SceneStage.Standing)
            {
                if (plan.Progress < 1.0 / 3)
                {
                    show = false;
                }
                else if (plan.Progress < 0.5)
                {
                    double transfer = (plan.Progress - 1.0 / 3) * 6;
                    left = SmoothPosition(222, 241, transfer);
                }
            }
            if (show)
            {
                using (SolidBrush cup = new SolidBrush(Color.FromArgb(71, 160, 211)))
                using (Pen straw = new Pen(Color.White, 0.8f))
                {
                    graphics.FillRectangle(cup, left, top, 5, 7);
                    graphics.DrawLine(straw, left + 3, top + 2, left + 4, top - 3);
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
