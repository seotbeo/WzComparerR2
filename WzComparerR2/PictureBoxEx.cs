using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevComponents.DotNetBar;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SpineV2 = Spine.V2;
using WzComparerR2.Animation;
using WzComparerR2.Common;
using WzComparerR2.Config;
using WzComparerR2.Controls;
using WzComparerR2.Encoders;
using WzComparerR2.Rendering;
using WzComparerR2.WzLib;

namespace WzComparerR2
{
    public partial class PictureBoxEx : AnimationControl
    {
        public PictureBoxEx() : base()
        {
            this.AutoAdjustPosition = true;
            this.sbInfo = new StringBuilder();
            this.OverlayTransformChanged += (sender, e) =>
            {
                this.InvalidateSaveBounds();
                this.OverlayLayersChanged?.Invoke(this, EventArgs.Empty);
            };
        }

        public bool AutoAdjustPosition { get; set; }
        public string PictureName { get; set; }
        public bool ShowInfo { get; set; }
        public bool CustomSaveEnabled => this.customSaveOptions != null;
        public AnimationClipOptions CustomSaveOptions => this.customSaveOptions?.Clone();
        public event EventHandler CustomSaveOptionsChanged;

        public override System.Drawing.Font Font
        {
            get { return base.Font; }
            set
            {
                base.Font = value;
                this.xnaFont?.Dispose();
                this.xnaFont = new XnaFont(this.GraphicsDevice, value);
            }
        }

        public XnaFont XnaFont
        {
            get
            {
                if (xnaFont == null && this.Font != null)
                {
                    this.xnaFont = new XnaFont(this.GraphicsDevice, this.Font);
                }
                return this.xnaFont;
            }
        }

        private XnaFont xnaFont;
        private SpriteBatchEx sprite;
        private StringBuilder sbInfo;
        private AnimationClipOptions customSaveOptions;
        private bool saveBoundsDirty = true;
        private Rectangle saveBounds;
        private string saveBoundsSettings;
        private int saveBoundsLength;
        private Rectangle clipDragBounds;
        private System.Drawing.Point clipDragPoint;
        private int clipDragHandle = -1;
        private bool isClipViewportDragging;
        private const int ClipHandleSize = 8;

        private Rectangle ClipBounds
        {
            get
            {
                return new Rectangle(this.customSaveOptions.Left.Value, this.customSaveOptions.Top.Value, 
                    this.customSaveOptions.Right.Value - this.customSaveOptions.Left.Value, this.customSaveOptions.Bottom.Value - this.customSaveOptions.Top.Value);
            }
        }

        private Vector2 ClipScreenOffset
        {
            get
            {
                return new Vector2(this.Padding.Left, this.Padding.Top) + (this.Items.FirstOrDefault()?.Position.ToVector2() ?? Vector2.Zero);
            }
        }
        
        public void ShowImage(Wz_Png png)
        {
            this.ShowImage(png, 0);
        }

        public void ShowImage(Wz_Png png, int page)
        {
            if (this.ShowOverlayAni) return; // 애니메이션 중첩 중일때는 자동 png 미리보기 없음

            //添加到动画控件
            Texture2D texture;
            if (png is UnityLib.Wzjs.UnityCanvas)
            {
                using (var bitmap = png.ExtractPng(page))
                    texture = bitmap.ToTexture(this.GraphicsDevice);
            }
            else
            {
                texture = png.ToTexture(page, this.GraphicsDevice);
            }

            var frame = new Animation.Frame()
            {
                Texture = texture,
                Png = png,
                Page = page,
                Delay = 0,
                Origin = Point.Zero,
            };

            var frameData = new Animation.FrameAnimationData();
            frameData.Frames.Add(frame);

            this.ShowAnimation(frameData);
        }

        public FrameAnimationData LoadVideo(Wz_Video wzVideo, Wz_Vector origin = null)
        {
            return new MaplestoryCanvasVideoLoader().Load(wzVideo, this.GraphicsDevice, origin);
        }

        public FrameAnimationData LoadFrameAnimation(Wz_Node node, FrameAnimationCreatingOptions options = default, bool loadTexture = true)
        {
            return FrameAnimationData.CreateFromNode(node, this.GraphicsDevice, options, PluginBase.PluginManager.FindWz, loadTexture);
        }

        public ISpineAnimationData LoadSpineAnimation(Wz_Node node)
        {
            return this.LoadSpineAnimation(SpineLoader.Detect(node));
        }

        public ISpineAnimationData LoadSpineAnimation(SpineDetectionResult detectionResult)
        {
            if (!detectionResult.Success)
                return null;
            var textureLoader = new WzSpineTextureLoader(detectionResult.SourceNode.ParentNode, this.GraphicsDevice, PluginBase.PluginManager.FindWz);
            // workaround for Map/Back/bossLimbo.img/spine/3/02_Passage_01_BgColor.skel, #266
            textureLoader.EnableTextureMissingFallback = true;
            if (detectionResult.Version == SpineVersion.V2)
                return SpineAnimationDataV2.Create(detectionResult, textureLoader);
            else if (detectionResult.Version == SpineVersion.V4)
                return SpineAnimationDataV4.Create(detectionResult, textureLoader);
            else
                return null;
        }

        public MultiFrameAnimationData LoadMultiFrameAnimation(Wz_Node node)
        {
            return MultiFrameAnimationData.CreateFromNode(node, this.GraphicsDevice, PluginBase.PluginManager.FindWz);
        }

        public FrameAnimationData LoadPngFrameAnimation(Wz_Node node)
        {
            return FrameAnimationData.CreateFromPngNode(node, this.GraphicsDevice, PluginBase.PluginManager.FindWz);
        }

        public FrameAnimationData CaptureAnimation(IEnumerable<AnimationItem> aniItems, IEnumerable<Tuple<int, int>> aniItemTimes, int time = 0, Point? targetSize = null, bool applyCustomSaveOptions = false)
        {
            var frameAnimationData = new FrameAnimationData();

            using var rec = new AnimationRecoder(this.GraphicsDevice);
            rec.Items.AddRange(aniItems);
            rec.ItemTimes.AddRange(aniItemTimes);
            if (applyCustomSaveOptions && this.CustomSaveEnabled)
            {
                foreach (var item in rec.Items.Where(item => !(item is OverlayAnimator)))
                {
                    item.Position = Point.Zero;
                }
            }
            int length = rec.GetMaxLength();

            if (time < 0 || time > length)
            {
                return null;
            }

            rec.ResetAll();
            rec.BackgroundColor = Color.Transparent;
            rec.Update(TimeSpan.FromMilliseconds(time));
            Rectangle bounds = new Rectangle();
            foreach (var aniItem in rec.Items)
            {
                var rect = aniItem.Measure();
                if (!(aniItem is OverlayAnimator))
                {
                    rect.Offset(aniItem.Position);
                }
                bounds = UnionVisibleBounds(bounds, rect);
            }
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                bounds = new Rectangle(0, 0, 1, 1);
            }
            if (applyCustomSaveOptions && this.CustomSaveEnabled)
            {
                var options = this.customSaveOptions;
                bounds = this.ClipBounds;
                targetSize = new Point(options.OutputWidth.Value, options.OutputHeight.Value);
                if (targetSize.Value.X <= 0 || targetSize.Value.Y <= 0 || targetSize.Value.X > 16384 || targetSize.Value.Y > 16384)
                {
                    return null;
                }
            }
            rec.Begin(bounds, targetSize);
            rec.Draw();
            var t2d = rec.GetPngTexture();
            var frame = new Frame(t2d, new Point(-bounds.Left, -bounds.Top), 0, 120, true);
            frameAnimationData.Frames.Add(frame);
            return frameAnimationData;
        }

        public List<System.Drawing.Bitmap> GetSpineDefault(Wz_Node node)
        {
            var ret = new List<System.Drawing.Bitmap>();
            ISpineAnimationData spineData = this.LoadSpineAnimation(SpineLoader.Detect(node));
            AnimationItem spineAni = spineData?.CreateAnimator() as AnimationItem;
            if (spineAni != null)
            {
                var aniList = (spineAni as ISpineAnimator).Animations.ToArray();
                foreach (var aniName in aniList)
                {
                    (spineAni as ISpineAnimator).SelectedAnimationName = aniName;
                    FrameAnimationData frameData = this.CaptureAnimation([spineAni], [new Tuple<int, int>(0, spineAni.Length)], 0);

                    if (frameData != null && frameData.Frames.Count == 1)
                    {
                        System.Drawing.Bitmap bmp;
                        var frame = frameData.Frames[0];
                        byte[] frameDataArray = new byte[frame.Texture.Width * frame.Texture.Height * 4];
                        frame.Texture.GetData(frameDataArray);
                        var targetSize = new Point(frame.Texture.Width, frame.Texture.Height);
                        unsafe
                        {
                            fixed (byte* pFrameBuffer = frameDataArray)
                            {
                                bmp = new System.Drawing.Bitmap(targetSize.X, targetSize.Y, targetSize.X * 4, System.Drawing.Imaging.PixelFormat.Format32bppArgb, new IntPtr(pFrameBuffer));
                            }
                        }
                        ret.Add(bmp);
                    }
                    this.DisposeAnimationItem(new FrameAnimator(frameData));
                }
                this.DisposeAnimationItem(spineAni);
            }
            return ret;
        }

        public void ShowAnimation(FrameAnimationData data)
        {
            this.ShowAnimation(new FrameAnimator(data));
            this.ShowOverlayAni = false;
        }

        public void ShowAnimation(ISpineAnimationData data)
        {
            this.ShowAnimation(data.CreateAnimator() as AnimationItem);
            this.ShowOverlayAni = false;
        }

        public void ShowAnimation(MultiFrameAnimationData data)
        {
            this.ShowAnimation(new MultiFrameAnimator(data));
            this.ShowOverlayAni = false;
        }

        public void ShowAnimation(AnimationItem animator)
        {
            this.ShowOverlayAni = false;
            DisposeItemList();

            AddItem(animator);

            if (this.AutoAdjustPosition)
            {
                this.AdjustPosition();
            }

            this.Invalidate();
        }

        public bool ShowChatBalloonRingOverlay(MultiFrameAnimationData data, string sourcePath)
        {
            string[] required = { "nw", "n", "ne", "w", "c", "e", "sw", "s", "se" };
            if (required.Any(key => !data.Frames.TryGetValue(key, out var frames) || frames.Count == 0))
            {
                return false;
            }

            var placements = new (string Key, int X, int Y)[]
            {
                ("nw", 0, 0),
                ("n", 0, 0), ("n", 28, 0),
                (data.Frames.ContainsKey("head") ? "head" : "n", 14, 0),
                ("ne", 42, 0),
                ("w", 0, 0),
                ("c", 0, 0), ("c", 14, 0), ("c", 28, 0),
                ("e", 42, 0),
                ("sw", 0, 14),
                ("s", 0, 14), ("s", 28, 14),
                (data.Frames.ContainsKey("arrow") ? "arrow" : "s", 14, 14),
                ("se", 42, 14)
            };
            int count = data.Frames["nw"].Count;
            if (placements.Any(part => data.Frames[part.Key].Count != count))
            {
                return false;
            }

            var result = new FrameAnimationData();
            var options = new OverlayOptions { Color = Color.White, Alpha = 100 };
            try
            {
                for (int i = 0; i < count; i++)
                {
                    var merged = new Frame(null, Point.Zero, 0, data.Frames["nw"][i].Delay, true);
                    try
                    {
                        foreach (var part in placements)
                        {
                            var source = data.Frames[part.Key][i];
                            var shifted = new Frame(source.Texture, new Point(source.Origin.X - part.X, source.Origin.Y - part.Y), source.Z, source.Delay, source.Blend);
                            var texture = FrameAnimationData.MergeFrameTextures(merged, shifted, this.GraphicsDevice, 100, options, out var origin);
                            merged.Texture?.Dispose();
                            merged.Texture = texture;
                            merged.Origin = origin;
                        }
                        result.Frames.Add(merged);
                    }
                    catch
                    {
                        merged.Texture?.Dispose();
                        throw;
                    }
                }
            }
            catch
            {
                this.DisposeAnimationItem(new FrameAnimator(result));
                throw;
            }

            this.AddOverlayLayer(new FrameAnimator(result), sourcePath, "말풍선 반지");
            return true;
        }

        public void AddHitboxOverlay(FrameAnimationData autoData, string sourcePath)
        {
            int duration = Math.Max(120, this.MaxLength);
            var config = ImageHandlerConfig.Default;
            using (var dialog = new FrmOverlayRectOptions(autoData != null))
            {
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                var options = dialog.GetValues();
                List<FrameAnimationData.TimelineData> timeline = options.RectAutoArea && autoData != null
                    ? this.GetAutoAreaTimeline(autoData, options.RectLT, duration)
                    : new List<FrameAnimationData.TimelineData>
                    {
                        new FrameAnimationData.TimelineData { LT = options.RectLT, RB = options.RectRB, Delay = duration }
                    };

                FrameAnimationData data;
                FrameAnimationData outline;
                if (options.RectAutoArea || options.ShapeType == OverlayShapeType.Rectangle)
                {
                    if (!options.RectAutoArea && (options.RectRB.X <= options.RectLT.X || options.RectRB.Y <= options.RectLT.Y))
                    {
                        MessageBoxEx.Show("입력한 범위가 올바르지 않습니다.", "범위 설정 오류");
                        return;
                    }
                    data = FrameAnimationData.CreateRectData(this.GraphicsDevice, System.Drawing.Color.White, timeline, drawOutline: false);
                    outline = FrameAnimationData.CreateRectData(this.GraphicsDevice, System.Drawing.Color.White, timeline, drawOutline: true);
                }
                else if (options.ShapeType == OverlayShapeType.Circle)
                {
                    if (options.RectRadius <= 0)
                    {
                        MessageBoxEx.Show("반지름은 0보다 커야 합니다.", "범위 설정 오류");
                        return;
                    }
                    data = FrameAnimationData.CreateCircleData(this.GraphicsDevice, options.RectRadius, System.Drawing.Color.White, timeline, drawOutline: false);
                    outline = FrameAnimationData.CreateCircleData(this.GraphicsDevice, options.RectRadius, System.Drawing.Color.White, timeline, drawOutline: true);
                }
                else
                {
                    if (options.Vertices.Count < 3)
                    {
                        MessageBoxEx.Show("정점이 최소 3개 필요합니다.", "범위 설정 오류");
                        return;
                    }
                    data = FrameAnimationData.CreatePolygonData(this.GraphicsDevice, options.Vertices, System.Drawing.Color.White, timeline, drawOutline: false);
                    outline = FrameAnimationData.CreatePolygonData(this.GraphicsDevice, options.Vertices, System.Drawing.Color.White, timeline, drawOutline: true);
                }
                if (data == null)
                {
                    return;
                }

                options.Color = config.OverlayRectColor.Value.ToXnaColor();
                options.Alpha = config.OverlayRectAlpha;
                options.AlphaEnd = duration;
                options.AniEndTime = duration;
                options.AniEndIndex = -1;
                options.AniOffset = 0;
                options.PngDelay = data.Frames.Sum(frame => frame.Delay);
                this.AddOverlayLayer(new FrameAnimator(data), sourcePath, "범위", false, options, true, outline == null ? null : new FrameAnimator(outline));
            }
        }

        private List<FrameAnimationData.TimelineData> GetAutoAreaTimeline(FrameAnimationData data, Point offset, int duration)
        {
            var timeline = new List<FrameAnimationData.TimelineData>();
            int time = 0;
            foreach (var frame in data.Frames)
            {
                if (time >= duration)
                {
                    break;
                }
                if (frame.Delay <= 0)
                {
                    continue;
                }
                int delay = Math.Min(frame.Delay, duration - time);
                timeline.Add(new FrameAnimationData.TimelineData
                {
                    LT = frame.LT + offset,
                    RB = frame.RB + offset,
                    Delay = delay,
                });
                time += delay;
            }
            return timeline;
        }

        public void AdjustPosition()
        {
            if (this.Items.Count <= 0)
                return;

            var animator = this.Items[0];
            var rect = new Rectangle();
            if (animator is FrameAnimator)
            {
                var aniItem = (FrameAnimator)animator;
                rect = aniItem.Data.GetBound();
            }
            else if (animator is MultiFrameAnimator)
            {
                var multiAniItem = (MultiFrameAnimator)animator;
                rect = multiAniItem.Data.GetBound(multiAniItem.SelectedAnimationName);
            }
            else if (animator is AnimationItem aniItem)
            {
                rect = aniItem.Measure();
            }
            animator.Position = new Point((int)(-rect.Left * this.GlobalScale), (int)(-rect.Top * this.GlobalScale));
        }

        public void UpdateLength(int index)
        {
            this.InvalidateSaveBounds();
            int start = this.ItemTimes[index].Item1;
            this.ItemTimes[index] = new Tuple<int, int>(0 + start, this.Items[index].Length + start);
            UpdateMaxLength();
            ResetTimer();
            ResetAll();
        }

        public bool SaveAsPng(AnimationItem aniItem, string fileName, ImageHandlerConfig config)
        {
            if (aniItem is FrameAnimator animator && animator.Data.Frames.Count == 1
                && animator.Data.Frames[0].Png is UnityLib.Wzjs.UnityCanvas canvas && canvas.IsPageEmpty(animator.Data.Frames[0].Page))
            {
                return false;
            }

            using var rec = new AnimationRecoder(this.GraphicsDevice);
            rec.Items.Add(aniItem);
            if (this.CustomSaveEnabled && !(aniItem is OverlayAnimator))
            {
                aniItem.Position = Point.Zero;
            }
            rec.ResetAll();

            var measuredBounds = aniItem.Measure();
            if (!(aniItem is OverlayAnimator))
            {
                measuredBounds.Offset(aniItem.Position);
            }
            var clipOptions = new AnimationClipOptions()
            {
                StartTime = 0,
                StopTime = 1,
                Left = measuredBounds.Left,
                Top = measuredBounds.Top,
                Right = measuredBounds.Right,
                Bottom = measuredBounds.Bottom,
                OutputWidth = measuredBounds.Width,
                OutputHeight = measuredBounds.Height,
            };

            clipOptions = this.ApplyCustomSaveOptions(clipOptions);

            var bounds = new Rectangle(
                clipOptions.Left.Value,
                clipOptions.Top.Value,
                clipOptions.Right.Value - clipOptions.Left.Value,
                clipOptions.Bottom.Value - clipOptions.Top.Value);
            var targetSize = new Point(clipOptions.OutputWidth.Value, clipOptions.OutputHeight.Value);
            if (bounds.Width <= 0 || bounds.Height <= 0 || targetSize.X <= 0 || targetSize.Y <= 0 || (this.CustomSaveEnabled && (targetSize.X > 16384 || targetSize.Y > 16384)))
            {
                return false;
            }

            switch (config.BackgroundType.Value)
            {
                default:
                case ImageBackgroundType.Transparent:
                    rec.BackgroundColor = Color.Transparent;
                    break;

                case ImageBackgroundType.Color:
                    rec.BackgroundColor = System.Drawing.Color.FromArgb(255, config.BackgroundColor.Value).ToXnaColor();
                    break;

                case ImageBackgroundType.Mosaic:
                    rec.BackgroundImage = MonogameUtils.CreateMosaic(GraphicsDevice,
                        config.MosaicInfo.Color0.ToXnaColor(),
                        config.MosaicInfo.Color1.ToXnaColor(),
                        Math.Max(1, config.MosaicInfo.BlockSize));
                    break;
            }

            bool isPlaying = this.IsPlaying;
            try
            {
                this.IsPlaying = false;
                rec.Begin(bounds, targetSize);
                rec.Draw();
                using (var texture = rec.GetPngTexture())
                {
                    byte[] frameData = new byte[texture.Width * texture.Height * 4];
                    texture.GetData(frameData);
                    var gcHandle = GCHandle.Alloc(frameData, GCHandleType.Pinned);
                    try
                    {
                        using (var bitmap = new System.Drawing.Bitmap(
                            texture.Width,
                            texture.Height,
                            texture.Width * 4,
                            System.Drawing.Imaging.PixelFormat.Format32bppArgb,
                            gcHandle.AddrOfPinnedObject()))
                        {
                            bitmap.Save(fileName, System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                    finally
                    {
                        gcHandle.Free();
                    }
                }
                return true;
            }
            finally
            {
                rec.BackgroundImage?.Dispose();
                this.IsPlaying = isPlaying;
            }
        }

        public bool SaveAsGif(IEnumerable<AnimationItem> aniItem, IEnumerable<Tuple<int, int>> aniItemTime, string fileName, ImageHandlerConfig config, GifEncoder encoder)
        {
            using var rec = new AnimationRecoder(this.GraphicsDevice);
            var cap = encoder.Compatibility;

            rec.Items.AddRange(aniItem);
            if (this.CustomSaveEnabled)
            {
                foreach (var item in rec.Items.Where(item => !(item is OverlayAnimator)))
                {
                    item.Position = Point.Zero;
                }
            }
            rec.ItemTimes.AddRange(aniItemTime);
            int length = rec.GetMaxLength();
            int delay = Math.Max(cap.MinFrameDelay, config.MinDelay);
            int[] timeline = null;
            if (!cap.IsFixedFrameRate && (rec.Items.Count <= 1 || rec.Items.Any(item => item is OverlayAnimator)))
            {
                timeline = rec.GetGifTimeLine(delay, cap.MaxFrameDelay);
            }

            // calc available canvas area
            Rectangle bounds = rec.MeasureBounds(delay, timeline);

            // customize clip/scale options
            AnimationClipOptions clipOptions = new AnimationClipOptions()
            {
                StartTime = 0,
                StopTime = length,
                Left = bounds.Left,
                Top = bounds.Top,
                Right = bounds.Right,
                Bottom = bounds.Bottom,
                OutputWidth = bounds.Width,
                OutputHeight = bounds.Height,
            };

            clipOptions = this.ApplyCustomSaveOptions(clipOptions);

            // validate params
            bounds = new Rectangle(
                clipOptions.Left.Value,
                clipOptions.Top.Value,
                clipOptions.Right.Value - clipOptions.Left.Value,
                clipOptions.Bottom.Value - clipOptions.Top.Value
                );
            var targetSize = new Point(clipOptions.OutputWidth.Value, clipOptions.OutputHeight.Value);
            var startTime = clipOptions.StartTime.Value;
            var stopTime = clipOptions.StopTime.Value;

            if (bounds.Width <= 0 || bounds.Height <= 0
                || targetSize.X <= 0 || targetSize.Y <= 0 || (this.CustomSaveEnabled && (targetSize.X > 16384 || targetSize.Y > 16384))
                || startTime < 0
                || stopTime - startTime <= 0)
            {
                return false;
            }
            length = stopTime - startTime;

            // create output dir
            string framesDirName = Path.Combine(Path.GetDirectoryName(fileName), Path.GetFileNameWithoutExtension(fileName) + ".frames");
            if (config.SavePngFramesEnabled && !Directory.Exists(framesDirName))
            {
                Directory.CreateDirectory(framesDirName);
            }

            // pre-render
            rec.ResetAll();
            switch (config.BackgroundType.Value)
            {
                default:
                case ImageBackgroundType.Transparent:
                    rec.BackgroundColor = Color.Transparent;
                    break;

                case ImageBackgroundType.Color:
                    rec.BackgroundColor = System.Drawing.Color.FromArgb(255, config.BackgroundColor.Value).ToXnaColor();
                    break;

                case ImageBackgroundType.Mosaic:
                    rec.BackgroundImage = MonogameUtils.CreateMosaic(GraphicsDevice,
                        config.MosaicInfo.Color0.ToXnaColor(),
                        config.MosaicInfo.Color1.ToXnaColor(),
                        Math.Max(1, config.MosaicInfo.BlockSize));
                    break;
            }

            // select encoder
            encoder.Init(fileName, targetSize.X, targetSize.Y);

            // pipeline functions
            IEnumerable<Tuple<byte[], int>> MergeFrames(IEnumerable<Tuple<byte[], int>> frames)
            {
                byte[] prevFrame = null;
                int prevDelay = 0;

                foreach (var frame in frames)
                {
                    byte[] currentFrame = frame.Item1;
                    int currentDelay = frame.Item2;

                    if (prevFrame == null)
                    {
                        prevFrame = currentFrame;
                        prevDelay = currentDelay;
                    }
                    else if (prevFrame.AsSpan().SequenceEqual(currentFrame.AsSpan()))
                    {
                        prevDelay += currentDelay;
                    }
                    else
                    {
                        yield return Tuple.Create(prevFrame, prevDelay);
                        prevFrame = currentFrame;
                        prevDelay = currentDelay;
                    }
                }

                if (prevFrame != null)
                {
                    yield return Tuple.Create(prevFrame, prevDelay);
                }
            }

            IEnumerable<int> RenderDelay()
            {
                int t = 0;
                while (t < length)
                {
                    int frameDelay = Math.Min(length - t, delay);
                    t += frameDelay;
                    yield return frameDelay;
                }
            }

            IEnumerable<int> ClipTimeline(int[] _timeline)
            {
                int t = 0;
                for (int i = 0; ; i = (i + 1) % timeline.Length)
                {
                    var frameDelay = timeline[i];
                    if (t < startTime)
                    {
                        if (t + frameDelay > startTime)
                        {
                            frameDelay = t + frameDelay - startTime;
                            t = startTime;
                        }
                        else
                        {
                            t += frameDelay;
                            continue;
                        }
                    }

                    if (t + frameDelay < stopTime)
                    {
                        yield return frameDelay;
                        t += frameDelay;
                    }
                    else
                    {
                        frameDelay = stopTime - t;
                        yield return frameDelay;
                        break;
                    }
                }
            }

            int prevTime = 0;
            async Task<int> ApplyFrame(byte[] frameData, int frameDelay)
            {
                byte[] gifData = null;
                if (cap.AlphaSupportMode != AlphaSupportMode.FullAlpha && config.BackgroundType.Value == ImageBackgroundType.Transparent)
                {
                    using (var rt2 = rec.GetGifTexture(config.BackgroundColor.Value.ToXnaColor(), config.MinMixedAlpha))
                    {
                        if (gifData == null)
                        {
                            gifData = new byte[frameData.Length];
                        }
                        rt2.GetData(gifData);
                    }
                }
                else
                {
                    gifData = frameData;
                }

                var tasks = new List<Task>();

                // save each frame as png
                if (config.SavePngFramesEnabled)
                {
                    tasks.Add(Task.Run(() =>
                    {
                        string pngFileName = Path.Combine(framesDirName, $"{prevTime}_{prevTime + frameDelay}.png");
                        GCHandle gcHandle = GCHandle.Alloc(frameData, GCHandleType.Pinned);
                        try
                        {
                            using (var bmp = new System.Drawing.Bitmap(targetSize.X, targetSize.Y, targetSize.X * 4, System.Drawing.Imaging.PixelFormat.Format32bppArgb, gcHandle.AddrOfPinnedObject()))
                            {
                                bmp.Save(pngFileName, System.Drawing.Imaging.ImageFormat.Png);
                            }
                        }
                        finally
                        {
                            gcHandle.Free();
                        }
                    }));
                }

                // append frame data to gif stream
                tasks.Add(Task.Run(() =>
                {
                    // TODO: only for gif here?
                    frameDelay = Math.Max(10, (int)(Math.Round(frameDelay / 10.0) * 10));

                    GCHandle gcHandle = GCHandle.Alloc(frameData, GCHandleType.Pinned);
                    try
                    {
                        encoder.AppendFrame(gcHandle.AddrOfPinnedObject(), frameDelay);
                    }
                    finally
                    {
                        gcHandle.Free();
                    }
                }));

                await Task.WhenAll(tasks);
                prevTime += frameDelay;
                return prevTime;
            }

            async Task RenderJob(IProgressDialogContext context, CancellationToken cancellationToken)
            {
                bool isCompareAndMergeFrames = timeline == null && !cap.IsFixedFrameRate;

                // build pipeline
                IEnumerable<int> delayEnumerator = timeline == null ? RenderDelay() : ClipTimeline(timeline);
                var step1 = delayEnumerator.TakeWhile(_ => !cancellationToken.IsCancellationRequested);
                var frameRenderEnumerator = step1.Select(frameDelay =>
                {
                    rec.Draw();
                    rec.Update(TimeSpan.FromMilliseconds(frameDelay));
                    return frameDelay;
                });
                var step2 = frameRenderEnumerator.TakeWhile(_ => !cancellationToken.IsCancellationRequested);
                var getFrameData = step2.Select(frameDelay =>
                {
                    using (var t2d = rec.GetPngTexture())
                    {
                        byte[] frameData = new byte[t2d.Width * t2d.Height * 4];
                        t2d.GetData(frameData);
                        return Tuple.Create(frameData, frameDelay);
                    }
                });
                var step3 = getFrameData.TakeWhile(_ => !cancellationToken.IsCancellationRequested);
                if (isCompareAndMergeFrames)
                {
                    var mergedFrameData = MergeFrames(step3);
                    step3 = mergedFrameData.TakeWhile(_ => !cancellationToken.IsCancellationRequested);
                }

                var step4 = step3.Select(item => ApplyFrame(item.Item1, item.Item2));

                // run pipeline
                bool isPlaying = this.IsPlaying;
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    this.IsPlaying = false;
                    rec.Begin(bounds, targetSize);
                    if (startTime > 0)
                    {
                        rec.Update(TimeSpan.FromMilliseconds(startTime));
                    }
                    context.ProgressMin = 0;
                    context.ProgressMax = length;
                    foreach (var task in step4)
                    {
                        int currentTime = await task;
                        context.Progress = currentTime;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    if (ex is AggregateException aggrEx && aggrEx.InnerExceptions.Count == 1)
                    {
                        context.Message = $"오류: {aggrEx.InnerExceptions[0].Message}";
                    }
                    else
                    {
                        context.Message = $"오류: {ex.Message}";
                    }
                    context.FullMessage = ex.ToString();
                    throw;
                }
                finally
                {
                    this.IsPlaying = isPlaying;
                }
            }

            var dialogResult = ProgressDialog.Show(this.FindForm(), "내보내는 중...", "애니메이션 저장하는 중...", true, false, RenderJob);
            return dialogResult == DialogResult.OK;
        }

        internal void InvalidateSaveBounds()
        {
            this.saveBoundsDirty = true;
        }

        public AnimationClipOptions GetDefaultSaveOptions()
        {
            var config = ImageHandlerConfig.Default;
            using var encoder = AnimateEncoderFactory.CreateEncoder(config);
            var cap = encoder.Compatibility;
            int delay = Math.Max(cap.MinFrameDelay, config.MinDelay);
            string settings = $"{config.GifEncoder}:{encoder.GetType().FullName}:{delay}:{cap.MaxFrameDelay}:{cap.IsFixedFrameRate}";
            if (this.saveBoundsDirty || this.saveBoundsSettings != settings || this.saveBoundsLength != this.MaxLength)
            {
                using var rec = new AnimationRecoder(this.GraphicsDevice);
                foreach (var item in this.Items)
                {
                    var clone = (AnimationItem)item.Clone();
                    clone.Position = Point.Zero;
                    rec.Items.Add(clone);
                }
                rec.ItemTimes.AddRange(this.ItemTimes);
                rec.GetMaxLength();
                int[] timeline = !cap.IsFixedFrameRate && (rec.Items.Count <= 1 || rec.Items.Any(item => item is OverlayAnimator))
                    ? rec.GetGifTimeLine(delay, cap.MaxFrameDelay)
                    : null;
                this.saveBounds = rec.MeasureBounds(delay, timeline);
                this.saveBoundsSettings = settings;
                this.saveBoundsLength = this.MaxLength;
                this.saveBoundsDirty = false;
            }
            var bounds = this.saveBounds;
            return new AnimationClipOptions
            {
                StartTime = 0,
                StopTime = Math.Max(1, this.MaxLength),
                Left = bounds.Left,
                Top = bounds.Top,
                Right = bounds.Right,
                Bottom = bounds.Bottom,
                OutputWidth = bounds.Width,
                OutputHeight = bounds.Height,
                OutputScale = 100
            };
        }

        public void SetCustomSaveEnabled(bool enabled)
        {
            if (enabled && this.Items.Count == 0)
            {
                return;
            }
            this.SetCustomSaveOptions(enabled ? this.customSaveOptions ?? this.GetDefaultSaveOptions() : null);
        }

        public void SetCustomSaveOptions(AnimationClipOptions options)
        {
            if (options != null && (!options.Left.HasValue || !options.Top.HasValue || !options.Right.HasValue
                || !options.Bottom.HasValue || options.Right <= options.Left || options.Bottom <= options.Top))
            {
                return;
            }

            this.clipDragHandle = -1;
            this.isClipViewportDragging = false;
            this.Capture = false;
            this.customSaveOptions = options?.Clone();
            this.Cursor = Cursors.Default;
            this.UpdateClipOutputSize();
            this.Invalidate();
            this.CustomSaveOptionsChanged?.Invoke(this, EventArgs.Empty);
        }

        private void UpdateClipOutputSize()
        {
            var options = this.customSaveOptions;
            if (options?.OutputScale is int scale)
            {
                options.OutputWidth = Math.Max(1, (int)Math.Min(int.MaxValue, Math.Round((options.Right.Value - (double)options.Left.Value) * scale / 100)));
                options.OutputHeight = Math.Max(1, (int)Math.Min(int.MaxValue, Math.Round((options.Bottom.Value - (double)options.Top.Value) * scale / 100)));
            }
        }

        private AnimationClipOptions ApplyCustomSaveOptions(AnimationClipOptions defaults)
        {
            var options = this.customSaveOptions;
            if (options == null)
            {
                return defaults;
            }

            var result = options.Clone();
            result.StartTime ??= defaults.StartTime;
            result.StopTime ??= defaults.StopTime;
            result.OutputWidth ??= result.Right - result.Left;
            result.OutputHeight ??= result.Bottom - result.Top;
            return result;
        }
        
        private Rectangle GetClipScreenBounds()
        {
            var bounds = this.ClipBounds;
            var offset = this.ClipScreenOffset;
            return new Rectangle((int)Math.Round(bounds.Left * this.GlobalScale + offset.X), (int)Math.Round(bounds.Top * this.GlobalScale + offset.Y),
                Math.Max(1, (int)Math.Round(bounds.Width * this.GlobalScale)), Math.Max(1, (int)Math.Round(bounds.Height * this.GlobalScale)));
        }

        private static Rectangle[] GetClipHandles(Rectangle bounds)
        {
            int centerX = bounds.Left + bounds.Width / 2;
            int centerY = bounds.Top + bounds.Height / 2;
            var points = new[] { new Point(bounds.Left, bounds.Top), new Point(centerX, bounds.Top), new Point(bounds.Right, bounds.Top),
                new Point(bounds.Right, centerY), new Point(bounds.Right, bounds.Bottom), new Point(centerX, bounds.Bottom),
                new Point(bounds.Left, bounds.Bottom), new Point(bounds.Left, centerY) };
            return points.Select(p => new Rectangle(p.X - ClipHandleSize / 2, p.Y - ClipHandleSize / 2, ClipHandleSize, ClipHandleSize)).ToArray();
        }

        private int HitTestClip(int x, int y)
        {
            var bounds = this.GetClipScreenBounds();
            var handles = GetClipHandles(bounds);
            for (int index = 0; index < handles.Length; index++)
            {
                if (handles[index].Contains(x, y))
                {
                    return index;
                }
            }
            const int margin = 4;
            if (Math.Abs(y - bounds.Top) <= margin && x >= bounds.Left && x <= bounds.Right) return 1;
            if (Math.Abs(x - bounds.Right) <= margin && y >= bounds.Top && y <= bounds.Bottom) return 3;
            if (Math.Abs(y - bounds.Bottom) <= margin && x >= bounds.Left && x <= bounds.Right) return 5;
            if (Math.Abs(x - bounds.Left) <= margin && y >= bounds.Top && y <= bounds.Bottom) return 7;
            return bounds.Contains(x, y) ? 8 : -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (this.CustomSaveEnabled && (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right))
            {
                this.Focus();
                int handle = e.Button == MouseButtons.Right ? 8 : this.HitTestClip(e.X, e.Y);
                this.clipDragHandle = handle;
                if (e.Button == MouseButtons.Left && (handle < 0 || handle == 8))
                {
                    this.clipDragHandle = -1;
                    this.isClipViewportDragging = true;
                    this.Cursor = Cursors.Default;
                    base.OnMouseDown(e);
                    return;
                }
                this.clipDragBounds = this.ClipBounds;
                this.clipDragPoint = e.Location;
                this.Cursor = handle == 8 ? Cursors.SizeAll : this.Cursor;
                this.Capture = this.clipDragHandle >= 0;
                return;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (this.isClipViewportDragging)
            {
                this.Cursor = Cursors.Default;
                base.OnMouseMove(e);
                return;
            }
            if (!this.CustomSaveEnabled)
            {
                base.OnMouseMove(e);
                return;
            }
            int handle = this.clipDragHandle >= 0 ? this.clipDragHandle : this.HitTestClip(e.X, e.Y);
            this.Cursor = this.clipDragHandle == 8 ? Cursors.SizeAll : handle == 0 || handle == 4 ? Cursors.SizeNWSE
                : handle == 2 || handle == 6 ? Cursors.SizeNESW : handle == 1 || handle == 5 ? Cursors.SizeNS
                : handle == 3 || handle == 7 ? Cursors.SizeWE : Cursors.Default;
            if (this.clipDragHandle < 0)
            {
                return;
            }
            int dx = (int)Math.Round((e.X - this.clipDragPoint.X) / this.GlobalScale);
            int dy = (int)Math.Round((e.Y - this.clipDragPoint.Y) / this.GlobalScale);
            var bounds = this.clipDragBounds;
            int left = bounds.Left, top = bounds.Top, right = bounds.Right, bottom = bounds.Bottom;
            if (handle == 8)
            {
                dx = Math.Max(-16384 - left, Math.Min(16384 - right, dx));
                dy = Math.Max(-16384 - top, Math.Min(16384 - bottom, dy));
                left += dx; right += dx; top += dy; bottom += dy;
            }
            else
            {
                if (handle == 0 || handle == 6 || handle == 7)
                {
                    left = Math.Max(-16384, Math.Min(right - 1, left + dx));
                }
                if (handle == 0 || handle == 1 || handle == 2)
                {
                    top = Math.Max(-16384, Math.Min(bottom - 1, top + dy));
                }
                if (handle == 2 || handle == 3 || handle == 4)
                {
                    right = Math.Min(16384, Math.Max(left + 1, right + dx));
                }
                if (handle == 4 || handle == 5 || handle == 6)
                {
                    bottom = Math.Min(16384, Math.Max(top + 1, bottom + dy));
                }
            }
            this.customSaveOptions.Left = left; this.customSaveOptions.Top = top;
            this.customSaveOptions.Right = right; this.customSaveOptions.Bottom = bottom;
            this.UpdateClipOutputSize();
            this.Invalidate();
            this.CustomSaveOptionsChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (this.isClipViewportDragging && e.Button == MouseButtons.Left)
            {
                this.isClipViewportDragging = false;
                base.OnMouseUp(e);
                return;
            }
            if (this.CustomSaveEnabled && (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right))
            {
                this.clipDragHandle = -1;
                this.Capture = false;
                return;
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!this.Capture)
            {
                this.clipDragHandle = -1;
                this.isClipViewportDragging = false;
                this.Cursor = Cursors.Default;
            }
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (this.clipDragHandle < 0)
            {
                base.OnMouseWheel(e);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && this.clipDragHandle >= 0)
            {
                var bounds = this.clipDragBounds;
                var options = this.CustomSaveOptions;
                options.Left = bounds.Left; options.Top = bounds.Top; options.Right = bounds.Right; options.Bottom = bounds.Bottom;
                this.SetCustomSaveOptions(options);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public override AnimationItem GetItemAt(int x, int y)
        {
            //固定获取当前显示的物件 无论鼠标在哪
            if (this.ShowOverlayAni)
            {
                var point = new Vector2(x - this.Padding.Left, y - this.Padding.Top);
                for (int index = this.Items.Count - 1; index >= 0; index--)
                {
                    if (this.Items[index] is OverlayAnimator layer && layer.IsVisible && this.CurrentTime >= this.ItemTimes[index].Item1 && this.CurrentTime < this.ItemTimes[index].Item2)
                    {
                        var local = Vector2.Transform((point - layer.Position.ToVector2()) / this.GlobalScale, Matrix.Invert(layer.Transform));
                        if (layer.Source.Measure().Contains((int)Math.Floor(local.X), (int)Math.Floor(local.Y)))
                        {
                            return layer;
                        }
                    }
                }
                return null;
            }
            return this.Items.Count > 0 ? this.Items[0] : null;
        }

        public override IEnumerable<AnimationItem> GetItemsAt(int x, int y)
        {
            if (this.ShowOverlayAni)
            {
                var item = this.GetItemAt(x, y) as OverlayAnimator;
                if (item != null)
                {
                    this.SelectedOverlayLayer = item;
                    this.OverlayLayersChanged?.Invoke(this, EventArgs.Empty);
                    return new AnimationItem[] { item };
                }
                return Enumerable.Empty<AnimationItem>();
            }
            return this.Items;
        }

        protected override void Initialize()
        {
            base.Initialize();
            this.sprite = new SpriteBatchEx(this.GraphicsDevice);
        }

        protected override void Update(TimeSpan elapsed)
        {
            base.Update(elapsed);
        }

        protected override void Draw()
        {
            base.Draw();
            this.DrawCustomSaveClip();

            if (this.ShowInfo && this.XnaFont != null)
            {
                UpdateInfoText();
                sprite.Begin();
                sprite.DrawStringEx(this.XnaFont, this.sbInfo, Vector2.Zero, Color.Black);
                sprite.End();
            }
        }

        private void DrawCustomSaveClip()
        {
            if (!this.CustomSaveEnabled)
            {
                return;
            }

            var bounds = this.GetClipScreenBounds();
            var area = new Rectangle(this.Padding.Left, this.Padding.Top,
                Math.Max(0, this.ClientSize.Width - this.Padding.Horizontal), Math.Max(0, this.ClientSize.Height - this.Padding.Vertical));
            var inside = Rectangle.Intersect(bounds, area);
            var shade = new Color(0, 0, 0, 85);
            this.sprite.Begin(rasterizerState: Microsoft.Xna.Framework.Graphics.RasterizerState.CullNone);
            if (inside.Width <= 0 || inside.Height <= 0)
            {
                this.sprite.FillRectangle(area, shade);
            }
            else
            {
                this.sprite.FillRectangle(new Rectangle(area.Left, area.Top, area.Width, inside.Top - area.Top), shade);
                this.sprite.FillRectangle(new Rectangle(area.Left, inside.Bottom, area.Width, area.Bottom - inside.Bottom), shade);
                this.sprite.FillRectangle(new Rectangle(area.Left, inside.Top, inside.Left - area.Left, inside.Height), shade);
                this.sprite.FillRectangle(new Rectangle(inside.Right, inside.Top, area.Right - inside.Right, inside.Height), shade);
            }
            this.sprite.DrawRectangle(bounds, Color.DeepSkyBlue);
            foreach (var handle in GetClipHandles(bounds))
            {
                this.sprite.FillRectangle(handle, Color.White);
                this.sprite.DrawRectangle(handle, Color.DeepSkyBlue);
            }
            this.sprite.End();
        }

        protected override void OnItemDragSave(AnimationItemEventArgs e)
        {
            if (e.Item is FrameAnimator animator && animator.Data.Frames.Count == 1
                && animator.Data.Frames[0].Png is UnityLib.Wzjs.UnityCanvas canvas && canvas.IsPageEmpty(animator.Data.Frames[0].Page))
            {
                return;
            }

            var fileName = Path.GetTempFileName();

            if ((e.Item as FrameAnimator)?.Data.Frames.Count == 1)
            {
                using (var bmp = (e.Item as FrameAnimator).Data.Frames[0].Png.ExtractPng())
                {
                    bmp.Save(fileName, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            else
            {
                //this.SaveAsGif(e.Item, fileName, ImageHandlerConfig.Default);
                // this is too lag so we don't support dragging gifs!
                return;
            }
            
            var imgObj = new ImageDataObject(null, fileName);
            this.DoDragDrop(imgObj, System.Windows.Forms.DragDropEffects.Copy);
            e.Handled = true;
        }

        private void UpdateInfoText()
        {
            this.sbInfo.Clear();
            if (ShowOverlayAni)
            {
                this.sbInfo.Append("애니메이션 중첩 중\n");
                this.Padding = new System.Windows.Forms.Padding(0, 28, 0, 0);
            }
            else
            {
                this.Padding = new System.Windows.Forms.Padding(0, 14, 0, 0);
            }
            if (this.Items.Count > 0)
            {
                //var aniItem = this.Items[0];
                var aniItem = this.Items[this.Items.Count - 1];
                int time = 0;
                /*
                if (aniItem is FrameAnimator frameAni)
                {
                    time = frameAni.CurrentTime;
                }
                else if (aniItem is ISpineAnimator spineAni)
                {
                    time = spineAni.CurrentTime;
                }
                else if (aniItem is MultiFrameAnimator)
                {
                    time = ((MultiFrameAnimator)aniItem).CurrentTime;
                }
                */
                time = this.CurrentTime;
                this.sbInfo.AppendFormat("pos: {0}, scale: {1:p0}, play: {2} / {3}",
                    aniItem.Position,
                    base.GlobalScale,
                    //aniItem.Length <= 0 ? 0 : (time % aniItem.Length),
                    //aniItem.Length);
                    this.MaxLength <= 0 ? 0 : (time % this.MaxLength),
                    this.MaxLength);
            }
        }

        public void DoPause()
        {
            base.Pause();
        }

        public void DoResume()
        {
            base.Resume();
        }

        public void DoTimeUpdate(int ms)
        {
            base.UpdateTimeOffset(ms);
        }

        public void DisposeAnimationItem(AnimationItem animationItem)
        {
            switch (animationItem)
            {
                case OverlayAnimator layer:
                    this.DisposeAnimationItem(layer.Source);
                    if (layer.Outline != null)
                    {
                        this.DisposeAnimationItem(layer.Outline);
                    }
                    break;
                case FrameAnimator frameAni:
                    if (frameAni.Data?.Frames != null)
                    {
                        foreach (var frame in frameAni.Data.Frames)
                        {
                            if (frame.Texture != null && !frame.Texture.IsDisposed)
                            {
                                frame.Texture.Dispose();
                            }
                        }
                    }
                    break;
                case MultiFrameAnimator multiFrameAni:
                    if (multiFrameAni?.Data?.Frames != null)
                    {
                        foreach (var kv in multiFrameAni?.Data?.Frames)
                        {
                            if (kv.Value != null)
                            {
                                foreach (var frame in kv.Value)
                                {
                                    if (frame.Texture != null && !frame.Texture.IsDisposed)
                                    {
                                        frame.Texture.Dispose();
                                    }
                                }
                            }
                        }
                    }
                    break;
                case SpineAnimatorV2 spineV2:
                    if (spineV2.Skeleton != null)
                    {
                        foreach(var slot in spineV2.Skeleton.Slots.Items)
                        {
                            var atlasRegion = (slot.Attachment switch
                            {
                                SpineV2.MeshAttachment mesh => mesh.RendererObject,
                                SpineV2.RegionAttachment region => region.RendererObject,
                                SpineV2.SkinnedMeshAttachment skinnedMesh => skinnedMesh.RendererObject,
                                _ => null
                            }) as SpineV2.AtlasRegion;
                            if (atlasRegion?.page?.rendererObject is Texture2D texture && !texture.IsDisposed)
                            {
                                texture.Dispose();
                            }
                        }
                    }
                    if (spineV2.Data.Atlas != null)
                    {
                        spineV2.Data.Atlas.Dispose();
                    }
                    break;
                case SpineAnimatorV4 spineV4:
                    if (spineV4.Skeleton != null)
                    {
                        foreach (var slot in spineV4.Skeleton.Slots.Items)
                        {
                            var atlasRegion = (slot.Attachment switch
                            {
                                Spine.MeshAttachment mesh => mesh.Region,
                                Spine.RegionAttachment region => region.Region,
                                _ => null
                            }) as Spine.AtlasRegion;
                            if (atlasRegion?.page?.rendererObject is Texture2D texture && !texture.IsDisposed)
                            {
                                texture.Dispose();
                            }
                        }
                    }
                    if (spineV4.Data.Atlas != null)
                    {
                        spineV4.Data.Atlas.Dispose();
                    }
                    break;
            }
        }

        public void DisposeItemList()
        {
            this.InvalidateSaveBounds();
            this.SetCustomSaveOptions(null);
            this.SelectedOverlayLayer = null;
            if (this.Items.Count > 0)
            {
                var itemsCopy = new List<AnimationItem>(this.Items);
                this.ClearItemList();
                foreach (var aniItem in itemsCopy)
                {
                    this.DisposeAnimationItem(aniItem);
                }
            }
            this.OverlayLayersChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
