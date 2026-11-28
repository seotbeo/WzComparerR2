using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WzComparerR2.WzLib;
using WzComparerR2.Common;
using WzComparerR2.PluginBase;
using WzComparerR2.Rendering;
using EmptyKeys.UserInterface;
using EmptyKeys.UserInterface.Controls;
using EmptyKeys.UserInterface.Input;
using EmptyKeys.UserInterface.Media;
using EmptyKeys.UserInterface.Media.Imaging;
using EmptyKeys.UserInterface.Data;
using Microsoft.Xna.Framework.Graphics;
using System.Globalization;

namespace WzComparerR2.MapRender.UI
{
    static class UIHelper
    {
        private static readonly Dictionary<uint, SolidColorBrush> textBrushes = new Dictionary<uint, SolidColorBrush>();

        public static Image AddResourceImage(Canvas canvas, string assetName, float left, float top)
        {
            var texture = Engine.Instance.AssetManager.LoadTexture(null, assetName);
            var image = new Image
            {
                Source = new BitmapImage { Texture = texture },
                Width = texture.Width,
                Height = texture.Height,
                Stretch = Stretch.None,
            };
            Canvas.SetLeft(image, left);
            Canvas.SetTop(image, top);
            canvas.Children.Add(image);
            return image;
        }

        public static TextBlock AddLabel(Canvas canvas, FontBase font, float left, float top, Brush foreground, TextWrapping textWrapping = TextWrapping.NoWrap, string text = "")
        {
            var label = new TextBlock
            {
                Font = font,
                Foreground = foreground,
                TextWrapping = textWrapping,
                IsHitTestVisible = false,
                Text = text,
            };
            Canvas.SetLeft(label, left);
            Canvas.SetTop(label, top);
            canvas.Children.Add(label);
            return label;
        }

        public static void AddTextBlocks(Canvas canvas, TooltipHelper.TextBlock[] blocks)
        {
            IWcR2Font lastFont = null;
            FontBase font = null;
            foreach (var block in blocks)
            {
                if (string.IsNullOrEmpty(block.Text) || block.Font == null)
                {
                    continue;
                }

                if (!ReferenceEquals(lastFont, block.Font))
                {
                    lastFont = block.Font;
                    font = Engine.Instance.Renderer.CreateFont(lastFont);
                }

                var color = block.ForeColor;
                if (!textBrushes.TryGetValue(color.PackedValue, out var brush))
                {
                    brush = new SolidColorBrush(new ColorW(color.R, color.G, color.B, color.A));
                    textBrushes.Add(color.PackedValue, brush);
                }
                AddLabel(canvas, font, block.Position.X, block.Position.Y, brush, text: block.Text);
            }
        }

        public static void ClearTextBrushCache()
        {
            textBrushes.Clear();
        }

        public static string CompactText(string text, float width, FontBase font)
        {
            const string ellipsis = "...";
            if (text.Length == 0 || font == null || float.IsPositiveInfinity(width) || font.MeasureString(text, 1, 1).Width <= width)
            {
                return text;
            }
            if (font.MeasureString(ellipsis, 1, 1).Width > width)
            {
                return string.Empty;
            }

            int[] textElements = StringInfo.ParseCombiningCharacters(text);
            int low = 0;
            int high = textElements.Length - 1;
            while (low < high)
            {
                int mid = low + (high - low + 1) / 2;
                if (font.MeasureString(text.Substring(0, textElements[mid]) + ellipsis, 1, 1).Width <= width)
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }
            return text.Substring(0, textElements[low]) + ellipsis;
        }

        public static IDisposable RegisterClickEvent<T>(UIElement control, Func<UIElement, PointF, T> getItemFunc, Action<T, PointF, bool> onClick)
        {
            var holder = new ClickEventHolder<T>(control)
            {
                GetItemFunc = getItemFunc,
                ClickFunc = onClick,
            };
            holder.Register();
            return holder;
        }

        public static IDisposable RegisterClickEvent<T>(UIElement root, UIElement control, Func<UIElement, PointF, T> getItemFunc,
            Action<T, PointF, bool> onMouseDown = null,
            Action<T, PointF, PointF, bool> onMouseMove = null,
            Action<T> onMouseEnter = null,
            Action<T> onMouseLeave = null,
            Action<T, PointF, bool> onClick = null)
        {
            var holder = new ClickEventHolder<T>(root, control)
            {
                GetItemFunc = getItemFunc,
                MouseDownFunc = onMouseDown,
                MouseMoveFunc = onMouseMove,
                MouseEnterFunc = onMouseEnter,
                MouseLeaveFunc = onMouseLeave,
                ClickFunc = onClick,
            };
            holder.Register();
            return holder;
        }

        public static TextureBase LoadTexture(Wz_Node node)
        {
            node = node?.GetLinkedSourceNode(PluginManager.FindWz);
            var png = node.GetValueEx<Wz_Png>(null);
            if (png != null)
            {
                return Engine.Instance.AssetManager.LoadTexture(null, node.FullPathToFile);
            }
            else
            {
                return null;
            }
        }

        public static HitMap CreateHitMap(Texture2D texture)
        {
            HitMap hitMap = null;
            byte[] colorData;
            bool[] rowHit;
            switch (texture.Format)
            {
                case SurfaceFormat.Color:
                case SurfaceFormat.Bgra32:
                    hitMap = new HitMap(texture.Width, texture.Height);
                    colorData = new byte[texture.Width * texture.Height * 4];
                    rowHit = new bool[texture.Width];
                    texture.GetData(colorData);
                    for (int y = 0; y < texture.Height; y++)
                    {
                        int rowStart = y * texture.Width * 4;
                        for (int i = 0; i < rowHit.Length; i++)
                        {
                            rowHit[i] = colorData[rowStart + i * 4 + 3] != 0;
                        }
                        hitMap.SetRow(y, rowHit);
                    }
                    break;

                case SurfaceFormat.Bgra4444:
                    hitMap = new HitMap(texture.Width, texture.Height);
                    colorData = new byte[texture.Width * texture.Height * 2];
                    rowHit = new bool[texture.Width];
                    texture.GetData(colorData);
                    for (int y = 0; y < texture.Height; y++)
                    {
                        int rowStart = y * texture.Width * 2;
                        for (int i = 0; i < rowHit.Length; i++)
                        {
                            rowHit[i] = colorData[rowStart + i * 2 + 1] >> 4 != 0;
                        }
                        hitMap.SetRow(y, rowHit);
                    }
                    break;

                default:
                    hitMap = new HitMap(true);
                    break;
            }
            return hitMap;
        }

        public static IValueConverter CreateConverter(Func<object, object> convertFunc)
        {
            return new CustomConverter(convertFunc);
        }

        public static IValueConverter CreateConverter<TIn, TOut>(Func<TIn, TOut> convertFunc)
        {
            var wrapFunc = new Func<object, object>(o =>
            {
                return (convertFunc != null && o is TIn) ? (object)convertFunc((TIn)o) : null;
            });
            return new CustomConverter(wrapFunc);
        }

        class ClickEventHolder<T> : IDisposable
        {
            public ClickEventHolder(UIElement control)
            {
                this.Control = control;
            }

            public ClickEventHolder(UIElement root, UIElement control)
            {
                this.Root = root;
                this.Control = control;
            }

            public UIElement Root { get; private set; }
            public UIElement Control { get; private set; }
            public Func<UIElement, PointF, T> GetItemFunc { get; set; }
            public Action<T, PointF, bool> MouseDownFunc { get; set; }
            public Action<T, PointF, PointF, bool> MouseMoveFunc { get; set; }
            public Action<T> MouseEnterFunc { get; set; }
            public Action<T> MouseLeaveFunc { get; set; }
            public Action<T, PointF, bool> ClickFunc { get; set; }

            private T leftClickeditem;
            private T hoveringItem;
            private bool ctrlOn => (this.Root as MapRenderUIRoot)?.CtrlOn ?? false;
            private PointF prevMousePos = new PointF(0, 0);

            public void Register()
            {
                this.Control.MouseDown += this.OnMouseDown;
                this.Control.MouseMove += this.OnMouseMove;
                this.Control.MouseUp += this.OnMouseUp;
            }

            public void Deregister()
            {
                this.Control.MouseDown -= this.OnMouseDown;
                this.Control.MouseMove -= this.OnMouseMove;
                this.Control.MouseUp -= this.OnMouseUp;
            }

            private void OnMouseDown(object sender, MouseButtonEventArgs e)
            {
                if (GetItemFunc != null && e.ChangedButton == EmptyKeys.UserInterface.Input.MouseButton.Left)
                {
                    var pos = e.GetPosition(this.Control);
                    this.leftClickeditem = GetItemFunc.Invoke(this.Control, pos);
                    if (leftClickeditem != null)
                    {
                        this.MouseDownFunc?.Invoke(leftClickeditem, pos, ctrlOn);
                    }
                    this.prevMousePos = pos;
                }
            }

            private void OnMouseMove(object sender, MouseEventArgs e)
            {
                if (GetItemFunc != null)
                {
                    var pos = e.GetPosition(this.Control);
                    T item = GetItemFunc.Invoke(this.Control, pos);
                    if (this.leftClickeditem != null)
                    {
                        this.MouseMoveFunc?.Invoke(this.leftClickeditem, prevMousePos, pos, ctrlOn);
                        this.prevMousePos = pos;
                    }
                    if (!object.Equals(item, this.hoveringItem))
                    {
                        if (this.hoveringItem != null) this.MouseLeaveFunc?.Invoke(this.hoveringItem);
                        if (item != null) this.MouseEnterFunc?.Invoke(item);
                    }
                    this.hoveringItem = item;
                }
            }

            private void OnMouseUp(object sender, MouseButtonEventArgs e)
            {
                if (GetItemFunc != null && e.ChangedButton == EmptyKeys.UserInterface.Input.MouseButton.Left)
                {
                    var pos = e.GetPosition(this.Control);
                    T item = GetItemFunc.Invoke(this.Control, pos);
                    if (item != null && object.Equals(item, this.leftClickeditem))
                    {
                        this.ClickFunc?.Invoke(item, pos, ctrlOn);
                    }
                    this.leftClickeditem = default(T);
                    this.prevMousePos = pos;
                }
            }

            void IDisposable.Dispose()
            {
                this.Deregister();
            }
        }

        class CustomConverter : IValueConverter
        {
            public CustomConverter(Func<object, object> convertFunc)
            {
                this.convertFunc = convertFunc;
            }

            private Func<object, object> convertFunc;

            public object Convert(object value, Type target, object parameter, CultureInfo culture)
            {
                return convertFunc?.Invoke(value);
            }

            public object ConvertBack(object value, Type target, object parameter, CultureInfo culture)
            {
                return convertFunc?.Invoke(value);
            }
        }
    }
}
