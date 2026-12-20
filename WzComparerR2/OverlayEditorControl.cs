using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WzComparerR2.Animation;
using WzComparerR2.Controls;

namespace WzComparerR2
{
    internal sealed class OverlayEditorControl : UserControl
    {
        public OverlayEditorControl(PictureBoxEx preview, Action addHitbox)
        {
            this.preview = preview;
            this.Dock = DockStyle.Right;
            this.Width = 300;

            this.split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.Panel1,
                Size = new Size(300, 500),
                Panel1MinSize = MinimumPanelHeight,
                Panel2MinSize = MinimumPanelHeight,
                SplitterDistance = DefaultSplitterPosition
            };
            var split = this.split;
            split.SizeChanged += (sender, e) => this.QueueSplitterRestore();
            split.VisibleChanged += (sender, e) => this.QueueSplitterRestore();
            split.Layout += (sender, e) => this.QueueSplitterRestore();
            split.SplitterMoving += (sender, e) => this.movingSplitter = true;
            split.SplitterMoved += (sender, e) =>
            {
                if (this.movingSplitter && !this.restoringSplitter)
                {
                    this.splitterPosition = e.SplitY;
                    this.movingSplitter = false;
                }
            };

            var layerGroup = new GroupBox
            {
                Text = "중첩 레이어",
                Dock = DockStyle.Fill
            };

            this.pinButton = new CheckBox
            {
                Appearance = Appearance.Button,
                AutoCheck = false,
                Checked = true,
                Text = string.Empty,
                ImageAlign = ContentAlignment.MiddleCenter,
                Size = new Size(24, 18),
                Location = new Point(layerGroup.ClientSize.Width - 30, 0),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            this.pinButton.Click += (sender, e) => this.PinToggleRequested?.Invoke(this, EventArgs.Empty);
            this.SetPinButtonStyle(true);

            var settingsGroup = new GroupBox
            {
                Text = "레이어 설정",
                Dock = DockStyle.Fill
            };

            var tools = new OverlayToolStrip
            {
                Dock = DockStyle.Top,
                GripStyle = ToolStripGripStyle.Hidden
            };
            tools.Items.Add(new ToolStripButton("범위 추가", null, (sender, e) => addHitbox()));

            this.delete = new ToolStripButton("삭제", null, (sender, e) => this.preview.DeleteOverlayLayer(this.preview.SelectedOverlayLayer));
            this.copy = new ToolStripButton("복사", null, (sender, e) => this.CopyLayer());
            this.up = new ToolStripButton("↑", null, (sender, e) => this.preview.MoveOverlayLayer(this.preview.SelectedOverlayLayer, 1));
            this.down = new ToolStripButton("↓", null, (sender, e) => this.preview.MoveOverlayLayer(this.preview.SelectedOverlayLayer, -1));
            this.merge = new ToolStripButton("병합", null, (sender, e) => this.MergeDown());
            this.reset = new ToolStripButton("초기화", null, (sender, e) =>
            {
                this.preview.DisposeItemList();
                this.preview.Invalidate();
            });
            tools.Items.AddRange(new ToolStripItem[]
            {
                new ToolStripSeparator(), this.delete, this.copy,
                new ToolStripSeparator(), this.up, this.down,
                new ToolStripSeparator(), this.merge, this.reset
            });

            this.layers = new OverlayLayerListControl(this.thumbnailImages);
            this.layers.SelectionChanged += this.SelectLayer;
            this.layers.DeleteRequested += (sender, e) => this.preview.DeleteOverlayLayer(this.layers.SelectedLayer);
            this.layers.LayerVisibilityChanged += (sender, e) => this.preview.RefreshOverlayLayers(updatePlayback: false);
            layerGroup.Controls.Add(this.layers);
            layerGroup.Controls.Add(tools);
            layerGroup.Controls.Add(this.pinButton);
            this.pinButton.BringToFront();

            this.settings = new OverlaySettingsControl();
            this.settings.ValuesChanged += this.OnSettingsChanged;
            settingsGroup.Controls.Add(this.settings);

            split.Panel1.Controls.Add(layerGroup);
            split.Panel2.Controls.Add(settingsGroup);
            this.Controls.Add(split);

            this.preview.OverlayLayersChanged += this.OnLayersChanged;
            this.RefreshLayers();
        }

        private const int ThumbnailSize = OverlayLayerListControl.ThumbnailSize;
        internal const int DefaultSplitterPosition = 90;
        internal const int MinimumPanelHeight = 50;

        private readonly PictureBoxEx preview;

        private readonly SplitContainer split;
        private int splitterPosition = DefaultSplitterPosition;
        private bool movingSplitter;
        private bool restoringSplitter;
        private bool splitterRestoreQueued;

        private readonly OverlayLayerListControl layers;
        private readonly OverlaySettingsControl settings;

        private readonly ToolStripButton delete;
        private readonly ToolStripButton copy;
        private readonly ToolStripButton reset;
        private readonly ToolStripButton up;
        private readonly ToolStripButton down;
        private readonly ToolStripButton merge;

        private readonly CheckBox pinButton;
        private readonly ToolTip pinToolTip = new ToolTip();
        private readonly Bitmap pinnedIcon = CreatePinIcon(true);
        private readonly Bitmap detachedIcon = CreatePinIcon(false);

        private readonly Dictionary<Guid, Bitmap> thumbnailImages = new Dictionary<Guid, Bitmap>();

        private bool isRefreshing;
        private bool wasOverlayActive;

        public event EventHandler PinToggleRequested;
        public event EventHandler OverlayStateChanged;

        public bool IsOverlayActive => this.preview.ShowOverlayAni;

        public int SplitterPosition
        {
            get => this.splitterPosition;
            set
            {
                this.splitterPosition = Math.Max(this.split.Panel1MinSize, value);
                this.RestoreSplitterPosition();
            }
        }

        private void RefreshLayers()
        {
            if (this.IsDisposed || this.Disposing || this.isRefreshing)
            {
                return;
            }

            bool stateChanged = this.wasOverlayActive != this.preview.ShowOverlayAni;
            this.wasOverlayActive = this.preview.ShowOverlayAni;
            this.Visible = this.wasOverlayActive;
            this.isRefreshing = true;
            this.layers.SuspendLayout();
            try
            {
                var items = this.preview.Items.OfType<OverlayAnimator>().Reverse().ToArray();
                var ids = new HashSet<Guid>(items.Select(layer => layer.Id));
                foreach (Guid id in this.thumbnailImages.Keys.Where(id => !ids.Contains(id)).ToArray())
                {
                    this.thumbnailImages[id].Dispose();
                    this.thumbnailImages.Remove(id);
                }
                foreach (var layer in items)
                {
                    if (!this.thumbnailImages.ContainsKey(layer.Id))
                    {
                        this.thumbnailImages.Add(layer.Id, this.CreateThumbnail(layer));
                    }
                }
                this.layers.SetLayers(items, this.preview.SelectedOverlayLayer);
                this.BindSelection();
            }
            finally
            {
                this.layers.ResumeLayout(true);
                this.isRefreshing = false;
            }
            if (stateChanged)
            {
                this.OverlayStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void BindSelection()
        {
            var selected = this.preview.SelectedOverlayLayer;
            var bound = this.settings.SelectedSettings;
            this.settings.Bind(bound?.Layer == selected ? bound : selected == null ? null : new OverlayLayerSettings(selected));
            this.layers.Invalidate();

            int index = this.preview.Items.IndexOf(selected);
            this.delete.Enabled = selected != null;
            this.copy.Enabled = selected != null;
            this.reset.Enabled = this.preview.Items.Count > 0;
            this.up.Enabled = index >= 0 && index < this.preview.Items.Count - 1;
            this.down.Enabled = index > 0;
            this.merge.Enabled = selected != null && this.preview.CanMergeOverlayDown(selected);
        }

        private void CopyLayer()
        {
            try
            {
                this.preview.CopyOverlayLayer(this.preview.SelectedOverlayLayer);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "레이어 복사 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void MergeDown()
        {
            try
            {
                this.preview.MergeOverlayDown(this.preview.SelectedOverlayLayer);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "레이어 합치기 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SelectLayer(object sender, EventArgs e)
        {
            if (this.isRefreshing || this.layers.SelectedLayer == null)
            {
                return;
            }
            this.preview.SelectedOverlayLayer = this.layers.SelectedLayer;
            this.BindSelection();
        }

        private void OnSettingsChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(OverlayLayerSettings.Name))
            {
                this.RefreshLayers();
                return;
            }
            if (e.PropertyName == nameof(OverlayLayerSettings.OutlineStyle))
            {
                this.preview.UpdateOverlayOutline(this.settings.SelectedSettings?.Layer);
            }
            if (e.PropertyName == nameof(OverlayLayerSettings.FlipX)
                || e.PropertyName == nameof(OverlayLayerSettings.FlipY)
                || e.PropertyName == nameof(OverlayLayerSettings.Tint)
                || e.PropertyName == nameof(OverlayLayerSettings.OutlineStyle))
            {
                this.InvalidateThumbnail(this.settings.SelectedSettings?.Layer);
            }
            bool updatePlayback = e.PropertyName == nameof(OverlayLayerSettings.Start)
                || e.PropertyName == nameof(OverlayLayerSettings.Duration)
                || e.PropertyName == nameof(OverlayLayerSettings.End)
                || e.PropertyName == nameof(OverlayLayerSettings.FirstFrame)
                || e.PropertyName == nameof(OverlayLayerSettings.LastFrame)
                || e.PropertyName == nameof(OverlayLayerSettings.Animation)
                || e.PropertyName == nameof(OverlayLayerSettings.Skin)
                || e.PropertyName == nameof(OverlayLayerSettings.MoveStart)
                || e.PropertyName == nameof(OverlayLayerSettings.SpeedX)
                || e.PropertyName == nameof(OverlayLayerSettings.SpeedY)
                || e.PropertyName == nameof(OverlayLayerSettings.GoX)
                || e.PropertyName == nameof(OverlayLayerSettings.GoY)
                || e.PropertyName == nameof(OverlayLayerSettings.FullMove)
                || e.PropertyName == nameof(OverlayLayerSettings.RotationStart)
                || e.PropertyName == nameof(OverlayLayerSettings.RotationSpeed)
                || e.PropertyName == nameof(OverlayLayerSettings.RotationAmount)
                || e.PropertyName == nameof(OverlayLayerSettings.FullRotate)
                || e.PropertyName == nameof(OverlayLayerSettings.Scale)
                || e.PropertyName == nameof(OverlayLayerSettings.ScaleGradation)
                || e.PropertyName == nameof(OverlayLayerSettings.ScaleDst)
                || e.PropertyName == nameof(OverlayLayerSettings.ScaleStart)
                || e.PropertyName == nameof(OverlayLayerSettings.ScaleEnd)
                || e.PropertyName == nameof(OverlayLayerSettings.FullScale);
            bool invalidateSaveBounds = e.PropertyName != nameof(OverlayLayerSettings.Tint)
                && e.PropertyName != nameof(OverlayLayerSettings.Masking)
                && e.PropertyName != nameof(OverlayLayerSettings.MaskOutside)
                && e.PropertyName != nameof(OverlayLayerSettings.OutlineStyle);
            this.preview.RefreshOverlayLayers(updatePlayback: updatePlayback, changedLayer: this.settings.SelectedSettings?.Layer, invalidateSaveBounds: invalidateSaveBounds);
        }

        private void OnLayersChanged(object sender, EventArgs e) => this.RefreshLayers();

        private void InvalidateThumbnail(OverlayAnimator layer)
        {
            if (layer != null && this.thumbnailImages.TryGetValue(layer.Id, out var image))
            {
                this.thumbnailImages.Remove(layer.Id);
                image.Dispose();
            }
        }

        private Bitmap CreateThumbnail(OverlayAnimator original)
        {
            var layer = (OverlayAnimator)original.Clone();
            layer.Position = Microsoft.Xna.Framework.Point.Zero;
            layer.IsVisible = true;
            layer.Options.MaskingType = OverlayMaskingType.None;
            if (layer.IsHitbox && (layer.Options.RectAutoArea || layer.Options.ShapeType != OverlayShapeType.Polygon))
            {
                return this.CreateShapeThumbnail(layer);
            }

            var image = new Bitmap(ThumbnailSize, ThumbnailSize);
            FrameAnimationData data = null;
            try
            {
                var bounds = layer.Measure();
                float ratio = Math.Min((float)ThumbnailSize / Math.Max(1, bounds.Width), (float)ThumbnailSize / Math.Max(1, bounds.Height));
                var size = new Microsoft.Xna.Framework.Point(Math.Max(1, (int)(bounds.Width * ratio)), Math.Max(1, (int)(bounds.Height * ratio)));
                data = this.preview.CaptureAnimation(new AnimationItem[] { layer }, new[] { Tuple.Create(0, layer.Length) }, 0, size);
                using (var graphics = Graphics.FromImage(image))
                {
                    DrawThumbnailFrame(graphics, data?.Frames.FirstOrDefault(), Color.White, 1f);
                }
                return image;
            }
            catch
            {
                image.Dispose();
                throw;
            }
            finally
            {
                if (data != null)
                {
                    this.preview.DisposeAnimationItem(new FrameAnimator(data));
                }
            }
        }

        private Bitmap CreateShapeThumbnail(OverlayAnimator layer)
        {
            var image = new Bitmap(ThumbnailSize, ThumbnailSize);
            var device = this.preview.GraphicsDevice;
            var bindings = device.GetRenderTargets();
            var timeline = new[]
            {
                new FrameAnimationData.TimelineData
                {
                    LT = Microsoft.Xna.Framework.Point.Zero,
                    RB = new Microsoft.Xna.Framework.Point(ThumbnailSize, ThumbnailSize),
                    Delay = 120
                }
            };
            FrameAnimationData fill = null, outline = null;
            try
            {
                try
                {
                    if (!layer.Options.RectAutoArea && layer.Options.ShapeType == OverlayShapeType.Circle)
                    {
                        fill = FrameAnimationData.CreateCircleData(device, ThumbnailSize / 2, Color.White, timeline, false);
                        outline = FrameAnimationData.CreateCircleData(device, ThumbnailSize / 2, Color.White, timeline, true, layer.Options.OutlineStyle);
                    }
                    else
                    {
                        fill = FrameAnimationData.CreateRectData(device, Color.White, timeline, false);
                        outline = FrameAnimationData.CreateRectData(device, Color.White, timeline, true, layer.Options.OutlineStyle);
                    }
                    var color = layer.Options.Color;
                    var tint = Color.FromArgb(color.A, color.R, color.G, color.B);
                    using (var graphics = Graphics.FromImage(image))
                    {
                        DrawThumbnailFrame(graphics, fill?.Frames.FirstOrDefault(), tint, layer.Opacity);
                        DrawThumbnailFrame(graphics, outline?.Frames.FirstOrDefault(), tint, 1f);
                    }
                }
                finally
                {
                    try
                    {
                        device.SetRenderTargets(bindings);
                    }
                    finally
                    {
                        if (fill != null)
                        {
                            this.preview.DisposeAnimationItem(new FrameAnimator(fill));
                        }
                        if (outline != null)
                        {
                            this.preview.DisposeAnimationItem(new FrameAnimator(outline));
                        }
                    }
                }
                return image;
            }
            catch
            {
                image.Dispose();
                throw;
            }
        }

        private static void DrawThumbnailFrame(Graphics graphics, Frame frame, Color tint, float opacity)
        {
            var texture = frame?.Texture;
            if (texture == null)
            {
                return;
            }
            byte[] pixels = new byte[texture.Width * texture.Height * 4];
            texture.GetData(pixels);
            for (int index = 0; index < pixels.Length; index += 4)
            {
                pixels[index] = (byte)(pixels[index] * tint.B / 255);
                pixels[index + 1] = (byte)(pixels[index + 1] * tint.G / 255);
                pixels[index + 2] = (byte)(pixels[index + 2] * tint.R / 255);
                pixels[index + 3] = (byte)Math.Max(0, Math.Min(255, pixels[index + 3] * tint.A / 255f * opacity));
            }
            using (var source = new Bitmap(texture.Width, texture.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                var bits = source.LockBits(new Rectangle(0, 0, source.Width, source.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, source.PixelFormat);
                try
                {
                    System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length);
                }
                finally
                {
                    source.UnlockBits(bits);
                }
                float scale = Math.Min((float)ThumbnailSize / source.Width, (float)ThumbnailSize / source.Height);
                int width = Math.Max(1, (int)(source.Width * scale));
                int height = Math.Max(1, (int)(source.Height * scale));
                graphics.DrawImage(source, (ThumbnailSize - width) / 2, (ThumbnailSize - height) / 2, width, height);
            }
        }

        private void QueueSplitterRestore()
        {
            if (this.splitterRestoreQueued || !this.IsHandleCreated || this.IsDisposed || this.Disposing)
            {
                return;
            }

            this.splitterRestoreQueued = true;
            this.BeginInvoke(new Action(() =>
            {
                this.splitterRestoreQueued = false;
                if (!this.IsDisposed && !this.Disposing)
                {
                    this.RestoreSplitterPosition();
                }
            }));
        }

        private void RestoreSplitterPosition()
        {
            if (this.restoringSplitter || this.movingSplitter || !this.split.Visible)
            {
                return;
            }
            int maximum = this.split.ClientSize.Height - this.split.SplitterWidth - this.split.Panel2MinSize;
            if (maximum < this.split.Panel1MinSize)
            {
                return;
            }
            int position = Math.Min(maximum, this.splitterPosition);
            if (this.split.SplitterDistance == position)
            {
                return;
            }
            this.restoringSplitter = true;
            try
            {
                this.split.SplitterDistance = position;
            }
            finally
            {
                this.restoringSplitter = false;
            }
        }

        public void SetPinButtonStyle(bool pinned)
        {
            this.pinButton.Text = string.Empty;
            this.pinButton.Checked = pinned;
            this.pinButton.Image = pinned ? this.pinnedIcon : this.detachedIcon;
            this.pinToolTip.SetToolTip(this.pinButton, pinned ? "패널 분리" : "패널 고정");
        }

        private static Bitmap CreatePinIcon(bool pinned)
        {
            var image = new Bitmap(12, 12);
            using (var graphics = Graphics.FromImage(image))
            using (var pen = new Pen(SystemColors.ControlText, 1.25f))
            using (var brush = new SolidBrush(pinned ? Color.RoyalBlue : SystemColors.ControlDark))
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.ScaleTransform(0.75f, 0.75f);
                graphics.TranslateTransform(7.5f, 7.5f);
                if (!pinned)
                {
                    graphics.RotateTransform(35);
                }
                var head = new[] { new Point(-3, -5), new Point(3, -5), new Point(2, 0), new Point(4, 3), new Point(-4, 3), new Point(-2, 0) };
                graphics.FillPolygon(brush, head);
                graphics.DrawPolygon(pen, head);
                graphics.DrawLine(pen, 0, 3, 0, 7);
            }
            return image;
        }

        private sealed class OverlayToolStrip : ToolStrip
        {
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);

                const int WM_MOUSEACTIVATE = 0x0021;
                const int MA_ACTIVATEANDEAT = 2;
                const int MA_ACTIVATE = 1;

                if (m.Msg == WM_MOUSEACTIVATE && m.Result == new IntPtr(MA_ACTIVATEANDEAT))
                {
                    m.Result = new IntPtr(MA_ACTIVATE);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.preview.OverlayLayersChanged -= this.OnLayersChanged;
                this.pinToolTip.Dispose();
                this.pinButton.Image = null;
                this.pinnedIcon.Dispose();
                this.detachedIcon.Dispose();
                foreach (var image in this.thumbnailImages.Values)
                {
                    image.Dispose();
                }
                this.thumbnailImages.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
