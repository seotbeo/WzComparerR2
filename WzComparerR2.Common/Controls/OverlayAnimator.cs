using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using WzComparerR2.Animation;

namespace WzComparerR2.Controls
{
    public sealed class OverlayAnimator : AnimationItem
    {
        public OverlayAnimator(AnimationItem source, string sourcePath, string name, OverlayOptions options = null)
        {
            this.Source = source;
            this.SourcePath = sourcePath ?? string.Empty;
            this.Name = name ?? "레이어";
            this.Options = options ?? new OverlayOptions { Color = Color.White, Alpha = 100, AniEndIndex = -1, PngDelay = 120 };
            this.Seek(0);
        }

        private int sourceTime = -1;

        public Guid Id { get; } = Guid.NewGuid();
        public AnimationItem Source { get; }
        public string SourcePath { get; set; }
        public string Name { get; set; }
        public FrameAnimator Outline { get; set; }
        public OverlayOptions Options { get; }
        public int LocalTime { get; private set; }
        public bool IsVisible { get; set; } = true;
        public bool IsHitbox { get; set; }
        public bool IsSpine => this.Source is ISpineAnimator;

        public IReadOnlyList<Frame> Frames
        {
            get
            {
                return this.Source is FrameAnimator frame ? frame.Data.Frames
                    : (this.Source is MultiFrameAnimator multi && multi.SelectedAnimationName != null) ? multi.Data.Frames[multi.SelectedAnimationName]
                    : null;
            }
        }

        public Frame CurrentFrame
        {
            get
            {
                return this.Source is FrameAnimator frame ? frame.CurrentFrame
                    : (this.Source as MultiFrameAnimator)?.CurrentFrame;
            }
        }

        public int FirstFrame
        {
            get
            {
                return Math.Max(0, Math.Min(this.Options.AniStartIndex, (this.Frames?.Count ?? 1) - 1));
            }
        }

        public int LastFrame
        {
            get
            {
                return this.Options.AniEndIndex < 0 ? (this.Frames?.Count ?? 1) - 1
                    : Math.Max(this.FirstFrame, Math.Min(this.Options.AniEndIndex, (this.Frames?.Count ?? 1) - 1));
            }
        }

        public int ContentLength
        {
            get
            {
                return this.Frames == null ? Math.Max(1, this.Options.PngDelay > 0 ? this.Options.PngDelay : this.Source.Length)
                    : this.Frames.Count == 1 ? Math.Max(1, this.Options.PngDelay)
                    : this.Frames.Count == 0 ? 1
                    : Math.Max(1, this.GetSelectedFrameLength());
            }
        }

        public int PlaybackLength
        {
            get
            {
                return this.IsHitbox && this.Options.PngDelay > 0 ? this.Options.PngDelay : this.ContentLength;
            }
        }

        public int MovementLength
        {
            get
            {
                int travel = Math.Max(TravelLength(this.Options.SpeedX, this.Options.GoX), TravelLength(this.Options.SpeedY, this.Options.GoY));
                return travel == 0 ? 0 : (int)Math.Min(int.MaxValue, (long)Math.Max(0, this.Options.MoveStartTime) + travel);
            }
        }

        public int RotationLength
        {
            get
            {
                int travel = TravelLength(this.Options.RotationSpeed, this.Options.RotationAmount);
                return travel == 0 ? 0 : (int)Math.Min(int.MaxValue, (long)Math.Max(0, this.Options.RotationStartTime) + travel);
            }
        }

        public int ScaleLength
        {
            get
            {
                return this.Options.ScaleGradation && this.Options.Scale != this.Options.ScaleDst ? Math.Max(0, this.Options.ScaleEndTime) : 0;
            }
        }

        public override int Length
        {
            get
            {
                return Math.Max(this.PlaybackLength, Math.Max(this.Options.FullMove ? this.MovementLength : 0, Math.Max(this.Options.FullRotate ? this.RotationLength : 0, this.Options.FullScale ? this.ScaleLength : 0)));
            }
        }

        public float CurrentScale
        {
            get
            {
                float scale = this.Options.Scale;
                if (this.Options.ScaleGradation)
                {
                    float progress = this.Options.ScaleEndTime <= this.Options.ScaleStartTime ? (this.LocalTime >= this.Options.ScaleEndTime ? 1 : 0)
                        : MathHelper.Clamp((this.LocalTime - this.Options.ScaleStartTime) / (float)(this.Options.ScaleEndTime - this.Options.ScaleStartTime), 0, 1);
                    scale = MathHelper.Lerp(scale, this.Options.ScaleDst, progress);
                }
                return scale / 100f;
            }
        }

        public float CurrentAngle
        {
            get
            {
                return this.Options.Angle + GetProgressOffset(this.Options.RotationSpeed, this.Options.RotationAmount, Math.Max(0, this.LocalTime - this.Options.RotationStartTime));
            }
        }

        public float Opacity
        {
            get
            {
                float alpha = this.Options.Alpha;
                if (this.Options.AlphaGradation)
                {
                    float progress = this.Options.AlphaEnd <= this.Options.AlphaStart ? (this.LocalTime >= this.Options.AlphaEnd ? 1 : 0)
                        : MathHelper.Clamp((this.LocalTime - this.Options.AlphaStart) / (float)(this.Options.AlphaEnd - this.Options.AlphaStart), 0, 1);
                    alpha = MathHelper.Lerp(alpha, this.Options.AlphaDst, progress);
                }
                return MathHelper.Clamp(alpha / 100f, 0, 1);
            }
        }

        public Matrix Transform
        {
            get
            {
                return Matrix.CreateScale((this.Options.FlipX ? -1 : 1) * this.CurrentScale, (this.Options.FlipY ? -1 : 1) * this.CurrentScale, 1)
                    * Matrix.CreateRotationZ(MathHelper.ToRadians(this.CurrentAngle))
                    * Matrix.CreateTranslation(this.Options.PosX + GetProgressOffset(this.Options.SpeedX, this.Options.GoX, Math.Max(0, this.LocalTime - this.Options.MoveStartTime)),
                        this.Options.PosY + GetProgressOffset(this.Options.SpeedY, this.Options.GoY, Math.Max(0, this.LocalTime - this.Options.MoveStartTime)), 0);
            }
        }

        public void Seek(int time)
        {
            this.LocalTime = Math.Max(0, time);
            int contentLength = this.ContentLength;
            int contentTime = this.LocalTime % contentLength;
            var frames = this.Frames;
            if (frames != null && frames.Count > 0)
            {
                if (frames.Count == 1)
                {
                    contentTime = frames[0].Delay <= 0 ? 0 : (int)((long)contentTime * frames[0].Delay / contentLength);
                }
                else
                {
                    contentTime += this.GetSelectedFrameStartTime();
                }
            }
            if (this.sourceTime < 0 || contentTime < this.sourceTime)
            {
                this.Source.Reset();
                this.Outline?.Reset();
                this.sourceTime = 0;
            }
            this.Source.Update(TimeSpan.FromMilliseconds(contentTime - this.sourceTime));
            this.Outline?.Update(TimeSpan.FromMilliseconds(contentTime - this.sourceTime));
            this.sourceTime = contentTime;
        }

        private int GetSelectedFrameLength()
        {
            if (this.Source is FrameAnimator frame)
            {
                return frame.GetFrameRangeLength(this.FirstFrame, this.LastFrame);
            }
            if (this.Source is MultiFrameAnimator multi)
            {
                return multi.GetFrameRangeLength(this.FirstFrame, this.LastFrame);
            }
            return 0;
        }

        private int GetSelectedFrameStartTime()
        {
            if (this.Source is FrameAnimator frame)
            {
                return frame.GetFrameStartTime(this.FirstFrame);
            }
            if (this.Source is MultiFrameAnimator multi)
            {
                return multi.GetFrameStartTime(this.FirstFrame);
            }
            return 0;
        }

        private static int TravelLength(int speed, int distance)
        {
            return speed == 0 || distance == 0 ? 0 : (int)Math.Min(int.MaxValue, Math.Ceiling(Math.Abs((double)distance / speed) * 1000));
        }

        private static float GetProgressOffset(int speed, int distance, int time)
        {
            return speed == 0 || distance == 0 ? 0 : (float)(Math.Sign(speed) * Math.Min(Math.Abs((double)distance), Math.Abs((double)speed) * time / 1000.0));
        }

        public override void Update(TimeSpan elapsed)
        {
            this.Seek(this.LocalTime + (int)elapsed.TotalMilliseconds);
        }

        public override void Reset()
        {
            this.sourceTime = -1;
            this.Seek(0);
        }

        public Rectangle MeasureBounds()
        {
            if (!this.IsVisible)
            {
                return Rectangle.Empty;
            }

            var frames = this.Frames;
            if (frames == null)
            {
                return this.TransformBounds(this.Source.Measure());
            }

            Rectangle bounds = Rectangle.Empty;
            int first = this.IsHitbox ? 0 : this.FirstFrame;
            int last = this.IsHitbox ? frames.Count - 1 : this.LastFrame;
            for (int index = first; index <= last; index++)
            {
                var rect = frames[index].Rectangle;
                if (rect.Width <= 0 || rect.Height <= 0)
                {
                    continue;
                }
                bounds = bounds.Width <= 0 || bounds.Height <= 0 ? rect : Rectangle.Union(bounds, rect);
            }
            return this.TransformBounds(bounds);
        }

        public override Rectangle Measure()
        {
            if (!this.IsVisible)
            {
                return Rectangle.Empty;
            }
            return this.TransformBounds(this.Source.Measure());
        }

        private Rectangle TransformBounds(Rectangle rect)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return Rectangle.Empty;
            }

            var matrix = this.Transform;

            var lt = Vector2.Transform(new Vector2(rect.Left, rect.Top), matrix);
            var rt = Vector2.Transform(new Vector2(rect.Right, rect.Top), matrix);
            var lb = Vector2.Transform(new Vector2(rect.Left, rect.Bottom), matrix);
            var rb = Vector2.Transform(new Vector2(rect.Right, rect.Bottom), matrix);

            var minimum = Vector2.Min(Vector2.Min(lt, rt), Vector2.Min(lb, rb));
            var maximum = Vector2.Max(Vector2.Max(lt, rt), Vector2.Max(lb, rb));

            int left = (int)Math.Floor(minimum.X);
            int top = (int)Math.Floor(minimum.Y);

            return new Rectangle(left, top, (int)Math.Ceiling(maximum.X) - left, (int)Math.Ceiling(maximum.Y) - top);
        }

        public override object Clone()
        {
            var clone = new OverlayAnimator((AnimationItem)this.Source.Clone(), this.SourcePath, this.Name, this.Options.Clone());
            clone.Position = this.Position;
            clone.IsHitbox = this.IsHitbox;
            clone.IsVisible = this.IsVisible;
            clone.Outline = (FrameAnimator)this.Outline?.Clone();
            clone.Reset();
            return clone;
        }
    }
}
