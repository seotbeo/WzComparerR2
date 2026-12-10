using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using WzComparerR2.Controls;

namespace WzComparerR2
{
    internal sealed class OverlayLayerListControl : ScrollableControl
    {
        public OverlayLayerListControl(IDictionary<Guid, Bitmap> thumbnails)
        {
            this.thumbnails = thumbnails;
            this.AutoScroll = true;
            this.Dock = DockStyle.Fill;
            this.BackColor = SystemColors.Window;
            this.ForeColor = SystemColors.WindowText;
            this.TabStop = true;
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.UserPaint | ControlStyles.Selectable, true);
        }

        internal const int ThumbnailSize = 48;

        private OverlayAnimator[] layers = new OverlayAnimator[0];
        private readonly IDictionary<Guid, Bitmap> thumbnails;
        private readonly ToolTip tooltip = new ToolTip();
        private OverlayAnimator selectedLayer;
        private bool isClampingScroll;

        public event EventHandler SelectionChanged;
        public event EventHandler LayerVisibilityChanged;
        public event EventHandler DeleteRequested;

        public OverlayAnimator SelectedLayer => this.selectedLayer;

        private int RowHeight => Math.Max(ThumbnailSize + 16, this.Font.Height * 3 + 12);

        public void SetLayers(OverlayAnimator[] layers, OverlayAnimator selectedLayer)
        {
            int offset = -this.AutoScrollPosition.Y;
            this.layers = layers;
            this.selectedLayer = selectedLayer;
            this.AutoScrollMinSize = new Size(0, layers.Length * this.RowHeight);
            this.AutoScrollPosition = new Point(0, offset);
            this.ClampScroll();
            this.Invalidate();
        }

        private void ToggleSelectedVisibility()
        {
            this.selectedLayer.IsVisible = !this.selectedLayer.IsVisible;
            this.LayerVisibilityChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            for (int index = 0; index < this.layers.Length; index++)
            {
                var row = new Rectangle(0, index * this.RowHeight + this.AutoScrollPosition.Y, this.ClientSize.Width, this.RowHeight);
                if (!row.IntersectsWith(e.ClipRectangle))
                {
                    continue;
                }

                var layer = this.layers[index];
                if (this.thumbnails.TryGetValue(layer.Id, out Bitmap image))
                {
                    e.Graphics.DrawImageUnscaled(image, row.Left + 5, row.Top + (row.Height - image.Height) / 2);
                }

                Rectangle toggleRect = this.VisibleToggleBounds(row);
                int left = row.Left + ThumbnailSize + 10;
                int width = Math.Max(0, toggleRect.Left - left - 4);
                int lineHeight = this.Font.Height;
                int top = row.Top + (row.Height - lineHeight * 3) / 2;

                string type = layer.IsHitbox ? "범위" : layer.IsSpine ? "Spine" : "Frame";
                int start = Math.Max(0, layer.Options.AniOffset);
                string[] lines = { layer.Name,
                    layer.SourcePath.Replace(Environment.NewLine, " + "),
                    $"[{type} {start}→{start + layer.Length} ({layer.Length}) ms]" };
                Color color = layer.IsVisible ? this.ForeColor : SystemColors.GrayText;
                for (int line = 0; line < lines.Length; line++)
                {
                    TextRenderer.DrawText(e.Graphics, lines[line], this.Font, new Rectangle(left, top + line * lineHeight, width, lineHeight), color,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | (line == 1 ? TextFormatFlags.PathEllipsis : TextFormatFlags.EndEllipsis));
                }

                ButtonRenderer.DrawButton(e.Graphics, toggleRect, layer.IsVisible ? PushButtonState.Pressed : PushButtonState.Normal);
                DrawVisibilityIcon(e.Graphics, toggleRect, layer.IsVisible);

                // 선택 레이어 강조 표시
                if (layer == this.selectedLayer)
                {
                    using (var border = new Pen(Color.DeepSkyBlue, 3) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                    {
                        e.Graphics.DrawRectangle(border, row.Left, row.Top, Math.Max(0, row.Width - 1), row.Height - 1);
                    }
                }
            }
        }

        private Rectangle VisibleToggleBounds(Rectangle row) => new Rectangle(Math.Max(row.Left + 4, row.Right - 43), row.Top + (row.Height - 22) / 2, 36, 22);

        private static void DrawVisibilityIcon(Graphics graphics, Rectangle bounds, bool visible)
        {
            var state = graphics.Save();
            try
            {
                graphics.TranslateTransform(bounds.Left + (bounds.Width - 20) / 2f, bounds.Top + (bounds.Height - 20) / 2f);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var pen = new Pen(visible ? Color.RoyalBlue : SystemColors.GrayText, 1.8f))
                {
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    graphics.DrawEllipse(pen, 5, 5, 8, 8);
                    if (!visible)
                    {
                        graphics.DrawLine(pen, 4, 4, 14, 14);
                    }
                }
            }
            finally
            {
                graphics.Restore(state);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            this.Focus();
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            int index = (e.Y - this.AutoScrollPosition.Y) / this.RowHeight;
            if (index < 0 || index >= this.layers.Length)
            {
                return;
            }

            this.selectedLayer = this.layers[index];
            this.SelectionChanged?.Invoke(this, EventArgs.Empty);
            var row = new Rectangle(0, index * this.RowHeight + this.AutoScrollPosition.Y, this.ClientSize.Width, this.RowHeight);
            if (this.VisibleToggleBounds(row).Contains(e.Location))
            {
                this.ToggleSelectedVisibility();
            }
            this.Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = (e.Y - this.AutoScrollPosition.Y) / this.RowHeight;
            string text = string.Empty;
            if (index >= 0 && index < this.layers.Length)
            {
                var layer = this.layers[index];
                text = string.IsNullOrEmpty(layer.SourcePath) ? layer.Name : layer.Name + Environment.NewLine + layer.SourcePath;
            }
            if (this.tooltip.GetToolTip(this) != text)
            {
                this.tooltip.SetToolTip(this, text);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Home || keyData == Keys.End || keyData == Keys.Delete || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData == Keys.Delete)
            {
                if (this.selectedLayer != null)
                {
                    this.DeleteRequested?.Invoke(this, EventArgs.Empty);
                }
                e.Handled = true;
                e.SuppressKeyPress = true;
                base.OnKeyDown(e);
                return;
            }

            int index = Array.IndexOf(this.layers, this.selectedLayer);
            int target = e.KeyCode == Keys.Up ? index - 1
                : e.KeyCode == Keys.Down ? index + 1
                : e.KeyCode == Keys.Home ? 0
                : e.KeyCode == Keys.End ? this.layers.Length - 1
                : index;
            if (e.KeyCode == Keys.Space && this.selectedLayer != null)
            {
                this.ToggleSelectedVisibility();
                this.Invalidate();
                e.Handled = true;
            }
            else if (target >= 0 && target < this.layers.Length && target != index)
            {
                this.selectedLayer = this.layers[target];
                this.SelectionChanged?.Invoke(this, EventArgs.Empty);
                int offset = -this.AutoScrollPosition.Y;
                int top = target * this.RowHeight;
                if (top < offset || top + this.RowHeight > offset + this.ClientSize.Height)
                {
                    this.AutoScrollPosition = new Point(0, top < offset ? top : top + this.RowHeight - this.ClientSize.Height);
                }
                this.ClampScroll();
                this.Invalidate();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            this.ClampScroll();
            this.Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            this.ClampScroll();
            this.Invalidate();
        }

        private void ClampScroll()
        {
            if (this.isClampingScroll)
            {
                return;
            }
            int maximum = Math.Max(0, this.layers.Length * this.RowHeight - this.ClientSize.Height);
            if (-this.AutoScrollPosition.Y > maximum)
            {
                this.isClampingScroll = true;
                this.AutoScrollPosition = new Point(0, maximum);
                this.isClampingScroll = false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.tooltip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
