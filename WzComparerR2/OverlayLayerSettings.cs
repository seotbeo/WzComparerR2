using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using WzComparerR2.Animation;
using WzComparerR2.Controls;

namespace WzComparerR2
{
    internal sealed class OverlayLayerSettings : CustomTypeDescriptor
    {
        public OverlayLayerSettings(OverlayAnimator layer)
        {
            this.Layer = layer;
        }

        private OverlayOptions Options => this.Layer.Options;

        [Browsable(false)]
        public OverlayAnimator Layer { get; }

        [Category("레이어"), DisplayName("이름")]
        public string Name
        {
            get => this.Layer.Name;
            set => this.Layer.Name = value ?? string.Empty;
        }

        [Category("레이어"), DisplayName("원본 경로"), ReadOnly(true)]
        public string SourcePath => this.Layer.SourcePath;

        [Category("레이어"), DisplayName("애니메이션"), TypeConverter(typeof(OverlayAnimationNameConverter))]
        public string Animation
        {
            get => this.Layer.Source is ISpineAnimator spine ? spine.SelectedAnimationName ?? string.Empty : (this.Layer.Source as MultiFrameAnimator)?.SelectedAnimationName;
            set
            {
                if (this.Layer.Source is ISpineAnimator spine && (value == string.Empty || spine.Animations.Contains(value)))
                {
                    spine.SelectedAnimationName = value;
                    this.Options.PngDelay = Math.Max(1, this.Layer.Source.Length);
                }
                else if (this.Layer.Source is MultiFrameAnimator multi && multi.Animations.Contains(value))
                {
                    multi.SelectedAnimationName = value;
                    this.Options.AniStartIndex = 0;
                    this.Options.AniEndIndex = -1;
                    this.Options.PngDelay = Math.Max(1, multi.Length);
                }
            }
        }

        [Category("레이어"), DisplayName("스킨"), TypeConverter(typeof(OverlaySkinConverter))]
        public string Skin
        {
            get => (this.Layer.Source as ISpineAnimator)?.SelectedSkin;
            set
            {
                if (this.Layer.Source is ISpineAnimator spine && spine.Skins.Contains(value))
                {
                    spine.SelectedSkin = value;
                }
            }
        }

        [Category("레이어"), DisplayName("마스킹"), TypeConverter(typeof(OverlayMaskingTypeConverter))]
        public string Masking
        {
            get
            {
                switch (this.Options.MaskingType)
                {
                    case OverlayMaskingType.Erase:
                        return "지우기";
                    case OverlayMaskingType.Keep:
                        return "남기기";
                    default:
                        return "없음";
                }
            }
            set
            {
                switch (value)
                {
                    case "지우기":
                        this.Options.MaskingType = OverlayMaskingType.Erase;
                        break;
                    case "남기기":
                        this.Options.MaskingType = OverlayMaskingType.Keep;
                        break;
                    default:
                        this.Options.MaskingType = OverlayMaskingType.None;
                        break;
                }
            }
        }

        [Category("레이어"), DisplayName("외부도 마스킹")]
        public bool MaskOutside
        {
            get => this.Options.MaskOutside;
            set => this.Options.MaskOutside = value;
        }

        [Category("시간"), DisplayName("원본 길이 (ms)"), ReadOnly(true)]
        public int SourceDuration => this.Layer.Source.Length;

        [Category("시간"), DisplayName("시작 시점 (ms)")]
        public int Start
        {
            get => this.Options.AniOffset;
            set
            {
                if (this.Layer.IsHitbox || this.Layer.IsSpine || this.Layer.Frames?.Count == 1)
                {
                    this.Duration = this.End - value;
                }
                this.Options.AniOffset = value;
            }
        }

        [Category("시간"), DisplayName("종료 시점 (ms)")]
        public int End
        {
            get => this.Start + this.Duration;
            set => this.Duration = value - this.Start;
        }

        [Category("시간"), DisplayName("재생 길이 (ms)")]
        public int Duration
        {
            get => this.Options.PngDelay;
            set => this.Options.PngDelay = value;
        }

        [Category("프레임"), DisplayName("시작 프레임")]
        public int FirstFrame
        {
            get => this.Layer.FirstFrame;
            set
            {
                if (value < 0 || value >= (this.Layer.Frames?.Count ?? 0))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "현재 프레임 범위에 맞는 값을 입력하세요.");
                }
                this.Options.AniStartIndex = value;
                if (this.Options.AniEndIndex >= 0 && this.Options.AniEndIndex < value)
                {
                    this.Options.AniEndIndex = value;
                }
            }
        }

        [Category("프레임"), DisplayName("끝 프레임")]
        public int LastFrame
        {
            get => this.Layer.LastFrame;
            set
            {
                if (value < 0 || value >= (this.Layer.Frames?.Count ?? 0))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "현재 프레임 범위에 맞는 값을 입력하세요.");
                }
                this.Options.AniEndIndex = value;
                if (this.Options.AniStartIndex > value)
                {
                    this.Options.AniStartIndex = value;
                }
            }
        }

        [Category("위치/변환"), DisplayName("X")]
        public int X
        {
            get => this.Options.PosX;
            set => this.Options.PosX = value;
        }

        [Category("위치/변환"), DisplayName("Y")]
        public int Y
        {
            get => this.Options.PosY;
            set => this.Options.PosY = value;
        }

        [Category("위치/변환"), DisplayName("좌우 반전")]
        public bool FlipX
        {
            get => this.Options.FlipX;
            set => this.Options.FlipX = value;
        }

        [Category("위치/변환"), DisplayName("상하 반전")]
        public bool FlipY
        {
            get => this.Options.FlipY;
            set => this.Options.FlipY = value;
        }

        [Category("이동"), DisplayName("이동 시작 (ms)")]
        public int MoveStart
        {
            get => this.Options.MoveStartTime;
            set => this.Options.MoveStartTime = value;
        }

        [Category("이동"), DisplayName("X 속도 (px/s)")]
        public int SpeedX
        {
            get => this.Options.SpeedX;
            set => this.Options.SpeedX = value;
        }

        [Category("이동"), DisplayName("Y 속도 (px/s)")]
        public int SpeedY
        {
            get => this.Options.SpeedY;
            set => this.Options.SpeedY = value;
        }

        [Category("이동"), DisplayName("X 이동 거리 (px)")]
        public int GoX
        {
            get => this.Options.GoX;
            set => this.Options.GoX = value;
        }

        [Category("이동"), DisplayName("Y 이동 거리 (px)")]
        public int GoY
        {
            get => this.Options.GoY;
            set => this.Options.GoY = value;
        }

        [Category("이동"), DisplayName("이동 완료까지 반복")]
        public bool FullMove
        {
            get => this.Options.FullMove;
            set => this.Options.FullMove = value;
        }

        [Category("회전"), DisplayName("각도 (°)")]
        public int Angle
        {
            get => this.Options.Angle;
            set => this.Options.Angle = value;
        }

        [Category("회전"), DisplayName("회전 시작 (ms)")]
        public int RotationStart
        {
            get => this.Options.RotationStartTime;
            set => this.Options.RotationStartTime = value;
        }

        [Category("회전"), DisplayName("회전 속도 (°/s)")]
        public int RotationSpeed
        {
            get => this.Options.RotationSpeed;
            set => this.Options.RotationSpeed = value;
        }

        [Category("회전"), DisplayName("회전량 (°)")]
        public int RotationAmount
        {
            get => this.Options.RotationAmount;
            set => this.Options.RotationAmount = value;
        }

        [Category("회전"), DisplayName("회전 완료까지 반복")]
        public bool FullRotate
        {
            get => this.Options.FullRotate;
            set => this.Options.FullRotate = value;
        }

        [Category("크기"), DisplayName("크기 (%)")]
        public int Scale
        {
            get => this.Options.Scale;
            set => this.Options.Scale = value;
        }

        [Category("크기"), DisplayName("크기 변화")]
        public bool ScaleGradation
        {
            get => this.Options.ScaleGradation;
            set => this.Options.ScaleGradation = value;
        }

        [Category("크기"), DisplayName("최종 크기 (%)")]
        public int ScaleDst
        {
            get => this.Options.ScaleDst;
            set => this.Options.ScaleDst = value;
        }

        [Category("크기"), DisplayName("변화 시작 (ms)")]
        public int ScaleStart
        {
            get => this.Options.ScaleStartTime;
            set => this.Options.ScaleStartTime = value;
        }

        [Category("크기"), DisplayName("변화 종료 (ms)")]
        public int ScaleEnd
        {
            get => this.Options.ScaleEndTime;
            set => this.Options.ScaleEndTime = value;
        }

        [Category("크기"), DisplayName("변화 완료까지 반복")]
        public bool FullScale
        {
            get => this.Options.FullScale;
            set => this.Options.FullScale = value;
        }

        [Category("색상/투명도"), DisplayName("색상")]
        public Color Tint
        {
            get => Color.FromArgb(this.Options.Color.A, this.Options.Color.R, this.Options.Color.G, this.Options.Color.B);
            set => this.Options.Color = new Microsoft.Xna.Framework.Color(value.R, value.G, value.B, value.A);
        }

        [Category("색상/투명도"), DisplayName("테두리"), TypeConverter(typeof(OverlayOutlineStyleConverter))]
        public string OutlineStyle
        {
            get => this.Options.OutlineStyle == OverlayOutlineStyle.Dashed ? "점선" : "실선";
            set => this.Options.OutlineStyle = value == "점선" ? OverlayOutlineStyle.Dashed : OverlayOutlineStyle.Solid;
        }

        [Category("색상/투명도"), DisplayName("불투명도 (%)")]
        public int Alpha
        {
            get => this.Options.Alpha;
            set => this.Options.Alpha = value;
        }

        [Category("색상/투명도"), DisplayName("그라데이션")]
        public bool Gradation
        {
            get => this.Options.AlphaGradation;
            set => this.Options.AlphaGradation = value;
        }

        [Category("색상/투명도"), DisplayName("최종 불투명도 (%)")]
        public int AlphaDst
        {
            get => this.Options.AlphaDst;
            set => this.Options.AlphaDst = value;
        }

        [Category("색상/투명도"), DisplayName("변화 시작 (ms)")]
        public int AlphaStart
        {
            get => this.Options.AlphaStart;
            set => this.Options.AlphaStart = value;
        }

        [Category("색상/투명도"), DisplayName("변화 종료 (ms)")]
        public int AlphaEnd
        {
            get => this.Options.AlphaEnd;
            set => this.Options.AlphaEnd = value;
        }

        [Category("범위"), DisplayName("모양"), ReadOnly(true)]
        public string Shape => this.Options.RectAutoArea ? "자동 영역" : this.Options.ShapeType.ToString();

        [Category("범위"), DisplayName("생성 범위 / 위치"), ReadOnly(true)]
        public string ShapeArea => this.Options.RectLT + " / " + this.Options.RectRB;

        [Category("범위"), DisplayName("반지름"), ReadOnly(true)]
        public int Radius => this.Options.RectRadius;

        [Category("범위"), DisplayName("정점 수"), ReadOnly(true)]
        public int VertexCount => this.Options.Vertices.Count;

        public OverlayNumberRule GetNumberRule(string name)
        {
            switch (name)
            {
                case nameof(Start):
                    return this.Layer.IsHitbox || this.Layer.IsSpine || this.Layer.Frames?.Count == 1
                        ? new OverlayNumberRule(Math.Max(0, this.End - 100000), Math.Min(100000, Math.Max(0, this.End - 1)), 30)
                        : new OverlayNumberRule(0, 100000, 30);
                case nameof(End):
                    return new OverlayNumberRule(this.Start + 1, this.Start + 100000, 30);
                case nameof(Duration):
                    return new OverlayNumberRule(0, 100000, 30);
                case nameof(FirstFrame):
                case nameof(LastFrame):
                    return new OverlayNumberRule(0, Math.Max(0, (this.Layer.Frames?.Count ?? 1) - 1), 1);
                case nameof(X):
                case nameof(Y):
                    return new OverlayNumberRule(-16384, 16384, 1);
                case nameof(Scale):
                case nameof(ScaleDst):
                    return new OverlayNumberRule(0, 1000, 1);
                case nameof(Angle):
                    return new OverlayNumberRule(-3600, 3600, 1);
                case nameof(SpeedX):
                case nameof(SpeedY):
                case nameof(RotationSpeed):
                    return new OverlayNumberRule(-100000, 100000, 1);
                case nameof(GoX):
                case nameof(GoY):
                    return new OverlayNumberRule(0, 16384, 1);
                case nameof(RotationAmount):
                    return new OverlayNumberRule(0, 100000, 1);
                case nameof(Alpha):
                case nameof(AlphaDst):
                    return new OverlayNumberRule(0, 100, 1);
                case nameof(AlphaStart):
                case nameof(AlphaEnd):
                    return new OverlayNumberRule(0, this.Layer.PlaybackLength, 30);
                case nameof(ScaleStart):
                case nameof(ScaleEnd):
                case nameof(MoveStart):
                case nameof(RotationStart):
                    return new OverlayNumberRule(0, 100000, 30);
                default:
                    return new OverlayNumberRule(0, int.MaxValue, 1);
            }
        }

        public override PropertyDescriptorCollection GetProperties() => this.GetProperties(new Attribute[0]);
        public override PropertyDescriptorCollection GetProperties(Attribute[] attributes)
        {
            var properties = TypeDescriptor.GetProperties(typeof(OverlayLayerSettings), attributes).Cast<PropertyDescriptor>().Where(property =>
            {
                switch (property.Name)
                {
                    case nameof(FirstFrame):
                    case nameof(LastFrame):
                        return !this.Layer.IsHitbox && this.Layer.Frames != null && this.Layer.Frames.Count > 1;
                    case nameof(SourceDuration):
                        return this.Layer.IsSpine;
                    case nameof(End):
                    case nameof(Duration):
                        return this.Layer.IsHitbox || this.Layer.IsSpine || this.Layer.Frames?.Count == 1;
                    case nameof(Animation):
                        return this.Layer.IsSpine || this.Layer.Source is MultiFrameAnimator;
                    case nameof(Skin):
                        return this.Layer.IsSpine;
                    case nameof(OutlineStyle):
                    case nameof(Shape):
                    case nameof(ShapeArea):
                    case nameof(Radius):
                    case nameof(VertexCount):
                        return this.Layer.IsHitbox;
                    default:
                        return property.IsBrowsable;
                }
            }).Select(property => (this.Options.MaskingType == OverlayMaskingType.None && property.Name == nameof(MaskOutside))
                || (!this.Options.AlphaGradation && (property.Name == nameof(AlphaDst) || property.Name == nameof(AlphaStart) || property.Name == nameof(AlphaEnd)))
                || (!this.Options.ScaleGradation && (property.Name == nameof(ScaleDst) || property.Name == nameof(ScaleStart) || property.Name == nameof(ScaleEnd) || property.Name == nameof(FullScale)))
                ? TypeDescriptor.CreateProperty(typeof(OverlayLayerSettings), property, ReadOnlyAttribute.Yes) : property).ToArray();
            return new PropertyDescriptorCollection(properties);
        }

        public override object GetPropertyOwner(PropertyDescriptor pd) => this;

        private sealed class OverlayMaskingTypeConverter : StringConverter
        {
            public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
            public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => true;
            public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
            {
                return new StandardValuesCollection(new[] { "없음", "지우기", "남기기" });
            }
        }

        private sealed class OverlayOutlineStyleConverter : StringConverter
        {
            public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
            public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => true;
            public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
            {
                return new StandardValuesCollection(new[] { "실선", "점선" });
            }
        }

        private sealed class OverlayAnimationNameConverter : StringConverter
        {
            public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
            public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => true;
            public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
            {
                var source = (context.Instance as OverlayLayerSettings)?.Layer.Source;
                System.Collections.ICollection choices = source is ISpineAnimator spine
                    ? new[] { string.Empty }.Concat(spine.Animations.Where(name => !string.IsNullOrEmpty(name))).ToArray()
                    : (source as MultiFrameAnimator)?.Animations;
                return new StandardValuesCollection(choices ?? Array.Empty<string>());
            }
        }

        private sealed class OverlaySkinConverter : StringConverter
        {
            public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
            public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => true;
            public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
            {
                System.Collections.ICollection choices = ((context.Instance as OverlayLayerSettings)?.Layer.Source as ISpineAnimator)?.Skins
                    .Where(name => !string.IsNullOrEmpty(name)).ToArray();
                return new StandardValuesCollection(choices ?? Array.Empty<string>());
            }
        }
    }

    internal readonly struct OverlayNumberRule
    {
        public OverlayNumberRule(int minimum, int maximum, int increment)
        {
            this.Minimum = minimum;
            this.Maximum = Math.Max(minimum, maximum);
            this.Increment = increment;
        }
        public int Minimum { get; }
        public int Maximum { get; }
        public int Increment { get; }
    }
}
