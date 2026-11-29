using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using EmptyKeys.UserInterface;
using EmptyKeys.UserInterface.Controls;
using EmptyKeys.UserInterface.Media;
using EmptyKeys.UserInterface.Data;
using EmptyKeys.UserInterface.Renderers;
using EmptyKeys.UserInterface.Media.Imaging;

using Microsoft.Xna.Framework;
using WzComparerR2.WzLib;
using Res = CharaSimResource.Resource;
using MathHelper = Microsoft.Xna.Framework.MathHelper;
using System.Globalization;
using WzComparerR2.MapRender.UI.Styles;

namespace WzComparerR2.MapRender.UI
{
    class UIMinimap3 : WindowEx
    {
        public static readonly DependencyProperty StreetNameProperty = DependencyProperty.Register("StreetName", typeof(string), typeof(UIMinimap3), new FrameworkPropertyMetadata(null));
        public static readonly DependencyProperty MapNameProperty = DependencyProperty.Register("MapName", typeof(string), typeof(UIMinimap3), new FrameworkPropertyMetadata(null));
        public static readonly DependencyProperty MapMarkProperty = DependencyProperty.Register("MapMark", typeof(TextureBase), typeof(UIMinimap3), new FrameworkPropertyMetadata(null));
        public static readonly DependencyProperty MinimapCanvasProperty = DependencyProperty.Register("MinimapCanvas", typeof(TextureBase), typeof(UIMinimap3), new FrameworkPropertyMetadata(null));
        public static readonly DependencyProperty MapRegionProperty = DependencyProperty.Register("MapRegion", typeof(Rect), typeof(UIMinimap3), new FrameworkPropertyMetadata(new Rect()));
        public static readonly DependencyProperty CameraViewPortProperty = DependencyProperty.Register("CameraViewPort", typeof(Rect), typeof(UIMinimap3), new FrameworkPropertyMetadata(new Rect()));
        public static readonly DependencyProperty IconsProperty = DependencyProperty.Register("Icons", typeof(List<MapIcon>), typeof(UIMinimap3), new FrameworkPropertyMetadata(null));
        public static readonly DependencyProperty CameraRegionVisibleProperty = DependencyProperty.Register("CameraRegionVisible", typeof(bool), typeof(UIMinimap3), new FrameworkPropertyMetadata(false));
        public static readonly DependencyProperty CanReturnToTownProperty = DependencyProperty.Register("CanReturnToTown", typeof(bool), typeof(UIMinimap3), new FrameworkPropertyMetadata(false));

        public UIMinimap3()
        {
            this.Focusable = false;
            this.Icons = new List<MapIcon>();
        }

        public event EventHandler WorldMapClick;
        public event EventHandler ReturnToTownClick;
        public int? ReturnMapID { get; set; }

        public bool CanReturnToTown
        {
            get { return (bool)GetValue(CanReturnToTownProperty); }
            set { SetValue(CanReturnToTownProperty, value); }
        }

        public string StreetName
        {
            get { return (string)GetValue(StreetNameProperty); }
            set { SetValue(StreetNameProperty, value); }
        }

        public string MapName
        {
            get { return (string)GetValue(MapNameProperty); }
            set { SetValue(MapNameProperty, value); }
        }

        public TextureBase MapMark
        {
            get { return (TextureBase)GetValue(MapMarkProperty); }
            set { SetValue(MapMarkProperty, value); }
        }

        public TextureBase MinimapCanvas
        {
            get { return (TextureBase)GetValue(MinimapCanvasProperty); }
            set { SetValue(MinimapCanvasProperty, value); }
        }

        public Rect MapRegion
        {
            get { return (Rect)GetValue(MapRegionProperty); }
            set { SetValue(MapRegionProperty, value); }
        }

        public Rect CameraViewPort
        {
            get { return (Rect)GetValue(CameraViewPortProperty); }
            set { SetValue(CameraViewPortProperty, value); }
        }

        public List<MapIcon> Icons
        {
            get { return (List<MapIcon>)GetValue(IconsProperty); }
            private set { SetValue(IconsProperty, value); }
        }

        public bool CameraRegionVisible
        {
            get { return (bool)GetValue(CameraRegionVisibleProperty); }
            set { SetValue(CameraRegionVisibleProperty, value); }
        }

        public MapArea MapAreaControl { get; private set; }
        public bool Mirror
        {
            get { return mirror; }
            set
            {
                if (value != mirror)
                {
                    // 新背景不区分镜像地图。
                }
                mirror = value;
            }
        }

        private UIMinimapResource resource;

        private TextBlock lblStreetName;
        private TextBlock lblMapName;

        private bool mirror;

        private Canvas canvas;
        private Border mapAreaBorder;
        private Border background;
        private Image imgMapMark;
        private ImageButton btnMin;
        private ImageButton btnMax;
        private ImageButton btnSmall;
        private ImageButton btnBig;
        private bool limitMapWidth;
        private readonly List<UIElement> rightButtons = new List<UIElement>();
        private int displayMode = 2;

        protected override void InitializeComponents()
        {
            this.resource = new UIMinimapResource();
            this.MinWidth = 185;
            this.MaxWidth = 1000;
            this.MaxHeight = 1000;
            this.canvas = new Canvas();
            this.canvas.Parent = this;
            this.Content = this.canvas;
            Border title = new Border { Height = 30, Background = Brushes.Transparent };
            title.SetBinding(Border.WidthProperty, new Binding(WidthProperty) { Source = this });
            this.SetDragTarget(title);

            this.mapAreaBorder = new Border();
            this.mapAreaBorder.Background = new SolidColorBrush(new ColorW(0, 0, 0, 255)) { Opacity = 160 / 255f };
            this.canvas.Children.Add(this.mapAreaBorder);
            this.background = new Border();
            this.background.IsHitTestVisible = false;
            this.canvas.Children.Add(this.background);
            this.canvas.Children.Add(title);
            MapArea mapArea = new MapArea();
            mapArea.Name = "mapArea";
            mapArea.SetBinding(MapArea.WidthProperty, new Binding(Border.WidthProperty) { Source = this.mapAreaBorder, Mode = BindingMode.TwoWay });
            mapArea.SetBinding(MapArea.HeightProperty, new Binding(Border.HeightProperty) { Source = this.mapAreaBorder, Mode = BindingMode.TwoWay });
            this.mapAreaBorder.Child = mapArea;
            this.SetBinding(MinimapCanvasProperty, new Binding("MinimapTexture") { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.SetBinding(MapRegionProperty, new Binding("MapRegion") { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.SetBinding(CameraViewPortProperty, new Binding("CameraViewPort") { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.SetBinding(IconsProperty, new Binding("Icons") { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.SetBinding(CameraRegionVisibleProperty, new Binding("CameraRegionVisible") { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.MapAreaControl = mapArea;

            this.imgMapMark = new Image();
            this.imgMapMark.SetBinding(Image.SourceProperty, new Binding("MapMark") { Source = this, Converter = new TextureImageConverter() });
            this.canvas.Children.Add(this.imgMapMark);
            TextBlock lblStreetName = new TextBlock();
            lblStreetName.Name = "lblStreetName";
            lblStreetName.Font = MapRenderFonts.MDMoris9Font11;
            lblStreetName.Foreground = new SolidColorBrush(new ColorW(212, 225, 229, 255));
            lblStreetName.SetBinding(TextBlock.TextProperty, new Binding("StreetName") { Source = this });
            this.canvas.Children.Add(lblStreetName);
            this.lblStreetName = lblStreetName;

            TextBlock lblMapName = new TextBlock();
            lblMapName.Name = "lblMapName";
            lblMapName.Font = MapRenderFonts.MDMoris9Font11;
            lblMapName.Foreground = Brushes.White;
            lblMapName.SetBinding(TextBlock.TextProperty, new Binding("MapName") { Source = this });
            this.canvas.Children.Add(lblMapName);
            this.lblMapName = lblMapName;

            this.btnMin = MapRenderButtonStyle.Create(ButtonStyle.MiniMap_Min);
            this.btnMin.Focusable = false;
            this.btnMin.Click += (_, _) => SetDisplayMode(this.displayMode - 1);
            Canvas.SetLeft(this.btnMin, 5);
            Canvas.SetTop(this.btnMin, 5);
            this.canvas.Children.Add(this.btnMin);

            this.btnMax = MapRenderButtonStyle.Create(ButtonStyle.MiniMap_Max);
            this.btnMax.Focusable = false;
            this.btnMax.Click += (_, _) => SetDisplayMode(this.displayMode + 1);
            Canvas.SetLeft(this.btnMax, 26);
            Canvas.SetTop(this.btnMax, 5);
            this.canvas.Children.Add(this.btnMax);

            this.btnSmall = MapRenderButtonStyle.Create(ButtonStyle.MiniMap_Small);
            this.btnSmall.Focusable = false;
            this.btnSmall.Click += (_, _) =>
            {
                this.limitMapWidth = true;
                CalcControlSize();
            };
            Canvas.SetLeft(this.btnSmall, 47);
            Canvas.SetTop(this.btnSmall, 5);
            this.canvas.Children.Add(this.btnSmall);

            this.btnBig = MapRenderButtonStyle.Create(ButtonStyle.MiniMap_Big);
            this.btnBig.Focusable = false;
            this.btnBig.Click += (_, _) =>
            {
                this.limitMapWidth = false;
                CalcControlSize();
            };
            Canvas.SetLeft(this.btnBig, 47);
            Canvas.SetTop(this.btnBig, 5);
            this.canvas.Children.Add(this.btnBig);

            ImageButton btnFilter = MapRenderButtonStyle.Create(ButtonStyle.MiniMap_Filter);
            btnFilter.Focusable = false;
            btnFilter.IsEnabled = false;
            Canvas.SetLeft(btnFilter, 0);
            Canvas.SetTop(btnFilter, 5);
            this.canvas.Children.Add(btnFilter);
            this.rightButtons.Add(btnFilter);

            ImageButton btnNpc = MapRenderButtonStyle.Create(ButtonStyle.MiniMap_Npc);
            btnNpc.Focusable = false;
            btnNpc.IsEnabled = false;
            Canvas.SetLeft(btnNpc, 0);
            Canvas.SetTop(btnNpc, 5);
            this.canvas.Children.Add(btnNpc);
            this.rightButtons.Add(btnNpc);

            ImageButton btnNavigation = MapRenderButtonStyle.Create(ButtonStyle.MiniMap_Navigation);
            btnNavigation.Focusable = false;
            btnNavigation.IsEnabled = false;
            Canvas.SetLeft(btnNavigation, 0);
            Canvas.SetTop(btnNavigation, 5);
            this.canvas.Children.Add(btnNavigation);
            this.rightButtons.Add(btnNavigation);

            TooltipImageButton btnMap = MapRenderButtonStyle.CreateTooltipImageButton(ButtonStyle.MiniMap_Map);
            btnMap.Focusable = false;
            btnMap.Click += (_, _) => this.WorldMapClick?.Invoke(this, EventArgs.Empty);
            btnMap.EnabledText = "클릭하면 월드맵을 열 수 있습니다.";
            btnMap.DisabledText = "월드맵을 이용할 수 없는 지역입니다.";
            btnMap.Placement = TooltipImageButton.TooltipPlacement.Button;
            Canvas.SetLeft(btnMap, 0);
            Canvas.SetTop(btnMap, 5);
            this.canvas.Children.Add(btnMap);
            this.rightButtons.Add(btnMap);

            TooltipImageButton btnTown = MapRenderButtonStyle.CreateTooltipImageButton(ButtonStyle.MiniMap_Town);
            btnTown.Focusable = false;
            btnTown.SetBinding(Button.IsEnabledProperty, new Binding("CanReturnToTown") { Source = this });
            btnTown.Click += (_, _) => this.ReturnToTownClick?.Invoke(this, EventArgs.Empty);
            btnTown.EnabledText = "클릭 시 #mapNameEulo 이동할 수 있습니다.";
            btnTown.DisabledText = "현재 위치에서는 사용할 수 없습니다.";
            btnTown.GetMapID = () => this.ReturnMapID;
            btnTown.Placement = TooltipImageButton.TooltipPlacement.Button;
            Canvas.SetLeft(btnTown, 0);
            Canvas.SetTop(btnTown, 5);
            this.canvas.Children.Add(btnTown);
            this.rightButtons.Add(btnTown);
            SetDisplayMode(2);
            base.InitializeComponents();
        }

        private void SetDisplayMode(int mode)
        {
            this.displayMode = Math.Max(0, Math.Min(2, mode));
            this.resource.LoadResource(Engine.Instance.AssetManager, this.displayMode);
            this.MinHeight = this.displayMode == 0 ? this.resource.C.Height : this.resource.NW.Height + this.resource.SW.Height;
            this.background.Background = this.displayMode == 0 ? (Brush)new LCRBrush { Resource = this.resource } : new NinePatchBrush { Resource = this.resource, PreserveBottomCornerWidths = true };
            this.btnMin.IsEnabled = this.displayMode > 0;
            this.btnMax.IsEnabled = this.displayMode < 2;
            CalcControlSize();
        }

        protected override void OnPropertyChanged(DependencyProperty property)
        {
            base.OnPropertyChanged(property);
            if (property == MinimapCanvasProperty || property == MapNameProperty || property == StreetNameProperty)
            {
                CalcControlSize();
            }
        }

        private void CalcControlSize()
        {
            if (this.lblMapName == null || this.btnMax == null || this.btnBig == null)
            {
                return;
            }
            bool collapsed = this.displayMode == 0;
            bool canResize = (this.MinimapCanvas?.Width ?? 0) > 210;
            bool useLimitedWidth = canResize && this.limitMapWidth;
            this.btnSmall.Visibility = !collapsed && canResize && !this.limitMapWidth ? Visibility.Visible : Visibility.Collapsed;
            this.btnBig.Visibility = !collapsed && canResize && this.limitMapWidth ? Visibility.Visible : Visibility.Collapsed;
            bool showNames = this.displayMode != 1;
            this.lblStreetName.Visibility = showNames ? Visibility.Visible : Visibility.Collapsed;
            this.lblMapName.Visibility = this.lblStreetName.Visibility;
            this.imgMapMark.Visibility = this.displayMode == 2 ? Visibility.Visible : Visibility.Collapsed;
            this.mapAreaBorder.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            Canvas.SetLeft(this.lblStreetName, collapsed ? 52 : 50);
            Canvas.SetTop(this.lblStreetName, collapsed ? 9 : 32);
            this.lblStreetName.Measure(new Size(double.MaxValue, double.MaxValue));
            Canvas.SetLeft(this.lblMapName, collapsed ? 52 + this.lblStreetName.DesiredSize.Width + 5 : 50);
            Canvas.SetTop(this.lblMapName, collapsed ? 9 : 50);
            this.lblMapName.Measure(new Size(double.MaxValue, double.MaxValue));
            Canvas.SetLeft(this.imgMapMark, 6);
            Canvas.SetTop(this.imgMapMark, 28);

            //计算边框
            int top = collapsed ? 30 : this.resource.N.Height;
            int bottom = collapsed ? 0 : this.resource.S.Height;
            int left = this.resource.W.Width, right = this.resource.E.Width;
            //计算实际大小
            int mapWidth = this.MinimapCanvas?.Width ?? 0;
            if (useLimitedWidth)
            {
                mapWidth = Math.Min(mapWidth, 210);
            }
            double width = collapsed ? 185 : mapWidth + left + right;
            if (showNames)
            {
                width = Math.Max(width, Math.Max(Canvas.GetLeft(this.lblStreetName) + this.lblStreetName.DesiredSize.Width, Canvas.GetLeft(this.lblMapName) + this.lblMapName.DesiredSize.Width) + (collapsed ? 115 : 9));
            }
            this.Width = MathHelper.Clamp((float)width, this.MinWidth, this.MaxWidth);
            this.Height = collapsed ? this.MinHeight : MathHelper.Clamp(Math.Min(this.MinimapCanvas?.Height ?? 0, 600) + top + bottom, this.MinHeight, this.MaxHeight);
            this.canvas.Width = this.Width;
            this.canvas.Height = this.Height;
            this.background.Width = this.Width;
            this.background.Height = this.Height;
            Canvas.SetLeft(this.mapAreaBorder, left);
            Canvas.SetTop(this.mapAreaBorder, top);
            this.MapAreaControl.Width = Math.Max(0, useLimitedWidth ? Math.Min(mapWidth, this.Width - left - right) : this.Width - left - right);
            this.MapAreaControl.Height = Math.Max(0, this.Height - top - bottom);
            for (int i = 0; i < this.rightButtons.Count; i++)
            {
                Canvas.SetLeft(this.rightButtons[i], this.Width - 26 - i * 21);
            }
        }

        public class MapArea : Control, ITooltipTarget
        {
            public MapArea()
            {
                iconRectCache = new List<IconRect>();
            }

            public TextureBase MinimapTexture { get; set; }
            public Rect MapRegion { get; set; }
            public Rect CameraViewPort { get; set; }
            public List<MapIcon> Icons { get; set; }
            public bool CameraRegionVisible { get; set; }

            private List<IconRect> iconRectCache;
            private PointF canvasPosCache;

            protected override void OnDraw(Renderer spriterenderer, double elapsedGameTime, float opacity)
            {
                base.OnDraw(spriterenderer, elapsedGameTime, opacity);

                if (this.MinimapTexture == null || this.MapRegion.Width <= 0 || this.MapRegion.Height <= 0)
                {
                    return;
                }

                var pos = this.RenderPosition;
                var size = this.RenderSize;
                spriterenderer.End();
                spriterenderer.BeginClipped(new Rect(pos.X, pos.Y, size.Width, size.Height));

                Matrix transform;
                Vector2 cameraPos;
                Vector2 cameraSize;
                //绘制canvas
                {
                    var canvas = this.MinimapTexture;
                    var mapRegion = this.MapRegion;

                    //计算世界坐标系到小地图坐标系的转换
                    transform = Matrix.CreateTranslation(-mapRegion.X, -mapRegion.Y, 0)
                            * Matrix.CreateScale((float)canvas.Width / mapRegion.Width, (float)canvas.Height / mapRegion.Height, 0);
                    var vp = this.CameraViewPort;
                    cameraPos = Vector2.Transform(new Vector2(vp.X, vp.Y), transform);
                    cameraSize = new Vector2(vp.Width * ((float)canvas.Width / mapRegion.Width), vp.Height * ((float)canvas.Height / mapRegion.Height));

                    //计算小地图显示位置
                    PointF canvasPos = new PointF();

                    if (this.Width >= canvas.Width)
                    {
                        canvasPos.X = (this.Width - canvas.Width) / 2;
                    }
                    else
                    {
                        float cameraCenterX = cameraPos.X + cameraSize.X / 2;
                        canvasPos.X = -MathHelper.Clamp(cameraCenterX - this.Width / 2, 0, canvas.Width - this.Width);
                    }
                    if (this.Height >= canvas.Height)
                    {
                        canvasPos.Y = (this.Height - canvas.Height) / 2;
                    }
                    else
                    {
                        float cameraCenterY = cameraPos.Y + cameraSize.Y / 2;
                        canvasPos.Y = -MathHelper.Clamp(cameraCenterY - this.Height / 2, 0, canvas.Height - this.Height);
                    }

                    this.canvasPosCache = canvasPos;
                    //计算全局坐标
                    canvasPos = new PointF(pos.X + canvasPos.X, pos.Y + canvasPos.Y);


                    transform *= Matrix.CreateTranslation(canvasPos.X, canvasPos.Y, 0);

                    //绘制小地图
                    spriterenderer.Draw(canvas, canvasPos, new Size(canvas.Width, canvas.Height), new ColorW(1f, 1f, 1f, opacity), false);
                }

                /* 绘制框线*/
                if (CameraRegionVisible)
                {
                    using (var gb = spriterenderer.CreateGeometryBuffer())
                    {
                        var pts = new List<PointF>();
                        pts.Add(new PointF(cameraPos.X, cameraPos.Y));
                        pts.Add(new PointF(cameraPos.X + cameraSize.X, cameraPos.Y));
                        pts.Add(new PointF(cameraPos.X + cameraSize.X, cameraPos.Y + cameraSize.Y));
                        pts.Add(new PointF(cameraPos.X, cameraPos.Y + cameraSize.Y));
                        pts.Add(pts[0]);
                        gb.FillColor(pts, GeometryPrimitiveType.LineStrip);

                        spriterenderer.DrawGeometryColor(gb,
                            new PointF(pos.X + canvasPosCache.X, pos.Y + canvasPosCache.Y),
                            new ColorW(255, 255, 0), opacity, 0f);
                    }
                }

                //绘制小图标
                Func<TextureBase, PointF, Rect> drawIconFunc = (texture, worldPos) =>
                {
                    var iconPos = Vector2.Transform(new Vector2(worldPos.X, worldPos.Y), transform);
                    var posF = new PointF(
                        Math.Round(iconPos.X - texture.Width / 2 - 0),
                        Math.Round(iconPos.Y - texture.Height / 2 - 5));
                    var iconSize = new Size(texture.Width, texture.Height);
                    spriterenderer.Draw(texture, posF, iconSize, new ColorW(1f, 1f, 1f, opacity), false);
                    return new Rect(posF.X - pos.X, posF.Y - pos.Y, iconSize.Width, iconSize.Height);
                };

                iconRectCache.Clear();
                foreach (var icon in this.Icons)
                {
                    switch (icon.IconType)
                    {
                        case IconType.Portal:
                            {
                                var texture = this.FindResource("portal") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.EnchantPortal:
                            {
                                var texture = this.FindResource("enchantportal") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.HiddenPortal:
                            {
                                var texture = this.FindResource("hiddenportal") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.Transport:
                            {
                                var texture = this.FindResource("transport") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.Npc:
                            {
                                var texture = this.FindResource("npc") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.EventNpc:
                            {
                                var texture = this.FindResource("eventnpc") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.Shop:
                            {
                                var texture = this.FindResource("shop") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.Trunk:
                            {
                                var texture = this.FindResource("trunk") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.ArrowUp:
                            {
                                var texture = this.FindResource("arrowup") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.Another:
                            {
                                var texture = this.FindResource("another") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;

                        case IconType.Mob:
                            {
                                var texture = this.FindResource($"mob_{icon.MobIconType}") as TextureBase;
                                if (texture != null)
                                {
                                    var rect = drawIconFunc(texture, icon.WorldPosition);
                                    iconRectCache.Add(new IconRect() { Rect = rect, Tooltip = icon.Tooltip });
                                }
                            }
                            break;
                    }
                }

                spriterenderer.EndClipped();
                spriterenderer.Begin();
            }

            public object GetTooltipTarget(PointF mouseLocation)
            {
                foreach (var iconRect in this.iconRectCache.Reverse<IconRect>())
                {
                    if (iconRect.Rect.Contains(mouseLocation))
                    {
                        return iconRect.Tooltip;
                    }
                }
                return null;
            }

            public void LoadWzResource()
            {
                var mapHelperNode = PluginBase.PluginManager.FindWz("Map/MapHelper.img/minimap")
                    ?? PluginBase.PluginManager.FindWz($"Base/{UnityLib.Classic.ClassicWzBridge.PrefabNodeName}/UI/UIMiniMap.prefab/UIMiniMap/_Components/1");
                Action<string> addResource = (key) =>
                {
                    Wz_Node resNode = mapHelperNode.Nodes[key];
                    var texture = UIHelper.LoadTexture(resNode);
                    if (texture != null)
                    {
                        this.Resources[key] = texture;
                    }
                };

                if (mapHelperNode != null)
                {
                    addResource("transport");
                    addResource("portal");
                    addResource("enchantportal");
                    addResource("hiddenportal");
                    addResource("npc");
                    addResource("eventnpc");
                    addResource("shop");
                    addResource("trunk");
                    addResource("arrowup");
                    addResource("another");
                }

                var mapHelperMobNode = mapHelperNode?.FindNodeByPath("mob");
                if (mapHelperMobNode != null)
                {
                    foreach (var mobIcon in mapHelperMobNode.Nodes)
                    {
                        var texture = UIHelper.LoadTexture(mobIcon);
                        if (texture != null)
                        {
                            this.Resources[$"mob_{mobIcon.Text}"] = texture;
                        }
                    }
                }
            }

            private struct IconRect
            {
                public Rect Rect;
                public object Tooltip;
            }
        }

        public class MapIcon
        {
            public IconType IconType { get; set; }
            public PointF WorldPosition { get; set; }
            public object Tooltip { get; set; }
            public string Tag { get; set; }
            public int MobIconType { get; set; }
        }

        public enum IconType
        {
            Unknown = 0,
            Portal,
            EnchantPortal,
            HiddenPortal,
            Transport,
            Npc,
            EventNpc,
            Shop,
            Trunk,
            ArrowUp,
            Another,
            Mob,
        }

        private sealed class UIMinimapResource : INinePatchResource<TextureBase>
        {
            public UIMinimapResource()
            {
                this.LoadResource(Engine.Instance.AssetManager);
            }

            /// <summary>
            /// 左上
            /// </summary>
            public TextureBase NW { get; set; }
            /// <summary>
            /// 上。
            /// </summary>
            public TextureBase N { get; set; }
            /// <summary>
            /// 右上。5
            /// </summary>
            public TextureBase NE { get; set; }

            /// <summary>
            /// 左。
            /// </summary>
            public TextureBase W { get; set; }
            /// <summary>
            /// 中。
            /// </summary>
            public TextureBase C { get; set; }
            /// <summary>
            /// 右。
            /// </summary>
            public TextureBase E { get; set; }

            /// <summary>
            /// 左下。
            /// </summary>
            public TextureBase SW { get; set; }
            /// <summary>
            /// 下。
            /// </summary>
            public TextureBase S { get; set; }
            /// <summary>
            /// 右下。
            /// </summary>
            public TextureBase SE { get; set; }

            public Microsoft.Xna.Framework.Point GetSize(TextureBase texture)
            {
                return new Microsoft.Xna.Framework.Point(texture.Width, texture.Height);
            }

            public void LoadResource(AssetManager assetManager, int mode = 2)
            {
                string prefix = "UIMap_img_MiniMap_" + (mode == 0 ? "Min" : mode == 1 ? "MinMap" : "MaxMap") + "_";
                this.W = assetManager.LoadTexture(null, prefix + "w");
                this.C = mode == 0 ? assetManager.LoadTexture(null, prefix + "c") : null;
                this.E = assetManager.LoadTexture(null, prefix + "e");
                if (mode != 0)
                {
                    this.NW = assetManager.LoadTexture(null, prefix + "nw");
                    this.N = assetManager.LoadTexture(null, prefix + "n");
                    this.NE = assetManager.LoadTexture(null, prefix + "ne");
                    this.SW = assetManager.LoadTexture(null, prefix + "sw");
                    this.S = assetManager.LoadTexture(null, prefix + "s");
                    this.SE = assetManager.LoadTexture(null, prefix + "se");
                }
            }
        }

        private class TextureImageConverter : IValueConverter
        {
            public object Convert(object value, Type target, object parameter, CultureInfo culture)
            {
                var texture = value as TextureBase;
                if (texture != null)
                {
                    return new BitmapImage() { Texture = texture };
                }
                return null;
            }

            public object ConvertBack(object value, Type target, object parameter, CultureInfo culture)
            {
                var image = value as BitmapImage;
                if (image != null)
                {
                    return image.Texture;
                }
                return null;
            }
        }
    }
}
