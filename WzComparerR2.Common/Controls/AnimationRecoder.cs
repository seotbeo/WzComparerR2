using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using WzComparerR2.Rendering;
using WzComparerR2.Animation;

namespace WzComparerR2.Controls
{
    public class AnimationRecoder : IDisposable
    {
        public AnimationRecoder(GraphicsDevice graphicsDevice)
        {
            this._device = graphicsDevice;
            this._graphics = new AnimationGraphics(_device);
            this.Items = new List<AnimationItem>();
            this.ItemTimes = new List<Tuple<int, int>>();
            this.BackgroundColor = Color.Transparent;
            this.CurrentTime = TimeSpan.Zero;
        }

        public List<AnimationItem> Items { get; private set; }
        public List<Tuple<int, int>> ItemTimes { get; private set; }
        public int MaxLength { get; private set; }

        public System.Drawing.Color GdipBackgroundColor
        {
            get
            {
                var c = this.BackgroundColor;
                return System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
            }
            set
            {
                this.BackgroundColor = value.ToXnaColor();
            }
        }

        public Color BackgroundColor { get; set; }

        public Texture2D BackgroundImage { get; set; }
        public TimeSpan CurrentTime { get; private set; }

        private GraphicsDevice _device;
        private RenderTargetBinding[] _oldBuffer;
        private RenderTarget2D _rt2d;
        private Rectangle _viewport;
        private Point _targetSize;
        private AnimationGraphics _graphics;
        private SpriteBatch _sb;
        private PngEffect _eff;

        public void Begin(Rectangle viewport, Point? targetSize = null)
        {
            this._targetSize = targetSize ?? viewport.Size;
            _rt2d = new RenderTarget2D(_device, _targetSize.X, _targetSize.Y, false, SurfaceFormat.Bgra32, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            var binding = _device.GetRenderTargets();
            _device.SetRenderTarget(_rt2d);

            this._viewport = viewport;
            this._oldBuffer = binding;

            this._sb = new SpriteBatch(_device);
            this._eff = new PngEffect(_device);
        }

        public void Update(TimeSpan elapsed)
        {
            CurrentTime += elapsed;
            var playingItems = GetPlayingAni((int)CurrentTime.TotalMilliseconds);
            foreach (var animation in playingItems)
            {
                if (animation.Item1 != null)
                {
                    if (animation.Item1 is OverlayAnimator layer)
                    {
                        layer.Seek((int)CurrentTime.TotalMilliseconds - this.ItemTimes[animation.Item2].Item1);
                    }
                    else
                    {
                        animation.Item1.Update(elapsed);
                    }
                }
            }
        }

        public void ResetRenderTarget(Rectangle rect)
        {
            this._targetSize = rect.Size;
            this._viewport = rect;
            if (_rt2d != null && !_rt2d.IsDisposed) _rt2d.Dispose();
            _rt2d = new RenderTarget2D(_device, _targetSize.X, _targetSize.Y, false, SurfaceFormat.Bgra32, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            _device.SetRenderTarget(_rt2d);
        }

        public void Draw()
        {
            System.Threading.Monitor.Enter(this._device);
            try
            {
                _device.SetRenderTarget(_rt2d);
                this.DrawAnimation();
            }
            finally
            {
                _device.SetRenderTargets(_oldBuffer);
                System.Threading.Monitor.Exit(this._device);
            }
        }

        private void DrawAnimation()
        {
            Matrix world = Matrix.CreateTranslation(-this._viewport.Left, -this._viewport.Top, 0);
            if (_targetSize != _viewport.Size)
            {
                world *= Matrix.CreateScale(
                    1f * _targetSize.X / _viewport.Width,
                    1f * _targetSize.Y / _viewport.Height,
                    1f);
            }

            var playingItems = GetPlayingAni((int)CurrentTime.TotalMilliseconds);
            this._graphics.DrawLayers(playingItems.Where(animation => animation != null).Select(animation => animation.Item1), world, this.DrawBackground);
        }

        private void DrawBackground()
        {
            if (this.BackgroundImage != null)
            {
                this._device.Clear(Color.Black);
                var rect = new Rectangle(0, 0, _targetSize.X, _targetSize.Y);
                _sb.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.PointWrap);
                _sb.Draw(this.BackgroundImage, Vector2.Zero, rect, Color.White);
                _sb.End();
            }
            else
            {
                this._device.Clear(this.BackgroundColor);
            }
        }

        public Texture2D GetPngTexture()
        {
            System.Threading.Monitor.Enter(this._device);
            try
            {
                var texture = new RenderTarget2D(_device, _rt2d.Width, _rt2d.Height, false, SurfaceFormat.Bgra32, DepthFormat.None);
                _device.SetRenderTarget(texture);
                _eff.AlphaMixEnabled = false;

                _device.Clear(Color.Transparent);
                _sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp, null, null, _eff, null);
                _sb.Draw(_rt2d, Vector2.Zero, Color.White);
                _sb.End();
                return texture;
            }
            finally
            {
                _device.SetRenderTargets(_oldBuffer);
                System.Threading.Monitor.Exit(this._device);
            }
        }

        public Texture2D GetGifTexture(Color mixColor, int minMixedAlpha)
        {
            System.Threading.Monitor.Enter(this._device);
            try
            {
                var texture = new RenderTarget2D(_device, _rt2d.Width, _rt2d.Height, false, SurfaceFormat.Bgra32, DepthFormat.None);
                _device.SetRenderTarget(texture);

                _eff.AlphaMixEnabled = true;
                _eff.MixedColor = mixColor;
                _eff.MinMixedAlpha = minMixedAlpha;

                _device.Clear(Color.Transparent);
                _sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp, null, null, _eff, null);
                _sb.Draw(_rt2d, Vector2.Zero, Color.White);
                _sb.End();

                return texture;
            }
            finally
            {
                _device.SetRenderTargets(_oldBuffer);
                System.Threading.Monitor.Exit(this._device);
            }
        }

        public void ResetAll()
        {
            foreach (var aniItem in this.Items)
            {
                aniItem.Reset();
            }
            this.CurrentTime = TimeSpan.Zero;
        }

        public int GetMaxLength()
        {
            //return this.Items.Select(aniItem => Math.Max(0, aniItem.Length)).Max();
            this.MaxLength = this.ItemTimes.Select(item => item.Item2).DefaultIfEmpty(0).Max();
            return MaxLength;
        }

        private IEnumerable<Tuple<AnimationItem, int>> GetPlayingAni(int curTime)
        {
            for (int i = 0; i < this.Items.Count; i++)
            {
                if ((this.MaxLength == 0) || (curTime >= this.ItemTimes[i].Item1 && curTime < this.ItemTimes[i].Item2))
                {
                    yield return new Tuple<AnimationItem, int>(this.Items[i], i);
                }
            }
        }

        public Rectangle MeasureBounds(int delay, int[] timeline = null)
        {
            if (delay <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(delay));
            }
            int length = this.GetMaxLength();
            this.ResetAll();
            Rectangle bounds = Rectangle.Empty;
            var delays = (IEnumerable<int>)timeline ?? Enumerable.Range(0, Math.Max(1, (int)Math.Ceiling((double)length / delay)))
                .Select(index => Math.Min(delay, Math.Max(1, length - index * delay)));
            foreach (int frameDelay in delays)
            {
                foreach (var item in this.Items)
                {
                    var rect = item.Measure();
                    if (!(item is OverlayAnimator))
                    {
                        rect.Offset(item.Position);
                    }
                    if (rect.Width > 0 && rect.Height > 0)
                    {
                        bounds = bounds.Width <= 0 || bounds.Height <= 0 ? rect : Rectangle.Union(bounds, rect);
                    }
                }
                this.Update(TimeSpan.FromMilliseconds(frameDelay));
            }
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                bounds = new Rectangle(0, 0, 1, 1);
            }
            this.ResetAll();
            return bounds;
        }

        public int[] GetGifTimeLine(int preferredFrameDelay, int? maxFrameDelay = null)
        {
            if (preferredFrameDelay <= 0)
            {
                preferredFrameDelay = 1;
            }
            if (maxFrameDelay != null && maxFrameDelay < preferredFrameDelay)
            {
                maxFrameDelay = preferredFrameDelay;
            }

            if (this.Items.Any(item => item is OverlayAnimator))
            {
                var boundaries = new SortedSet<int> { 0, this.MaxLength };
                for (int i = 0; i < this.Items.Count; i++)
                {
                    int start = this.ItemTimes[i].Item1;
                    int end = this.ItemTimes[i].Item2;
                    var layerBoundaries = new SortedSet<long> { start, end };
                    var animatedRanges = new List<Tuple<long, long>>();

                    void AddAnimatedRange(long first, long last)
                    {
                        first = Math.Max(start, first);
                        last = Math.Min(end, last);
                        if (first < last)
                        {
                            layerBoundaries.Add(first);
                            layerBoundaries.Add(last);
                            animatedRanges.Add(Tuple.Create(first, last));
                        }
                    }

                    if (this.Items[i] is OverlayAnimator layer)
                    {
                        var options = layer.Options;
                        if (layer.IsSpine)
                        {
                            AddAnimatedRange(start, end);
                        }
                        if (options.AlphaGradation && options.Alpha != options.AlphaDst)
                        {
                            if (options.AlphaEnd > options.AlphaStart)
                            {
                                AddAnimatedRange((long)start + options.AlphaStart, (long)start + options.AlphaEnd);
                            }
                            else
                            {
                                layerBoundaries.Add(Math.Max(start, Math.Min(end, (long)start + options.AlphaEnd)));
                            }
                        }
                        if (options.ScaleGradation && options.Scale != options.ScaleDst)
                        {
                            if (options.ScaleEndTime > options.ScaleStartTime)
                            {
                                AddAnimatedRange((long)start + options.ScaleStartTime, (long)start + options.ScaleEndTime);
                            }
                            else
                            {
                                layerBoundaries.Add(Math.Max(start, Math.Min(end, (long)start + options.ScaleEndTime)));
                            }
                        }
                        if (layer.MovementLength > options.MoveStartTime)
                        {
                            AddAnimatedRange((long)start + options.MoveStartTime, (long)start + layer.MovementLength);
                        }
                        if (layer.RotationLength > options.RotationStartTime)
                        {
                            AddAnimatedRange((long)start + options.RotationStartTime, (long)start + layer.RotationLength);
                        }

                        var frames = layer.Frames;
                        if (frames != null && frames.Count > 0)
                        {
                            for (long cycle = start; cycle < end; cycle += layer.ContentLength)
                            {
                                long time = cycle;
                                for (int frame = layer.FirstFrame; frame <= layer.LastFrame && time < end; frame++)
                                {
                                    long next = Math.Min(end, time + (frames.Count == 1 ? layer.ContentLength : frames[frame].Delay));
                                    layerBoundaries.Add(next);
                                    if (frames[frame].A0 != frames[frame].A1)
                                    {
                                        AddAnimatedRange(time, next);
                                    }
                                    time = next;
                                }
                            }
                        }
                    }
                    else
                    {
                        AddAnimatedRange(start, end);
                    }

                    long[] layerPoints = layerBoundaries.ToArray();
                    foreach (long time in layerPoints)
                    {
                        boundaries.Add((int)time);
                    }
                    for (int point = 1; point < layerPoints.Length; point++)
                    {
                        long first = layerPoints[point - 1];
                        long last = layerPoints[point];
                        if (animatedRanges.Any(range => range.Item1 < last && range.Item2 > first))
                        {
                            for (long time = first + preferredFrameDelay; time <= last - preferredFrameDelay; time += preferredFrameDelay)
                            {
                                boundaries.Add((int)time);
                            }
                        }
                    }
                }

                int[] points = boundaries.Where(t => t >= 0 && t <= this.MaxLength).ToArray();
                var timeline = new List<int>();
                for (int point = 1; point < points.Length; point++)
                {
                    int remaining = points[point] - points[point - 1];
                    if (maxFrameDelay.HasValue)
                    {
                        while (remaining > maxFrameDelay.Value)
                        {
                            timeline.Add(maxFrameDelay.Value);
                            remaining -= maxFrameDelay.Value;
                        }
                    }
                    timeline.Add(remaining);
                }
                return timeline.ToArray();
            }

            // only calculate the first layer
            foreach (var animation in this.Items.Where(_ani => _ani != null))
            {
                if (animation is FrameAnimator frameAni)
                {
                    // we won't skip any frame even frame delay is greater than preferred delay
                    var timeline = new List<int>();
                    int totalLength = 0;
                    foreach (var frame in frameAni.GetKeyFrames())
                    {
                        totalLength += frame.Length;
                        if (frame.Animated)
                        {
                            for (int ms = frame.Length; ms > 0;)
                            {
                                if (ms >= preferredFrameDelay)
                                {
                                    timeline.Add(preferredFrameDelay);
                                    ms -= preferredFrameDelay;
                                }
                                else
                                {
                                    if (timeline.Count > 0)
                                    {
                                        timeline[timeline.Count - 1] += ms;
                                    }
                                    else
                                    {
                                        // duration of the first frame less than minFrameDelay, but we can't simply ignore it.
                                        timeline.Add(ms);
                                    }
                                    ms = 0;
                                }
                            }
                        }
                        else
                        {
                            if (maxFrameDelay != null)
                            {
                                for (int ms = frame.Length; ms > 0;)
                                {
                                    if (ms >= maxFrameDelay.Value)
                                    {
                                        timeline.Add(maxFrameDelay.Value);
                                        ms -= maxFrameDelay.Value;
                                    }
                                    else
                                    {
                                        timeline.Add(ms);
                                        ms = 0;
                                    }
                                }
                            }
                            else
                            {
                                timeline.Add(frame.Length);
                            }
                        }
                    }

                    return timeline.ToArray();
                }
                else if (animation is ISpineAnimator)
                {
                    return null;
                }
                else if (animation is MultiFrameAnimator multiFrameAni)
                {
                    // we won't skip any frame even frame delay is greater than preferred delay
                    var timeline = new List<int>();
                    int totalLength = 0;
                    foreach (var frame in multiFrameAni.GetKeyFrames())
                    {
                        totalLength += frame.Length;
                        if (frame.Animated)
                        {
                            for (int ms = frame.Length; ms > 0;)
                            {
                                if (ms >= preferredFrameDelay)
                                {
                                    timeline.Add(preferredFrameDelay);
                                    ms -= preferredFrameDelay;
                                }
                                else
                                {
                                    if (timeline.Count > 0)
                                    {
                                        timeline[timeline.Count - 1] += ms;
                                    }
                                    else
                                    {
                                        // duration of the first frame less than minFrameDelay, but we can't simply ignore it.
                                        timeline.Add(ms);
                                    }
                                    ms = 0;
                                }
                            }
                        }
                        else
                        {
                            if (maxFrameDelay != null)
                            {
                                for (int ms = frame.Length; ms > 0;)
                                {
                                    if (ms >= maxFrameDelay.Value)
                                    {
                                        timeline.Add(maxFrameDelay.Value);
                                        ms -= maxFrameDelay.Value;
                                    }
                                    else
                                    {
                                        timeline.Add(ms);
                                        ms = 0;
                                    }
                                }
                            }
                            else
                            {
                                timeline.Add(frame.Length);
                            }
                        }
                    }

                    return timeline.ToArray();
                }
            }

            return null;
        }

        public void Dispose()
        {
            if (this._device == null)
            {
                return;
            }
            try
            {
                if (this._oldBuffer != null)
                {
                    this._device.SetRenderTargets(this._oldBuffer);
                }
            }
            finally
            {
                this._rt2d?.Dispose();
                this._rt2d = null;
                this._eff?.Dispose();
                this._sb?.Dispose();
                this._graphics.End(true);
                this._device = null;
                this._oldBuffer = null;
            }
        }
    }
}
