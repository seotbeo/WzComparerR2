using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using WzComparerR2.Animation;
using WzComparerR2.Controls;

namespace WzComparerR2
{
    public partial class PictureBoxEx
    {
        public event EventHandler OverlayLayersChanged;
        public OverlayAnimator SelectedOverlayLayer { get; set; }

        public OverlayAnimator AddOverlayLayer(AnimationItem source, string path, string name, bool isPng = false, OverlayOptions options = null, bool isHitbox = false, FrameAnimator outline = null)
        {
            OverlayAnimator layer;
            try
            {
                if (!this.ShowOverlayAni)
                {
                    this.DisposeItemList();
                    this.ShowOverlayAni = true;
                }

                if (source is ISpineAnimator spine && (string.IsNullOrEmpty(spine.SelectedSkin) || !spine.Skins.Contains(spine.SelectedSkin)))
                {
                    string skin = spine.Skins.FirstOrDefault(name => !string.IsNullOrEmpty(name));
                    if (skin != null)
                    {
                        spine.SelectedSkin = skin;
                    }
                }

                if (options == null)
                {
                    options = new OverlayOptions
                    {
                        Color = Color.White,
                        Alpha = 100,
                        AniEndIndex = -1,
                        AlphaEnd = isPng ? 120 : Math.Max(1, source.Length),
                        PngDelay = isPng && source is not ISpineAnimator ? 120 : Math.Max(1, source.Length)
                    };
                }

                layer = new OverlayAnimator(source, path, name, options)
                {
                    IsHitbox = isHitbox,
                    Outline = outline
                };
                this.Items.Add(layer);
            }
            catch
            {
                this.DisposeAnimationItem(source);
                if (outline != null)
                {
                    this.DisposeAnimationItem(outline);
                }
                throw;
            }
            this.ResetTimer();
            this.SelectedOverlayLayer = layer;
            this.RefreshOverlayLayers(adjustPosition: true);
            return layer;
        }

        public void RefreshOverlayLayers(bool adjustPosition = false, bool updatePlayback = true, OverlayAnimator changedLayer = null, bool invalidateSaveBounds = true)
        {
            if (invalidateSaveBounds)
            {
                this.InvalidateSaveBounds();
            }
            if (updatePlayback)
            {
                int time = this.CurrentTime;
                this.ItemTimes.Clear();
                foreach (var item in this.Items)
                {
                    int start = item is OverlayAnimator layer ? Math.Max(0, layer.Options.AniOffset) : 0;
                    this.ItemTimes.Add(Tuple.Create(start, start + item.Length));
                    if (item is OverlayAnimator overlay && (changedLayer == null || overlay == changedLayer))
                    {
                        overlay.Reset();
                        overlay.Seek(Math.Max(0, time - start));
                    }
                }
                this.UpdateMaxLength();
                if (time >= this.MaxLength)
                {
                    this.ResetTimer();
                    this.ResetAll();
                }
            }

            if (adjustPosition && this.AutoAdjustPosition)
            {
                this.AdjustOverlayPosition();
            }

            if (!this.Items.OfType<OverlayAnimator>().Any(layer => layer.IsVisible && layer.Options.MaskingType != OverlayMaskingType.None))
            {
                this.ReleaseOverlayMaskingResources();
            }
            this.OverlayLayersChanged?.Invoke(this, EventArgs.Empty);
            this.Invalidate();
        }

        public void DeleteOverlayLayer(OverlayAnimator layer)
        {
            int index = this.Items.IndexOf(layer);
            if (index >= 0)
            {
                this.Items.RemoveAt(index);
                this.DisposeAnimationItem(layer);
                this.SelectedOverlayLayer = this.Items.ElementAtOrDefault(Math.Min(index, this.Items.Count - 1)) as OverlayAnimator;
                this.RefreshOverlayLayers();
            }
        }

        public void CopyOverlayLayer(OverlayAnimator original)
        {
            int index = this.Items.IndexOf(original);
            if (index < 0)
            {
                return;
            }

            AnimationItem source = null;
            FrameAnimator outline = null;
            var multiData = new MultiFrameAnimationData();
            bool registered = false;
            try
            {
                if (original.Source is FrameAnimator frame)
                {
                    source = new FrameAnimator(FrameAnimationData.CopyFrames(frame.Data.Frames, this.GraphicsDevice));
                }
                else if (original.Source is MultiFrameAnimator multi)
                {
                    foreach (var entry in multi.Data.Frames)
                    {
                        multiData.Frames.Add(entry.Key, FrameAnimationData.CopyFrames(entry.Value, this.GraphicsDevice).Frames);
                    }
                    source = new MultiFrameAnimator(multiData) { SelectedAnimationName = multi.SelectedAnimationName };
                }
                else if (original.Source is ISpineAnimator spine)
                {
                    var node = PluginBase.PluginManager.FindWz(original.SourcePath);
                    var data = node == null ? null : this.LoadSpineAnimation(node);
                    if (data == null)
                    {
                        throw new InvalidOperationException("Spine 원본 WZ 데이터를 다시 불러올 수 없습니다.");
                    }
                    var copiedSpine = data.CreateAnimator();
                    source = (AnimationItem)copiedSpine;
                    copiedSpine.SelectedAnimationName = spine.SelectedAnimationName;
                    copiedSpine.SelectedSkin = spine.SelectedSkin;
                    copiedSpine.RepeatInterval = spine.RepeatInterval;
                    copiedSpine.NextAnimationName = spine.NextAnimationName == null ? null : new Queue<string>(spine.NextAnimationName);
                }
                else
                {
                    throw new InvalidOperationException("복사할 수 없는 레이어입니다.");
                }

                if (original.Outline != null)
                {
                    outline = new FrameAnimator(FrameAnimationData.CopyFrames(original.Outline.Data.Frames, this.GraphicsDevice));
                }
                var copy = new OverlayAnimator(source, original.SourcePath, original.Name + " 복사", original.Options.Clone())
                {
                    Position = original.Position,
                    IsHitbox = original.IsHitbox,
                    IsVisible = original.IsVisible,
                    Outline = outline
                };
                this.Items.Insert(index + 1, copy);
                registered = true;
                this.SelectedOverlayLayer = copy;
                this.RefreshOverlayLayers();
            }
            finally
            {
                if (!registered)
                {
                    if (source != null)
                    {
                        this.DisposeAnimationItem(source);
                    }
                    else
                    {
                        foreach (var frames in multiData.Frames.Values)
                        {
                            foreach (var frame in frames)
                            {
                                frame.Texture?.Dispose();
                            }
                        }
                    }
                    if (outline != null)
                    {
                        this.DisposeAnimationItem(outline);
                    }
                }
            }
        }

        public void MoveOverlayLayer(OverlayAnimator layer, int direction)
        {
            int index = this.Items.IndexOf(layer);
            int target = index + direction;
            if (index >= 0 && target >= 0 && target < this.Items.Count)
            {
                var time = this.ItemTimes[index];
                this.Items.RemoveAt(index);
                this.Items.Insert(target, layer);
                this.ItemTimes.RemoveAt(index);
                this.ItemTimes.Insert(target, time);
                this.RefreshOverlayLayers(updatePlayback: false, invalidateSaveBounds: false);
            }
        }

        public bool CanMergeOverlayDown(OverlayAnimator layer)
        {
            int index = this.Items.IndexOf(layer);
            return index > 0 && !layer.IsSpine
                && this.Items[index - 1] is OverlayAnimator below && !below.IsSpine && below.Options.MaskingType == OverlayMaskingType.None;
        }

        public void MergeOverlayDown(OverlayAnimator layer)
        {
            if (!this.CanMergeOverlayDown(layer))
            {
                return;
            }

            int index = this.Items.IndexOf(layer);
            OverlayAnimator below = (OverlayAnimator)this.Items[index - 1];
            FrameAnimationData lowerData = null, upperData = null, merged = null;
            bool committed = false;
            var bindings = this.GraphicsDevice.GetRenderTargets();
            try
            {
                int start = Math.Min(below.Options.AniOffset, layer.Options.AniOffset);
                if (layer.Options.MaskingType != OverlayMaskingType.None)
                {
                    merged = FrameAnimationData.MergeMaskedAnimationData(below, layer, this.GraphicsDevice);
                }
                else
                {
                    lowerData = this.BakeOverlayLayer(below);
                    upperData = this.BakeOverlayLayer(layer);

                    int lowerOffset = below.Options.AniOffset - start;
                    int upperOffset = layer.Options.AniOffset - start;
                    if (lowerOffset > 0)
                    {
                        lowerData.Frames.Insert(0, new Frame(null, Point.Zero, 0, lowerOffset, true));
                    }
                    if (upperOffset > 0)
                    {
                        upperData.Frames.Insert(0, new Frame(null, Point.Zero, 0, upperOffset, true));
                    }

                    var options = new OverlayOptions
                    {
                        Color = Color.White,
                        Alpha = 100
                    };
                    merged = FrameAnimationData.MergeAnimationData(lowerData, upperData, this.GraphicsDevice, 0, 0, 0, 0, upperData.Frames.Count - 1, options);
                }
                var result = new OverlayAnimator(new FrameAnimator(merged), string.Empty, below.Name + "+" + layer.Name,
                    new OverlayOptions
                    {
                        Color = Color.White,
                        Alpha = 100,
                        AniEndIndex = -1,
                        AniOffset = start,
                        PngDelay = merged.Frames.Sum(frame => frame.Delay)
                    });
                result.Position = below.Position;

                this.Items.RemoveAt(index);
                this.Items[index - 1] = result;
                this.SelectedOverlayLayer = result;
                committed = true;

                this.DisposeAnimationItem(layer);
                this.DisposeAnimationItem(below);
                this.RefreshOverlayLayers();
            }
            finally
            {
                try
                {
                    this.GraphicsDevice.SetRenderTargets(bindings);
                }
                finally
                {
                    var retained = new HashSet<Texture2D>(committed ? merged.Frames.Select(frame => frame.Texture) : Enumerable.Empty<Texture2D>());
                    foreach (var data in new[] { lowerData, upperData, committed ? null : merged })
                    {
                        foreach (var frame in data?.Frames ?? Enumerable.Empty<Frame>())
                        {
                            if (frame.Texture != null && !retained.Contains(frame.Texture) && !frame.Texture.IsDisposed)
                            {
                                frame.Texture.Dispose();
                            }
                        }
                    }
                }
            }
        }

        public void UpdateOverlayOutline(OverlayAnimator layer)
        {
            if (layer == null || !layer.IsHitbox || layer.Frames == null)
            {
                return;
            }

            var options = layer.Options;
            var timeline = new List<FrameAnimationData.TimelineData>();
            foreach (var frame in layer.Frames)
            {
                var rect = frame.Rectangle;
                var position = new Point(rect.Left, rect.Top);
                if (!options.RectAutoArea && options.ShapeType == OverlayShapeType.Circle)
                {
                    position += new Point(options.RectRadius, options.RectRadius);
                }
                else if (!options.RectAutoArea && options.ShapeType == OverlayShapeType.Polygon)
                {
                    position -= new Point(options.Vertices.Min(vertex => vertex.X), options.Vertices.Min(vertex => vertex.Y));
                }
                timeline.Add(new FrameAnimationData.TimelineData
                {
                    LT = position, RB = new Point(rect.Right, rect.Bottom), Delay = frame.Delay
                });
            }

            FrameAnimationData data;
            if (options.RectAutoArea || options.ShapeType == OverlayShapeType.Rectangle)
            {
                data = FrameAnimationData.CreateRectData(this.GraphicsDevice, System.Drawing.Color.White, timeline, true, options.OutlineStyle);
            }
            else if (options.ShapeType == OverlayShapeType.Circle)
            {
                data = FrameAnimationData.CreateCircleData(this.GraphicsDevice, options.RectRadius, System.Drawing.Color.White, timeline, true, options.OutlineStyle);
            }
            else
            {
                data = FrameAnimationData.CreatePolygonData(this.GraphicsDevice, options.Vertices, System.Drawing.Color.White, timeline, true, options.OutlineStyle);
            }
            if (data == null)
            {
                return;
            }

            var outline = new FrameAnimator(data);
            var previous = layer.Outline;
            layer.Outline = outline;
            layer.Reset();
            int index = this.Items.IndexOf(layer);
            int start = index >= 0 ? this.ItemTimes[index].Item1 : 0;
            layer.Seek(Math.Max(0, this.CurrentTime - start));
            if (previous != null)
            {
                this.DisposeAnimationItem(previous);
            }
        }

        private void AdjustOverlayPosition()
        {
            Rectangle bounds = Rectangle.Empty;
            foreach (var layer in this.Items.OfType<OverlayAnimator>())
            {
                var rect = layer.MeasureBounds();
                bounds = UnionVisibleBounds(bounds, rect);
            }

            var position = new Point((int)(-bounds.Left * this.GlobalScale), (int)(-bounds.Top * this.GlobalScale));
            foreach (var layer in this.Items.OfType<OverlayAnimator>())
            {
                layer.Position = position;
            }
        }

        private static Rectangle UnionVisibleBounds(Rectangle bounds, Rectangle rect)
        {
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return bounds;
            }
            return bounds.Width <= 0 || bounds.Height <= 0 ? rect : Rectangle.Union(bounds, rect);
        }

        private FrameAnimationData BakeOverlayLayer(OverlayAnimator original)
        {
            var layer = (OverlayAnimator)original.Clone();
            layer.Position = Point.Zero;

            using var rec = new AnimationRecoder(this.GraphicsDevice);
            rec.Items.Add(layer);
            rec.ItemTimes.Add(Tuple.Create(0, layer.Length));
            rec.GetMaxLength();
            var delays = rec.GetGifTimeLine(30);
            Rectangle bounds = Rectangle.Empty;
            foreach (int delay in delays)
            {
                bounds = UnionVisibleBounds(bounds, layer.Measure());
                rec.Update(TimeSpan.FromMilliseconds(delay));
            }
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                bounds = new Rectangle(0, 0, 1, 1);
            }

            var result = new FrameAnimationData();
            try
            {
                rec.ResetAll();
                rec.Begin(bounds);
                foreach (int delay in delays)
                {
                    rec.Draw();
                    result.Frames.Add(new Frame(rec.GetPngTexture(), new Point(-bounds.Left, -bounds.Top), 0, delay, true));
                    rec.Update(TimeSpan.FromMilliseconds(delay));
                }
                return result;
            }
            catch
            {
                this.DisposeAnimationItem(new FrameAnimator(result));
                throw;
            }
        }
    }
}
