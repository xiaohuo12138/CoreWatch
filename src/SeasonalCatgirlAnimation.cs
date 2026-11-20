using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace DesktopMonitor
{
    /// <summary>雪地与花园共用绘制管线，使用各自的动作素材、目标轨迹和交互道具。</summary>
    internal sealed class SeasonalCatgirlAnimation : ISceneAnimation
    {
        internal enum StoryStage { Working, Playing, Observing, Resting, Returning, Repositioning }

        /// <summary>人物与雪球或蝴蝶共用世界坐标和 24 秒循环，避免目标与人物独立漂移。</summary>
        internal struct FramePlan
        {
            public StoryStage Stage;
            public int Row;
            public int Frame;
            public float Center;
            public float Baseline;
            public bool FacingRight;
            public float TargetX;
            public float TargetY;
            public double Progress;
        }

        internal const double CycleLength = 24;
        private readonly SceneKind kind;
        private readonly Bitmap sprites;
        private readonly Bitmap background;

        public SeasonalCatgirlAnimation(SceneKind kind)
        {
            this.kind = kind;
            string prefix = kind == SceneKind.Snow ? "Snow" : "Garden";
            sprites = LoadBitmap("CoreWatch." + prefix + "Catgirl");
            try
            {
                background = LoadBitmap("CoreWatch." + prefix + "Background");
            }
            catch
            {
                sprites.Dispose();
                throw;
            }
        }

        private static Bitmap LoadBitmap(string resource)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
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

        /// <summary>从新主题的循环时间生成共用人物和目标坐标，不影响系统指标采样。</summary>
        internal static FramePlan GetFramePlan(SceneKind kind, double seconds)
        {
            double time = Math.Max(0, seconds) % CycleLength;
            return kind == SceneKind.Snow ? GetSnowPlan(time) : GetGardenPlan(time);
        }

        /// <summary>推去、玩雪、绕到另一侧、搓手休息、推回、再绕回，雪球位置在循环处连续。</summary>
        private static FramePlan GetSnowPlan(double time)
        {
            FramePlan plan = new FramePlan { Baseline = 94, FacingRight = true, TargetY = 84 };
            if (time < 8)
            {
                plan.Stage = StoryStage.Working;
                plan.Progress = time / 8;
                plan.Center = Lerp(50, 170, plan.Progress);
                plan.TargetX = plan.Center + 19;
                plan.Frame = (int)(time * 6) % 6;
            }
            else if (time < 12)
            {
                plan.Stage = StoryStage.Playing;
                plan.Row = 2;
                plan.Progress = (time - 8) / 4;
                plan.Center = 170;
                plan.TargetX = 189;
                plan.Frame = (int)((time - 8) * 3) % 6;
            }
            else if (time < 14)
            {
                plan.Stage = StoryStage.Observing;
                plan.Row = 1;
                plan.Progress = (time - 12) / 2;
                plan.Center = Lerp(170, 208, plan.Progress);
                plan.TargetX = 189;
                plan.Baseline -= (float)(7 * Math.Sin(plan.Progress * Math.PI));
                plan.Frame = (int)((time - 12) * 6) % 6;
            }
            else if (time < 18)
            {
                plan.Stage = StoryStage.Resting;
                plan.Row = 3;
                plan.Progress = (time - 14) / 4;
                plan.Center = 208;
                plan.TargetX = 189;
                plan.FacingRight = false;
                plan.Frame = Math.Min(5, (int)((time - 14) * 1.5));
            }
            else if (time < 22)
            {
                plan.Stage = StoryStage.Returning;
                plan.Progress = (time - 18) / 4;
                plan.Center = Lerp(208, 88, plan.Progress);
                plan.TargetX = plan.Center - 19;
                plan.FacingRight = false;
                plan.Frame = (int)((time - 18) * 6) % 6;
            }
            else
            {
                plan.Stage = StoryStage.Repositioning;
                plan.Row = 1;
                plan.Progress = (time - 22) / 2;
                plan.Center = Lerp(88, 50, plan.Progress);
                plan.TargetX = 69;
                plan.FacingRight = false;
                plan.Baseline -= (float)(7 * Math.Sin(plan.Progress * Math.PI));
                plan.Frame = (int)((time - 22) * 6) % 6;
            }
            return plan;
        }

        /// <summary>蝴蝶引路、躲开伸手、落到花上、停在掌心，再陪猫娘返回起点。</summary>
        private static FramePlan GetGardenPlan(double time)
        {
            FramePlan plan = new FramePlan { Baseline = 94, FacingRight = true, TargetY = 65 };
            if (time < 8)
            {
                plan.Stage = StoryStage.Working;
                plan.Progress = time / 8;
                plan.Center = Lerp(50, 220, plan.Progress);
                plan.Frame = (int)(time * 6) % 6;
                plan.TargetX = plan.Center + 20;
                plan.TargetY += (float)(7 * Math.Sin(plan.Progress * Math.PI * 4));
            }
            else if (time < 12)
            {
                plan.Stage = StoryStage.Playing;
                plan.Row = 1;
                plan.Progress = (time - 8) / 4;
                plan.Center = 220;
                plan.Frame = (int)((time - 8) * 3) % 6;
                plan.Baseline -= (float)(4 * Math.Sin(plan.Progress * Math.PI));
                plan.TargetX = 240 + (float)(8 * Math.Sin(plan.Progress * Math.PI * 2));
                plan.TargetY -= (float)(8 * Math.Sin(plan.Progress * Math.PI));
            }
            else if (time < 16)
            {
                plan.Stage = StoryStage.Observing;
                plan.Row = 2;
                plan.Progress = (time - 12) / 4;
                plan.Center = 220;
                plan.Frame = Math.Min(5, (int)(plan.Progress * 6));
                plan.TargetX = Lerp(240, 233, plan.Progress);
                plan.TargetY += (float)(18 * Math.Sin(plan.Progress * Math.PI));
            }
            else if (time < 20)
            {
                plan.Stage = StoryStage.Resting;
                plan.Row = 3;
                plan.Progress = (time - 16) / 4;
                plan.Center = 220;
                plan.Frame = (int)((time - 16) * 3) % 6;
                plan.TargetX = 233;
            }
            else
            {
                plan.Stage = StoryStage.Returning;
                plan.Progress = (time - 20) / 4;
                plan.Center = Lerp(220, 50, plan.Progress);
                plan.Frame = (int)((time - 20) * 6) % 6;
                plan.FacingRight = false;
                plan.TargetX = plan.Center + 13 + (float)(7 * plan.Progress);
                plan.TargetY += (float)(3 * Math.Sin(plan.Progress * Math.PI));
            }
            return plan;
        }

        public void Draw(Graphics graphics, double seconds)
        {
            FramePlan plan = GetFramePlan(kind, seconds);
            GraphicsState scene = graphics.Save();
            try
            {
                graphics.SetClip(new RectangleF(14, 8, 272, 90), CombineMode.Intersect);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(background, new Rectangle(14, 8, 272, 90));
                if (kind == SceneKind.Snow)
                {
                    DrawSnowman(graphics);
                }
                else
                {
                    DrawFlower(graphics);
                }
                GraphicsState actor = graphics.Save();
                graphics.TranslateTransform(plan.Center, plan.Baseline);
                graphics.ScaleTransform(plan.FacingRight ? 1 : -1, 1);
                graphics.DrawImage(sprites, new RectangleF(-26, -48.75f, 52, 52),
                    new RectangleF(plan.Frame * 128, plan.Row * 128, 128, 128), GraphicsUnit.Pixel);
                graphics.Restore(actor);
                if (kind == SceneKind.Snow)
                {
                    DrawSnowball(graphics, plan);
                    DrawSnowflakes(graphics, seconds);
                    if (plan.Stage == StoryStage.Playing)
                    {
                        DrawTossedSnow(graphics, plan.Progress);
                    }
                }
                else
                {
                    DrawButterfly(graphics, plan.TargetX, plan.TargetY, seconds);
                }
            }
            finally
            {
                graphics.Restore(scene);
            }
        }

        private static void DrawSnowball(Graphics graphics, FramePlan plan)
        {
            GraphicsState ball = graphics.Save();
            graphics.TranslateTransform(plan.TargetX, plan.TargetY);
            graphics.RotateTransform((plan.TargetX - 69) * 180 / (float)(Math.PI * 10));
            using (SolidBrush snow = new SolidBrush(Color.FromArgb(248, 253, 255)))
            using (Pen ice = new Pen(Color.FromArgb(136, 186, 214), 0.9f))
            {
                graphics.FillEllipse(snow, -10, -10, 20, 20);
                graphics.DrawEllipse(ice, -10, -10, 20, 20);
                graphics.DrawArc(ice, -7, -6, 9, 12, 15, 120);
                graphics.DrawArc(ice, 0, -3, 5, 6, 120, 110);
            }
            graphics.Restore(ball);
        }

        private static void DrawSnowman(Graphics graphics)
        {
            using (SolidBrush snow = new SolidBrush(Color.FromArgb(249, 254, 255)))
            using (SolidBrush blue = new SolidBrush(Color.FromArgb(102, 169, 216)))
            using (Pen rim = new Pen(Color.FromArgb(165, 198, 219), 0.8f))
            using (SolidBrush eyes = new SolidBrush(Color.FromArgb(49, 76, 100)))
            {
                graphics.FillEllipse(snow, 240, 74, 24, 21);
                graphics.FillEllipse(snow, 244, 62, 16, 16);
                graphics.DrawEllipse(rim, 240, 74, 24, 21);
                graphics.DrawEllipse(rim, 244, 62, 16, 16);
                graphics.FillRectangle(blue, 245, 75, 15, 3);
                graphics.FillRectangle(blue, 255, 77, 3, 7);
                graphics.FillEllipse(eyes, 248, 68, 1.5f, 1.5f);
                graphics.FillEllipse(eyes, 254, 68, 1.5f, 1.5f);
            }
        }

        private static void DrawSnowflakes(Graphics graphics, double seconds)
        {
            using (SolidBrush flake = new SolidBrush(Color.FromArgb(175, 255, 255, 255)))
            {
                for (int index = 0; index < 14; index++)
                {
                    float left = 20 + index * 18 + (float)(2 * Math.Sin(seconds + index));
                    float top = 38 + (float)((seconds * 7 + index * 11) % 58);
                    graphics.FillEllipse(flake, left, top, 1.4f, 1.4f);
                }
            }
        }

        private static void DrawTossedSnow(Graphics graphics, double progress)
        {
            double phase = (progress * 2) % 1;
            using (SolidBrush snow = new SolidBrush(Color.FromArgb(245, 255, 255)))
            {
                for (int index = 0; index < 6; index++)
                {
                    float left = 181 + index * 1.5f + (float)(phase * 8);
                    float top = 73 - (float)(20 * Math.Sin(phase * Math.PI)) + index;
                    graphics.FillEllipse(snow, left, top, 1.6f, 1.6f);
                }
            }
        }

        private static void DrawFlower(Graphics graphics)
        {
            using (Pen stem = new Pen(Color.FromArgb(70, 135, 77), 1))
            using (SolidBrush petal = new SolidBrush(Color.FromArgb(255, 244, 187)))
            using (SolidBrush center = new SolidBrush(Color.FromArgb(236, 181, 76)))
            {
                graphics.DrawLine(stem, 238, 86, 238, 95);
                for (int index = 0; index < 5; index++)
                {
                    double angle = index * Math.PI * 2 / 5;
                    graphics.FillEllipse(petal, 236.5f + (float)(2 * Math.Cos(angle)), 84.5f + (float)(2 * Math.Sin(angle)), 3, 3);
                }
                graphics.FillEllipse(center, 237, 85, 2, 2);
            }
        }

        private static void DrawButterfly(Graphics graphics, float left, float top, double seconds)
        {
            float wing = 1.2f + (float)(3 * Math.Abs(Math.Sin(seconds * 13)));
            using (SolidBrush gold = new SolidBrush(Color.FromArgb(255, 210, 109)))
            using (Pen outline = new Pen(Color.FromArgb(112, 112, 88), 0.6f))
            {
                graphics.FillEllipse(gold, left - wing, top - 5, wing, 6);
                graphics.FillEllipse(gold, left, top - 5, wing, 6);
                graphics.FillEllipse(gold, left - wing * 0.75f, top, wing * 0.75f, 4);
                graphics.FillEllipse(gold, left, top, wing * 0.75f, 4);
                graphics.DrawLine(outline, left, top - 4, left, top + 3);
                graphics.DrawLine(outline, left, top - 4, left - 1.5f, top - 6);
                graphics.DrawLine(outline, left, top - 4, left + 1.5f, top - 6);
            }
        }

        public void Dispose()
        {
            sprites.Dispose();
            background.Dispose();
        }
    }
}
