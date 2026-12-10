using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using WzComparerR2.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using WzComparerR2.Controls;

namespace WzComparerR2.Rendering
{
    public class AnimationGraphics
    {
        public AnimationGraphics(GraphicsDevice graphicsDevice)
            : this (graphicsDevice, new SpriteBatch(graphicsDevice))
        {
        }

        public AnimationGraphics(GraphicsDevice graphicsDevice, SpriteBatch sprite)
        {
            this.GraphicsDevice = graphicsDevice;
            this.sprite = sprite;
            this.spineRenderer = new Spine.SkeletonRenderer(graphicsDevice);
            this.blendState = StateEx.NonPremultipled_Hidef();
        }

        public GraphicsDevice GraphicsDevice { get; private set; }

        private SpriteBatch sprite;
        private Spine.SkeletonRenderer spineRenderer;
        private BlendState blendState;
        private RenderTarget2D compositionTarget;
        private RenderTarget2D maskTarget;
        private Texture2D maskAreaPixel;
        private BlendState eraseMaskBlend;
        private BlendState keepMaskBlend;

        public void ReleaseMaskingResources()
        {
            this.GraphicsDevice.Textures[0] = null;
            this.compositionTarget?.Dispose();
            this.maskTarget?.Dispose();
            this.maskAreaPixel?.Dispose();
            this.eraseMaskBlend?.Dispose();
            this.keepMaskBlend?.Dispose();
            this.compositionTarget = null;
            this.maskTarget = null;
            this.maskAreaPixel = null;
            this.eraseMaskBlend = null;
            this.keepMaskBlend = null;
        }

        private void EnsureMaskingResources(int width, int height)
        {
            if (this.compositionTarget != null && !this.compositionTarget.IsDisposed
                && this.compositionTarget.Width == width && this.compositionTarget.Height == height)
            {
                return;
            }
            this.ReleaseMaskingResources();
            try
            {
                this.compositionTarget = new RenderTarget2D(this.GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                this.maskTarget = new RenderTarget2D(this.GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.None);
                this.maskAreaPixel = new Texture2D(this.GraphicsDevice, 1, 1);
                this.maskAreaPixel.SetData(new[] { Color.White });
                this.eraseMaskBlend = StateEx.SrcAlphaMask();
                this.keepMaskBlend = new BlendState
                {
                    ColorSourceBlend = Blend.Zero,
                    ColorDestinationBlend = Blend.SourceAlpha,
                    AlphaSourceBlend = Blend.Zero,
                    AlphaDestinationBlend = Blend.SourceAlpha
                };
            }
            catch
            {
                this.ReleaseMaskingResources();
                throw;
            }
        }

        public void DrawLayers(IEnumerable<AnimationItem> items, Matrix world, Action drawBackground, bool positionInScreenSpace = false)
        {
            var layers = items.Where(item => item != null).ToArray();
            bool hasMask = layers.OfType<OverlayAnimator>().Any(layer => layer.IsVisible && layer.Options.MaskingType != OverlayMaskingType.None);
            if (!hasMask)
            {
                if (this.compositionTarget != null)
                {
                    this.ReleaseMaskingResources();
                }
                drawBackground();
                foreach (var item in layers)
                {
                    this.Draw(item, world, positionInScreenSpace);
                }
                return;
            }

            var bindings = this.GraphicsDevice.GetRenderTargets();
            var viewport = this.GraphicsDevice.Viewport;
            var scissor = this.GraphicsDevice.ScissorRectangle;
            this.EnsureMaskingResources(viewport.Width, viewport.Height);
            try
            {
                this.GraphicsDevice.Textures[0] = null;
                this.GraphicsDevice.SetRenderTarget(this.compositionTarget);
                this.GraphicsDevice.Clear(Color.Transparent);
                foreach (var item in layers)
                {
                    if (item is OverlayAnimator layer && layer.Options.MaskingType != OverlayMaskingType.None)
                    {
                        if (!layer.IsVisible)
                        {
                            continue;
                        }
                        this.GraphicsDevice.Textures[0] = null;
                        this.GraphicsDevice.SetRenderTarget(this.maskTarget);
                        bool opaqueOutside = layer.Options.MaskOutside;
                        this.GraphicsDevice.Clear(opaqueOutside ? Color.White : Color.Transparent);
                        if (opaqueOutside)
                        {
                            this.ClearMaskArea(layer, world, positionInScreenSpace);
                        }
                        this.Draw(layer, world, positionInScreenSpace, isMasking: true);
                        this.GraphicsDevice.Textures[0] = null;
                        this.GraphicsDevice.SetRenderTarget(this.compositionTarget);
                        var blend = layer.Options.MaskingType == OverlayMaskingType.Keep ? this.keepMaskBlend : this.eraseMaskBlend;
                        this.sprite.Begin(blendState: blend, samplerState: SamplerState.PointClamp, rasterizerState: RasterizerState.CullNone);
                        this.sprite.Draw(this.maskTarget, Vector2.Zero, Color.White);
                        this.sprite.End();
                    }
                    else
                    {
                        this.Draw(item, world, positionInScreenSpace);
                    }
                }
            }
            finally
            {
                this.GraphicsDevice.Textures[0] = null;
                this.GraphicsDevice.SetRenderTargets(bindings);
                this.GraphicsDevice.Viewport = viewport;
                this.GraphicsDevice.ScissorRectangle = scissor;
            }
            drawBackground();
            // Transparent accumulation stores premultiplied RGB; composite it without multiplying alpha again.
            this.sprite.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.PointClamp, rasterizerState: RasterizerState.CullNone);
            this.sprite.Draw(this.compositionTarget, Vector2.Zero, Color.White);
            this.sprite.End();
            this.GraphicsDevice.Textures[0] = null;
        }

        private static Matrix GetLayerWorld(OverlayAnimator layer, Matrix world, bool positionInScreenSpace)
        {
            Matrix position = Matrix.CreateTranslation(layer.Position.X, layer.Position.Y, 0);
            return positionInScreenSpace ? layer.Transform * world * position : layer.Transform * position * world;
        }

        private void ClearMaskArea(OverlayAnimator layer, Matrix world, bool positionInScreenSpace)
        {
            // Frames use their texture rectangle; Spine uses the current pose bounds.
            var area = layer.Source.Measure();
            if (area.Width <= 0 || area.Height <= 0)
            {
                return;
            }

            var layerWorld = GetLayerWorld(layer, world, positionInScreenSpace);
            if (layer.Source.Position != Point.Zero)
            {
                layerWorld *= Matrix.CreateTranslation(layer.Source.Position.X, layer.Source.Position.Y, 0);
            }
            this.sprite.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.PointClamp, rasterizerState: RasterizerState.CullNone, transformMatrix: layerWorld);
            this.sprite.Draw(this.maskAreaPixel, area, Color.Transparent);
            this.sprite.End();
        }

        public void Draw(AnimationItem animator, Matrix world, bool positionInScreenSpace = false, bool isMasking = false)
        {
            if (animator is OverlayAnimator layer)
            {
                if (!layer.IsVisible)
                {
                    return;
                }

                Matrix layerWorld = GetLayerWorld(layer, world, positionInScreenSpace);
                if (layer.Source is ISpineAnimator spine)
                {
                    if (spine is SpineAnimatorV2 v2)
                    {
                        float r = v2.Skeleton.R, g = v2.Skeleton.G, b = v2.Skeleton.B, a = v2.Skeleton.A;
                        try
                        {
                            v2.Skeleton.R = r * layer.Options.Color.R / 255f;
                            v2.Skeleton.G = g * layer.Options.Color.G / 255f;
                            v2.Skeleton.B = b * layer.Options.Color.B / 255f;
                            v2.Skeleton.A = a * layer.Opacity * layer.Options.Color.A / 255f;
                            this.Draw(spine, layerWorld);
                        }
                        finally
                        {
                            v2.Skeleton.R = r;
                            v2.Skeleton.G = g;
                            v2.Skeleton.B = b;
                            v2.Skeleton.A = a;
                        }
                    }
                    else if (spine is SpineAnimatorV4 v4)
                    {
                        float r = v4.Skeleton.R, g = v4.Skeleton.G, b = v4.Skeleton.B, a = v4.Skeleton.A;
                        try
                        {
                            v4.Skeleton.R = r * layer.Options.Color.R / 255f;
                            v4.Skeleton.G = g * layer.Options.Color.G / 255f;
                            v4.Skeleton.B = b * layer.Options.Color.B / 255f;
                            v4.Skeleton.A = a * layer.Opacity * layer.Options.Color.A / 255f;
                            this.Draw(spine, layerWorld);
                        }
                        finally
                        {
                            v4.Skeleton.R = r;
                            v4.Skeleton.G = g;
                            v4.Skeleton.B = b;
                            v4.Skeleton.A = a;
                        }
                    }
                }
                else if (layer.CurrentFrame is Frame frame && frame.Texture != null)
                {
                    Color tint = layer.Options.Color;
                    tint.A = (byte)MathHelper.Clamp(frame.A0 * layer.Opacity * tint.A / 255f, 0, 255);
                    this.sprite.Begin(SpriteSortMode.Deferred, this.blendState, rasterizerState: RasterizerState.CullNone, transformMatrix: layerWorld);
                    this.sprite.Draw(frame.Texture, Vector2.Zero, frame.AtlasRect, tint, 0, frame.Origin.ToVector2(), 1, SpriteEffects.None, 0);
                    if (!isMasking && layer.Outline?.CurrentFrame is Frame outline && outline.Texture != null)
                    {
                        this.sprite.Draw(outline.Texture, Vector2.Zero, outline.AtlasRect, layer.Options.Color, 0, outline.Origin.ToVector2(), 1, SpriteEffects.None, 0);
                    }
                    this.sprite.End();
                }
            }
            else if (animator is FrameAnimator frame)
            {
                this.Draw(frame, world);
            }
            else if (animator is ISpineAnimator spine)
            {
                this.Draw(spine, world);
            }
            else if (animator is MultiFrameAnimator multi)
            {
                this.Draw(multi, world);
            }
        }

        public void Draw(FrameAnimator animator, Matrix world)
        {
            Frame frame = animator.CurrentFrame;
            if (frame != null && frame.Texture != null)
            {
                if (animator.Position != Point.Zero)
                {
                    world *= Matrix.CreateTranslation(animator.Position.X, animator.Position.Y, 0);
                }

                sprite.Begin(SpriteSortMode.Deferred, this.blendState, transformMatrix: world);
                sprite.Draw(frame.Texture,
                    Vector2.Zero,
                    frame.AtlasRect,
                    new Color(Color.White, frame.A0),
                    0,
                    frame.Origin.ToVector2(),
                    1,
                    SpriteEffects.None,
                    0);
                sprite.End();
            }
        }

        public void Draw(ISpineAnimator animator, Matrix world)
        {
            if (animator is AnimationItem aniItem && aniItem.Position != Point.Zero)
            {
                world *= Matrix.CreateTranslation(aniItem.Position.X, aniItem.Position.Y, 0);
            }

            spineRenderer.PremultipliedAlpha = animator.Data.PremultipliedAlpha;
            if (spineRenderer.Effect is BasicEffect basicEff)
            {
                basicEff.World = world;
                basicEff.Projection = Matrix.CreateOrthographicOffCenter(0, this.GraphicsDevice.Viewport.Width, this.GraphicsDevice.Viewport.Height, 0, 1, 0);
            }

            spineRenderer.Begin();
            animator.Render(spineRenderer);
            spineRenderer.End();
        }

        public void Draw(MultiFrameAnimator animator, Matrix world)
        {
            Frame frame = animator.CurrentFrame;
            if (frame != null && frame.Texture != null)
            {
                if (animator.Position != Point.Zero)
                {
                    world *= Matrix.CreateTranslation(animator.Position.X, animator.Position.Y, 0);
                }

                sprite.Begin(SpriteSortMode.Deferred, this.blendState, transformMatrix: world);
                sprite.Draw(frame.Texture,
                    Vector2.Zero,
                    frame.AtlasRect,
                    new Color(Color.White, frame.A0),
                    0,
                    frame.Origin.ToVector2(),
                    1,
                    SpriteEffects.None,
                    0);
                sprite.End();
            }
        }

        public void End(bool disposeSprite)
        {
            this.ReleaseMaskingResources();
            if (disposeSprite)
            {
                this.sprite.Dispose();
            }
            this.spineRenderer.Dispose();
            this.blendState.Dispose();
        }
    }
}
