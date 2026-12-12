using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using WzComparerR2.Controls;

namespace WzComparerR2.Animation
{
    public class StateMachineAnimator
    {
        public StateMachineAnimator(IDictionary<string, RepeatableFrameAnimationData> data)
            : this(new FrameStateMachineData(data))
        {
        }

        public StateMachineAnimator(ISpineAnimationData data)
            : this(data, null, null)
        {
        }

        public StateMachineAnimator(ISpineAnimationData data, IDictionary<string, string> animations, IDictionary<string, int> durations, IDictionary<string, List<BodyRectFrame>> bodyRects = null)
            : this(new SpineStateMachineData(data, animations, durations, bodyRects))
        {
        }

        private StateMachineAnimator(IStateMachineAnimationData data)
        {
            this.Data = data;
            this.Data.AnimationEnd += Data_AnimationEnd;
        }

        public IStateMachineAnimationData Data { get; private set; }
        public IStateMachineAnimationData EffectData { get; private set; }

        public event EventHandler<AnimationEndEventArgs> AnimationEnd;
        public event EventHandler<AnimationEndEventArgs> EffectAnimationEnd;
        public Point CurrentLT
        {
            get { return this.Data.CurrentLT; }
        }
        public Point CurrentRB
        {
            get { return this.Data.CurrentRB; }
        }


        public Rectangle CurrentRenderBounds
        {
            get
            {
                if (this.Data is SpineStateMachineData spineData)
                {
                    return spineData.RenderBounds;
                }
                return this.Data.GetMesh() is Frame frame ? frame.Rectangle : Rectangle.Empty;
            }
        }

        public class BodyRectFrame
        {
            public BodyRectFrame(int time, bool active, bool curve, Rectangle bounds)
            {
                this.Time = time;
                this.Active = active;
                this.Curve = curve;
                this.Bounds = bounds;
            }

            public int Time { get; }
            public bool Active { get; }
            public bool Curve { get; }
            public Rectangle Bounds { get; }
        }

        public void SetEffectData(Dictionary<string, RepeatableFrameAnimationData> data)
        {
            this.SetEffectData(new FrameStateMachineData(data));
        }

        public void SetEffectData(IStateMachineAnimationData data)
        {
            this.EffectData = data;
            this.EffectData.AnimationEnd += Data_EffectAnimationEnd;
        }

        public void SetAnimation(string aniName)
        {
            int idx = this.Data.States.IndexOf(aniName);
            this.Data.SelectedStateIndex = idx;
        }

        public void SetEffectAnimation(string aniName)
        {
            if (this.EffectData == null)
                return;
            int idx = this.EffectData.States.IndexOf(aniName);
            this.EffectData.SelectedStateIndex = idx;
        }

        public string GetCurrent()
        {
            return this.Data.SelectedState;
        }

        public string GetCurrentEffect()
        {
            return this.EffectData?.SelectedState ?? "invisible";
        }

        public void Update(TimeSpan elapsedTime)
        {
            this.Data.Update(elapsedTime);
            this.EffectData?.Update(elapsedTime);
        }

        protected virtual void OnAnimationEnd(AnimationEndEventArgs e)
        {
            this.AnimationEnd?.Invoke(this, e);

            if (!e.IsHandled)
            {
                if (e.CurrentState != e.NextState)
                {
                    this.SetAnimation(e.NextState);
                }
            }
        }
        
        protected virtual void OnEffectAnimationEnd(AnimationEndEventArgs e)
        {
            this.EffectAnimationEnd?.Invoke(this, e);

            if (!e.IsHandled)
            {
                if (e.CurrentState != e.NextState)
                {
                    this.SetEffectAnimation(e.NextState);
                }
            }
        }

        private void Data_AnimationEnd(object sender, EventArgs e)
        {
            string state = GetCurrent();
            var ev = new AnimationEndEventArgs(state);
            ev.NextState = state;
            this.OnAnimationEnd(ev);
        }

        private void Data_EffectAnimationEnd(object sender, EventArgs e)
        {
            string state = GetCurrentEffect();
            var ev = new AnimationEndEventArgs(state);
            ev.NextState = state;
            this.OnEffectAnimationEnd(ev);
        }

        public class AnimationEndEventArgs : EventArgs
        {
            public AnimationEndEventArgs(string currentState)
            {
                this.CurrentState = currentState;
            }

            public bool IsHandled { get; set; }
            public string CurrentState { get; }
            public string NextState { get; set; }
        }

        /// <summary>
        /// 用于帧动画的状态机数据。
        /// </summary>
        private class FrameStateMachineData : IStateMachineAnimationData
        {
            public FrameStateMachineData(IDictionary<string, RepeatableFrameAnimationData> data)
            {
                this.data = new Dictionary<string, RepeatableFrameAnimationData>(data);
                this.States = new ReadOnlyCollection<string>(new List<string>(this.data.Keys));
                this.SelectedStateIndex = -1;
            }

            private IDictionary<string, RepeatableFrameAnimationData> data;
            private int selectedIndex;
            private RepeatableFrameAnimator selectedData;

            public ReadOnlyCollection<string> States { get; private set; }

            public int SelectedStateIndex
            {
                get { return this.selectedIndex; }
                set
                {
                    if (value < 0 || value >= this.States.Count)
                    {
                        this.selectedIndex = -1;
                        this.selectedData = null;
                    }
                    else
                    {
                        this.selectedIndex = value;
                        this.selectedData = new RepeatableFrameAnimator(this.data[SelectedState]);
                    }
                }
            }

            public string SelectedState
            {
                get { return this.selectedIndex < 0 ? null : this.States[selectedIndex]; }
            }

            public Point CurrentLT
            {
                get { return this.selectedData?.CurrentFrame?.LT ?? Point.Zero; }
            }

            public Point CurrentRB
            {
                get { return this.selectedData?.CurrentFrame?.RB ?? Point.Zero; }
            }

            public event EventHandler AnimationEnd;

            protected virtual void OnAnimationEnd(EventArgs e)
            {
                this.AnimationEnd?.Invoke(this, e);
            }

            public void Update(TimeSpan elapsedTime)
            {
                if (this.selectedData == null)
                    return;
                if (this.selectedData.CurrentTime + elapsedTime.TotalMilliseconds >= selectedData.Length)
                {
                    this.selectedData.Update(elapsedTime);
                    //this.Update(TimeSpan.FromMilliseconds(selectedData.Length - selectedData.CurrentTime));
                    OnAnimationEnd(EventArgs.Empty);
                }
                else
                {
                    this.selectedData.Update(elapsedTime);
                }
            }

            public object GetMesh()
            {
                return this.selectedData?.CurrentFrame;
            }
        }

        /// <summary>
        /// 用于骨骼动画的状态机数据。
        /// </summary>
        private class SpineStateMachineData : IStateMachineAnimationData
        {
            public SpineStateMachineData(ISpineAnimationData data, IDictionary<string, string> animations, IDictionary<string, int> durations, IDictionary<string, List<BodyRectFrame>> bodyRects)
            {
                this.animator = data.CreateAnimator();
                this.animationItem = (AnimationItem)this.animator;
                this.animations = animations == null
                    ? this.animator.Animations.ToDictionary(name => name, name => name)
                    : animations.Where(pair => this.animator.Animations.Contains(pair.Value)).ToDictionary(pair => pair.Key, pair => pair.Value);
                this.durations = durations == null ? new() : new Dictionary<string, int>(durations);
                this.bodyRects = bodyRects == null ? new() : bodyRects.ToDictionary(pair => pair.Key, pair => pair.Value.OrderBy(frame => frame.Time).ToList());
                this.States = new ReadOnlyCollection<string>(this.animations.Keys.ToList());
                if (string.IsNullOrEmpty(this.animator.SelectedSkin))
                {
                    var skin = this.animator.Skins.FirstOrDefault(name => !string.IsNullOrEmpty(name));
                    if (skin != null)
                    {
                        this.animator.SelectedSkin = skin;
                    }
                }
                this.SelectedStateIndex = -1;
            }

            private readonly ISpineAnimator animator;
            private readonly AnimationItem animationItem;
            private readonly IDictionary<string, string> animations;
            private readonly IDictionary<string, int> durations;
            private readonly IDictionary<string, List<BodyRectFrame>> bodyRects;
            private int selectedIndex;
            private double currentTime;
            private Rectangle bounds;

            public Rectangle RenderBounds { get; private set; }

            public string SelectedState
            {
                get { return this.selectedIndex < 0 ? null : this.States[this.selectedIndex]; }
            }

            public int SelectedStateIndex
            {
                get { return this.selectedIndex; }
                set
                {
                    this.selectedIndex = value >= 0 && value < this.States.Count ? value : -1;
                    this.currentTime = 0;
                    this.animator.SelectedAnimationName = this.SelectedState == null ? null : this.animations[this.SelectedState];
                    this.UpdateBounds();
                }
            }

            public Point CurrentLT
            {
                get { return this.bounds.Location; }
            }

            public Point CurrentRB
            {
                get { return new Point(this.bounds.Right, this.bounds.Bottom); }
            }

            public ReadOnlyCollection<string> States { get; private set; }

            public event EventHandler AnimationEnd;

            public object GetMesh()
            {
                return this.SelectedState == null ? null : this.animator.Skeleton;
            }

            private void UpdateBounds(double? time = null)
            {
                this.RenderBounds = this.SelectedState == null ? Rectangle.Empty : this.animationItem.Measure();
                if (this.SelectedState == null || !this.bodyRects.TryGetValue(this.SelectedState, out var frames))
                {
                    return;
                }

                var frame = frames.LastOrDefault(item => item.Time <= (time ?? this.currentTime));
                if (frame != null)
                {
                    this.bounds = frame.Active ? frame.Bounds : Rectangle.Empty;
                }
            }

            public void Update(TimeSpan deltaTime)
            {
                if (this.SelectedState == null)
                {
                    return;
                }

                int length = this.durations.TryGetValue(this.SelectedState, out var duration) && duration > 0 ? duration : this.animationItem.Length;
                this.currentTime += deltaTime.TotalMilliseconds;
                length = Math.Max(1, length);
                bool ended = this.currentTime >= length;
                if (ended)
                {
                    this.UpdateBounds(length);
                    this.currentTime %= length;
                    this.animationItem.Reset();
                    this.animationItem.Update(TimeSpan.FromMilliseconds(this.currentTime));
                }
                else
                {
                    this.animationItem.Update(deltaTime);
                }
                if (ended)
                {
                    this.AnimationEnd?.Invoke(this, EventArgs.Empty);
                }
                this.UpdateBounds();
            }
        }
    }
}
