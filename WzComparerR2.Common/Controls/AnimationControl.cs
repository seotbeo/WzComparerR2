using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using WzComparerR2.Animation;
using WzComparerR2.Rendering;

namespace WzComparerR2.Controls
{
    public partial class AnimationControl : GraphicsDeviceControl
    {
        public AnimationControl()
        {
            InitializeComponent();
            this.MouseDown += AnimationControl_MouseDown;
            this.MouseUp += AnimationControl_MouseUp;
            this.MouseMove += AnimationControl_MouseMove;
            this.MouseWheel += AnimationControl_MouseWheel;

            this.Items = new List<AnimationItem>();
            this.ItemTimes = new List<Tuple<int, int>>();
            this.MouseDragEnabled = true;
            this.GlobalScale = 1f;

            this.timer = new Timer();
            timer.Interval = 30;
            timer.Tick += Timer_Tick;
            timer.Enabled = true;
            this.sw = Stopwatch.StartNew();
        }

        public List<AnimationItem> Items { get; private set; }
        public List<Tuple<int, int>> ItemTimes { get; private set; }
        public bool MouseDragEnabled { get; set; }
        public bool MouseDragSaveEnabled { get; set; }
        public bool ShowPositionGridOnDrag { get; set; }
        public bool ShowOverlayAni { get; set; } = false;
        public event EventHandler OverlayTransformChanged;

        public float GlobalScale
        {
            get { return this.globalScale; }
            set { this.globalScale = MathHelper.Clamp(value, 0.1f, 10f); }
        }

        public bool IsPlaying
        {
            get { return this.timer.Enabled; }
            set
            {
                if (value)
                {
                    this.lastUpdateTime = TimeSpan.Zero;
                    this.sw.Restart();
                }
                this.timer.Enabled = value;
            }
        }

        public bool IsPaused
        {
            get { return this.paused; }
        }

        public int FrameInterval
        {
            get { return this.timer.Interval; }
            set { this.timer.Interval = value; }
        }

        public int MaxLength
        {
            get { return this.maxLength; }
            set { this.maxLength = value; }
        }

        public int CurrentTime
        {
            get { return (int)(this.lastUpdateTime + this.timeOffset).TotalMilliseconds; }
        }

        private float globalScale;
        private Timer timer;
        private Stopwatch sw;
        private TimeSpan lastUpdateTime;
        private TimeSpan timeOffset;
        private bool paused;
        private int maxLength;

        private SpriteBatchEx sprite;
        private AnimationGraphics graphics;

        //拖拽相关
        private MouseDragContext mouseDragContext;

        //离屏绘制相关

        protected override void Initialize()
        {
            sprite = new SpriteBatchEx(this.GraphicsDevice);
            graphics = new AnimationGraphics(this.GraphicsDevice, sprite);
        }

        protected virtual void Update(TimeSpan elapsed)
        {
            /*
            foreach (var animation in this.Items)
            {
                if (animation != null)
                {
                    animation.Update(elapsed);
                }
            }
            */
            var curTime = (int)(this.lastUpdateTime + this.timeOffset).TotalMilliseconds;
            if (curTime >= maxLength)
            {
                ResetTimer();
                ResetAll();
            }
            else
            {
                var playingItems = GetPlayingAni(curTime);
                foreach (var animation in playingItems)
                {
                    if (animation.Item1 != null)
                    {
                        if (animation.Item1 is OverlayAnimator layer)
                        {
                            layer.Seek(curTime - this.ItemTimes[animation.Item2].Item1);
                        }
                        else
                        {
                            animation.Item1.Update(elapsed);
                        }
                    }
                }
            }
        }

        public virtual void DrawBackground()
        {
            this.GraphicsDevice.Clear(this.BackColor.ToXnaColor());
        }

        protected override void Draw()
        {
            //绘制场景
            Matrix mtViewport = Matrix.CreateTranslation(this.Padding.Left, this.Padding.Top, 0);
            Matrix mtAnimation = Matrix.CreateScale(GlobalScale, GlobalScale, 1) * mtViewport;

            var curTime = (int)(this.lastUpdateTime + this.timeOffset).TotalMilliseconds;
            var playingItems = GetPlayingAni(curTime);
            graphics.DrawLayers(playingItems.Where(animation => animation != null).Select(animation => animation.Item1), mtAnimation, this.DrawBackground, positionInScreenSpace: true);

            //绘制辅助内容
            if (ShowPositionGridOnDrag && this.mouseDragContext.IsDragging && this.mouseDragContext.DraggingItem != null)
            {
                var pos = this.mouseDragContext.DraggingItem.Position;
                this.sprite.Begin(transformMatrix: mtViewport);
                this.sprite.DrawLine(new Point(0, pos.Y), new Point(this.Width, pos.Y), 1, Color.Indigo);
                this.sprite.DrawLine(new Point(pos.X, 0), new Point(pos.X, this.Height), 1, Color.Indigo);
                this.sprite.End();
            }
        }

        public virtual AnimationItem GetItemAt(int x, int y)
        {
            for(int i = this.Items.Count - 1; i >= 0; i--)
            {
                var item = this.Items[i];
                var bound = item.Measure();
                var rect = new Rectangle(
                    (int)Math.Round(item.Position.X + bound.X* this.GlobalScale),
                    (int)Math.Round(item.Position.Y + bound.Y * this.GlobalScale),
                    (int)Math.Round(bound.Width * this.GlobalScale),
                    (int)Math.Round(bound.Height * this.GlobalScale));
                if (rect.Contains(x, y))
                {
                    return item;
                }
            }
            return null;
        }

        public virtual IEnumerable<AnimationItem> GetItemsAt(int x, int y)
        {
            for (int i = this.Items.Count - 1; i >= 0; i--)
            {
                var item = this.Items[i];
                var bound = item.Measure();
                var rect = new Rectangle(
                    (int)Math.Round(item.Position.X + bound.X * this.GlobalScale),
                    (int)Math.Round(item.Position.Y + bound.Y * this.GlobalScale),
                    (int)Math.Round(bound.Width * this.GlobalScale),
                    (int)Math.Round(bound.Height * this.GlobalScale));
                if (rect.Contains(x, y))
                {
                    yield return item;
                }
            }
            yield return null;
        }

        public void ResetTimer()
        {
            this.timeOffset = TimeSpan.Zero;
            this.lastUpdateTime = TimeSpan.Zero;
            if (this.IsPaused) this.sw.Reset();
            else this.sw.Restart();
        }

        public void ResetAll()
        {
            foreach (var aniItem in this.Items)
            {
                aniItem.Reset();
            }
        }

        public void UpdateMaxLength()
        {
            this.MaxLength = this.ItemTimes.Select(item => item.Item2).DefaultIfEmpty(0).Max();
        }

        private IEnumerable<Tuple<AnimationItem, int>> GetPlayingAni(int curTime)
        {
            for (int i = 0; i < this.Items.Count; i++)
            {
                if (this.MaxLength == 0 || (curTime >= this.ItemTimes[i].Item1 && curTime < this.ItemTimes[i].Item2))
                {
                    yield return new Tuple<AnimationItem, int>(this.Items[i], i);
                }
            }
        }

        public void ReleaseOverlayMaskingResources()
        {
            this.graphics?.ReleaseMaskingResources();
        }

        public void ClearItemList()
        {
            this.ReleaseOverlayMaskingResources();
            this.Items.Clear();
            this.ItemTimes.Clear();
            UpdateMaxLength();
            ResetTimer();
        }

        public void RemoveTopItem()
        {
            this.Items.RemoveAt(this.Items.Count - 1);
            this.ItemTimes.RemoveAt(this.ItemTimes.Count - 1);
            UpdateMaxLength();
        }

        public void AddItem(AnimationItem item, int start = 0, int end = 0)
        {
            this.Items.Add(item);
            int length = item is ISpineAnimator spine && spine.RepeatInterval > 0 ? spine.RepeatInterval : Math.Max(item.Length, end);
            this.ItemTimes.Add(new Tuple<int, int>(start, length + start));
            UpdateMaxLength();
            ResetTimer();
            ResetAll();
        }

        protected void Pause()
        {
            this.sw.Stop();
            this.timer.Enabled = false;
            this.paused = true;
        }

        protected void Resume()
        {
            this.sw.Start();
            this.timer.Enabled = true;
            this.paused = false;
        }

        public void SeekTime(int timeMs)
        {
            if (this.MaxLength <= 0 || this.Items.Count == 0)
            {
                return;
            }

            int target = Math.Max(0, Math.Min((this.MaxLength - 10) / 10 * 10, timeMs));
            this.ResetTimer();
            this.timeOffset = TimeSpan.FromMilliseconds(target);
            for (int i = 0; i < this.Items.Count; i++)
            {
                var item = this.Items[i];
                int localTime = Math.Max(0, target - this.ItemTimes[i].Item1);
                if (item is OverlayAnimator layer)
                {
                    layer.Seek(localTime);
                }
                else if (item != null)
                {
                    item.Reset();
                    if (target >= this.ItemTimes[i].Item1 && target < this.ItemTimes[i].Item2)
                    {
                        item.Update(TimeSpan.FromMilliseconds(localTime));
                    }
                }
            }
            this.Invalidate();
        }

        protected void UpdateTimeOffset(int ms)
        {
            if (!this.IsPaused || !this.Visible)
            {
                return;
            }

            var round = (10 - this.CurrentTime % 10) % 10;
            var offset = TimeSpan.FromMilliseconds(ms + round) + this.lastUpdateTime + this.timeOffset;

            offset = TimeSpan.FromMilliseconds(Math.Max(0, Math.Min((this.MaxLength - 10) / 10 * 10, offset.TotalMilliseconds)));
            this.ResetTimer();
            this.ResetAll();
            this.timeOffset = offset;

            this.Update(offset);
            this.Invalidate();
        }

        #region EVENTS
        protected virtual void OnItemDragSave(AnimationItemEventArgs e)
        {

        }


        private void AnimationControl_MouseDown(object sender, MouseEventArgs e)
        {
            this.Focus();
            bool layerMove = this.ShowOverlayAni && e.Button == MouseButtons.Right;
            if (this.MouseDragEnabled && (e.Button == MouseButtons.Left || layerMove))
            {
                var items = (this.ShowOverlayAni && !layerMove ? this.Items : this.GetItemsAt(e.X, e.Y)).Where(item => item != null).ToArray();
                this.mouseDragContext.IsDragging = items.Length > 0;
                this.mouseDragContext.Button = e.Button;
                this.mouseDragContext.LayerMove = layerMove;
                this.mouseDragContext.MouseDownPoint = new Point(e.X, e.Y);
                this.mouseDragContext.DraggingItem = items.FirstOrDefault();
                this.mouseDragContext.DraggingItems = items;
                this.mouseDragContext.StartPositions = items.ToDictionary(item => item,
                    item => layerMove && item is OverlayAnimator layer ? new Point(layer.Options.PosX, layer.Options.PosY) : item.Position);
                this.Capture = this.mouseDragContext.IsDragging;
            }
            if ((Control.ModifierKeys & Keys.Control) != 0 && e.Button == MouseButtons.Middle)
            {
                this.GlobalScale = 1f;
            }
            if (this.IsPaused && this.Visible)
            {
                this.Invalidate();
            }
        }

        private void AnimationControl_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == this.mouseDragContext.Button)
            {
                bool layerMove = this.mouseDragContext.IsDragging && this.mouseDragContext.LayerMove;
                this.mouseDragContext.IsDragging = false;
                this.Capture = false;
                if (layerMove)
                {
                    this.OverlayTransformChanged?.Invoke(this, EventArgs.Empty);
                }
            }
            if (this.IsPaused && this.Visible)
            {
                this.Invalidate();
            }
        }

        private void AnimationControl_MouseMove(object sender, MouseEventArgs e)
        {
            if (!this.MouseDragEnabled || !this.mouseDragContext.IsDragging)
            {
                return;
            }

            foreach (var item in this.mouseDragContext.DraggingItems ?? Enumerable.Empty<AnimationItem>())
            {
                if (item == null || !this.Items.Contains(item))
                {
                    continue;
                }

                Point startPosition = this.mouseDragContext.StartPositions[item];
                if (this.mouseDragContext.LayerMove && item is OverlayAnimator layer)
                {
                    float scale = this.GlobalScale;
                    layer.Options.PosX = Math.Max(-100000, Math.Min(100000, (int)Math.Round((e.X - this.mouseDragContext.MouseDownPoint.X) / scale) + startPosition.X));
                    layer.Options.PosY = Math.Max(-100000, Math.Min(100000, (int)Math.Round((e.Y - this.mouseDragContext.MouseDownPoint.Y) / scale) + startPosition.Y));
                }
                else
                {
                    item.Position = new Point(e.X - this.mouseDragContext.MouseDownPoint.X + startPosition.X, e.Y - this.mouseDragContext.MouseDownPoint.Y + startPosition.Y);
                }

                //处理拖拽保存
                if (!this.mouseDragContext.LayerMove && this.MouseDragSaveEnabled && (Control.ModifierKeys & Keys.Control) != 0)
                {
                    var dragSize = SystemInformation.DragSize;
                    var dragBox = new Rectangle(mouseDragContext.MouseDownPoint, new Point(dragSize.Width, dragSize.Height));
                    if (!dragBox.Contains(new Point(e.X, e.Y)))
                    {
                        var e2 = new AnimationItemEventArgs(item);
                        this.OnItemDragSave(e2);
                        if (e2.Handled)
                        {
                            this.mouseDragContext.IsDragging = false;
                            this.Capture = false;
                        }
                    }
                }
            }
            if (this.IsPaused && this.Visible)
            {
                this.Invalidate();
            }
        }

        private void AnimationControl_MouseWheel(object sender, MouseEventArgs e)
        {
            const int WHEEL_DELTA = 120;
            if ((Control.ModifierKeys & Keys.Control) != 0)
            {
                float wheelTicks = e.Delta / WHEEL_DELTA;
                float oldScale = this.GlobalScale;
                float newScale = oldScale * (1 + 0.1f * wheelTicks);
                if (oldScale.CompareTo(1f) * newScale.CompareTo(1f) == -1) // scaling cross 100%
                {
                    newScale = 1f;
                }
                this.GlobalScale = newScale;
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            var curTime = sw.Elapsed;
            var elapsed = curTime - lastUpdateTime;
            lastUpdateTime = curTime;

            if (this.Visible)
            {
                this.Update(elapsed);
                this.Invalidate();
            }
        }
        #endregion

        private struct MouseDragContext
        {
            public bool IsDragging;
            public Point MouseDownPoint;
            public MouseButtons Button;
            public bool LayerMove;
            public Dictionary<AnimationItem, Point> StartPositions;
            public AnimationItem DraggingItem;
            public IEnumerable<AnimationItem> DraggingItems;
        }
    }
}
