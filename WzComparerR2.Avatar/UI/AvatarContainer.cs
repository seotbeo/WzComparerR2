using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace WzComparerR2.Avatar.UI
{
    public partial class AvatarContainer : Control
    {
        public AvatarContainer()
        {
            InitializeComponent();
            SetStyle(ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true); // 禁止擦除背景.  
            SetStyle(ControlStyles.DoubleBuffer, true); // 双缓冲  
            bmpCache = new Dictionary<string, BitmapOrigin[]>();
            this.BmpScale = 1;
        }

        /// <summary>
        /// 获取或设置纸娃娃的绘图原点。
        /// </summary>
        public Point Origin { get; set; }
        public bool ShowMosaic { get; private set; } = true;

        //绘图相关
        Dictionary<string, BitmapOrigin[]> bmpCache;
        string currentKey;
        int BmpScale;
        Bitmap bg;
        BitmapOrigin previewBackground;

        //事件相关
        bool isDragging;
        Point lastPressingPoint;

        public void SetMosaicBackground(bool enabled)
        {
            this.ShowMosaic = enabled;
            this.Invalidate();
        }

        public void SetColorBackground(Color color)
        {
            this.BackColor = color;
            this.bg?.Dispose();
            this.bg = null;
            this.Invalidate();
        }

        public void SetPreviewBackground(BitmapOrigin background)
        {
            ClearPreviewBackground();
            this.previewBackground = background;
            this.Invalidate();
        }

        private void ClearPreviewBackground()
        {
            this.previewBackground.Bitmap?.Dispose();
            this.previewBackground = new BitmapOrigin();
        }

        public void ClearAllCache()
        {
            foreach (var cache in bmpCache.Values)
            {
                foreach (var bmpOrigin in cache)
                {
                    var bmp = bmpOrigin.Bitmap;
                    if (bmp != null)
                    {
                        bmp.Dispose();
                    }
                }
            }
            this.bmpCache.Clear();
        }

        public void AddCache(string key, BitmapOrigin[] layers)
        {
            this.bmpCache[key] = layers;
        }

        public bool HasCache(string key)
        {
            return this.bmpCache.ContainsKey(key);
        }

        public void SetKey(string key)
        {
            this.currentKey = key;
            this.Invalidate();
        }

        public void ChangeScale()
        {
            this.BmpScale = this.BmpScale % 3 + 1;
            this.Invalidate();
        }

        public void ResetOrigin()
        {
            this.Origin = new Point(this.Width / 2, this.Height / 2 + 40);
        }

        protected override void OnPaint(PaintEventArgs pe)
        {
            Graphics g = pe.Graphics;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            DrawBackgrnd(g);

            BitmapOrigin[] layers;
            if (currentKey != null && this.bmpCache.TryGetValue(currentKey, out layers) && layers != null)
            {
                foreach(var bmp in layers)
                {
                    if (bmp.Bitmap != null)
                    {
                        Point point = new Point(this.Origin.X - bmp.Origin.X * this.BmpScale, this.Origin.Y - bmp.Origin.Y * this.BmpScale);
                        Rectangle rect = new Rectangle(point.X, point.Y, (bmp.Bitmap.Width * this.BmpScale), (int)(bmp.Bitmap.Height * this.BmpScale));
                        g.DrawImage(bmp.Bitmap, rect);
                    }
                }
               
            }

            base.OnPaint(pe);
        }

        private void DrawBackgrnd(Graphics g)
        {
            g.Clear(this.BackColor);
            if (this.ShowMosaic)
            {
                if (bg == null)
                {
                    bg = new Bitmap(16, 16, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    Color mosaicColor = this.BackColor.GetBrightness() >= 0.5f
                        ? Color.FromArgb(this.BackColor.R * 211 / 255, this.BackColor.G * 211 / 255, this.BackColor.B * 211 / 255)
                        : Color.FromArgb(this.BackColor.R + (255 - this.BackColor.R) * 44 / 255, this.BackColor.G + (255 - this.BackColor.G) * 44 / 255, this.BackColor.B + (255 - this.BackColor.B) * 44 / 255);
                    using (Graphics g1 = Graphics.FromImage(bg))
                    using (SolidBrush brush = new SolidBrush(mosaicColor))
                    {
                        g1.FillRectangle(brush, bg.Width / 2, 0, bg.Width / 2, bg.Height / 2);
                        g1.FillRectangle(brush, 0, bg.Height / 2, bg.Width / 2, bg.Height / 2);
                    }
                }
                using (TextureBrush brush = new TextureBrush(bg, WrapMode.Tile))
                {
                    g.FillRectangle(brush, new Rectangle(Point.Empty, this.Size));
                }
            }

            if (this.previewBackground.Bitmap != null)
            {
                Point point = new Point(this.Origin.X - this.previewBackground.Origin.X, this.Origin.Y - this.previewBackground.Origin.Y);
                Size size = this.previewBackground.Bitmap.Size;
                g.DrawImage(this.previewBackground.Bitmap, new Rectangle(point, size));
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if ((e.Button & System.Windows.Forms.MouseButtons.Left) == System.Windows.Forms.MouseButtons.Left)
            {
                isDragging = true;
                lastPressingPoint = e.Location;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (isDragging)
            {
                int dx = e.X - lastPressingPoint.X;
                int dy = e.Y - lastPressingPoint.Y;
                this.Origin = new Point(Origin.X + dx, Origin.Y + dy);
                this.lastPressingPoint = new Point(e.X, e.Y);
                this.Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if ((e.Button & System.Windows.Forms.MouseButtons.Left) == System.Windows.Forms.MouseButtons.Left)
            {
                isDragging = false;
            }
            base.OnMouseUp(e);
        }
    }
}
