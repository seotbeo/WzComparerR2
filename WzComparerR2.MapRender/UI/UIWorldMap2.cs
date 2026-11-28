using EmptyKeys.UserInterface;
using EmptyKeys.UserInterface.Controls;
using EmptyKeys.UserInterface.Data;
using EmptyKeys.UserInterface.Input;
using EmptyKeys.UserInterface.Media;
using EmptyKeys.UserInterface.Media.Imaging;
using EmptyKeys.UserInterface.Renderers;
using SharpDX;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using WzComparerR2.Common;
using WzComparerR2.MapRender.Patches2;
using WzComparerR2.MapRender.UI.Styles;
using WzComparerR2.PluginBase;
using WzComparerR2.WzLib;
using MathHelper = Microsoft.Xna.Framework.MathHelper;
using Res = CharaSimResource.Resource;
using SystemInformation = System.Windows.Forms.SystemInformation;
using XnaColor = Microsoft.Xna.Framework.Color;

namespace WzComparerR2.MapRender.UI
{
    class UIWorldMap2 : WindowEx
    {
        public static readonly DependencyProperty CurrentWorldMapProperty = DependencyProperty.Register("CurrentWorldMap", typeof(WorldMapInfo), typeof(UIWorldMap2), new FrameworkPropertyMetadata(null));
        public static readonly DependencyProperty CurrentMapIDProperty = DependencyProperty.Register("CurrentMapID", typeof(int?), typeof(UIWorldMap2), new FrameworkPropertyMetadata(null));
        public static readonly DependencyProperty UseImageNameAsInfoNameProperty = DependencyProperty.Register("UseImageNameAsInfoName", typeof(bool), typeof(UIWorldMap2), new FrameworkPropertyMetadata(false));
        public static readonly DependencyProperty SelectedQuestLimitIndexProperty = DependencyProperty.Register("SelectedQuestLimitIndex", typeof(int), typeof(UIWorldMap2), new FrameworkPropertyMetadata(-1));
        public static readonly DependencyProperty SelectedFogIndexProperty = DependencyProperty.Register("SelectedFogIndex", typeof(int), typeof(UIWorldMap2), new FrameworkPropertyMetadata(-1));

        public UIWorldMap2() : base()
        {
            this.worldMaps = new ObservableCollection<WorldMapInfo>();

            this.CmbMaps.ItemsSource = this.worldMaps;

            //添加默认item样式
            var template = this.CmbMaps.FindResource(typeof(string)) as DataTemplate;
            if (template != null)
            {
                this.CmbMaps.Resources.Add(typeof(WorldMapInfo), template);
                this.CmbQuestList.Resources.Add(typeof(QuestLimitInfo), template);
                this.CmbFogList.Resources.Add(typeof(FogInfo), template);
            }

            //添加默认点击事件
            UIHelper.RegisterClickEvent(this.MapArea, (_, point) => this.MapArea.HitTest(point), this.OnMapAreaClick);
        }

        public bool IsDataLoaded { get; private set; }
        public ComboBox CmbMaps { get; private set; }
        public ComboBox CmbQuestList { get; private set; }
        public ComboBox CmbFogList { get; private set; }
        public WorldMapArea MapArea { get; private set; }
        public MapSpot SelectedMapSpot { get; private set; }
        public StringLinker StringLinker { get; set; }

        public event EventHandler<MapSpotEventArgs> MapSpotClick;

        private List<Button> buttons { get; } = new List<Button>();
        private ObservableCollection<WorldMapInfo> worldMaps;
        private ImageButton btnCurrentMap;
        private ImageButton btnBack;
        private MapInfoPanel mapInfoPanel;
        private MapSpot lastClickedMapSpot;
        private PointF lastMapSpotClickPosition;
        private int lastMapSpotClickTime;

        private WorldMapInfo BaseWorldMap { get; set; }
        protected WorldMapInfo ParentWorldMap => this.CurrentWorldMap?.ParentMap != null ? this.CurrentWorldMap.ParentMapInfo : null;

        public WorldMapInfo CurrentWorldMap
        {
            get { return (WorldMapInfo)this.GetValue(CurrentWorldMapProperty); }
            set { this.SetValue(CurrentWorldMapProperty, value); }
        }

        public int? CurrentMapID
        {
            get { return (int?)this.GetValue(CurrentMapIDProperty); }
            set { this.SetValue(CurrentMapIDProperty, value); }
        }

        public bool UseImageNameAsInfoName
        {
            get { return (bool)this.GetValue(UseImageNameAsInfoNameProperty); }
            set { this.SetValue(UseImageNameAsInfoNameProperty, value); }
        }

        protected override void InitializeComponents()
        {
            var canvasBackTexture = Engine.Instance.AssetManager.LoadTexture(null, "UIMap_img_WorldMap_backgrnd");
            this.Width = canvasBackTexture.Width;
            this.Height = canvasBackTexture.Height;

            var canvas = new Canvas { Width = this.Width, Height = this.Height };
            canvas.Background = new ImageBrush() { ImageSource = new BitmapImage() { Texture = canvasBackTexture }, Stretch = Stretch.None };
            canvas.Parent = this;
            this.Content = canvas;

            this.mapInfoPanel = new MapInfoPanel { Height = this.Height };
            this.mapInfoPanel.TeleportClick += (_, _) =>
            {
                this.HandleMapAreaClick(this.SelectedMapSpot, default(PointF), false);
            };
            AddControl(canvas, this.mapInfoPanel, 0, 0);

            Border title = new Border();
            title.Width = this.Width;
            title.Height = 20;
            title.Background = Brushes.Transparent;
            AddControl(canvas, title, 0, 0);
            this.SetDragTarget(title);

            InitializeMapArea(canvas, 198, 75);
            this.MapArea.AlignImageTopLeft = true;

            this.btnCurrentMap = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_GoToCurrentMap);
            btnCurrentMap.Click += (_, _) => JumpToCurrentMap();
            AddControl(canvas, btnCurrentMap, 205, 40);

            this.btnBack = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_GoToUpperWorldMap);
            btnBack.Click += BtnBack_Click;
            AddControl(canvas, btnBack, 247, 40);
            this.UpdateNavigationButtons();

            ImageButton btnNavigation = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_Navigation);
            btnNavigation.IsEnabled = false;
            AddControl(canvas, btnNavigation, 709, 40);

            ImageButton btnBookMark = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_BookMark);
            btnBookMark.IsEnabled = false;
            AddControl(canvas, btnBookMark, 751, 40);

            ImageButton btnSearch = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_Search);
            btnSearch.IsEnabled = false;
            AddControl(canvas, btnSearch, 793, 40);

            ImageButton btnClose = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_Close);
            btnClose.Click += BtnClose_Click;
            AddControl(canvas, btnClose, 829, 12);
            this.buttons.Add(btnClose);

            ComboBox cmbMaps = MapRenderComboBoxStyle.Create(ComboBoxStyle.ComboBox21);
            cmbMaps.SetBinding(ComboBox.SelectedItemProperty, new Binding(CurrentWorldMapProperty) { Source = this, Mode = BindingMode.TwoWay });
            AddControl(canvas, cmbMaps, 294, 42);
            this.CmbMaps = cmbMaps;

            ComboBox cmbFogList = MapRenderComboBoxStyle.Create(ComboBoxStyle.ComboBox21);
            cmbFogList.SetBinding(ComboBox.SelectedIndexProperty, new Binding(SelectedFogIndexProperty) { Source = this, Mode = BindingMode.TwoWay });
            AddControl(canvas, cmbFogList, 424, 42);
            this.CmbFogList = cmbFogList;

            ComboBox cmbQuestList = MapRenderComboBoxStyle.Create(ComboBoxStyle.ComboBox21);
            cmbQuestList.SetBinding(ComboBox.SelectedIndexProperty, new Binding(SelectedQuestLimitIndexProperty) { Source = this, Mode = BindingMode.TwoWay });
            AddControl(canvas, cmbQuestList, 554, 42);
            this.CmbQuestList = cmbQuestList;

            base.InitializeComponents();
        }

        private void InitializeMapArea(Canvas canvas, float left, float top)
        {
            WorldMapArea mapArea = new WorldMapArea();
            mapArea.Width = 640;
            mapArea.Height = 480;
            mapArea.InputBindings.Add(new InputBinding(new RelayCommand(MapArea_RightClick), new MouseGesture(MouseAction.RightClick)));
            Canvas.SetLeft(mapArea, left);
            Canvas.SetTop(mapArea, top);
            canvas.Children.Add(mapArea);
            this.SetBinding(CurrentWorldMapProperty, new Binding(Control.DataContextProperty) { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.SetBinding(CurrentMapIDProperty, new Binding("CurrentMapID") { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.SetBinding(SelectedQuestLimitIndexProperty, new Binding("SelectedQuestIndex") { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.SetBinding(SelectedFogIndexProperty, new Binding("SelectedFogIndex") { Source = mapArea, Mode = BindingMode.OneWayToSource });
            this.MapArea = mapArea;
        }

        protected override void OnPropertyChanged(DependencyProperty property)
        {
            base.OnPropertyChanged(property);
            this.UpdateWorldMapProperties(property);
            if (property == VisibilityProperty && this.Visibility != Visibility.Visible)
            {
                this.lastClickedMapSpot = null;
                this.CloseDropDowns();
            }
            if (property == CurrentWorldMapProperty || property == CurrentMapIDProperty)
            {
                this.lastClickedMapSpot = null;
            }
            if (property == CurrentMapIDProperty)
            {
                this.SetMapInfo(this.MapArea?.FindCurrentMapSpot(this.CurrentWorldMap, this.CurrentMapID));
            }
            if (property == CurrentWorldMapProperty || property == CurrentMapIDProperty || property == VisibilityProperty)
            {
                this.UpdateNavigationButtons();
            }
        }

        private void UpdateWorldMapProperties(DependencyProperty property)
        {

            if (property == CurrentMapIDProperty && this.IsDataLoaded)
            {
                this.UpdateBaseWorldMap();
            }

            if (property == CurrentWorldMapProperty)
            {
                if (this.CmbQuestList != null)
                {
                    var quests = this.CurrentWorldMap?.QuestLimit;
                    if (quests == null || quests.Count <= 0)
                    {
                        if (this.CmbQuestList.ItemsSource != null)
                        {
                            this.CmbQuestList.ItemsSource = null;
                        }
                        this.CmbQuestList.Visibility = Visibility.Hidden;
                    }
                    else
                    {
                        var dataSource = new List<object>();
                        dataSource.AddRange(quests);
                        dataSource.Add("(none)");
                        this.CmbQuestList.ItemsSource = dataSource;
                        this.CmbQuestList.SelectedIndex = 0;
                        this.CmbQuestList.Visibility = Visibility.Visible;
                    }
                }
                if (this.CmbFogList != null)
                {
                    var fogs = this.CurrentWorldMap?.Fog;
                    if (fogs == null || fogs.Count <= 0)
                    {
                        if (this.CmbFogList.ItemsSource != null)
                        {
                            this.CmbFogList.ItemsSource = null;
                        }
                        this.CmbFogList.Visibility = Visibility.Hidden;
                    }
                    else
                    {
                        var dataSource = new List<object>();
                        dataSource.AddRange(fogs);
                        dataSource.Add("(none)");
                        this.CmbFogList.ItemsSource = dataSource;
                        this.CmbFogList.SelectedIndex = 0;
                        this.CmbFogList.Visibility = Visibility.Visible;
                    }
                }
            }
        }

        public void LoadWzResource()
        {
            if (this.IsDataLoaded)
            {
                return;
            }

            Dictionary<string, string> nameDictionary = new Dictionary<string, string>();
            var uiNode = PluginBase.PluginManager.FindWz("UI/UIWindow2.img/WorldMap");
            foreach (var search in new[] { "worldSearch", "regionSearch1", "regionSearch2", "regionSearch3" })
            {
                var searchNode = uiNode?.FindNodeByPath("combo:" + search + "\\contents\\" + search);
                foreach (var unitNode in searchNode?.Nodes ?? new Wz_Node.WzNodeCollection(null))
                {
                    string dataValue = unitNode.Nodes["data"].GetValueEx<string>(null);
                    string stringValue = unitNode.Nodes["string"].GetValueEx<string>(null);
                    if (dataValue != null && stringValue != null)
                    {
                        nameDictionary.Add(dataValue, stringValue);
                    }
                }
            }

            //读取所有世界地图
            var worldmapNode = PluginBase.PluginManager.FindWz("Map/WorldMap");
            if (worldmapNode == null) //加载失败
            {
                return;
            }

            this.worldMaps.Clear();
            this.CurrentWorldMap = null;

            foreach (var imgNode in worldmapNode.Nodes)
            {
                var img = imgNode.GetNodeWzImage();
                Wz_Node node;
                if (img != null && img.TryExtract())
                {
                    var worldMapInfo = new WorldMapInfo();

                    //加载地图索引
                    node = img.Node.Nodes["info"];
                    if (node != null)
                    {
                        if (!this.UseImageNameAsInfoName)
                        {
                            worldMapInfo.Name = node.Nodes["WorldMap"].GetValueEx<string>(null);
                        }
                        worldMapInfo.ParentMap = node.Nodes["parentMap"].GetValueEx<string>(null);
                    }
                    if (string.IsNullOrEmpty(worldMapInfo.Name))
                    {
                        var m = Regex.Match(img.Name, @"^(.*)\.img$");
                        worldMapInfo.Name = m.Success ? m.Result("$1") : img.Name;
                    }

                    //加载地图名称
                    {
                        var m = Regex.Match(worldMapInfo.Name, @"^WorldMap(.+)$");
                        if (m.Success)
                        {
                            var stringNode = PluginBase.PluginManager.FindWz("String/WorldMap.img/" + m.Result("$1"));
                            worldMapInfo.DisplayName = stringNode?.Nodes["name"].GetValueEx<string>(null);
                        }
                    }

                    if (nameDictionary.ContainsKey(worldMapInfo.Name))
                    {
                        worldMapInfo.DisplayName = nameDictionary[worldMapInfo.Name];
                    }

                    //加载baseImg
                    node = img.Node.Nodes["BaseImg"]?.Nodes["0"];
                    if (node == null)
                    {
                        continue;
                    }
                    worldMapInfo.BaseImg = LoadTextureItem(node);

                    //加载地图列表
                    node = img.Node.Nodes["MapList"];
                    if (node != null)
                    {
                        // KMST 1125: the spot indices are not always continuous.
                        var spotNodes = node.Nodes.Select(child => new {
                                child,
                                index = int.TryParse(child.Text, out var nodeInex) ? nodeInex : -1,
                            }).Where(item => item.index > -1)
                            .OrderBy(item => item.index)
                            .Select(item => item.child);

                        foreach (var spotNode in spotNodes)
                        {
                            var spot = new MapSpot();
                            var location = spotNode.Nodes["spot"]?.GetValueEx<Wz_Vector>(null);
                            if (location != null)
                            {
                                spot.Spot = location.ToPointF();
                            }
                            else //兼容pre-bb的格式
                            {
                                spot.IsPreBB = true;
                                spot.Spot = new PointF(spotNode.Nodes["x"].GetValueEx<int>(0),
                                    spotNode.Nodes["y"].GetValueEx<int>(0));
                            }
                            spot.Type = spotNode.Nodes["type"].GetValueEx<int>(0);
                            spot.Title = spotNode.Nodes["title"].GetValueEx<string>(null);
                            spot.Desc = spotNode.Nodes["desc"].GetValueEx<string>(null);
                            spot.TownDesc = spotNode.Nodes["townDesc"].GetValueEx<string>(null);
                            spot.NoTooltip = spotNode.Nodes["noToolTip"].GetValueEx<int>(0) != 0;
                            spot.NoInfo = spotNode.Nodes["noInfo"].GetValueEx<int>(0) != 0;
                            var pathNode = spotNode.Nodes["path"];
                            if (pathNode != null)
                            {
                                spot.Path = LoadTextureItem(pathNode);
                            }
                            var mapNoNode = spotNode.Nodes["mapNo"];
                            if (mapNoNode != null)
                            {
                                foreach (var subNode in mapNoNode.Nodes)
                                {
                                    spot.MapNo.Add(subNode.GetValue<int>());
                                }
                            }
                            worldMapInfo.MapList.Add(spot);
                        }
                    }

                    //加载地图链接
                    node = img.Node.Nodes["MapLink"];
                    if (node != null)
                    {
                        foreach (var mapLinkNode in node.Nodes)
                        {
                            var link = new MapLink();
                            link.Index = int.Parse(mapLinkNode.Text);
                            link.Tooltip = mapLinkNode.Nodes["toolTip"].GetValueEx<string>(null);
                            link.Desc = mapLinkNode.Nodes["desc"].GetValueEx<string>(null);
                            var linkNode = mapLinkNode.Nodes["link"];
                            if (linkNode != null)
                            {
                                link.LinkMap = linkNode.Nodes["linkMap"].GetValueEx<string>(null);
                                var linkImgNode = linkNode.Nodes["linkImg"];
                                if (linkImgNode != null)
                                {
                                    link.LinkImg = LoadTextureItem(linkImgNode, true);
                                }
                            }
                            worldMapInfo.MapLinks.Add(link);
                        }
                    }

                    //KMST1070 加载阶段大地图
                    node = img.Node.Nodes["QuestLimit"];
                    if (node != null)
                    {
                        var qlNode = node.Nodes["default"];
                        if (qlNode != null)
                        {
                            worldMapInfo.QuestLimit.Add(this.LoadQuestLimit(qlNode));
                        }
                        for (int i = 0; ; i++)
                        {
                            qlNode = node.Nodes[i.ToString()];
                            if (qlNode == null)
                            {
                                break;
                            }

                            worldMapInfo.QuestLimit.Add(this.LoadQuestLimit(qlNode));
                        }
                    }

                    node = img.Node.Nodes["Fog"];
                    if (node != null)
                    {
                        for (int i = 0; ; i++)
                        {
                            var fogNode = node.Nodes[i.ToString()];
                            if (fogNode == null)
                            {
                                break;
                            }

                            worldMapInfo.Fog.Add(this.LoadFog(fogNode));
                        }
                    }

                    this.worldMaps.Add(worldMapInfo);
                }
            }

            //读取公共资源
            var worldMapResNode = PluginBase.PluginManager.FindWz("Map/MapHelper.img/worldMap");
            var mapImageNode = worldMapResNode?.Nodes["mapImage"];
            if (mapImageNode != null)
            {
                foreach (var imgNode in mapImageNode.Nodes)
                {
                    var texture = this.LoadTextureItem(imgNode);
                    var key = "mapImage/" + imgNode.Text;
                    this.Resources[key] = texture;
                }
            }

            var curPosNode = worldMapResNode?.Nodes["curPos"];
            if (curPosNode != null)
            {
                var frames = new List<KeyValuePair<TextureItem, int>>();
                for (int i = 0; curPosNode.Nodes[i.ToString()] != null; i++)
                {
                    var frameNode = curPosNode.Nodes[i.ToString()];
                    frames.Add(new KeyValuePair<TextureItem, int>(this.LoadTextureItem(frameNode), Math.Max(1, frameNode.Nodes["delay"].GetValueEx(120))));
                }
                this.Resources["curPos"] = frames;
            }

            var selectPosNode = worldMapResNode?.FindNodeByPath(@"selectPos\0");
            if (selectPosNode != null)
            {
                this.Resources["selectPos"] = this.LoadTextureItem(selectPosNode);
            }

            //处理当前地图信息
            foreach (var map in this.worldMaps)
            {
                if (map.ParentMap != null)
                {
                    map.ParentMapInfo = this.worldMaps.FirstOrDefault(_map => _map.Name == map.ParentMap);
                }
            }

            this.IsDataLoaded = true;
            this.UpdateBaseWorldMap();
            this.JumpToCurrentMap();
            this.SetMapInfo(this.MapArea.FindCurrentMapSpot(this.CurrentWorldMap, this.CurrentMapID));
        }

        private QuestLimitInfo LoadQuestLimit(Wz_Node node)
        {
            var questLimit = new QuestLimitInfo();
            questLimit.Name = node.Text;

            var baseImgNode = node.Nodes["0"];
            if (baseImgNode != null)
            {
                questLimit.BaseImg = this.LoadTextureItem(baseImgNode);
            }

            var openMapNode = node.Nodes["openMap"];
            if (openMapNode != null)
            {
                for (int i = 0; ; i++)
                {
                    var subNode = openMapNode.Nodes[i.ToString()];
                    if (subNode == null)
                    {
                        break;
                    }

                    var spotIndex = subNode.GetValue<int>();
                    questLimit.OpenMaps.Add(spotIndex);
                }
            }

            var closeMapNode = node.Nodes["closeMap"];
            if (closeMapNode != null)
            {
                for (int i = 0; ; i++)
                {
                    var subNode = closeMapNode.Nodes[i.ToString()];
                    if (subNode == null)
                    {
                        break;
                    }

                    var spotIndex = subNode.GetValue<int>();
                    questLimit.CloseMaps.Add(spotIndex);
                }
            }

            questLimit.IsDefault = node.Nodes["default"].GetValueEx(0) != 0;
            questLimit.Quest = node.Nodes["quest"].GetValueEx(0);
            questLimit.State = node.Nodes["state"].GetValueEx(0);
            questLimit.CloseMapImageType = node.Nodes["closeMapImageType"].GetValueEx<int?>(null);

            return questLimit;
        }

        private FogInfo LoadFog(Wz_Node node)
        {
            var fog = new FogInfo();
            fog.Name = node.Text;

            var imgNode = node.Nodes["0"];
            if (imgNode != null)
            {
                fog.Img = this.LoadTextureItem(imgNode);
                if (fog.Img != null)
                {
                    fog.Img.Origin.Y -= 20;
                    fog.Img.Z = 255;
                }
            }

            fog.Quest = node.Nodes["quest"].GetValueEx(0);
            fog.State = node.Nodes["qState"].GetValueEx(0);

            return fog;
        }

        public void JumpToCurrentMap()
        {
            this.CurrentWorldMap = this.BaseWorldMap;
        }

        private void UpdateBaseWorldMap()
        {
            if (this.CurrentMapID != null)
            {
                var mapID = this.CurrentMapID.Value;
                var query = this.worldMaps.Where(_map => _map.MapList.Any(_spot => _spot.MapNo.Contains(mapID)))
                    .Select(_map =>
                    {
                        HashSet<string> hs = new();
                        int level = 0;
                        for (var cur = _map; cur != null; cur = cur.ParentMapInfo)
                        {
                            if (!hs.Add(cur.Name)) break;
                            level++;
                        }
                        return new { map = _map, level = level };
                    })
                    .OrderByDescending(item => item.level);
                var suitMap = query.FirstOrDefault()?.map;
                if (suitMap != null)
                {
                    this.CurrentWorldMap = suitMap;
                    this.BaseWorldMap = suitMap;
                    return;
                }
            }
            this.CurrentWorldMap = this.worldMaps.FirstOrDefault();
            this.BaseWorldMap = this.CurrentWorldMap;
        }

        private TextureItem LoadTextureItem(Wz_Node node, bool loadHitMap = false)
        {
            var item = new TextureItem();
            var linkNode = node.GetLinkedSourceNode(PluginBase.PluginManager.FindWz);
            item.Texture = UIHelper.LoadTexture(linkNode);
            item.Z = node.Nodes["z"].GetValueEx<int>(0);
            var origin = node.Nodes["origin"]?.GetValueEx<Wz_Vector>(null);
            item.Origin = origin.ToPointF();
            if (item.Texture != null && loadHitMap)
            {
                item.HitMap = UIHelper.CreateHitMap(item.Texture.GetNativeTexture() as Microsoft.Xna.Framework.Graphics.Texture2D);
            }
            return item;
        }

        private void OnMapAreaClick(object obj, PointF mousePos, bool ctrlOn)
        {
            if (!(obj is MapSpot spot))
            {
                this.lastClickedMapSpot = null;
                this.HandleMapAreaClick(obj, mousePos, ctrlOn);
                return;
            }

            int now = Environment.TickCount;
            var size = SystemInformation.DoubleClickSize;
            bool isDoubleClick = this.lastClickedMapSpot == spot
                && unchecked((uint)(now - this.lastMapSpotClickTime)) <= SystemInformation.DoubleClickTime
                && Math.Abs(mousePos.X - this.lastMapSpotClickPosition.X) <= size.Width / 2f
                && Math.Abs(mousePos.Y - this.lastMapSpotClickPosition.Y) <= size.Height / 2f;

            this.SetMapInfo(spot);
            if (isDoubleClick)
            {
                this.lastClickedMapSpot = null;
                this.HandleMapAreaClick(obj, mousePos, ctrlOn);
            }
            else
            {
                this.lastClickedMapSpot = spot;
                this.lastMapSpotClickPosition = mousePos;
                this.lastMapSpotClickTime = now;
            }
        }

        private void HandleMapAreaClick(object obj, PointF mousePos, bool ctrlOn)
        {
            if (obj is MapLink)
            {
                var link = (MapLink)obj;
                var linkmapInfo = this.worldMaps.FirstOrDefault(map => map.Name == link.LinkMap);
                if (linkmapInfo != null)
                {
                    this.CurrentWorldMap = linkmapInfo;
                }
            }
            else if (obj is MapSpot)
            {
                var spot = (MapSpot)obj;
                if (spot.MapNo.Count > 0)
                {
                    this.MapSpotClick?.Invoke(this, new MapSpotEventArgs(spot.MapNo[0]));
                }
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            this.GoBack();
        }

        private void MapArea_RightClick(object obj)
        {
            this.GoBack();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Hide();
            this.DisableButtons();
        }

        private void DisableButtons()
        {
            foreach (var button in buttons)
            {
                button.IsEnabled = false;
            }
        }

        public void EnableButtons()
        {
            foreach (var button in buttons)
            {
                button.IsEnabled = true;
            }
            this.UpdateNavigationButtons();
        }

        private void GoBack()
        {
            var parentMap = this.ParentWorldMap;
            if (parentMap != null)
            {
                this.CurrentWorldMap = parentMap;
            }
        }

        public void SetMapInfo(MapSpot spot)
        {
            if (ReferenceEquals(this.SelectedMapSpot, spot))
            {
                return;
            }

            this.SelectedMapSpot = spot;
            if (this.MapArea != null)
            {
                this.MapArea.SelectedMapSpot = spot;
            }
            StringResult result = null;
            if (spot != null && spot.MapNo.Count > 0)
            {
                this.StringLinker?.StringMap.TryGetValue(spot.MapNo[0], out result);
            }
            this.mapInfoPanel?.SetMapSpot(spot, result, this.StringLinker);
        }

        private void UpdateNavigationButtons()
        {
            bool canNavigate = this.Visibility == Visibility.Visible && this.IsDataLoaded;
            if (this.btnCurrentMap != null)
            {
                this.btnCurrentMap.IsEnabled = canNavigate && this.CurrentWorldMap != this.BaseWorldMap;
            }
            if (this.btnBack != null)
            {
                this.btnBack.IsEnabled = canNavigate && this.ParentWorldMap != null && this.ParentWorldMap != this.CurrentWorldMap;
            }
        }

        public void CloseDropDowns()
        {
            if (!(this.Content is Canvas canvas))
            {
                return;
            }

            foreach (var control in canvas.Children)
            {
                if (control is ComboBox comboBox && comboBox.IsDropDownOpen)
                {
                    comboBox.IsDropDownOpen = false;
                }
            }
        }

        private static void AddControl(Canvas canvas, UIElement control, float left, float top)
        {
            Canvas.SetLeft(control, left);
            Canvas.SetTop(control, top);
            canvas.Children.Add(control);
        }

        public class WorldMapArea : Control, ITooltipTarget
        {
            public bool AlignImageTopLeft { get; set; }
            public bool ShowPathImage { get; set; }

            public WorldMapArea()
            {
                this.hitAreaCache = new List<DrawItem>();
            }

            public WorldMapInfo WorldMap { get; set; }
            public int? CurrentMapID { get; set; }
            public MapSpot SelectedMapSpot { get; set; }
            public int SelectedQuestIndex { get; set; }
            public int SelectedFogIndex { get; set; }

            private List<DrawItem> hitAreaCache;
            private double curPosTime;

            public object GetTooltipTarget(PointF mouseLocation)
            {
                var hitItem = HitTest(mouseLocation);
                switch(hitItem)
                {
                    case MapSpot spot:
                        return new UIWorldMap2.MapSpotTooltip()
                        {
                            Spot = spot
                        };

                    case MapLink link:
                        return new UIWorldMap2.MapLinkTooltip()
                        {
                            Link = link
                        };
                }
                return null;
            }

            public object HitTest(PointF position)
            {
                for (int i = this.hitAreaCache.Count - 1; i >= 0; i--)
                {
                    var item = this.hitAreaCache[i];
                    var pos = new PointF(position.X - item.Position.X, position.Y - item.Position.Y);
                    if (item.Target != null)
                    {
                        if (item.TextureItem.HitMap != null ? item.TextureItem.HitMap[(int)pos.X, (int)pos.Y]
                            : new Rect(0, 0, item.TextureItem.Texture.Width, item.TextureItem.Texture.Height).Contains(pos))
                        {
                            return item.Target;
                        }
                    }
                }
                return null;
            }

            public MapSpot FindCurrentMapSpot(WorldMapInfo worldMap, int? mapID)
            {
                if (worldMap == null || mapID == null)
                {
                    return null;
                }

                var baseImg = worldMap.BaseImg;
                var spotState = this.GetQuestSpotStates(worldMap, ref baseImg);
                return FindCurrentMapSpot(worldMap, mapID, spotState);
            }

            private static MapSpot FindCurrentMapSpot(WorldMapInfo worldMap, int? mapID, SpotState[] spotState)
            {
                if (mapID != null)
                {
                    for (int i = worldMap.MapList.Count - 1; i >= 0; i--)
                    {
                        var spot = worldMap.MapList[i];
                        if ((!spotState[i].IsOverride || spotState[i].IsVisible) && spot.MapNo.Contains(mapID.Value))
                        {
                            return spot;
                        }
                    }
                }
                return null;
            }

            private SpotState[] GetQuestSpotStates(WorldMapInfo curMap, ref TextureItem baseImg)
            {
                SpotState[] spotState = new SpotState[curMap.MapList.Count];

                if (curMap.QuestLimit != null && this.SelectedQuestIndex > -1 && this.SelectedQuestIndex < curMap.QuestLimit.Count)
                {
                    for (int i = 0; i <= this.SelectedQuestIndex; i++)
                    {
                        var quest = curMap.QuestLimit[i];
                        //重写底图
                        if (quest.BaseImg != null)
                        {
                            baseImg = quest.BaseImg;
                        }
                        else if (quest.IsDefault)
                        {
                            baseImg = curMap.BaseImg;
                        }
                        //重写spot属性

                        if (quest.IsDefault)
                        {
                            for (int j = 0; j < spotState.Length; j++)
                            {
                                spotState[j].IsOverride = true;
                                spotState[j].IsVisible = false;
                            }
                        }
                        foreach (var spotIndex in quest.CloseMaps)
                        {
                            spotState[spotIndex].IsOverride = true;
                            spotState[spotIndex].IsVisible = true;
                            spotState[spotIndex].IsOpen = false;
                            spotState[spotIndex].ImgType = quest.CloseMapImageType ?? -1;
                        }
                        foreach (var spotIndex in quest.OpenMaps)
                        {
                            spotState[spotIndex].IsOverride = true;
                            spotState[spotIndex].IsVisible = true;
                            spotState[spotIndex].IsOpen = true;
                            spotState[spotIndex].ImgType = -1;
                        }
                    }
                }
                return spotState;
            }

            protected override void OnDraw(Renderer spriterenderer, double elapsedGameTime, float opacity)
            {
                base.OnDraw(spriterenderer, elapsedGameTime, opacity);
                this.hitAreaCache.Clear();

                var curMap = this.DataContext as WorldMapInfo;
                if (curMap == null)
                {
                    return;
                }

                TextureItem baseImg = curMap.BaseImg;
                var spotState = this.GetQuestSpotStates(curMap, ref baseImg);

                var baseOrigin = new PointF((int)this.Width / 2, (int)this.Height / 2);
                if (this.AlignImageTopLeft)
                {
                    baseOrigin = baseImg?.Origin ?? new PointF();
                }
                else if (baseImg?.Texture != null)
                {
                    var baseImgRect = new Rect(baseOrigin.X - baseImg.Origin.X, baseOrigin.Y - baseImg.Origin.Y, baseImg.Texture.Width, baseImg.Texture.Height);
                    // workaround for CMS WorldMap177
                    int overflowThreshold = 10;
                    if (baseImgRect.Left < -overflowThreshold || baseImgRect.Right > this.Width + overflowThreshold
                        || baseImgRect.Top < -overflowThreshold || baseImgRect.Bottom > this.Height + overflowThreshold)
                    {
                        // draw baseImg aligned center by adjusting baseOrigin
                        PointF baseImgOriginNew = new PointF(baseImg.Texture.Width / 2, baseImg.Texture.Height / 2);
                        PointF originDiff = new PointF(baseImgOriginNew.X - baseImg.Origin.X, baseImgOriginNew.Y - baseImg.Origin.Y);
                        baseOrigin = new PointF(baseOrigin.X - originDiff.X, baseOrigin.Y - originDiff.Y);
                    }
                }

                var drawOrder = new List<DrawItem>();
                var addItem = new Action<TextureItem, object>((texture, obj) =>
                {
                    drawOrder.Add(new DrawItem() { Target = obj, TextureItem = texture });
                });

                //获取鼠标位置
                var mousePos = InputManager.Current.MouseDevice.GetPosition(this);
                var curSpot = FindCurrentMapSpot(curMap, this.CurrentMapID, spotState);
                MapSpot selectedSpot = null;

                //绘制底图
                if (baseImg != null)
                {
                    addItem(baseImg, null);
                }

                //绘制link
                foreach (var link in curMap.MapLinks)
                {
                    if (link.LinkImg != null)
                    {
                        var pos = new PointF(mousePos.X - (baseOrigin.X - link.LinkImg.Origin.X),
                           mousePos.Y - (baseOrigin.Y - link.LinkImg.Origin.Y));
                        if (link.LinkImg.HitMap?[(int)pos.X, (int)pos.Y] ?? false)
                        {
                            addItem(link.LinkImg, link);
                            break;
                        }
                    }
                }

                //绘制地图点
                for (int i = 0, i0 = curMap.MapList.Count; i < i0; i++)
                {
                    var spot = curMap.MapList[i];
                    int spotType = spot.Type;
                    if (spotState[i].IsOverride) //重写判定
                    {
                        if (!spotState[i].IsVisible)
                        {
                            continue;
                        }
                        if (!spotState[i].IsOpen) //close
                        {
                            if (spotState[i].ImgType > -1)
                            {
                                spotType = spotState[i].ImgType;
                            }
                        }
                    }

                    var texture = this.FindResource("mapImage/" + spotType) as TextureItem;
                    if (texture != null)
                    {
                        var item = new TextureItem()
                        {
                            Texture = texture.Texture,
                            Origin = new PointF(-spot.Spot.X + texture.Origin.X, -spot.Spot.Y + texture.Origin.Y),
                            Z = 128 + texture.Z
                        };
                        if (spot.IsPreBB && curMap.BaseImg != null) //pre-bb地图点调整
                        {
                            item.Origin.X += curMap.BaseImg.Origin.X;
                            item.Origin.Y += curMap.BaseImg.Origin.Y;
                        }
                        addItem(item, spot);

                        //判断鼠标位置绘制path
                        if (this.ShowPathImage && spot.Path != null)
                        {
                            var rect = new Rect(baseOrigin.X - item.Origin.X, baseOrigin.Y - item.Origin.Y, texture.Texture.Width, texture.Texture.Height);
                            if (rect.Contains(mousePos))
                            {
                                addItem(spot.Path, null);
                            }
                        }
                    }

                    if (spot == this.SelectedMapSpot)
                    {
                        selectedSpot = spot;
                    }
                }

                if (curMap.Fog != null && this.SelectedFogIndex > -1 && this.SelectedFogIndex < curMap.Fog.Count)
                {
                    for (int i = 0; i <= this.SelectedFogIndex; i++)
                    {
                        var fog = curMap.Fog[i];
                        //重写底图
                        if (fog.Img != null)
                        {
                            addItem(fog.Img, null);
                        }
                    }
                }

                //绘制当前地图标记
                if (curSpot != null)
                {
                    TextureItem posTexture = null;
                    if (this.FindResource("curPos") is List<KeyValuePair<TextureItem, int>> frames && frames.Count > 0)
                    {
                        this.curPosTime = (this.curPosTime + elapsedGameTime) % frames.Sum(frame => (double)frame.Value);
                        double time = this.curPosTime;
                        foreach (var frame in frames)
                        {
                            posTexture = frame.Key;
                            if (time < frame.Value)
                            {
                                break;
                            }
                            time -= frame.Value;
                        }
                    }
                    if (posTexture != null)
                    {
                        var item = new TextureItem()
                        {
                            Texture = posTexture.Texture,
                            Origin = new PointF(-curSpot.Spot.X + posTexture.Origin.X, -curSpot.Spot.Y + posTexture.Origin.Y),
                            Z = 255,
                        };
                        addItem(item, null);
                    }
                }

                if (selectedSpot != null && this.FindResource("selectPos") is TextureItem selectTexture && selectTexture.Texture != null)
                {
                    addItem(new TextureItem()
                    {
                        Texture = selectTexture.Texture,
                        Origin = new PointF(-selectedSpot.Spot.X + selectTexture.Origin.X, -selectedSpot.Spot.Y + selectTexture.Origin.Y),
                        Z = 256,
                    }, null);
                }

                //开始绘制
                foreach (var item in drawOrder.OrderBy(_item => _item.TextureItem.Z))
                {
                    var tex = item.TextureItem;
                    if (tex != null)
                    {
                        var pos = new PointF(baseOrigin.X - tex.Origin.X, baseOrigin.Y - tex.Origin.Y);
                        var size = new Size(tex.Texture.Width, tex.Texture.Height);
                        spriterenderer.Draw(tex.Texture,
                            new PointF(this.RenderPosition.X + pos.X, this.RenderPosition.Y + pos.Y),
                            size,
                            new ColorW(1f, 1f, 1f, opacity),
                            false);

                        item.Position = pos;
                        this.hitAreaCache.Add(item);
                    }
                }
            }

            private class DrawItem
            {
                public object Target;
                public PointF Position;
                public TextureItem TextureItem;
            }

            private struct SpotState
            {
                public bool IsOverride;
                public bool IsVisible;
                public bool IsOpen;
                public int ImgType;
            }
        }

        public class WorldMapInfo
        {
            public string Name { get; set; }
            public string DisplayName { get; set; }
            public string ParentMap { get; set; }
            public TextureItem BaseImg { get; set; }
            public List<MapSpot> MapList { get; private set; } = new List<MapSpot>();
            public List<MapLink> MapLinks { get; private set; } = new List<MapLink>();
            public List<QuestLimitInfo> QuestLimit { get; private set; } = new List<QuestLimitInfo>();
            public List<FogInfo> Fog { get; private set; } = new List<FogInfo>();

            //缓存数据
            public WorldMapInfo ParentMapInfo { get; set; }

            public override string ToString()
            {
                return this.DisplayName ?? this.Name ?? base.ToString();
            }
        }

        public class MapSpot
        {
            public PointF Spot { get; set; }
            public bool IsPreBB { get; set; }
            public int Type { get; set; }
            public TextureItem Path { get; set; }
            public string Title { get; set; }
            public string Desc { get; set; }
            public string TownDesc { get; set; }
            public List<int> MapNo { get; private set; } = new List<int>();
            public bool NoTooltip { get; set; }
            public bool NoInfo { get; set; }
            private MapSpotInfo _mapSpotInfo { get; set; }
            public MapSpotInfo MapSpotInfo => _mapSpotInfo ??= MapSpotInfo.Create(this);

            public override string ToString()
            {
                return string.Format("{0}, {1} maps, {2}", this.Title ?? "(null)", this.MapNo.Count, this.GetType().Name);
            }
        }

        public class MapSpotInfo
        {
            public bool IsTown { get; set; } = false;
            public bool IsIndividualHuntField { get; set; } = false;
            public int LvLimit { get; private set; } = 0;
            public int QrLimit { get; private set; } = 0;
            public int Barrier { get; private set; } = 0;
            public int BarrierArc { get; private set; } = 0;
            public int BarrierAut { get; private set; } = 0;
            public List<KeyValuePair<int, string>> MobList { get; } = new(); // int id, string lvText
            public List<KeyValuePair<int, bool>> NpcList { get; } = new(); // int id, bool hide

            public static MapSpotInfo Create(MapSpot spot)
            {
                var ret = new MapSpotInfo();
                if (spot == null || spot.MapNo.Count == 0) return ret;

                bool isTown = false, isIndividualHuntField = false;
                int lvLimit = 0, qrLimit = 0, barrier = 0, barrierArc = 0, barrierAut = 0;
                HashSet<int> mobs = new HashSet<int>();
                HashSet<int> npcs = new HashSet<int>();
                foreach (var mapNo in spot.MapNo)
                {
                    var infoNode = PluginBase.PluginManager.FindWz(string.Format("Map/Map/Map{0}/{1:D9}.img/info", mapNo / 100000000, mapNo));
                    if (infoNode != null)
                    {
                        isTown = isTown || infoNode.Nodes["town"].GetValueEx(0) != 0;
                        isIndividualHuntField = isIndividualHuntField || infoNode.Nodes["individualHuntField"].GetValueEx(0) != 0;
                        lvLimit = Math.Max(lvLimit, infoNode.Nodes["lvLimit"].GetValueEx(0));
                        if (qrLimit <= 0)
                        {
                            qrLimit = Math.Max(qrLimit, infoNode.Nodes["qrLimit"].GetValueEx(0));
                        }
                        barrier = Math.Max(barrier, infoNode.Nodes["barrier"].GetValueEx(0));
                        barrierArc = Math.Max(barrierArc, infoNode.Nodes["barrierArc"].GetValueEx(0));
                        barrierAut = Math.Max(barrierAut, infoNode.Nodes["barrierAut"].GetValueEx(0));
                    }

                    var mapInfo = PluginManager.FindWz(string.Format("Etc/MapObjectInfo.img/{0}", mapNo));
                    if (mapInfo != null)
                    {
                        var mobNode = mapInfo.Nodes["mob"];
                        if (mobNode != null)
                        {
                            foreach (var valNode in mobNode.Nodes)
                            {
                                int id = valNode.GetValueEx(0);
                                if (id > 0)
                                {
                                    mobs.Add(id);
                                }
                            }
                        }
                        var npcNode = mapInfo.Nodes["npc"];
                        if (npcNode != null)
                        {
                            foreach (var valNode in npcNode.Nodes)
                            {
                                int id = valNode.GetValueEx(0);
                                if (id > 0)
                                {
                                    npcs.Add(id);
                                }
                            }
                        }
                    }
                }

                ret.IsTown = isTown;
                ret.IsIndividualHuntField = isIndividualHuntField;
                ret.LvLimit = lvLimit;
                ret.QrLimit = qrLimit;
                ret.Barrier = barrier;
                ret.BarrierArc = barrierArc;
                ret.BarrierAut = barrierAut;

                if (mobs.Count > 0)
                {
                    foreach (var mobID in mobs)
                    {
                        var mobLevel = PluginManager.FindWz(string.Format("Mob/{0:D7}.img/info/level", mobID)).GetValueEx<int>(0);
                        var mobDescLevelForWorldMap = PluginManager.FindWz(string.Format("Mob/{0:D7}.img/info/descLevelforWorldmap", mobID)).GetValueEx<string>(null);
                        string mobLevelText = mobDescLevelForWorldMap ?? mobLevel.ToString();
                        ret.MobList.Add(new KeyValuePair<int, string>(mobID, mobLevelText));
                    }
                }
                if (npcs.Count > 0)
                {
                    foreach (var npcID in npcs)
                    {
                        var npcInfo = PluginManager.FindWz(string.Format("Npc/{0:D7}.img/info", npcID));
                        var hide = npcInfo?.Nodes["hide"].GetValueEx<int>(0) != 0;
                        var hideName = npcInfo?.Nodes["hideName"].GetValueEx<int>(0) != 0;
                        ret.NpcList.Add(new KeyValuePair<int, bool>(npcID, hide || hideName));
                    }
                }
                return ret;
            }
        }

        public class MapLink
        {
            public int Index { get; set; }
            public string Tooltip { get; set; }
            public string Desc { get; set; }
            public string LinkMap { get; set; }
            public TextureItem LinkImg { get; set; }
        }

        public class QuestLimitInfo
        {
            public string Name { get; set; }
            public TextureItem BaseImg { get; set; }
            public List<int> OpenMaps { get; private set; } = new List<int>();
            public List<int> CloseMaps { get; private set; } = new List<int>();
            public int Quest { get; set; }
            public int State { get; set; }
            public int? CloseMapImageType { get; set; }
            public bool IsDefault { get; set; }

            public override string ToString()
            {
                return this.Name;
            }
        }

        public class FogInfo
        {
            public string Name { get; set; }
            public TextureItem Img { get; set; }
            public int Quest { get; set; }
            public int State { get; set; }

            public override string ToString()
            {
                return this.Name;
            }
        }

        public class TextureItem
        {
            public TextureBase Texture;
            public PointF Origin;
            public int Z;
            public HitMap HitMap;
        }

        public readonly struct MapLifeTooltip : IEquatable<MapLifeTooltip>
        {
            public MapLifeTooltip(LifeItem.LifeType type, int id, string levelText = null)
            {
                this.Type = type;
                this.ID = id;
                this.LevelText = levelText;
            }

            public LifeItem.LifeType Type { get; }
            public int ID { get; }
            public string LevelText { get; }

            public bool Equals(MapLifeTooltip other)
            {
                return this.Type == other.Type && this.ID == other.ID;
            }

            public override bool Equals(object obj)
            {
                return obj is MapLifeTooltip other && this.Equals(other);
            }

            public override int GetHashCode()
            {
                return unchecked((int)this.Type * 397 ^ this.ID);
            }
        }

        public class MapSpotTooltip
        {
            public MapSpot Spot { get; set; }
        }

        public class MapLinkTooltip
        {
            public MapLink Link { get; set; }
        }

        public class MapSpotEventArgs : EventArgs
        {
            public MapSpotEventArgs(int mapID)
            {
                this.MapID = mapID;
            }

            public int MapID { get; private set; }
        }

        private sealed class MapInfoPanel : Canvas, ITooltipTarget
        {
            private readonly ImageButton btnTeleport;
            private readonly ImageButton btnPremiumTeleport;
            private readonly ImageButton btnNavigationStart;
            private readonly Image mapInfoCover;
            private readonly Image mapInfoNormal;
            private readonly Image mapNameNormal;
            private readonly Image fieldTypeTown;
            private readonly Image fieldTypeIndividualHunt;
            private readonly TextBlock TB_MapName;
            private readonly TextBlock TB_MapName_Cover;
            private readonly Canvas Canvas_MapDesc;
            private readonly Canvas Canvas_MapDesc_Cover;
            private readonly Canvas Canvas_MapLimitPanel;
            private readonly ScrollViewer mapCoverScrollViewer;
            private readonly ScrollViewer mapLifeScrollViewer;
            private Rect questLimitBounds;
            private string questLimitName;
            private readonly TooltipHelper.TextLayouter descriptionLayouter = new TooltipHelper.TextLayouter { DefaultColor = new XnaColor(171, 181, 187), CharacterWrapEnabled = true };

            public event RoutedEventHandler TeleportClick
            {
                add { this.btnTeleport.Click += value; }
                remove { this.btnTeleport.Click -= value; }
            }

            public MapInfoPanel()
            {
                this.Width = 175;
                this.Height = 441;
                this.Background = Brushes.Transparent;

                this.mapInfoCover = UIHelper.AddResourceImage(this, "UIMap_img_WorldMap_mapInfo_layer_mapInfoCover", 7, 28);
                this.mapInfoCover.IsHitTestVisible = false;

                this.mapInfoNormal = UIHelper.AddResourceImage(this, "UIMap_img_WorldMap_mapInfo_layer_mapInfoNormal", 7, 97);
                this.mapInfoNormal.IsHitTestVisible = false;

                this.mapNameNormal = UIHelper.AddResourceImage(this, "UIMap_img_WorldMap_mapInfo_layer_mapNameNormal", 7, 28);
                this.mapNameNormal.IsHitTestVisible = false;

                this.fieldTypeTown = UIHelper.AddResourceImage(this, "UIMap_img_WorldMap_mapInfo_fieldType_0", 16, 28);
                this.fieldTypeTown.IsHitTestVisible = false;

                this.fieldTypeIndividualHunt = UIHelper.AddResourceImage(this, "UIMap_img_WorldMap_mapInfo_fieldType_1", 16, 28);
                this.fieldTypeIndividualHunt.IsHitTestVisible = false;

                this.TB_MapName = UIHelper.AddLabel(this, MapRenderFonts.MDMoris9Font11, 20, 53, Brushes.White);
                this.TB_MapName_Cover = UIHelper.AddLabel(this, MapRenderFonts.NanumGothicExtraBold15, 21, 51, Brushes.White);
                UIHelper.AddLabel(this, MapRenderFonts.MDMoris9Font11, 119, 453, Brushes.White, text: "이용 가능");

                this.btnTeleport = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_Teleport);
                this.btnTeleport.IsEnabled = false;
                AddControl(this, this.btnTeleport, 11, 476);

                this.btnPremiumTeleport = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_PremiumTeleport1);
                this.btnPremiumTeleport.IsEnabled = false;
                AddControl(this, this.btnPremiumTeleport, 135, 476);

                this.btnNavigationStart = MapRenderButtonStyle.Create(ButtonStyle.WorldMap_NavigationStart);
                this.btnNavigationStart.IsEnabled = false;
                AddControl(this, this.btnNavigationStart, 11, 516);

                this.Canvas_MapDesc = new Canvas { Width = 143 };
                this.mapLifeScrollViewer = new ScrollViewer
                {
                    Width = 155,
                    Height = 280,
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(0),
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Template = MapRenderScrollBarStyle.Create(ScrollBarStyle.VScr111),
                    Content = this.Canvas_MapDesc,
                };
                this.mapLifeScrollViewer.ScrollChanged += (_, _) =>
                {
                    if (this.Canvas_MapDesc.Children.Count > 14)
                    {
                        float rowHeight = ((Canvas)this.Canvas_MapDesc.Children[0]).Height;
                        float offset = (float)Math.Round(this.mapLifeScrollViewer.VerticalOffset / rowHeight) * rowHeight;
                        if (Math.Abs(offset - this.mapLifeScrollViewer.VerticalOffset) > 0.01f)
                        {
                            this.mapLifeScrollViewer.ScrollToVerticalOffset(offset);
                        }
                    }
                };
                this.mapLifeScrollViewer.PreviewMouseWheel += (_, e) =>
                {
                    if (this.Canvas_MapDesc.Children.Count > 14)
                    {
                        float rowHeight = ((Canvas)this.Canvas_MapDesc.Children[0]).Height;
                        this.mapLifeScrollViewer.ScrollToVerticalOffset(this.mapLifeScrollViewer.VerticalOffset - Math.Sign(e.Delta) * rowHeight);
                    }
                    e.Handled = true;
                };
                AddControl(this, this.mapLifeScrollViewer, 16, 145);

                this.Canvas_MapDesc_Cover = new Canvas { Width = 138, IsHitTestVisible = false };
                this.mapCoverScrollViewer = new ScrollViewer
                {
                    Width = 150,
                    Height = 310,
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(0),
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Template = MapRenderScrollBarStyle.Create(ScrollBarStyle.VScr111),
                    Content = this.Canvas_MapDesc_Cover,
                };
                AddControl(this, this.mapCoverScrollViewer, 21, 116);

                this.Canvas_MapLimitPanel = new Canvas { Height = 18, IsHitTestVisible = false };
                AddControl(this, this.Canvas_MapLimitPanel, 14, 101);

                this.SetMapSpot(null, null, null);
            }

            public void SetMapSpot(MapSpot spot, StringResult sr, StringLinker stringLinker)
            {
                bool useCover = spot?.NoInfo ?? true;
                this.btnTeleport.IsEnabled = spot != null && spot.MapNo.Count > 0;

                string streetName = spot?.Title ?? sr?["streetName"] ?? string.Empty;
                string mapName = spot?.Title ?? sr?["mapName"] ?? string.Empty;
                string mapDesc = sr?["mapDesc"] ?? string.Empty;

                Visibility coverVisibility = useCover ? Visibility.Visible : Visibility.Collapsed;
                Visibility infoVisibility = useCover ? Visibility.Collapsed : Visibility.Visible;

                if (useCover)
                {
                    this.fieldTypeTown.Visibility = Visibility.Collapsed;
                    this.fieldTypeIndividualHunt.Visibility = Visibility.Collapsed;

                    this.mapInfoCover.Visibility = coverVisibility;
                    this.mapInfoNormal.Visibility = infoVisibility;
                    this.TB_MapName_Cover.Text = UIHelper.CompactText(streetName, 150, this.TB_MapName_Cover.Font);
                    this.SetCoverDescription(spot?.Desc ?? mapDesc, spot?.TownDesc);
                }
                else
                {
                    var spotInfo = spot?.MapSpotInfo;
                    if (spotInfo?.IsTown == true)
                    {
                        this.fieldTypeTown.Visibility = Visibility.Visible;
                        this.fieldTypeIndividualHunt.Visibility = Visibility.Collapsed;
                    }
                    else if (spotInfo?.IsIndividualHuntField == true)
                    {
                        this.fieldTypeTown.Visibility = Visibility.Collapsed;
                        this.fieldTypeIndividualHunt.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        this.fieldTypeTown.Visibility = Visibility.Collapsed;
                        this.fieldTypeIndividualHunt.Visibility = Visibility.Collapsed;
                    }

                    this.mapInfoCover.Visibility = coverVisibility;
                    this.mapInfoNormal.Visibility = infoVisibility;
                    this.TB_MapName.Text = UIHelper.CompactText(mapName, 130, this.TB_MapName.Font);
                    this.SetMapLimit(spot, stringLinker);
                    this.SetMapLife(spot, stringLinker);
                }
                this.mapNameNormal.Visibility = infoVisibility;
                this.TB_MapName.Visibility = infoVisibility;
                this.TB_MapName_Cover.Visibility = coverVisibility;
                this.Canvas_MapLimitPanel.Visibility = infoVisibility;
                this.Canvas_MapDesc.Visibility = infoVisibility;
                this.Canvas_MapDesc_Cover.Visibility = coverVisibility;
                this.mapCoverScrollViewer.Visibility = coverVisibility;
                this.mapLifeScrollViewer.Visibility = infoVisibility;
            }

            private void SetMapLife(MapSpot spot, StringLinker stringLinker)
            {
                this.Canvas_MapDesc.Children.Clear();
                this.Canvas_MapDesc.Height = 0;
                this.mapLifeScrollViewer.ScrollToTop();
                this.mapLifeScrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                if (spot == null)
                {
                    return;
                }

                var info = spot.MapSpotInfo;
                foreach (var mob in info.MobList)
                {
                    StringResult sr = null;
                    stringLinker?.StringMob.TryGetValue(mob.Key, out sr);
                    this.AddMapLife("lifeMob", $"{sr?.Name ?? mob.Key.ToString()}(Lv.{mob.Value})", "#fcffff0066#", new MapLifeTooltip(LifeItem.LifeType.Mob, mob.Key, mob.Value));
                }
                HashSet<string> addedNpc = new HashSet<string>();
                foreach (var npc in info.NpcList)
                {
                    if (npc.Value) continue; // hide
                    StringResult sr = null;
                    stringLinker?.StringNpc.TryGetValue(npc.Key, out sr);
                    var npcName = sr?.Name ?? npc.Key.ToString();
                    if (addedNpc.Add(npcName))
                    {
                        this.AddMapLife("lifeNpc", npcName, "#fcff66ffff#", new MapLifeTooltip(LifeItem.LifeType.Npc, npc.Key));
                    }
                }
                if (this.Canvas_MapDesc.Children.Count > 0)
                {
                    float rowHeight = ((Canvas)this.Canvas_MapDesc.Children[0]).Height;
                    this.mapLifeScrollViewer.Height = rowHeight * 14;
                    this.mapLifeScrollViewer.VerticalScrollBarVisibility = this.Canvas_MapDesc.Children.Count > 14
                        ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
                }
            }

            private void AddMapLife(string lifeType, string text, string normalColor, MapLifeTooltip tooltip)
            {
                string assetPrefix = $"UIMap_img_WorldMap_mapInfo_{lifeType}_";

                var row = new MapLifeRow(tooltip) { Background = Brushes.Transparent };

                var background = UIHelper.AddResourceImage(row, assetPrefix + "mouseOverBase", 0, 0);
                background.IsHitTestVisible = false;
                background.Visibility = Visibility.Collapsed;
                row.Width = background.Width;
                row.Height = background.Height;

                var icon = UIHelper.AddResourceImage(row, assetPrefix + "icon", 0, 0);
                icon.IsHitTestVisible = false;

                var textCanvas = new Canvas { Width = row.Width - 22, Height = row.Height - 4, IsHitTestVisible = false };
                AddControl(row, textCanvas, 22, 4);

                var font = MapRenderFonts.MDMoris9Font11;
                text = UIHelper.CompactText(text, textCanvas.Width, font);
                var nativeFont = (IWcR2Font)font.GetNativeFont();

                void SetText(string color)
                {
                    textCanvas.Children.Clear();
                    int y = 0;
                    var blocks = this.descriptionLayouter.LayoutFormatText(nativeFont, color + text + "#k", (int)textCanvas.Width, ref y, 18);
                    UIHelper.AddTextBlocks(textCanvas, blocks);
                }

                SetText(normalColor);
                row.MouseEnter += (_, _) =>
                {
                    background.Visibility = Visibility.Visible;
                    SetText("#fcffffffff#");
                };
                row.MouseLeave += (_, _) =>
                {
                    background.Visibility = Visibility.Collapsed;
                    SetText(normalColor);
                };

                AddControl(this.Canvas_MapDesc, row, 0, this.Canvas_MapDesc.Height);
                this.Canvas_MapDesc.Height += row.Height;
            }

            private void SetMapLimit(MapSpot spot, StringLinker stringLinker)
            {
                const string assetPrefix = "UIMap_img_WorldMap_mapInfo_mapLimit_";
                const int intervalX = 53;
                this.Canvas_MapLimitPanel.Children.Clear();
                this.Canvas_MapLimitPanel.Visibility = Visibility.Collapsed;
                this.questLimitName = null;
                if (spot == null)
                {
                    return;
                }

                MapSpotInfo mapSpotInfo = spot.MapSpotInfo;

                int left = 0;
                float width = 0;
                var numbers = new List<KeyValuePair<int, int>>();
                void AddLimit(int type, int value)
                {
                    var icon = UIHelper.AddResourceImage(this.Canvas_MapLimitPanel, assetPrefix + type + "_0", left, 0);
                    icon.IsHitTestVisible = false;
                    width = Math.Max(width, left + icon.Width);
                    if (type == 1)
                    {
                        this.questLimitBounds = new Rect(14 + left, 101, icon.Width, icon.Height);
                        if (stringLinker != null && stringLinker.StringQuest.TryGetValue(value, out var quest))
                        {
                            this.questLimitName = quest["name"];
                        }
                    }
                    else if (value >= 0)
                    {
                        numbers.Add(new KeyValuePair<int, int>(left + 40, value));
                    }
                    left += intervalX;
                }

                if (mapSpotInfo.LvLimit > 0)
                {
                    AddLimit(0, mapSpotInfo.LvLimit);
                }
                if (mapSpotInfo.QrLimit > 0)
                {
                    AddLimit(1, mapSpotInfo.QrLimit);
                }
                if (mapSpotInfo.Barrier > 0)
                {
                    AddLimit(2, mapSpotInfo.Barrier);
                }
                if (mapSpotInfo.BarrierArc > 0)
                {
                    AddLimit(3, mapSpotInfo.BarrierArc);
                }
                if (mapSpotInfo.BarrierAut > 0)
                {
                    AddLimit(4, mapSpotInfo.BarrierAut);
                }

                foreach (var number in numbers)
                {
                    float digitRight = number.Key;
                    string digits = number.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    for (int i = digits.Length - 1; i >= 0; i--)
                    {
                        var image = UIHelper.AddResourceImage(this.Canvas_MapLimitPanel, assetPrefix + "num_" + digits[i], 0, 5);
                        image.IsHitTestVisible = false;
                        digitRight -= image.Width;
                        Canvas.SetLeft(image, digitRight);
                    }
                    width = Math.Max(width, number.Key);
                }

                this.Canvas_MapLimitPanel.Width = width;
                this.Canvas_MapLimitPanel.Visibility = left > 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            public object GetTooltipTarget(PointF mouseLocation)
            {
                return this.Canvas_MapLimitPanel.Visibility == Visibility.Visible &&
                    !string.IsNullOrEmpty(this.questLimitName)
                    && this.questLimitBounds.Contains(mouseLocation) ? this.questLimitName : null;
            }

            private void SetCoverDescription(string description, string townDescription)
            {
                this.Canvas_MapDesc_Cover.Children.Clear();
                this.Canvas_MapDesc_Cover.Height = 0;
                this.mapCoverScrollViewer.ScrollToTop();

                if (!string.IsNullOrEmpty(townDescription))
                {
                    description += "\n#fcffd1ff32#" + townDescription + "#k";
                }
                if (string.IsNullOrEmpty(description))
                {
                    return;
                }

                var font = (IWcR2Font)MapRenderFonts.MDMoris9Font11.GetNativeFont();
                int lineHeight = 18;
                int width = (int)this.Canvas_MapDesc_Cover.Width;
                int y = 0;
                var blocks = this.descriptionLayouter.LayoutFormatText(font, description, width, ref y, lineHeight);
                UIHelper.AddTextBlocks(this.Canvas_MapDesc_Cover, blocks);
                this.Canvas_MapDesc_Cover.Height = Math.Max(y, blocks.Length > 0
                    ? blocks.Max(block => block.Position.Y + block.Font.MeasureString(block.Text).Y) : 0);
            }

            private sealed class MapLifeRow : Canvas, ITooltipTarget
            {
                private readonly object tooltip;

                public MapLifeRow(MapLifeTooltip tooltip)
                {
                    this.tooltip = tooltip;
                }

                public object GetTooltipTarget(PointF mouseLocation)
                {
                    return this.tooltip;
                }
            }
        }
    }
}
