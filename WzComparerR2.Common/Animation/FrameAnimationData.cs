using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using WzComparerR2.Controls;
using WzComparerR2.Rendering;
using WzComparerR2.WzLib;

namespace WzComparerR2.Animation
{
    public class FrameAnimationData 
    {
        public FrameAnimationData()
        {
            this.Frames = new List<Frame>();
        }

        public FrameAnimationData(IEnumerable<Frame> frames)
        {
            this.Frames = new List<Frame>(frames);
        }

        public List<Frame> Frames { get; private set; }

        public Rectangle GetBound()
        {
            Rectangle? bound = null;
            foreach (var frame in this.Frames)
            {
                bound = bound == null ? frame.Rectangle : Rectangle.Union(frame.Rectangle, bound.Value);
            }
            return bound ?? Rectangle.Empty;
        }

        public static FrameAnimationData CreateFromNode(Wz_Node node, GraphicsDevice graphicsDevice, FrameAnimationCreatingOptions options, GlobalFindNodeFunction findNode, bool loadTexture = true)
        {
            if (node == null)
                return null;
            var anime = new FrameAnimationData();
            if (options.HasFlag(FrameAnimationCreatingOptions.ScanAllChildrenFrames))
            {
                foreach(var frameNode in node.Nodes)
                {
                    Frame frame = Frame.CreateFromNode(frameNode, graphicsDevice, findNode, loadTexture);
                    if (frame != null)
                    {
                        anime.Frames.Add(frame);
                    }
                }
            }
            else
            {
                for (int i = 0; ; i++)
                {
                    Wz_Node frameNode = node.FindNodeByPath(i.ToString());

                    if (frameNode == null || frameNode.Value == null)
                        break;
                    Frame frame = Frame.CreateFromNode(frameNode, graphicsDevice, findNode, loadTexture);

                    if (frame == null)
                        break;
                    anime.Frames.Add(frame);
                }
            }

            if (anime.Frames.Count > 0)
                return anime;
            else
                return null;
        }


        public static FrameAnimationData CreateFromPngNode(Wz_Node node, GraphicsDevice graphicsDevice, GlobalFindNodeFunction findNode)
        {
            if (node == null || node.Value == null)
                return null;
            var anime = new FrameAnimationData();

            Frame frame = Frame.CreateFromNode(node, graphicsDevice, findNode);

            if (frame != null) anime.Frames.Add(frame);

            if (anime.Frames.Count > 0)
                return anime;
            else
                return null;
        }

        public static FrameAnimationData CreateRectData(GraphicsDevice graphicsDevice, System.Drawing.Color baseColor, IEnumerable<TimelineData> timeline, bool drawOutline, OverlayOutlineStyle outlineStyle = OverlayOutlineStyle.Solid)
        {
            var thickness = 2;

            var tmpFrameAnimationData = new FrameAnimationData();
            foreach (var item in timeline)
            {
                var length = item.Delay;
                var lt = item.LT;
                var rb = item.RB;
                var width = -lt.X + rb.X;
                var height = -lt.Y + rb.Y;
                Point origin = new Point(-lt.X, -lt.Y);

                if (length <= 0) continue;
                if (width <= 0 || height <= 0)
                {
                    tmpFrameAnimationData.Frames.Add(new Frame(null, origin, 0, length, true));
                    continue;
                }

                var fillColor = baseColor.ToXnaColor();

                if (drawOutline)
                {
                    using var bitmap = new System.Drawing.Bitmap(width, height);
                    using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                    using (var pen = new System.Drawing.Pen(baseColor, thickness))
                    {
                        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                        ApplyOutlineStyle(pen, outlineStyle);
                        int inset = thickness / 2;
                        graphics.DrawRectangle(pen, inset, inset, Math.Max(0, width - thickness), Math.Max(0, height - thickness));
                    }
                    tmpFrameAnimationData.Frames.Add(new Frame(bitmap.ToTexture(graphicsDevice), origin, 0, length, true));
                    continue;
                }

                using SpriteBatchEx spriteBatch = new SpriteBatchEx(graphicsDevice);
                Rectangle rectangle = new Rectangle(0, 0, width, height);

                RenderTarget2D renderTarget = new RenderTarget2D(graphicsDevice, width, height, false, SurfaceFormat.Bgra32, DepthFormat.None, 0, Microsoft.Xna.Framework.Graphics.RenderTargetUsage.DiscardContents);
                graphicsDevice.SetRenderTarget(renderTarget);
                graphicsDevice.Clear(Color.Transparent);

                spriteBatch.Begin();

                spriteBatch.FillRectangle(rectangle, fillColor);

                spriteBatch.End();
                graphicsDevice.SetRenderTarget(null);

                var tmpFrame = new Frame((Texture2D)renderTarget, origin, 0, length, true);
                tmpFrameAnimationData.Frames.Add(tmpFrame);
            }

            if (tmpFrameAnimationData.Frames.Count > 0)
                return tmpFrameAnimationData;
            else
                return null;
        }

        public static FrameAnimationData CreateCircleData(GraphicsDevice graphicsDevice, int radius, System.Drawing.Color baseColor, IEnumerable<TimelineData> timeline, bool drawOutline, OverlayOutlineStyle outlineStyle = OverlayOutlineStyle.Solid)
        {
            int thickness = 2;

            var tmpFrameAnimationData = new FrameAnimationData();
            var outlineColor = baseColor;
            foreach (var item in timeline)
            {
                var length = item.Delay;
                var pos = item.LT;
                var x = pos.X;
                var y = pos.Y;
                Point origin = new Point(-x + radius, -y + radius);

                if (length <= 0) continue;
                if (radius <= 0)
                {
                    tmpFrameAnimationData.Frames.Add(new Frame(null, origin, 0, length, true));
                    continue;
                }

                var fillColor = baseColor;

                using var bmp = new System.Drawing.Bitmap(radius * 2, radius * 2);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var brush = new System.Drawing.SolidBrush(fillColor))
                    {
                        if (!drawOutline)
                        {
                            g.FillEllipse(brush, 0, 0, radius * 2, radius * 2);
                        }
                    }
                    using (var pen = new System.Drawing.Pen(outlineColor, thickness))
                    {
                        int inset = thickness / 2;
                        if (drawOutline)
                        {
                            ApplyOutlineStyle(pen, outlineStyle);
                            g.DrawEllipse(pen, inset, inset, radius * 2 - thickness, radius * 2 - thickness);
                        }
                    }
                }

                var tmpFrame = new Frame(bmp.ToTexture(graphicsDevice), origin, 0, length, true);
                tmpFrameAnimationData.Frames.Add(tmpFrame);
            }

            if (tmpFrameAnimationData.Frames.Count > 0)
                return tmpFrameAnimationData;
            else
                return null;
        }

        public static FrameAnimationData CreatePolygonData(GraphicsDevice graphicsDevice, IEnumerable<Point> vertices, System.Drawing.Color baseColor, IEnumerable<TimelineData> timeline, bool drawOutline, OverlayOutlineStyle outlineStyle = OverlayOutlineStyle.Solid)
        {
            int thickness = 2;

            var tmpFrameAnimationData = new FrameAnimationData();
            var outlineColor = baseColor;
            var rx = vertices.Min(p => p.X);
            var ry = vertices.Min(p => p.Y);
            var rw = vertices.Max(p => p.X) - rx;
            var rh = vertices.Max(p => p.Y) - ry;

            System.Drawing.Point[] drawingVertices = vertices.Select(p => new System.Drawing.Point(p.X - rx, p.Y - ry)).ToArray();

            foreach (var item in timeline)
            {
                var length = item.Delay;
                var pos = item.LT;
                var x = pos.X;
                var y = pos.Y;
                Point origin = new Point(-x - rx, -y - ry);

                if (length <= 0) continue;
                if (rw <= 0 || rh <= 0)
                {
                    tmpFrameAnimationData.Frames.Add(new Frame(null, origin, 0, length, true));
                    continue;
                }

                var fillColor = baseColor;

                using var bmp = new System.Drawing.Bitmap(rw, rh);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var brush = new System.Drawing.SolidBrush(fillColor))
                    {
                        if (!drawOutline)
                        {
                            g.FillPolygon(brush, drawingVertices);
                        }
                    }
                    using (var pen = new System.Drawing.Pen(outlineColor, thickness))
                    {
                        if (drawOutline)
                        {
                            ApplyOutlineStyle(pen, outlineStyle);
                            g.DrawPolygon(pen, drawingVertices);
                        }
                    }
                }

                var tmpFrame = new Frame(bmp.ToTexture(graphicsDevice), origin, 0, length, true);
                tmpFrameAnimationData.Frames.Add(tmpFrame);
            }

            if (tmpFrameAnimationData.Frames.Count > 0)
                return tmpFrameAnimationData;
            else
                return null;
        }

        private static void ApplyOutlineStyle(System.Drawing.Pen pen, OverlayOutlineStyle style)
        {
            if (style == OverlayOutlineStyle.Dashed)
            {
                pen.DashPattern = new[] { 5f / pen.Width, 5f / pen.Width };
                pen.DashCap = System.Drawing.Drawing2D.DashCap.Flat;
            }
        }

        private static void AppendAddFrames(FrameAnimationData anime, FrameAnimationData addData, GraphicsDevice graphicsDevice,
            ref int addCount, int addMax, OverlayOptions options)
        {
            while (addCount < addMax)
            {
                Frame frame = addData.Frames[addCount];
                if (frame.Delay > 0)
                {
                    Texture2D texture = frame.Texture;
                    if (texture != null && options.Color != Color.White)
                    {
                        texture = CopyTexture(graphicsDevice, texture, color: options.Color);
                    }
                    anime.Frames.Add(new Frame(texture, frame.Origin, frame.Z, frame.Delay, frame.Blend));
                }
                addCount++;
            }
        }

        public static FrameAnimationData MergeMaskedAnimationData(OverlayAnimator below, OverlayAnimator mask, GraphicsDevice graphicsDevice)
        {
            var lower = (OverlayAnimator)below.Clone();
            var upper = (OverlayAnimator)mask.Clone();
            lower.Position = Point.Zero;
            upper.Position = Point.Zero;
            int start = Math.Min(below.Options.AniOffset, mask.Options.AniOffset);
            int lowerStart = below.Options.AniOffset - start;
            int upperStart = mask.Options.AniOffset - start;
            var bindings = graphicsDevice.GetRenderTargets();
            var result = new FrameAnimationData();
            try
            {
                using var rec = new AnimationRecoder(graphicsDevice);
                rec.Items.Add(lower);
                rec.ItemTimes.Add(Tuple.Create(lowerStart, lowerStart + lower.Length));
                rec.Items.Add(upper);
                rec.ItemTimes.Add(Tuple.Create(upperStart, upperStart + upper.Length));
                rec.GetMaxLength();
                var delays = rec.GetGifTimeLine(30);
                var bounds = rec.MeasureBounds(30, delays);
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
                foreach (var texture in result.Frames.Select(frame => frame.Texture).Where(texture => texture != null).Distinct())
                {
                    texture.Dispose();
                }
                throw;
            }
            finally
            {
                graphicsDevice.SetRenderTargets(bindings);
            }
        }

        public static FrameAnimationData MergeAnimationData(FrameAnimationData baseData, FrameAnimationData addData, GraphicsDevice graphicsDevice,
            int delayOffset, int moveX, int moveY, int frameStart, int frameEnd, OverlayOptions options)
        {
            var anime = new FrameAnimationData();
            int baseCount = 0;
            //int addCount = 0;
            int addCount = frameStart;
            int baseMax = baseData.Frames.Count;
            //int addMax = addData.Frames.Count;
            int addMax = frameEnd + 1;
            int baseDelayAll = 0;
            int addDelayAll = 0;
            int globalDelay = 0;

            // dispose useless textures
            for (int i = 0; i < frameStart; i++)
            {
                var frameD = addData.Frames[i];
                if (frameD.Texture != null && !frameD.Texture.IsDisposed)
                {
                    frameD.Texture.Dispose();
                }
            }
            for (int i = frameEnd + 1; i < addData.Frames.Count; i++)
            {
                var frameD = addData.Frames[i];
                if (frameD.Texture != null && !frameD.Texture.IsDisposed)
                {
                    frameD.Texture.Dispose();
                }
            }

            foreach (var frame in baseData.Frames)
            {
                baseDelayAll += frame.Delay;
            }
            for (int i = addCount; i < addMax; i++)
            {
                addDelayAll += addData.Frames[i].Delay;
                addData.Frames[i].Origin = new Point(addData.Frames[i].Origin.X - moveX, addData.Frames[i].Origin.Y - moveY);
            }
            /*
            foreach (var frame in addData.Frames)
            {
                addDelayAll += frame.Delay;
                frame.Origin = new Point(frame.Origin.X - moveX, frame.Origin.Y - moveY);
            }
            */

            if (baseDelayAll <= delayOffset) // base 애니메이션 후에 add 애니메이션 재생
            {
                for (int i = baseCount; i < baseMax; i++)
                {
                    if (baseData.Frames[i].Delay != 0)
                    {
                        anime.Frames.Add(baseData.Frames[i]);
                    }
                }

                if (baseDelayAll != delayOffset)
                {
                    Frame f = new Frame(null, Point.Zero, baseData.Frames[baseMax - 1].Z, delayOffset - baseDelayAll, baseData.Frames[baseMax - 1].Blend); // 더미 프레임
                    anime.Frames.Add(f);
                }

                /*
                for (int i = addCount; i < addMax; i++)
                {
                    if (addData.Frames[i].Delay != 0)
                    {
                        anime.Frames.Add(addData.Frames[i]);
                    }
                }
                */
                AppendAddFrames(anime, addData, graphicsDevice,
                    ref addCount, addMax, options);
            }
            else // base 애니메이션 중에 add 애니메이션 재생
            {
                // delayOffset 처리
                int frontDelay = delayOffset;
                int baseDisposeStart = 0;
                while (frontDelay > 0)
                {
                    if (baseData.Frames[baseCount].Delay > frontDelay)
                    {
                        var curFrame = baseData.Frames[baseCount];
                        Frame f = new Frame(curFrame.Texture, curFrame.Origin, curFrame.Z, frontDelay, curFrame.Blend);
                        anime.Frames.Add(f);

                        baseData.Frames[baseCount].Delay -= frontDelay;
                        frontDelay = 0;
                        baseDisposeStart++;
                    }
                    else
                    {
                        var curFrame = baseData.Frames[baseCount];
                        Frame f = new Frame(curFrame.Texture, curFrame.Origin, curFrame.Z, curFrame.Delay, curFrame.Blend);
                        anime.Frames.Add(f);

                        frontDelay -= baseData.Frames[baseCount].Delay;
                        baseCount++;
                    }
                }
                baseDisposeStart += baseCount;

                // 프레임 합성
                int maxDelay = Math.Min(baseDelayAll, addDelayAll);
                if (maxDelay > 0)
                {
                    while (baseCount < baseMax && addCount < addMax)
                    {
                        int thisDelay = Math.Min(baseData.Frames[baseCount].Delay, addData.Frames[addCount].Delay);

                        Point newOrigin;
                        globalDelay += thisDelay;

                        Frame thisFrame = new Frame(MergeFrameTextures(baseData.Frames[baseCount], addData.Frames[addCount], graphicsDevice, 100, options, out newOrigin),
                            newOrigin, baseData.Frames[baseCount].Z, thisDelay, baseData.Frames[baseCount].Blend);

                        anime.Frames.Add(thisFrame);

                        baseData.Frames[baseCount].Delay -= thisDelay;
                        addData.Frames[addCount].Delay -= thisDelay;


                        if (baseData.Frames[baseCount].Delay <= 0)
                        {
                            baseCount++;
                        }
                        if (addData.Frames[addCount].Delay <= 0)
                        {
                            addCount++;
                        }
                        if (globalDelay >= maxDelay) break;
                    }
                }

                // dispose textures which is not needed anymore
                for (int i = baseDisposeStart; i < baseCount; i++)
                {
                    var frameD = baseData.Frames[i];
                    if (frameD.Texture != null && !frameD.Texture.IsDisposed)
                    {
                        frameD.Texture.Dispose();
                    }
                }
                for (int i = frameStart; i < addCount; i++)
                {
                    var frameD = addData.Frames[i];
                    if (frameD.Texture != null && !frameD.Texture.IsDisposed)
                    {
                        frameD.Texture.Dispose();
                    }
                }

                // 남은 프레임 붙여넣기
                if (baseCount < baseMax)
                {
                    for (int i = baseCount; i < baseMax; i++)
                    {
                        anime.Frames.Add(baseData.Frames[i]);
                    }
                }
                else if (addCount < addMax)
                {
                    /*
                    for (int i = addCount; i < addMax; i++)
                    {
                        anime.Frames.Add(addData.Frames[i]);
                    }
                    */
                    AppendAddFrames(anime, addData, graphicsDevice,
                        ref addCount, addMax, options);
                }
            }

            if (anime.Frames.Count > 0)
                return anime;
            else
                return null;
        }

        public static Texture2D MergeFrameTextures(Frame frame1, Frame frame2, GraphicsDevice graphicsDevice, int alpha2, OverlayOptions options, out Point newOrigin)
        {
            Texture2D texture1 = frame1.Texture;
            Texture2D texture2 = frame2.Texture;

            if (texture1 == null)
            {
                newOrigin = new Point(frame2.Origin.X, frame2.Origin.Y);
                return CopyTexture(graphicsDevice, texture2, color: options.Color, alpha: alpha2);
            }
            else if (texture2 == null)
            {
                newOrigin = new Point(frame1.Origin.X, frame1.Origin.Y);
                return CopyTexture(graphicsDevice, texture1);
            }

            int dl = Math.Max(frame2.Origin.X - frame1.Origin.X, 0);
            int dt = Math.Max(frame2.Origin.Y - frame1.Origin.Y, 0);
            int dr = Math.Max((-frame2.Origin.X + texture2.Width) - (-frame1.Origin.X + texture1.Width), 0);
            int db = Math.Max((-frame2.Origin.Y + texture2.Height) - (-frame1.Origin.Y + texture1.Height), 0);

            int width = texture1.Width + dl + dr;
            int height = texture1.Height + dt + db;
            newOrigin = new Point(frame1.Origin.X + dl, frame1.Origin.Y + dt);
            var offsetX = newOrigin.X - frame2.Origin.X - dl;
            var offsetY = newOrigin.Y - frame2.Origin.Y - dt;

            RenderTarget2D renderTarget = new RenderTarget2D(graphicsDevice, width, height, false, SurfaceFormat.Bgra32, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
            using SpriteBatch spriteBatch = new SpriteBatch(graphicsDevice);
            using PngEffect pngEffect = new PngEffect(graphicsDevice);
            pngEffect.Overlay = true;

            graphicsDevice.SetRenderTarget(renderTarget);
            graphicsDevice.Clear(Color.Transparent);

            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque);
            spriteBatch.Draw(texture1, new Vector2(dl, dt), null, Color.White, 0, Vector2.Zero, 1, SpriteEffects.None, 0);
            spriteBatch.End();

            pngEffect.Parameters["TextureDst"].SetValue(texture1);
            pngEffect.Parameters["scaler"].SetValue(new Vector2((float)texture2.Width / texture1.Width, (float)texture2.Height / texture1.Height));
            pngEffect.Parameters["offset"].SetValue(new Vector2((float)offsetX / texture1.Width, (float)offsetY / texture1.Height));
            pngEffect.Parameters["alpha"].SetValue(alpha2 / 100f);

            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque, null, null, null, pngEffect, null);
            spriteBatch.Draw(texture2, new Vector2(newOrigin.X - frame2.Origin.X, newOrigin.Y - frame2.Origin.Y), null, options.Color, 0, Vector2.Zero, 1, SpriteEffects.None, 0);
            spriteBatch.End();

            graphicsDevice.SetRenderTarget(null);

            return renderTarget;
        }

        private static Texture2D CopyTexture(GraphicsDevice graphicsDevice, Texture2D texture,
            Point newSize = default(Point), Vector2 position = default(Vector2), Color? color = null, int alpha = 100, float rad = 0f, Vector2 origin = default(Vector2), float scale = 1f,
            SpriteEffects se = SpriteEffects.None)
        {
            if (texture == null) return null;

            var width = texture.Width;
            var height = texture.Height;
            if (newSize != Point.Zero)
            {
                width = newSize.X;
                height = newSize.Y;
            }

            RenderTarget2D renderTarget = new RenderTarget2D(graphicsDevice, width, height, false, SurfaceFormat.Bgra32, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
            using SpriteBatch spriteBatch = new SpriteBatch(graphicsDevice);

            graphicsDevice.SetRenderTarget(renderTarget);
            graphicsDevice.Clear(Color.Transparent);
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque);
            spriteBatch.Draw(texture, position, null, (color ?? Color.White) * (alpha / 100f), rad, origin, scale, se, 0);
            spriteBatch.End();

            graphicsDevice.SetRenderTarget(null);

            return renderTarget;
        }

        public static FrameAnimationData CopyFrames(IEnumerable<Frame> frames, GraphicsDevice graphicsDevice)
        {
            var result = new FrameAnimationData();
            var bindings = graphicsDevice.GetRenderTargets();
            try
            {
                try
                {
                    using var spriteBatch = new SpriteBatch(graphicsDevice);
                    foreach (var frame in frames)
                    {
                        var copy = new Frame(null, frame.Origin, frame.Z, frame.Delay, frame.Blend)
                        {
                            A0 = frame.A0,
                            A1 = frame.A1,
                            LT = frame.LT,
                            RB = frame.RB,
                            Png = frame.Png,
                            Page = frame.Page
                        };
                        result.Frames.Add(copy);
                        if (frame.Texture == null)
                        {
                            continue;
                        }
                        var size = frame.AtlasRect?.Size ?? new Point(frame.Texture.Width, frame.Texture.Height);
                        var texture = new RenderTarget2D(graphicsDevice, size.X, size.Y, false, SurfaceFormat.Bgra32, DepthFormat.None);
                        copy.Texture = texture;

                        graphicsDevice.SetRenderTarget(texture);
                        graphicsDevice.Clear(Color.Transparent);
                        spriteBatch.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.PointClamp);
                        spriteBatch.Draw(frame.Texture, Vector2.Zero, frame.AtlasRect, Color.White);
                        spriteBatch.End();
                    }
                }
                finally
                {
                    graphicsDevice.SetRenderTargets(bindings);
                }
                return result;
            }
            catch
            {
                foreach (var frame in result.Frames)
                {
                    frame.Texture?.Dispose();
                }
                throw;
            }
        }

        public struct TimelineData
        {
            public Point LT;
            public Point RB;
            public int Delay;
        }
    }

    [Flags]
    public enum FrameAnimationCreatingOptions
    {
        None = 0,
        FindFrameNameInOrdinalNumber = 1 << 0,
        ScanAllChildrenFrames = 1 << 1,
    }
}
