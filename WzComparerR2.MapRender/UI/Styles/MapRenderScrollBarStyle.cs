using System.Linq;
using System;
using EmptyKeys.UserInterface;
using EmptyKeys.UserInterface.Controls;
using EmptyKeys.UserInterface.Controls.Primitives;
using EmptyKeys.UserInterface.Data;
using EmptyKeys.UserInterface.Media;
using EmptyKeys.UserInterface.Media.Imaging;
using EmptyKeys.UserInterface.Themes;
using EmptyKeysScrollBarStyle = EmptyKeys.UserInterface.Themes.ScrollBarStyle;

namespace WzComparerR2.MapRender.UI.Styles
{
    enum ScrollBarStyle
    {
        VScr111,
        VScr112,
    }

    static class MapRenderScrollBarStyle
    {
        public static ControlTemplate Create(ScrollBarStyle preset)
        {
            switch (preset)
            {
                case ScrollBarStyle.VScr111:
                    return CreateVScr111();
                case ScrollBarStyle.VScr112:
                    return CreateVScr112();
                default:
                    throw new ArgumentOutOfRangeException(nameof(preset));
            }
        }

        private static ControlTemplate CreateVScr111()
        {
            const string assetPrefix = "Basic_img_VScr111_enabled_";
            return CreateVerticalScrollViewer(
                LoadImage(assetPrefix + "base"),
                LoadStates(assetPrefix + "prev0", assetPrefix + "prev1", assetPrefix + "prev2"),
                LoadStates(assetPrefix + "next0", assetPrefix + "next1", assetPrefix + "next2"),
                LoadStates(assetPrefix + "thumb0", assetPrefix + "thumb1", assetPrefix + "thumb2"));
        }

        private static ControlTemplate CreateVScr112()
        {
            const string assetPrefix = "Basic_img_VScr112_enabled_";
            return CreateVerticalScrollViewer(
                LoadImage(assetPrefix + "base"),
                LoadStates(assetPrefix + "prev0", assetPrefix + "prev1", assetPrefix + "prev2"),
                LoadStates(assetPrefix + "next0", assetPrefix + "next1", assetPrefix + "next2"),
                LoadStates(assetPrefix + "thumb0", assetPrefix + "thumb1", assetPrefix + "thumb2"));
        }

        private static ControlTemplate CreateVerticalScrollViewer(BitmapImage trackNormal, StateImages previous, StateImages next, StateImages thumb)
        {
            var viewerTemplate = ScrollViewerStyle.CreateControlTemplate();
            if (trackNormal == null || !previous.IsComplete || !next.IsComplete || !thumb.IsComplete)
            {
                return viewerTemplate;
            }

            var barTemplate = EmptyKeysScrollBarStyle.CreateVerticalScrollBarControlTemplate();
            return new ControlTemplate(typeof(ScrollViewer), parent =>
            {
                var root = viewerTemplate.CreateVisualTree(parent);
                var bar = (ScrollBar)VisualTreeHelper.Instance.FindElementByName(root, "PART_VerticalScrollBar");
                bar.Width = trackNormal.Texture.Width;
                bar.MinWidth = bar.Width;
                bar.MaxWidth = bar.Width;
                bar.SetBinding(ScrollBar.ViewportSizeProperty, new Binding(ScrollViewer.ViewportHeightProperty)
                {
                    Source = parent,
                    Converter = UIHelper.CreateConverter((float viewportHeight) => float.NaN),
                });
                bar.SetBinding(UIElement.OpacityProperty, new Binding(UIElement.IsEnabledProperty)
                {
                    Source = bar,
                    Converter = UIHelper.CreateConverter((bool enabled) => enabled ? 1f : 0f),
                });
                bar.Template = new ControlTemplate(typeof(ScrollBar), owner =>
                {
                    var grid = (Grid)barTemplate.CreateVisualTree(owner);
                    var background = grid.Children.OfType<Border>().Single();
                    background.Background = new ImageBrush { ImageSource = trackNormal, Stretch = Stretch.Fill };
                    Grid.SetRow(background, 1);
                    Grid.SetRowSpan(background, 1);

                    var buttons = grid.Children.OfType<RepeatButton>().ToArray();
                    var up = buttons.Single(button => button.Command == ScrollBar.LineUpCommand);
                    var down = buttons.Single(button => button.Command == ScrollBar.LineDownCommand);
                    Grid.SetRow(up, 0);
                    Grid.SetRow(down, 2);
                    up.Height = previous.Normal.Texture.Height;
                    down.Height = next.Normal.Texture.Height;
                    grid.RowDefinitions[Grid.GetRow(up)].Height = new GridLength(up.Height);
                    grid.RowDefinitions[Grid.GetRow(down)].Height = new GridLength(down.Height);
                    up.Template = CreateImageTemplate(typeof(RepeatButton), previous, Button.IsPressedProperty);
                    down.Template = CreateImageTemplate(typeof(RepeatButton), next, Button.IsPressedProperty);

                    var track = grid.Children.OfType<Track>().Single();
                    track.Thumb.Margin = new Thickness(0);
                    track.Thumb.Height = thumb.Normal.Texture.Height;
                    track.Thumb.MinHeight = thumb.Normal.Texture.Height;
                    track.Thumb.MaxHeight = thumb.Normal.Texture.Height;
                    track.Thumb.Template = CreateImageTemplate(typeof(Thumb), thumb, Thumb.IsDraggingProperty);
                    return grid;
                });
                return root;
            });
        }

        private static ControlTemplate CreateImageTemplate(Type controlType, StateImages images, DependencyProperty pressedProperty)
        {
            return new ControlTemplate(controlType, owner =>
            {
                var image = new StateImage(images) { Parent = owner, Stretch = Stretch.Fill };
                image.SetBinding(StateImage.PressedStateProperty, new Binding(pressedProperty) { Source = owner });
                image.SetBinding(StateImage.HoverStateProperty, new Binding(UIElement.IsMouseOverProperty) { Source = owner });
                return image;
            });
        }

        private static StateImages LoadStates(string normalAsset, string pressedAsset, string hoverAsset)
        {
            return new StateImages(LoadImage(normalAsset), LoadImage(pressedAsset), LoadImage(hoverAsset));
        }

        private static BitmapImage LoadImage(string assetName)
        {
            var texture = Engine.Instance.AssetManager.LoadTexture(null, assetName);
            return texture != null ? new BitmapImage { Texture = texture } : null;
        }

        private sealed class StateImages
        {
            public StateImages(BitmapImage normal, BitmapImage pressed, BitmapImage hover)
            {
                this.Normal = normal;
                this.Pressed = pressed;
                this.Hover = hover;
            }

            public BitmapImage Normal { get; }
            public BitmapImage Pressed { get; }
            public BitmapImage Hover { get; }
            public bool IsComplete => this.Normal != null && this.Pressed != null && this.Hover != null;
        }

        private sealed class StateImage : Image
        {
            public static readonly DependencyProperty PressedStateProperty = RegisterState("PressedState", false);
            public static readonly DependencyProperty HoverStateProperty = RegisterState("HoverState", false);

            private readonly StateImages images;

            public StateImage(StateImages images)
            {
                this.images = images;
                this.Source = images.Normal;
            }

            protected override void OnPropertyChanged(DependencyProperty property)
            {
                base.OnPropertyChanged(property);
                if (property == PressedStateProperty || property == HoverStateProperty)
                {
                    this.Source = this.GetValue(PressedStateProperty) is true ? this.images.Pressed
                        : this.GetValue(HoverStateProperty) is true ? this.images.Hover
                        : this.images.Normal;
                }
            }

            private static DependencyProperty RegisterState(string name, bool defaultValue)
            {
                return DependencyProperty.Register(name, typeof(bool), typeof(StateImage), new FrameworkPropertyMetadata(defaultValue));
            }
        }
    }
}
