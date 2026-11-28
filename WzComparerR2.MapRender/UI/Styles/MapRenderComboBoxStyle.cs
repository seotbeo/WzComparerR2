using System;
using System.Linq;
using EmptyKeys.UserInterface;
using EmptyKeys.UserInterface.Controls;
using EmptyKeys.UserInterface.Controls.Primitives;
using EmptyKeys.UserInterface.Data;
using EmptyKeys.UserInterface.Input;
using EmptyKeys.UserInterface.Media;
using EmptyKeys.UserInterface.Themes;
using EmptyKeysComboBoxStyle = EmptyKeys.UserInterface.Themes.ComboBoxStyle;

namespace WzComparerR2.MapRender.UI.Styles
{
    enum ComboBoxStyle
    {
        ComboBox21,
    }

    static class MapRenderComboBoxStyle
    {
        public sealed class Options
        {
            public FontBase Font { get; set; }
            public float Width { get; set; } = 125;
            public float DropDownMaxHeight { get; set; } = 150;
            public float DropDownItemHeight { get; set; } = 22;
            public bool ShowAllDropDownItems { get; set; }
            public ScrollBarStyle ScrollBarStyle { get; set; } = ScrollBarStyle.VScr112;
            public HorizontalAlignment HorizontalTextAlignment { get; set; } = HorizontalAlignment.Left;
            public VerticalAlignment VerticalTextAlignment { get; set; } = VerticalAlignment.Center;
            public Brush DropDownBorderBrush { get; set; } = CreateHighlightBrush();
            public Brush DropDownBackground { get; set; } = CreateDefaultBackgroundBrush();
            public StateColors Normal { get; } = new StateColors(CreateDefaultTextBrush(), CreateDefaultTextBrush(), CreateDefaultBackgroundBrush());
            public StateColors Pressed { get; } = new StateColors(CreateDefaultTextBrush(), Brushes.White, CreateHighlightBrush());
            public StateColors MouseOver { get; } = new StateColors(CreateDefaultTextBrush(), Brushes.White, CreateHighlightBrush());
            public StateColors Disabled { get; } = new StateColors(Brushes.Gray, Brushes.Gray, CreateDefaultBackgroundBrush());

            private static Brush CreateDefaultTextBrush()
            {
                return new SolidColorBrush(new ColorW(112, 123, 136, 255));
            }

            private static Brush CreateDefaultBackgroundBrush()
            {
                return new SolidColorBrush(new ColorW(238, 238, 238, 255));
            }

            private static Brush CreateHighlightBrush()
            {
                return new SolidColorBrush(new ColorW(192, 199, 203, 255));
            }
        }

        public sealed class StateColors
        {
            internal StateColors(Brush text, Brush itemText, Brush itemBackground)
            {
                Text = text;
                ItemText = itemText;
                ItemBackground = itemBackground;
            }

            public Brush Text { get; set; }
            public Brush ItemText { get; set; }
            public Brush ItemBackground { get; set; }
        }

        public static ComboBox Create(ComboBoxStyle preset, Options options = null)
        {
            switch (preset)
            {
                case ComboBoxStyle.ComboBox21:
                    return CreateComboBox21(options);
                default:
                    throw new ArgumentOutOfRangeException(nameof(preset));
            }
        }

        private static ComboBox CreateComboBox21(Options options)
        {
            const string assetPrefix = "Basic_img_ComboBox21";
            var backgrounds = new[] { "normal", "pressed", "mouseOver", "disabled" }
                .Select(state => new LCRBrush { Resource = new FrameImages($"{assetPrefix}_{state}_0", $"{assetPrefix}_{state}_1", $"{assetPrefix}_{state}_2") })
                .ToArray();
            return CreateComboBox(options, backgrounds);
        }

        private static ComboBox CreateComboBox(Options options, LCRBrush[] backgrounds)
        {
            const float itemVerticalPadding = 2;
            options = options ?? new Options();
            var font = options.Font ?? MapRenderFonts.MDMoris9Font11;
            float itemHeight = options.DropDownItemHeight;
            var colors = new[] { options.Normal, options.Pressed, options.MouseOver, options.Disabled };
            var normal = backgrounds[0].Resource;

            var combo = new StyledComboBox();
            combo.ItemTemplate = new DataTemplate(parent =>
            {
                var label = new EllipsisTextBlock { Parent = parent, Font = font, TextWrapping = TextWrapping.NoWrap };
                label.SetBinding(EllipsisTextBlock.FullTextProperty, new Binding(UIElement.DataContextProperty)
                {
                    Source = parent,
                    Converter = UIHelper.CreateConverter(value => value?.ToString() ?? string.Empty),
                });
                return label;
            });
            Border popupBorder = null;
            ScrollViewer scrollViewer = null;
            combo.DropDownItemTemplate = CreateItemTemplate(combo, options, font, colors, itemHeight, itemVerticalPadding);
            combo.DropDownClosed += (_, _) => combo.SetLastHoveredItem(null);
            var defaultTemplate = EmptyKeysComboBoxStyle.CreateComboBoxControlTemplate();
            combo.Template = new ControlTemplate(typeof(StyledComboBox), parent =>
            {
                // Preserve the stock template parts used by ComboBox for input and selection.
                var grid = (Grid)defaultTemplate.CreateVisualTree(parent);
                var button = grid.Children.OfType<ToggleButton>().Single();
                var text = grid.Children.OfType<ContentPresenter>().Single();
                var popup = grid.Children.OfType<Popup>().Single();
                popupBorder = (Border)popup.Child;
                float borderWidth = options.DropDownBorderBrush == null ? 0 : 1;
                var popupContent = (Grid)popupBorder.Child;
                scrollViewer = popupContent.Children.OfType<ScrollViewer>().Single();
                scrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
                scrollViewer.Template = MapRenderScrollBarStyle.Create(options.ScrollBarStyle);
                popupBorder.Child = null;
                popupBorder.Background = options.DropDownBorderBrush ?? options.DropDownBackground;
                popupBorder.BorderBrush = null;
                popupBorder.BorderThickness = new Thickness(0);
                // A solid BorderBrush allocates a texture the size of the entire popup.
                popupBorder.Child = new Border { Background = options.DropDownBackground, Margin = new Thickness(borderWidth), Child = popupContent };
                popupBorder.Font = font;
                popupBorder.SetBinding(UIElement.WidthProperty, new Binding(UIElement.WidthProperty) { Source = parent });
                grid.Font = font;
                grid.Background = backgrounds[(int)VisualState.Normal];
                grid.Foreground = colors[(int)VisualState.Normal].Text;

                button.Background = null;
                button.BorderBrush = null;
                button.BorderThickness = new Thickness(0);
                button.ClickMode = ClickMode.Press;
                button.Template = new ControlTemplate(typeof(ToggleButton), owner =>
                {
                    var frame = new StateBorder(state =>
                    {
                        grid.Background = backgrounds[(int)state];
                        grid.Foreground = colors[(int)state].Text;
                        return Brushes.Transparent;
                    }) { Parent = owner };
                    frame.Watch(owner, ToggleButton.IsCheckedProperty);
                    return frame;
                });

                text.Margin = new Thickness(normal.W.Width + 2, 0, normal.E.Width + 2, 0);
                text.HorizontalAlignment = options.HorizontalTextAlignment;
                text.VerticalAlignment = options.VerticalTextAlignment;
                return grid;
            });
            combo.Background = null;
            combo.BorderBrush = null;
            combo.BorderThickness = new Thickness(0);
            combo.MinWidth = normal.W.Width + normal.E.Width;
            combo.Width = Math.Max(combo.MinWidth, options.Width);
            combo.Height = Math.Max(normal.W.Height, Math.Max(normal.C.Height, normal.E.Height));
            combo.MaxDropDownHeight = options.DropDownMaxHeight;
            combo.DropDownOpened += (_, _) => UpdateDropDownSize(combo, popupBorder, scrollViewer, options, itemHeight);
            return combo;
        }

        private static void UpdateDropDownSize(ComboBox combo, Border popupBorder, ScrollViewer scrollViewer, Options options, float itemHeight)
        {
            if (scrollViewer == null)
            {
                return;
            }

            var viewport = Engine.Instance.Renderer.GetViewport();
            float top = combo.VisualPosition.Y - viewport.Y;
            float bottom = viewport.Height - top - combo.ActualHeight;
            float availableHeight = Math.Max(1, Math.Min(viewport.Height, Math.Max(top, bottom)));
            float borderHeight = options.DropDownBorderBrush == null ? 0 : 2;
            float desiredHeight = Math.Max(1, combo.Items.Count * itemHeight + borderHeight);
            float height = options.ShowAllDropDownItems ? desiredHeight : options.DropDownMaxHeight;
            combo.MaxDropDownHeight = Math.Max(1, Math.Min(height, availableHeight));
            popupBorder.Height = options.ShowAllDropDownItems ? float.NaN : combo.MaxDropDownHeight;
            scrollViewer.VerticalScrollBarVisibility = desiredHeight > combo.MaxDropDownHeight ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        }

        private static ControlTemplate CreateItemTemplate(StyledComboBox combo, Options options, FontBase font, StateColors[] colors, float itemHeight, float itemVerticalPadding)
        {
            return new ControlTemplate(typeof(ComboBoxItem), owner =>
            {
                var item = new StateBorder(state => colors[(int)state].ItemBackground, state => colors[(int)state].ItemText) { Parent = owner, Font = font, Height = itemHeight, Padding = new Thickness(6, itemVerticalPadding, 6, itemVerticalPadding) };
                item.Child = CommonHelpers.CreateContentPresenter(owner, "Content");
                item.Child.HorizontalAlignment = options.HorizontalTextAlignment;
                item.Child.VerticalAlignment = options.VerticalTextAlignment;
                item.Child.IsHitTestVisible = false;
                item.Watch(owner);
                item.WatchInitialSelection(owner, combo);
                owner.MouseEnter += (_, _) =>
                {
                    if (owner.IsEnabled && combo.IsDropDownOpen)
                    {
                        combo.SetLastHoveredItem(item);
                    }
                };
                item.PreviewMouseDown += (_, e) =>
                {
                    if (e.ChangedButton == EmptyKeys.UserInterface.Input.MouseButton.Left)
                    {
                        item.SetValue(StateBorder.PressedStateProperty, true);
                    }
                };
                item.PreviewMouseUp += (_, _) => item.SetValue(StateBorder.PressedStateProperty, false);
                item.MouseLeave += (_, _) => item.SetValue(StateBorder.PressedStateProperty, false);
                return item;
            });
        }

        private sealed class EllipsisTextBlock : TextBlock
        {
            public static readonly DependencyProperty FullTextProperty = DependencyProperty.Register("FullText", typeof(string), typeof(EllipsisTextBlock), new FrameworkPropertyMetadata(string.Empty));

            private string lastText;
            private float lastWidth = float.NaN;
            private FontBase lastFont;

            protected override void OnPropertyChanged(DependencyProperty property)
            {
                base.OnPropertyChanged(property);
                if (property == FullTextProperty)
                {
                    this.InvalidateMeasure();
                }
            }

            protected override Size MeasureOverride(Size availableSize)
            {
                string fullText = (string)this.GetValue(FullTextProperty) ?? string.Empty;
                var font = this.Font;
                float width = availableSize.Width;
                if (fullText != this.lastText || width != this.lastWidth || font != this.lastFont)
                {
                    this.lastText = fullText;
                    this.lastWidth = width;
                    this.lastFont = font;
                    string text = UIHelper.CompactText(fullText, width, font);
                    if (this.Text != text)
                    {
                        this.Text = text;
                    }
                }
                return base.MeasureOverride(availableSize);
            }

        }

        private sealed class StyledComboBox : ComboBox
        {
            public static readonly DependencyProperty HasHoveredItemProperty = DependencyProperty.Register("HasHoveredItem", typeof(bool), typeof(StyledComboBox), new FrameworkPropertyMetadata(false));

            private StateBorder lastHoveredItem;

            public ControlTemplate DropDownItemTemplate { get; set; }

            public void SetLastHoveredItem(StateBorder item)
            {
                if (this.lastHoveredItem == item)
                {
                    return;
                }

                this.lastHoveredItem?.SetValue(StateBorder.RetainedHoverStateProperty, false);
                this.lastHoveredItem = item;
                this.SetValue(HasHoveredItemProperty, item != null);
                this.lastHoveredItem?.SetValue(StateBorder.RetainedHoverStateProperty, true);
            }

            protected override void SetContainer(UIElement container, UIElement item)
            {
                base.SetContainer(container, item);
                if (container is ComboBoxItem comboItem)
                {
                    comboItem.Template = this.DropDownItemTemplate;
                }
            }
        }

        private enum VisualState
        {
            Normal,
            Pressed,
            MouseOver,
            Disabled,
        }

        private sealed class StateBorder : Border
        {
            private static readonly DependencyProperty EnabledStateProperty = RegisterState("EnabledState", true);
            public static readonly DependencyProperty PressedStateProperty = RegisterState("PressedState");
            private static readonly DependencyProperty HoverStateProperty = RegisterState("HoverState");
            public static readonly DependencyProperty RetainedHoverStateProperty = RegisterState("RetainedHoverState");
            private static readonly DependencyProperty SelectedStateProperty = RegisterState("SelectedState");
            private static readonly DependencyProperty HasHoveredItemProperty = RegisterState("HasHoveredItem");
            private readonly Func<VisualState, Brush> background;
            private readonly Func<VisualState, Brush> foreground;

            public StateBorder(Func<VisualState, Brush> background, Func<VisualState, Brush> foreground = null)
            {
                this.background = background;
                this.foreground = foreground;
            }

            public void Watch(UIElement owner, DependencyProperty pressed = null)
            {
                this.SetBinding(EnabledStateProperty, new Binding(IsEnabledProperty) { Source = owner });
                if (pressed != null)
                {
                    this.SetBinding(PressedStateProperty, new Binding(pressed) { Source = owner });
                }
                this.SetBinding(HoverStateProperty, new Binding(IsMouseOverProperty) { Source = owner });
                UpdateAppearance();
            }

            public void WatchInitialSelection(UIElement owner, StyledComboBox combo)
            {
                this.SetBinding(SelectedStateProperty, new Binding(Selector.IsSelectedProperty) { Source = owner });
                this.SetBinding(HasHoveredItemProperty, new Binding(StyledComboBox.HasHoveredItemProperty) { Source = combo });
            }

            protected override void OnPropertyChanged(DependencyProperty property)
            {
                base.OnPropertyChanged(property);
                if (property == EnabledStateProperty || property == PressedStateProperty || property == HoverStateProperty
                    || property == RetainedHoverStateProperty || property == SelectedStateProperty || property == HasHoveredItemProperty)
                {
                    UpdateAppearance();
                }
            }

            private void UpdateAppearance()
            {
                var state = VisualState.Normal;
                if (GetValue(EnabledStateProperty) is false)
                {
                    state = VisualState.Disabled;
                }
                else if (GetValue(PressedStateProperty) is true)
                {
                    state = VisualState.Pressed;
                }
                else if (GetValue(HoverStateProperty) is true || GetValue(RetainedHoverStateProperty) is true
                    || (GetValue(SelectedStateProperty) is true && GetValue(HasHoveredItemProperty) is false))
                {
                    state = VisualState.MouseOver;
                }
                this.Background = this.background(state);
                if (this.foreground != null)
                {
                    this.Foreground = this.foreground(state);
                }
            }

            private static DependencyProperty RegisterState(string name, bool defaultValue = false)
            {
                return DependencyProperty.Register(name, typeof(bool), typeof(StateBorder), new FrameworkPropertyMetadata(defaultValue));
            }
        }

        private sealed class FrameImages : INinePatchResource<TextureBase>
        {
            public FrameImages(string leftAsset, string centerAsset, string rightAsset)
            {
                var assets = Engine.Instance.AssetManager;
                W = assets.LoadTexture(null, leftAsset);
                C = assets.LoadTexture(null, centerAsset);
                E = assets.LoadTexture(null, rightAsset);
            }

            public TextureBase W { get; }
            public TextureBase C { get; }
            public TextureBase E { get; }
            public TextureBase NW => null;
            public TextureBase N => null;
            public TextureBase NE => null;
            public TextureBase SW => null;
            public TextureBase S => null;
            public TextureBase SE => null;

            public Microsoft.Xna.Framework.Point GetSize(TextureBase texture)
            {
                return new Microsoft.Xna.Framework.Point(texture.Width, texture.Height);
            }
        }
    }
}
