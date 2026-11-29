using System;
using EmptyKeys.UserInterface;
using EmptyKeys.UserInterface.Controls;
using EmptyKeys.UserInterface.Media;
using EmptyKeys.UserInterface.Media.Imaging;

namespace WzComparerR2.MapRender.UI
{
    class TooltipImageButton : ImageButton, ITooltipTarget
    {
        public enum TooltipPlacement
        {
            Mouse,
            Button,
        }

        private Image image;

        public TooltipImageButton()
        {
            this.Background = Brushes.Transparent;
            this.Template = new ControlTemplate(CreateControls);
        }

        public string EnabledText { get; set; }
        public string DisabledText { get; set; }
        public Func<int?> GetMapID { get; set; }
        public TooltipPlacement Placement { get; set; } = TooltipPlacement.Mouse;
        public PointF TooltipOffset { get; set; } = new PointF(21, 0);

        private UIElement CreateControls(UIElement parent)
        {
            this.image = new Image();
            this.image.Parent = parent;
            this.image.IsHitTestVisible = false;
            UpdateImage();
            return this.image;
        }

        protected override void OnPropertyChanged(DependencyProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == ImageNormalProperty
                || property == ImageHoverProperty
                || property == ImagePressedProperty
                || property == ImageDisabledProperty
                || property == ImageStretchProperty
                || property == IsEnabledProperty
                || property == IsMouseOverProperty
                || property == IsPressedProperty)
            {
                UpdateImage();
            }
        }

        private void UpdateImage()
        {
            if (this.image == null)
            {
                return;
            }
            BitmapImage source = this.ImageNormal;
            if (!this.IsEnabled)
            {
                source = this.ImageDisabled ?? source;
            }
            else if (this.IsPressed)
            {
                source = this.ImagePressed ?? source;
            }
            else if (this.IsMouseOver)
            {
                source = this.ImageHover ?? source;
            }
            this.image.Source = source;
            this.image.Stretch = this.ImageStretch;
        }

        public object GetTooltipTarget(PointF mouseLocation)
        {
            string text = this.IsEnabled ? this.EnabledText : this.DisabledText;
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }
            return new ButtonTooltip
            {
                Text = text,
                MapID = this.GetMapID?.Invoke(),
                Position = this.Placement == TooltipPlacement.Button ? new PointF(this.RenderPosition.X + this.TooltipOffset.X, this.RenderPosition.Y + this.TooltipOffset.Y) : (PointF?)null,
            };
        }

        public class ButtonTooltip
        {
            public string Text { get; set; }
            public int? MapID { get; set; }
            public PointF? Position { get; set; }
        }
    }
}
