using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using WzComparerR2.WzLib;
using WzComparerR2.MapRender.Particles;
using WzComparerR2.Common;
using WzComparerR2.MapRender.Effects;
using WzComparerR2.MapRender.Patches2;
using WzComparerR2.PluginBase;
using WzComparerR2.Animation;
using WzComparerR2.Rendering;

namespace WzComparerR2.MapRender
{
    public class MapData
    {
        public MapData(IRandom random)
        {
            this.Scene = new MapScene();
            this.MiniMap = new MiniMap();
            this.Tooltips = new List<TooltipItem>();
            this.MapEvents = new List<MapEvent>();
            this.FootholdManager = new FootholdManager();
            this.Date = DateTime.Now;

            this.random = random;
        }

        #region 基本信息
        public int? ID { get; set; }
        public string Name { get; set; }
        public int? Link { get; set; }
        public Rectangle VRect { get; set; }
        public string MapMark { get; set; }
        public string Bgm { get; set; }
        private readonly List<BgmRegion> bgmRegions = new List<BgmRegion>();
        internal IReadOnlyList<BgmRegion> BgmRegions => this.bgmRegions;

        internal sealed class BgmRegion
        {
            public Point LT;
            public Point RB;
            public string Bgm;
        }

        public bool IsTown { get; set; }
        public bool CanFly { get; set; }
        public bool CanSwim { get; set; }
        public int? ReturnMap { get; set; }
        public bool HideMinimap { get; set; }
        public int FieldLimit { get; set; }
        public string FieldScript { get; set; }

        public MiniMap MiniMap { get; private set; }
        public MapLight Light { get; private set; }
        #endregion

        public MapScene Scene { get; private set; }
        public IList<TooltipItem> Tooltips { get; private set; }
        public List<MapEvent> MapEvents { get; private set; }
        public FootholdManager FootholdManager { get; private set; }
        public DateTime Date { get; set; }
        public bool EnableMobMovement
        {
            get { return enableMobMovement; }
            set
            {
                if (enableMobMovement == value)
                {
                    return;
                }

                enableMobMovement = value;
                var hs = new HashSet<int>();
                foreach (var life in this.Scene.Mobs)
                {
                    if (life.Controller != null)
                    {
                        if (!value && life.Controller.CanDie)
                        {
                            if (!hs.Add(life.Controller.ID))
                            {
                                life.Controller.PlayRegenSound = false; // 소리 테러 방지
                                life.Controller.PlayDieSound = false; // 소리 테러 방지
                            }
                            life.Controller.SetDied(blockRevive: true);
                        }
                        life.Controller.EnableMovement(value);
                    }
                }
            }
        }
        public bool EnableMobDownJump
        {
            get { return enableMobDownJump; }
            set
            {
                if (enableMobDownJump == value)
                {
                    return;
                }

                enableMobDownJump = value;
                foreach (var life in this.Scene.Mobs)
                {
                    if (life.Controller != null)
                    {
                        life.Controller.DownJumpEnabled = value;
                    }
                }
            }
        }
        public SoundEffectPlayer SoundEffPlayer;
        public Action<SceneItem> LoadSceneItemResource;
        internal MapRenderTimer Timer { get; set; }
        public Action<string> ParticleLoadLogger;

        private readonly IRandom random;
        private bool enableMobMovement;
        private bool enableMobDownJump = false;
        private List<Tuple<SceneItem, int, int>> moveLayerQueue = new();
        private List<Tuple<SceneItem, int>> addToLayerQueue = new();
        private List<SceneItem> removeFromLayerQueue = new();
        private readonly List<MobProjectileItem> projectiles = new List<MobProjectileItem>();
        private readonly Dictionary<int, Music.Handle> sharedMobSoundHandles = new Dictionary<int, Music.Handle>();

        public void Load(Wz_Node mapImgNode, ResourceLoader resLoader)
        {
            var infoNode = mapImgNode.Nodes["info"];
            if (infoNode == null)
            {
                throw new Exception("Cannot find map info node.");
            }

            //试图读取ID
            LoadIDOrName(mapImgNode);
            //加载基本信息
            LoadInfo(infoNode);
            LoadBgmRegions();
            //读取link
            if (this.Link != null && !FindMapByID(this.Link.Value, out mapImgNode))
            {
                throw new Exception("Cannot find or extract map link node.");
            }

            //加载小地图
            Wz_Node node;
            if (!string.IsNullOrEmpty(this.MapMark))
            {
                node = PluginManager.FindWz("Map\\MapHelper.img\\mark\\" + this.MapMark)?.GetLinkedSourceNode(PluginManager.FindWz);
                if (node != null)
                {
                    node = node.GetLinkedSourceNode(PluginManager.FindWz);
                    this.MiniMap.MapMark = resLoader.Load<Texture2D>(node);
                }
            }
            if ((node = mapImgNode.Nodes["miniMap"]) != null)
            {
                LoadMinimap(node, resLoader);
            }

            //加载地图元件
            if ((node = mapImgNode.Nodes["back"]) != null)
            {
                LoadBack(node);
            }
            for (int i = 0; i <= 7; i++)
            {
                if ((node = mapImgNode.Nodes[i.ToString()]) != null)
                {
                    LoadLayer(node, i);
                }
            }
            if ((node = mapImgNode.Nodes["foothold"]) != null)
            {
                this.FootholdManager = new FootholdManager();
                this.Scene.FootholdContainerById.Clear();
                int groupIndex = 0;
                for (int i = 0; i <= 7; i++)
                {
                    var fhLevel = node.Nodes[i.ToString()];
                    if (fhLevel != null)
                    {
                        LoadFoothold(fhLevel, i, ref groupIndex);
                    }
                }
                FootholdManager.Build();
            }
            if ((node = mapImgNode.Nodes["life"]) != null)
            {
                LoadLife(node);
            }
            if ((node = mapImgNode.Nodes["reactor"]) != null)
            {
                LoadReactor(node);
            }
            if ((node = mapImgNode.Nodes["portal"]) != null)
            {
                LoadPortal(node);
            }
            if ((node = mapImgNode.Nodes["ladderRope"]) != null)
            {
                LoadLadderRope(node);
            }
            if ((node = mapImgNode.Nodes["skyWhale"]) != null)
            {
                LoadSkyWhale(node);
            }
            if ((node = mapImgNode.Nodes["illuminantCluster"]) != null)
            {
                LoadIlluminantCluster(node);
            }
            if ((node = mapImgNode.Nodes["ToolTip"]) != null)
            {
                LoadTooltip(node);
            }
            if ((node = mapImgNode.Nodes["particle"]) != null)
            {
                LoadParticle(node);
            }
            if ((node = mapImgNode.Nodes["light"]) != null)
            {
                LoadLight(node);
            }
            if ((node = mapImgNode.Nodes["effect"]) != null)
            {
                LoadMapEvents(node);
            }

            //计算地图大小
            CalcMapSize();
        }

        private void LoadIDOrName(Wz_Node mapImgNode)
        {
            var m = Regex.Match(mapImgNode.Text, @"(\d{9})\.img");
            if (m.Success)
            {
                this.ID = int.Parse(m.Result("$1"));
            }
            this.Name = mapImgNode.Text;
        }

        private void LoadInfo(Wz_Node infoNode)
        {
            int l = infoNode.Nodes["VRLeft"].GetValueEx(0),
                t = infoNode.Nodes["VRTop"].GetValueEx(0),
                r = infoNode.Nodes["VRRight"].GetValueEx(0),
                b = infoNode.Nodes["VRBottom"].GetValueEx(0);
            this.VRect = new Rectangle(l, t, r - l, b - t);
            this.Bgm = infoNode.Nodes["bgm"].GetValueEx<string>(null);
            this.Link = infoNode.Nodes["link"].GetValueEx<int>();
            this.MapMark = infoNode.Nodes["mapMark"].GetValueEx<string>(null);

            this.IsTown = infoNode.Nodes["town"].GetValueEx(false);
            this.CanFly = infoNode.Nodes["fly"].GetValueEx(false);
            this.CanSwim = infoNode.Nodes["swim"].GetValueEx(false);
            this.ReturnMap = infoNode.Nodes["returnMap"].GetValueEx<int>();
            this.HideMinimap = infoNode.Nodes["hideMinimap"].GetValueEx(false);
            this.FieldLimit = infoNode.Nodes["fieldLimit"].GetValueEx(0);
            this.FieldScript = infoNode.Nodes["fieldScript"].GetValueEx<string>(null);
        }

        private void LoadBgmRegions()
        {
            this.bgmRegions.Clear();
            if (this.ID / 100 != 9932670)
            {
                return;
            }
            var node = PluginManager.FindWz($@"Etc\MinigameClient.img\DimensionTower\fieldList\{this.ID}\bgmRegions")
                ?? PluginManager.FindWz($@"Etc\MinigameClient.img\reverseDimensionTower\fieldList\{this.ID}\bgmRegions");
            if (node == null)
            {
                return;
            }
            foreach (var region in node.Nodes)
            {
                this.bgmRegions.Add(new BgmRegion
                {
                    LT = region.FindNodeByPath("lt").GetValueEx<Wz_Vector>(new Wz_Vector(0, 0)).ToPoint(),
                    RB = region.FindNodeByPath("rb").GetValueEx<Wz_Vector>(new Wz_Vector(0, 0)).ToPoint(),
                    Bgm = region.FindNodeByPath("bgm").GetValueEx<string>("Bgm00/Silence")
                });
            }
        }

        private void LoadMinimap(Wz_Node miniMapNode, ResourceLoader resLoader)
        {
            Wz_Node canvas = miniMapNode.FindNodeByPath("canvas"),
                   width = miniMapNode.FindNodeByPath("width"),
                   height = miniMapNode.FindNodeByPath("height"),
                   centerX = miniMapNode.FindNodeByPath("centerX"),
                   centerY = miniMapNode.FindNodeByPath("centerY"),
                   mag = miniMapNode.FindNodeByPath("mag");
            this.MiniMap.ExtraCanvas.Clear();

            canvas = canvas.GetLinkedSourceNode(PluginManager.FindWz);
            if (canvas != null)
            {
                this.MiniMap.Canvas = resLoader.Load<Texture2D>(canvas);
                this.MiniMap.ExtraCanvas.Add("canvas", this.MiniMap.Canvas);
            }
            else
            {
                this.MiniMap.Canvas = null;
            }

            // example mapID: 993200000, KMST1140
            for (int i = 1; ; i++)
            {
                string canvasName = $"canvas{i}";
                var extraCanvas = miniMapNode.FindNodeByPath(canvasName);
                if (extraCanvas == null)
                {
                    break;
                }
                extraCanvas = extraCanvas.GetLinkedSourceNode(PluginManager.FindWz);
                this.MiniMap.ExtraCanvas.Add(canvasName, resLoader.Load<Texture2D>(extraCanvas));
            }

            this.MiniMap.Width = width.GetValueEx(0);
            this.MiniMap.Height = height.GetValueEx(0);
            this.MiniMap.CenterX = centerX.GetValueEx(0);
            this.MiniMap.CenterY = centerY.GetValueEx(0);
            this.MiniMap.Mag = mag.GetValueEx(0);
        }

        private void LoadBack(Wz_Node backNode)
        {
            foreach (var node in backNode.Nodes)
            {
                var item = BackItem.LoadFromNode(node);
                item.Name = $"back_{node.Text}";
                item.Index = int.Parse(node.Text);

                (item.IsFront ? this.Scene.Front : this.Scene.Back).Slots.Add(item);
            }
        }

        private void LoadLayer(Wz_Node layerNode, int level)
        {
            var layerSceneNode = (LayerNode)this.Scene.Layers.Nodes[level];

            //读取obj
            var objNode = layerNode.Nodes["obj"];
            if (objNode != null)
            {
                foreach (var node in objNode.Nodes)
                {
                    var item = ObjItem.LoadFromNode(node);
                    item.Name = $"obj_{level}_{node.Text}";
                    item.Index = int.Parse(node.Text);

                    layerSceneNode.Obj.Slots.Add(item);
                }
            }

            //读取tile
            string tS = layerNode.Nodes["info"]?.Nodes["tS"].GetValueEx<string>(null);
            var tileNode = layerNode.Nodes["tile"];
            if (tS != null && tileNode != null)
            {
                foreach (var node in tileNode.Nodes)
                {
                    var item = TileItem.LoadFromNode(node);
                    item.TS = tS;
                    item.Name = $"tile_{level}_{node.Text}";
                    item.Index = int.Parse(node.Text);

                    layerSceneNode.Tile.Slots.Add(item);
                }
            }
        }

        private void LoadFoothold(Wz_Node fhLayerNode, int level, ref int groupIndex)
        {
            var layerSceneNode = (LayerNode)this.Scene.Layers.Nodes[level];

            foreach (var group in fhLayerNode.Nodes)
            {
                FootholdGroup fhGroup = new FootholdGroup(groupIndex++);
                foreach (var node in group.Nodes)
                {
                    var item = FootholdItem.LoadFromNode(node);
                    item.ID = int.Parse(node.Text);
                    item.Name = $"fh_{level}_{group.Text}_{node.Text}";
                    item.LayerLevel = level;

                    var fhSceneNode = new ContainerNode<FootholdItem>() { Item = item };
                    layerSceneNode.Foothold.Nodes.Add(fhSceneNode);
                    this.Scene.FootholdContainerById[item.ID] = fhSceneNode;
                    fhGroup.Add(item);
                }
                FootholdManager.Add(fhGroup, level);
            }
        }

        private void LoadLife(Wz_Node lifeNode)
        {
            bool isCategory = lifeNode.Nodes["isCategory"].GetValueEx<int>(0) != 0;
            var lifeNodeList = !isCategory ? lifeNode.Nodes : lifeNode.Nodes.SelectMany(n => n.Nodes);

            int i = 0;
            var hs = new HashSet<int>();
            foreach (var node in lifeNodeList)
            {
                var item = LifeItem.LoadFromNode(node);
                if (isCategory)
                {
                    item.Name = $"life_{item.Type}_{node.ParentNode.Text}_{node.Text}";
                    item.Index = i++;
                }
                else
                {
                    item.Name = $"life_{item.Type}_{node.Text}";
                    item.Index = int.Parse(node.Text);
                }

                if (item.Type == LifeItem.LifeType.Npc)
                {
                    var npcNode = PluginManager.FindWz(string.Format("Npc/{0:D7}.img/info", item.ID));
                    if ((npcNode?.Nodes["hide"].GetValueEx(0) ?? 0) != 0)
                    {
                        continue;
                    }
                }

                // init controller
                item.Controller = new BehaviorController(item, FootholdManager, movementEnabled: this.EnableMobMovement)
                {
                    DownJumpEnabled = this.EnableMobDownJump,
                    SwimEnabled = this.CanSwim
                };
                item.Controller.InitRandom(this.random);
                if (!hs.Add(item.Controller.ID)) item.Controller.PlayRegenSound = false; // 소리 테러 방지

                //直接绑定foothold
                var fhNode = FindFootholdByID(item.Controller.CurLayerFoothold);
                if (fhNode != null)
                {
                    fhNode.Slots.Add(item);
                }
                else
                {
                    Scene.Fly.Sky.Slots.Add(item);
                }
            }
        }

        private void LoadPortal(Wz_Node portalNode)
        {
            string mapID = this.ID.ToString().PadLeft(9, '0');
            var portalTooltipNode = PluginManager.FindWz("String/ToolTipHelp.img/PortalTooltip/" + this.ID);
            var graphMapNode = PluginManager.FindWz(string.Format("Map/Map/Graph.img/{0:D2}/{1}/portal", this.ID / 10000000, mapID));
            if (graphMapNode == null)
            {
                foreach (var graphImgSubNode in PluginManager.FindWz("Map/Map/Graph.img")?.Nodes ?? Enumerable.Empty<Wz_Node>())
                {
                    if (graphImgSubNode.Nodes[mapID] != null)
                    {
                        graphMapNode = graphImgSubNode.Nodes[mapID].Nodes["portal"];
                        break;
                    }
                }
            }

            foreach (var node in portalNode.Nodes)
            {
                var item = PortalItem.LoadFromNode(node);
                item.Name = $"portal_{node.Text}";
                item.Index = int.Parse(node.Text);

                //加载tooltip
                if (portalTooltipNode != null && !string.IsNullOrEmpty(item.PName))
                {
                    var tooltipNode = portalTooltipNode.Nodes[item.PName];
                    if (tooltipNode != null)
                    {
                        var tooltip = new PortalItem.ItemTooltip();

                        if (tooltipNode.Nodes.Count > 0)
                        {
                            tooltip.Title = tooltipNode.Nodes["Title"].GetValueEx<string>(null);
                        }
                        else
                        {
                            tooltip.Title = tooltipNode.GetValue<String>();
                        }

                        item.Tooltip = tooltip;
                    }
                }
                //Graph.img에 따른 이동경로 출력
                item.GraphTargetMap = new List<int>();
                if (graphMapNode != null)
                {
                    foreach (var graphPortalNode in graphMapNode.Nodes)
                    {
                        if (item.Index == graphPortalNode.Nodes["portalNum"].GetValueEx<int>())
                        {
                            var targetMapID = graphPortalNode.Nodes["targetMap"].GetValueEx<int>();
                            if (targetMapID != null)
                            {
                                item.GraphTargetMap.Add(targetMapID.Value);
                            }
                        }
                    }
                }
                Scene.Fly.Portal.Slots.Add(item);
            }
        }

        private void LoadReactor(Wz_Node reactorNode)
        {
            //计算reactor所在层
            var layer = Scene.Layers.Nodes.OfType<LayerNode>()
                .FirstOrDefault(l => l.Foothold.Nodes.Count > 0)
                ?? (Scene.Layers.Nodes[0] as LayerNode);

            foreach (var node in reactorNode.Nodes)
            {
                var item = ReactorItem.LoadFromNode(node);
                item.Name = $"reactor_{node.Text}";
                item.Index = int.Parse(node.Text);

                layer.Reactor.Slots.Add(item);
            }
        }

        private void LoadLadderRope(Wz_Node ladderRopeNode)
        {
            foreach (var node in ladderRopeNode.Nodes)
            {
                var item = LadderRopeItem.LoadFromNode(node);
                item.Name = $"ladderRope_{node.Text}";
                item.Index = int.Parse(node.Text);

                Scene.Fly.LadderRope.Slots.Add(item);
            }
        }

        private void LoadSkyWhale(Wz_Node skyWhaleNode)
        {
            foreach (var node in skyWhaleNode.Nodes)
            {
                var item = SkyWhaleItem.LoadFromNode(node);
                item.Name = node.Text;
                Scene.Fly.SkyWhale.Slots.Add(item);
            }
        }

        private void LoadIlluminantCluster(Wz_Node illuminantClusterNode)
        {
            foreach (var node in illuminantClusterNode.Nodes)
            {
                if (node.Nodes.Count > 0)
                {
                    var item = IlluminantClusterItem.LoadFromNode(node);
                    item.Name = node.Text;
                    Scene.Fly.IlluminantCluster.Slots.Add(item);
                }
            }
        }

        private void LoadTooltip(Wz_Node tooltipNode)
        {
            Func<Wz_Node, Rectangle> getRect = (node) =>
            {
                int x1 = node.Nodes["x1"].GetValueEx<int>(0);
                int x2 = node.Nodes["x2"].GetValueEx<int>(0);
                int y1 = node.Nodes["y1"].GetValueEx<int>(0);
                int y2 = node.Nodes["y2"].GetValueEx<int>(0);
                return new Rectangle(x1, y1, x2 - x1, y2 - y1);
            };

            var tooltipDescNode = PluginManager.FindWz("String/ToolTipHelp.img/Mapobject/" + this.ID);

            for (int i = 0; ; i++)
            {
                var rectNode = tooltipNode.Nodes[i.ToString()];
                var charNode = tooltipNode.Nodes[i + "char"];
                if (rectNode != null)
                {
                    var item = new TooltipItem();
                    item.Name = i.ToString();
                    item.Index = i;
                    item.Rect = getRect(rectNode);
                    if (charNode != null)
                    {
                        item.CharRect = getRect(charNode);
                    }

                    var descNode = tooltipDescNode?.Nodes[i.ToString()];
                    if (descNode != null)
                    {
                        item.Title = descNode.Nodes["Title"].GetValueEx<string>(null);
                        item.Desc = descNode.Nodes["Desc"].GetValueEx<string>(null);
                        item.ItemEU = descNode.Nodes["ItemEU"].GetValueEx<string>(null);
                    }

                    this.Tooltips.Add(item);
                }
                else
                {
                    break;
                }
            }
        }

        private void LoadParticle(Wz_Node node)
        {
            foreach (var particleNode in node.Nodes)
            {
                var item = ParticleItem.LoadFromNode(particleNode);
                item.Name = node.Text;
                foreach (var placement in item.SubItems)
                {
                    var placedItem = item.ForPlacement(placement);
                    placedItem.GetRenderContainer(this.Scene).Slots.Add(placedItem);
                }
            }
        }

        private void LoadLight(Wz_Node node)
        {
            var mapLight = new MapLight()
            {
                Mode = node.Nodes["mode"].GetValueEx(0),
                AmbientColor = node.Nodes["ambient_color"].GetXnaColor(),
                DirectionalLightColor = node.Nodes["directional_light_color"].GetXnaColor(),
                LuminanceLimit = node.Nodes["luminance_limit"].GetValueEx(0f),
                BackColor = node.Nodes["back_color"].GetXnaColor(),
            };

            for (int i=0; ; i++)
            {
                var lightNode = node.Nodes[i.ToString()];
                if (lightNode == null)
                {
                    break;
                }

                var light = new Light2D()
                {
                    Type = lightNode.Nodes["type"].GetValueEx(0),
                    X = lightNode.Nodes["x"].GetValueEx(0),
                    Y = lightNode.Nodes["y"].GetValueEx(0),
                    Color = lightNode.Nodes["color"].GetXnaColor(),
                    InnerRadius = lightNode.Nodes["inner_radius"].GetValueEx(0),
                    OuterRadius = lightNode.Nodes["outer_radius"].GetValueEx(0),
                    InnerAngle = lightNode.Nodes["inner_angle"].GetValueEx(0),
                    OuterAngle = lightNode.Nodes["outer_angle"].GetValueEx(0),
                    DirectionAngle = lightNode.Nodes["direction_angle"].GetValueEx(0),
                };
                mapLight.Lights.Add(light);
            }
            this.Light = mapLight;
        }

        private void LoadMapEvents(Wz_Node effectNode)
        {
            foreach (var node in effectNode.Nodes)
            {
                var index = node.Text;
                var type = node.FindNodeByPath("type").GetValueEx<string>(null);
                var defaultAnimation = node.FindNodeByPath("defaultAnimation").GetValueEx<string>(null);
                var changedAnimation = node.FindNodeByPath("changedAnimation").GetValueEx<string>(null);
                var tags = node.FindNodeByPath("tags").GetValueEx<string>(null);
                var item = new MapEvent(index, type, defaultAnimation, changedAnimation, tags);

                this.MapEvents.Add(item);
            }
        }

        private void CalcMapSize()
        {
            if (!this.VRect.IsEmpty)
            {
                return;
            }

            var rect = Rectangle.Empty;

            int xMAX = int.MinValue;
            foreach (LayerNode layer in this.Scene.Layers.Nodes)
            {
                foreach (ContainerNode<FootholdItem> item in layer.Foothold.Nodes)
                {
                    var fh = item.Item;
                    var fhRect = new Rectangle(
                        Math.Min(fh.X1, fh.X2),
                        Math.Min(fh.Y1, fh.Y2),
                        Math.Abs(fh.X2 - fh.X1),
                        Math.Abs(fh.Y2 - fh.Y1));
                    xMAX = Math.Max(fhRect.Right, xMAX);
                    var oldrec = rect;
                    if (rect.IsEmpty)
                    {
                        rect = fhRect;
                    }
                    else
                    {
                        Rectangle newRect;
                        Rectangle.Union(ref rect, ref fhRect, out newRect);
                        rect = newRect;
                    }
                }
            }

            rect.Y -= 250;
            rect.Height += 450;

            foreach (LadderRopeItem item in this.Scene.Fly.LadderRope.Slots)
            {
                var lrRect = new Rectangle(item.X, Math.Min(item.Y1, item.Y2), 1, Math.Abs(item.Y2 - item.Y1));
                if (rect.IsEmpty)
                {
                    rect = lrRect;
                }
                else
                {
                    Rectangle newRect;
                    Rectangle.Union(ref rect, ref lrRect, out newRect);
                    rect = newRect;
                }
            }

            this.VRect = rect;
        }

        private ContainerNode<FootholdItem> FindFootholdByID(int fhID)
        {
            if (this.Scene.FootholdContainerById.TryGetValue(fhID, out var ret))
            {
                return ret;
            }
            return this.Scene.Layers.Nodes.OfType<LayerNode>()
                .SelectMany(layerNode => layerNode.Foothold.Nodes).OfType<ContainerNode<FootholdItem>>()
                .FirstOrDefault(fhNode => fhNode.Item.ID == fhID);
        }

        /// <summary>
        /// 对场景中所有的物件预加载动画资源。
        /// </summary>
        /// <param name="resLoader"></param>
        public void PreloadResource(ResourceLoader resLoader)
        {
            Action<SceneNode> loadFunc = null;
            loadFunc = (node) =>
            {
                var container = node as ContainerNode;
                if (container != null)
                {
                    foreach (var item in container.Slots)
                    {
                        if (item is BackItem)
                        {
                            PreloadResource(resLoader, (BackItem)item);
                        }
                        else if (item is ObjItem)
                        {
                            PreloadResource(resLoader, (ObjItem)item);
                        }
                        else if (item is TileItem)
                        {
                            PreloadResource(resLoader, (TileItem)item);
                        }
                        else if (item is LifeItem)
                        {
                            PreloadResource(resLoader, (LifeItem)item);
                        }
                        else if (item is PortalItem)
                        {
                            PreloadResource(resLoader, (PortalItem)item);
                        }
                        else if (item is IlluminantClusterItem)
                        {
                            PreloadResource(resLoader, (IlluminantClusterItem)item);
                        }
                        else if (item is ReactorItem)
                        {
                            PreloadResource(resLoader, (ReactorItem)item);
                        }
                        else if (item is ParticleItem)
                        {
                            PreloadResource(resLoader, (ParticleItem)item);
                        }
                        else if (item is SkillItem)
                        {
                            PreloadResource(resLoader, (SkillItem)item);
                        }
                        else if (item is DraggableAniItem)
                        {
                            PreloadResource(resLoader, (DraggableAniItem)item);
                        }
                    }
                }

                foreach (var child in node.Nodes)
                {
                    loadFunc(child);
                }
            };

            loadFunc(this.Scene);
        }

        private void PreloadResource(ResourceLoader resLoader, BackItem back)
        {
            string aniDir;
            switch (back.Ani)
            {
                case 0: aniDir = "back"; break;
                case 1: aniDir = "ani"; break;
                case 2: aniDir = $"spine{back.SpineNo}"; break;
                default: throw new Exception($"Unknown back ani value: {back.Ani}.");
            }
            string path = $@"Map\Back\{back.BS}.img\{aniDir}\{back.No}";
            var aniNode = PluginManager.FindWz(path)?.ResolveUol();
            var aniItem = aniNode != null ? resLoader.LoadAnimationData(aniNode) : null;
            var animator = CreateAnimator(aniItem, back.SpineAni);

            Rectangle bounds = Rectangle.Empty;
            switch (animator)
            {
                case FrameAnimator frameAnimator:
                    bounds = frameAnimator.Data.GetBound();
                    break;
                case WzComparerR2.Controls.AnimationItem animationItem:
                    bounds = animationItem.Measure();
                    break;
                case MsCustomSprite msCustomSprite:
                    bounds = new Rectangle(Point.Zero, msCustomSprite.Size.ToPoint());
                    break;
            }

            back.View = new BackItem.ItemView()
            {
                Animator = animator,
                FlowX = back.FlowX,
                FlowY = back.FlowY,
                Bounds = bounds,
            };
        }

        private void PreloadResource(ResourceLoader resLoader, ObjItem obj)
        {
            if (obj.Hide)
            {
                obj.View = new ObjItem.ItemView(obj);
                return;
            }
            string path = $@"Map\Obj\{obj.OS}.img\{obj.L0}\{obj.L1}\{obj.L2}";
            var aniItem = resLoader.LoadAnimationData(path);
            obj.View = new ObjItem.ItemView(obj)
            {
                Animator = CreateAnimator(aniItem, obj.SpineAni),
                Flip = obj.Flip
            };
        }

        private void PreloadResource(ResourceLoader resLoader, TileItem tile)
        {
            string path = $@"Map\Tile\{tile.TS}.img\{tile.U}\{tile.No}";
            var aniItem = resLoader.LoadAnimationData(path);
            tile.View = new TileItem.ItemView()
            {
                Animator = CreateAnimator(aniItem)
            };
        }

        private void PreloadResource(ResourceLoader resLoader, LifeItem life)
        {
            string path;
            if (life.Hide)
            {
                life.View = new LifeItem.ItemView();
                return;
            }
            switch (life.Type)
            {
                case LifeItem.LifeType.Mob:
                    path = $@"Mob\{life.ID:D7}.img";
                    var mobNode = PluginManager.FindWz(path);

                    //加载mob数据
                    if (mobNode != null)
                    {
                        life.LifeInfo = LifeInfo.CreateFromNode(mobNode);
                        life.Controller.SetLifeInfo(life.LifeInfo);
                    }

                    //获取link
                    int? mobLink = mobNode?.FindNodeByPath(@"info\link").GetValueEx<int>();
                    if (mobLink != null)
                    {
                        path = $@"Mob\{mobLink.Value:D7}.img";
                        mobNode = PluginManager.FindWz(path);
                    }

                    //加载动画
                    if (mobNode != null)
                    {
                        var aniItem = this.CreateSMAnimator(mobNode, resLoader, forceCreateRegen: true);
                        if (aniItem != null)
                        {
                            life.View = new LifeItem.ItemView()
                            {
                                Animator = aniItem
                            };
                        }
                        var effAniItem = this.CreateEffectAnimationData(mobNode, resLoader);
                        if (effAniItem != null)
                        {
                            (life.View.Animator as StateMachineAnimator)?.SetEffectData(effAniItem);
                        }
                        AddMobAI(life, CreateProjectileData(mobNode, resLoader));
                        life.Controller.InitFlyState();
                    }
                    break;

                case LifeItem.LifeType.Npc:
                    path = $@"Npc\{life.ID:D7}.img";
                    var npcNode = PluginManager.FindWz(path);

                    //TODO: 加载npc数据

                    life.HideName = (npcNode?.FindNodeByPath(@"info\hideName")?.GetValueEx<int>(0) ?? 0) != 0;
                    var customFontNode = npcNode?.FindNodeByPath(@"info\customFont:func");
                    if (customFontNode != null)
                    {
                        life.CustomFont = LifeItem.LoadCustomFontFunc(customFontNode);
                    }

                    int? npcLink = npcNode?.FindNodeByPath(@"info\link").GetValueEx<int>();
                    if (npcLink != null)
                    {
                        path = $@"Npc\{npcLink.Value:D7}.img";
                        npcNode = PluginManager.FindWz(path);
                    }

                    //加载动画
                    if (npcNode != null)
                    {
                        var aniItem = this.CreateSMAnimator(npcNode, resLoader);
                        if (aniItem != null)
                        {
                            AddNpcAI(aniItem);
                            life.View = new LifeItem.ItemView()
                            {
                                Animator = aniItem
                            };
                        }
                    }
                    break;
            }

            if (life.View == null) //空动画
            {
                life.View = new LifeItem.ItemView();
            }
        }

        private void PreloadResource(ResourceLoader resLoader, PortalItem portal)
        {
            string path;

            var view = new PortalItem.ItemView();
            //加载editor
            {
                var typeName = PortalItem.TryGetPortalType(portal.Type);
                path = $@"Map\MapHelper.img\portal\editor\{typeName}";
                var aniData = resLoader.LoadAnimationData(path);
                if (aniData != null)
                {
                    view.EditorAnimator = CreateAnimator(aniData);
                }

            }
            //加载动画
            {
                string typeName, imgName;
                switch (portal.Type)
                {
                    case 7:
                        typeName = PortalItem.TryGetPortalType(2); break;
                    default:
                        typeName = PortalItem.TryGetPortalType(portal.Type); break;
                }

                switch (portal.Image)
                {
                    case 0:
                        imgName = "default"; break;
                    default:
                        imgName = portal.Image.ToString(); break;
                }
                path = $@"Map\MapHelper.img\portal\game\{typeName}\{imgName}";

                var aniNode = PluginManager.FindWz(path);
                if (aniNode == null)
                {
                    path = $@"Map\MapHelper.img\portal\game\{typeName}";
                    aniNode = PluginManager.FindWz(path);
                }
                if (aniNode != null)
                {
                    bool useParts = new[] { "portalStart", "portalContinue", "portalExit" }
                        .Any(aniName => aniNode.Nodes[aniName] != null);

                    if (useParts) //加载动作动画
                    {
                        var animator = CreateSMAnimator(aniNode, resLoader);
                        view.Animator = animator;
                        view.Controller = new PortalItem.Controller(view);
                    }
                    else //加载普通动画
                    {
                        var aniData = resLoader.LoadAnimationData(aniNode);
                        if (aniData != null)
                        {
                            view.Animator = CreateAnimator(aniData);
                        }
                    }
                }
            }

            portal.View = view;
        }

        private void PreloadResource(ResourceLoader resLoader, IlluminantClusterItem illuminantCluster)
        {
            string path;

            var view = new IlluminantClusterItem.ItemView();
            path = $@"Map\Obj\sellas.img\fieldGimmick\cluster\{illuminantCluster.StartPoint * 2}";

            var aniNode = PluginManager.FindWz(path);
            if (aniNode != null)
            {
                var aniData = resLoader.LoadAnimationData(aniNode);
                if (aniData != null)
                {
                    view.Animator = CreateAnimator(aniData);
                }
            }

            illuminantCluster.StartView = view;

            view = new IlluminantClusterItem.ItemView();
            path = $@"Map\Obj\sellas.img\fieldGimmick\cluster\{illuminantCluster.EndPoint * 2 + 1}";

            aniNode = PluginManager.FindWz(path);
            if (aniNode != null)
            {
                var aniData = resLoader.LoadAnimationData(aniNode);
                if (aniData != null)
                {
                    view.Animator = CreateAnimator(aniData);
                }
            }

            illuminantCluster.EndView = view;
        }

        private void PreloadResource(ResourceLoader resLoader, ReactorItem reactor)
        {
            string path = $@"Reactor\{reactor.ID:D7}.img";
            var reactorNode = PluginManager.FindWz(path);

            int? reactorLink = reactorNode?.FindNodeByPath(@"info\link").GetValueEx<int>();
            if (reactorLink != null)
            {
                path = $@"Reactor\{reactorLink.Value:D7}.img";
                reactorNode = PluginManager.FindWz(path);
            }

            //加载动画
            var aniData = new Dictionary<string, RepeatableFrameAnimationData>();

            Wz_Node frameNode;
            for (int i = 0; (frameNode = reactorNode.Nodes[i.ToString()]) != null; i++)
            {
                //加载循环动画
                var ani = resLoader.LoadAnimationData(frameNode) as RepeatableFrameAnimationData;
                if (ani != null)
                {
                    var ani2 = new RepeatableFrameAnimationData(ani.Frames);
                    ani2.Repeat = ani.Repeat ?? true; //默认循环
                    aniData.Add(i.ToString(), ani2);
                }

                //加载跳转动画
                var hitNode = frameNode.Nodes["hit"];
                Wz_Uol uol;
                if ((uol = hitNode?.GetValue<Wz_Uol>()) != null)
                {
                    hitNode = uol.HandleUol(hitNode);
                }
                if (hitNode != null)
                {
                    var aniHit = resLoader.LoadAnimationData(hitNode) as RepeatableFrameAnimationData;
                    aniData.Add($@"{i}/hit", aniHit);
                }
            }

            var view = new ReactorItem.ItemView();
            view.Animator = new StateMachineAnimator(aniData);
            view.Controller = new ReactorItem.Controller(view);

            reactor.View = view;
        }

        private void PreloadResource(ResourceLoader resLoader, ParticleItem particle)
        {
            var pendingSystem = particle.View?.ParticleSystem;
            particle.View = null;
            string directory = particle.Path;
            string fallback = $@"Effect\particle.img\{particle.ParticleName}";
            string path = string.IsNullOrEmpty(directory) ? fallback : directory.Replace('/', '\\') + "\\" + particle.ParticleName;
            try
            {
                pendingSystem?.Dispose();
                pendingSystem = null;
                var particleNode = PluginManager.FindWz(path);
                if (particleNode == null && path != fallback)
                {
                    path = fallback;
                    particleNode = PluginManager.FindWz(path);
                }

                if (particleNode == null)
                {
                    return;
                }

                var desc = resLoader.LoadParticleDesc(particleNode);
                if (desc is ParticleDesc1 || desc is ParticleDesc3)
                {
                    pendingSystem = new ParticleSystem(this.random);
                    pendingSystem.LoadModularDescription(desc, resLoader.GraphicsDevice);
                    particle.View = new ParticleItem.ItemView { ParticleSystem = pendingSystem };
                    pendingSystem = null;
                    return;
                }
                switch (desc)
                {
                    case ParticleDesc desc0:
                        {
                            pendingSystem = new ParticleSystem(this.random);
                            pendingSystem.LoadDescription(desc0);

                            for (int i = 0; i < particle.SubItems.Length; i++)
                            {
                                var subItem = particle.SubItems[i];
                                if (subItem.Quest.Exists(quest => !resLoader.PatchVisibility.IsQuestVisible(quest.ID, quest.State)))
                                {
                                    continue;
                                }
                                var pGroup = pendingSystem.CreateGroup(i.ToString());
                                pGroup.Position = new Vector2(subItem.X, subItem.Y);
                                pGroup.Active();
                                pendingSystem.Groups.Add(pGroup);
                            }

                            particle.View = new ParticleItem.ItemView { ParticleSystem = pendingSystem };
                            pendingSystem = null;
                        }
                        break;
                }
            }
            catch (Exception ex) when (IsRecoverableParticleLoadError(ex))
            {
                this.ReportParticleLoadError("파티클 로딩 실패", particle, path, ex);
            }
            finally
            {
                if (pendingSystem != null)
                {
                    try
                    {
                        pendingSystem.Dispose();
                    }
                    catch (Exception ex) when (IsRecoverableParticleLoadError(ex))
                    {
                        this.ReportParticleLoadError("파티클 리소스 해제 실패", particle, path, ex);
                    }
                }
            }
        }

        internal void DisposeParticleResources()
        {
            var nodes = new Stack<SceneNode>();
            nodes.Push(this.Scene);
            while (nodes.Count > 0)
            {
                var node = nodes.Pop();
                if (node is ContainerNode container)
                {
                    foreach (var particle in container.Slots.OfType<ParticleItem>())
                    {
                        particle.View?.ParticleSystem?.Dispose();
                        particle.View = null;
                    }
                }
                foreach (var child in node.Nodes)
                {
                    nodes.Push(child);
                }
            }
        }

        private void ReportParticleLoadError(string operation, ParticleItem particle, string path, Exception exception)
        {
            string message = $"{operation}: 파티클={particle.ParticleName}, 경로={path}, {exception.GetType().Name}: {exception.Message}";
            System.Diagnostics.Trace.TraceWarning("{0}, requested directory={1}. {2}", message, particle.Path, exception);
            try
            {
                this.ParticleLoadLogger?.Invoke(message);
            }
            catch (Exception ex) when (IsRecoverableParticleLoadError(ex))
            {
                System.Diagnostics.Trace.TraceWarning("Particle UI logging failed: {0}", ex);
            }
        }

        private static bool IsRecoverableParticleLoadError(Exception exception)
        {
            for (var error = exception; error != null; error = error.InnerException)
            {
                if (error is OutOfMemoryException || error is StackOverflowException || error is AccessViolationException
                    || error is OperationCanceledException || error is System.Threading.ThreadAbortException)
                {
                    return false;
                }
                switch (error.HResult)
                {
                    case unchecked((int)0x887A0005): // DXGI_ERROR_DEVICE_REMOVED
                    case unchecked((int)0x887A0006): // DXGI_ERROR_DEVICE_HUNG
                    case unchecked((int)0x887A0007): // DXGI_ERROR_DEVICE_RESET
                    case unchecked((int)0x887A0020): // DXGI_ERROR_DRIVER_INTERNAL_ERROR
                        return false;
                }
            }
            return true;
        }

        private void PreloadResource(ResourceLoader resLoader, SkillItem skill)
        {
            var aniItem = resLoader.LoadAnimationData(skill.AniNode);
            skill.View = new SkillItem.ItemView()
            {
                Animator = CreateAnimator(aniItem),
            };
        }

        private void PreloadResource(ResourceLoader resLoader, DraggableAniItem ani)
        {
            var aniItem = resLoader.LoadAnimationData(ani.AniNode);
            ani.View = new DraggableAniItem.ItemView()
            {
                Animator = CreateAnimator(aniItem),
            };
        }

        public void LoadResource(ResourceLoader resLoader, SceneItem item)
        {
            if (item is BackItem)
            {
                PreloadResource(resLoader, (BackItem)item);
            }
            else if (item is ObjItem)
            {
                PreloadResource(resLoader, (ObjItem)item);
            }
            else if (item is TileItem)
            {
                PreloadResource(resLoader, (TileItem)item);
            }
            else if (item is LifeItem)
            {
                PreloadResource(resLoader, (LifeItem)item);
            }
            else if (item is PortalItem)
            {
                PreloadResource(resLoader, (PortalItem)item);
            }
            else if (item is IlluminantClusterItem)
            {
                PreloadResource(resLoader, (IlluminantClusterItem)item);
            }
            else if (item is ReactorItem)
            {
                PreloadResource(resLoader, (ReactorItem)item);
            }
            else if (item is ParticleItem)
            {
                PreloadResource(resLoader, (ParticleItem)item);
            }
            else if (item is SkillItem)
            {
                PreloadResource(resLoader, (SkillItem)item);
            }
            else if (item is DraggableAniItem)
            {
                PreloadResource(resLoader, (DraggableAniItem)item);
            }
        }

        private StateMachineAnimator CreateSMAnimator(Wz_Node node, ResourceLoader resLoader, bool forceCreateRegen = false)
        {
            // detect spine
            var spineNode = node.Nodes["spine"]?.ResolveUol();
            var id = node.Text.EndsWith(".img") ? node.Text.Substring(0, node.Text.Length - 4) : node.Text;
            var spineAssetNode = spineNode?.Nodes["skeleton.atlas"] ?? node.Nodes[id + ".atlas"] ?? node.Nodes["skeleton.atlas"];
            if (spineAssetNode != null && resLoader.LoadAnimationData(spineAssetNode) is ISpineAnimationData spineData)
            {
                var animations = new Dictionary<string, string>();
                var durations = new Dictionary<string, int>();
                var bodyRects = new Dictionary<string, List<StateMachineAnimator.BodyRectFrame>>();
                foreach (var actionNode in node.Nodes)
                {
                    var animationName = actionNode.Nodes["spineAniName"].GetValueEx<string>(null);
                    if (string.IsNullOrEmpty(animationName))
                    {
                        animationName = actionNode.Nodes["aniName"].GetValueEx<string>(null);
                    }
                    if (!string.IsNullOrEmpty(animationName))
                    {
                        animations.Add(actionNode.Text, animationName);
                        durations.Add(actionNode.Text, actionNode.Nodes["spineAniDuration"].GetValueEx<int>(0));
                        var bodyRectNode = actionNode.Nodes["bodyRect"]?.ResolveUol();
                        if (bodyRectNode != null)
                        {
                            var frames = new List<StateMachineAnimator.BodyRectFrame>();
                            foreach (var frameNode in bodyRectNode.Nodes)
                            {
                                var lt = frameNode.Nodes["lt"].GetValueEx<Wz_Vector>(new Wz_Vector(0, 0)).ToPoint();
                                var rb = frameNode.Nodes["rb"].GetValueEx<Wz_Vector>(new Wz_Vector(0, 0)).ToPoint();
                                int time = frameNode.Nodes["time"].GetValueEx<int>(0);
                                bool active = frameNode.Nodes["active"].GetValueEx<int>(0) != 0;
                                bool curve = frameNode.Nodes["curve"].GetValueEx<int>(0) != 0;
                                frames.Add(new StateMachineAnimator.BodyRectFrame(time, active, curve, new Rectangle(lt.X, lt.Y, rb.X - lt.X, rb.Y - lt.Y)));
                            }
                            bodyRects.Add(actionNode.Text, frames);
                        }
                    }
                }
                if (forceCreateRegen && !animations.ContainsKey("regen"))
                {
                    var defaultState = new[] { "stand", "fly", "move" }.FirstOrDefault(animations.ContainsKey);
                    if (defaultState != null)
                    {
                        animations.Add("regen", animations[defaultState]);
                        durations.Add("regen", 120);
                    }
                }
                var animator = new StateMachineAnimator(spineData, animations, durations, bodyRects);
                if (animator.Data.States.Count > 0)
                {
                    return animator;
                }
            }

            var aniData = new Dictionary<string, RepeatableFrameAnimationData>();
            if ((node.Nodes["info"]?.Nodes["component"]?.Nodes?.Count ?? 0) > 0)
            {
                var componentNode = node.Nodes["info"]?.Nodes["component"];
                foreach (var actName in new[] { "stand", "walk" })
                {
                    var ani = resLoader.LoadAvatarAnimationData(componentNode, actName) as RepeatableFrameAnimationData;
                    if (ani != null)
                    {
                        aniData.Add(actName, ani);
                    }
                }
            }
            else
            {
                if (forceCreateRegen && node.Nodes["regen"] == null)
                {
                    var actionNode = node.FindNodeByPath("stand\\0") ?? node.FindNodeByPath("fly\\0") ?? node.FindNodeByPath("move\\0");
                    if (actionNode != null)
                    {
                        var ani = new RepeatableFrameAnimationData((resLoader.LoadAnimationData(actionNode, node.FullPathToFile + "_regen") as FrameAnimationData).Frames);
                        if (ani != null)
                        {
                            var frame = ani.Frames.FirstOrDefault();
                            if (frame != null)
                            {
                                frame.Delay = 120;
                                frame.A0 = 0;
                                aniData.Add("regen", ani);
                            }
                        }
                    }
                }
                foreach (var actionNode in node.Nodes)
                {
                    var actName = actionNode.Text;
                    if (actName != "info" && !actName.StartsWith("condition"))
                    {
                        var ani = resLoader.LoadAnimationData(actionNode) as RepeatableFrameAnimationData;
                        if (ani != null)
                        {
                            if (!((actName.StartsWith("attack") || actName.StartsWith("skill")) &&
                                (ani.Frames.Count == 1 && ani.Frames[0].Texture?.Width == 1 && ani.Frames[0].Texture?.Height == 1))) // 의미없는 ani는 추가x
                            {
                                aniData.Add(actName, ani);
                            }
                        }
                    }
                }
                long date = Int64.Parse(Date.ToString("yyyyMMddHHmm"));
                foreach (var conditionNode in node.Nodes.Where(n => n.Text.StartsWith("condition")))
                {
                    if ((conditionNode.Nodes.Any(n => n.Text.All(char.IsDigit)) && conditionNode.Nodes.Where(n => n.Text.All(char.IsDigit)).All(n => resLoader.PatchVisibility.IsQuestVisibleExact(int.Parse(n.Text), Convert.ToInt32(n.Value)))) || (conditionNode.Nodes["dateStart"].GetValueEx<long>(0) <= date && date <= conditionNode.Nodes["dateEnd"].GetValueEx<long>(0)))
                    {
                        aniData.Clear();
                        foreach (var conditionedActionNode in conditionNode.Nodes)
                        {
                            var conditionedActName = conditionedActionNode.Text;
                            if (conditionedActName != "dateStart" && conditionedActName != "dateEnd")
                            {
                                var ani = resLoader.LoadAnimationData(conditionedActionNode) as RepeatableFrameAnimationData;
                                if (ani != null)
                                {
                                    aniData.Add(conditionNode.Text + "/" + conditionedActName, ani);
                                }
                            }
                        }
                        break;
                    }
                }
            }
            if (aniData.Count > 0)
            {
                return new StateMachineAnimator(aniData);
            }
            else
            {
                return null;
            }
        }

        private Dictionary<string, RepeatableFrameAnimationData> CreateEffectAnimationData(Wz_Node node, ResourceLoader resLoader)
        {
            var aniData = new Dictionary<string, RepeatableFrameAnimationData>();
            foreach (var actionNode in node.Nodes)
            {
                var effectNode = actionNode.FindNodeByPath("info\\effect");
                if (effectNode != null)
                {
                    var delay = effectNode.ParentNode?.FindNodeByPath("effectAfter")?.GetValueEx<int>(0) ?? 0;
                    var ani = resLoader.LoadAnimationData(effectNode) as RepeatableFrameAnimationData;
                    if (ani != null)
                    {
                        if (delay > 0)
                        {
                            var firstFrame = ani.Frames.FirstOrDefault();
                            if (firstFrame != null && !(firstFrame.Texture == null && firstFrame.Delay == delay))
                                ani.Frames.Insert(0, new Frame() { Delay = delay });
                        }
                        aniData.Add(actionNode.Text + "_effect", ani);
                    }
                }
            }
            return aniData;
        }

        private object CreateAnimator(object animationData, string aniName = null)
        {
            switch (animationData) {
                case RepeatableFrameAnimationData repFrameAni:
                    return new RepeatableFrameAnimator(repFrameAni);

                case FrameAnimationData frameAni:
                    return new FrameAnimator(frameAni);

                case ISpineAnimationData spineAniData:
                    var spineAni = spineAniData.CreateAnimator();
                    spineAni.SelectedAnimationName = aniName;
                    return spineAni;

                case MsCustomSpriteData msSpriteData:
                    var defaultTexture = msSpriteData.Textures[0].Texture;
                    return new MsCustomSprite()
                    {
                        Size = new Vector2(defaultTexture.Width, defaultTexture.Height),
                        Material = ShaderMaterialFactory.Create(msSpriteData),
                    };

                default:
                    return null;
            }
        }

        private void AddMobAI(LifeItem life, IDictionary<string, MobProjectileItem.Definition> projectileData)
        {
            var binding = new MobBehaviorBinding(life, SoundEffPlayer, this.sharedMobSoundHandles, TrySummonMob, RequestMoveLayer, RequestRemoveFromLayer, projectileData, SpawnProjectile, this.Timer);
            binding.Bind();
        }

        private Dictionary<string, MobProjectileItem.Definition> CreateProjectileData(Wz_Node node, ResourceLoader resLoader)
        {
            var result = new Dictionary<string, MobProjectileItem.Definition>();
            foreach (var action in node.Nodes)
            {
                Wz_Node infoNode = action.Nodes["info"];
                if (infoNode == null) continue;

                Wz_Node ballNode = infoNode?.Nodes["ball"];
                if (ballNode == null) continue;

                Wz_Vector sp = infoNode.FindNodeByPath(@"range\sp").GetValueEx<Wz_Vector>(null);
                int range = infoNode.FindNodeByPath(@"range\r").GetValueEx<int>(0);
                int speed = 200 * infoNode.Nodes["bulletSpeed"].GetValueEx<int>(100) / 100;
                if (sp == null || range <= 0 || speed <= 0)
                {
                    continue;
                }

                var animation = resLoader.LoadAnimationData(ballNode) as FrameAnimationData;
                if (animation == null || animation.Frames.Count == 0)
                {
                    continue;
                }

                result[action.Text] = new MobProjectileItem.Definition
                {
                    Animation = new RepeatableFrameAnimationData(animation.Frames),
                    StartPoint = new Vector2(sp.X, sp.Y),
                    Range = range,
                    Speed = speed,
                    AttackAfter = Math.Max(0, infoNode.Nodes["attackAfter"].GetValueEx<int>(0))
                };
            }
            return result;
        }


        private void SpawnProjectile(BehaviorController owner, MobProjectileItem.Definition definition, TimeSpan elapsed)
        {
            var projectile = new MobProjectileItem(definition, owner);
            projectile.Update(elapsed);
            if (!projectile.IsExpired)
            {
                this.projectiles.Add(projectile);
                this.addToLayerQueue.Add(Tuple.Create<SceneItem, int>(projectile, owner.CurLayerFoothold));
            }
        }

        internal void UpdateProjectiles(TimeSpan elapsed)
        {
            for (int i = this.projectiles.Count - 1; i >= 0; i--)
            {
                var projectile = this.projectiles[i];
                projectile.Update(elapsed);
                if (projectile.IsExpired)
                {
                    RequestRemoveFromLayer(projectile);
                    this.projectiles.RemoveAt(i);
                }
            }
        }

        private void AddNpcAI(StateMachineAnimator ani)
        {
            var actions = new[] { "stand", "say", "mouse", "move", "hand", "laugh", "eye", "walk" };
            var availActions = ani.Data.States.Where(act => !act.EndsWith("_old") && Array.Exists(actions, acts => act.Contains(acts))).ToArray();
            if (availActions.Length > 0)
            {
                ani.AnimationEnd += (o, e) =>
                {
                    e.NextState = availActions[this.random.Next(availActions.Length)];
                };
            }
        }

        public static bool FindMapByID(int mapID, out Wz_Node mapImgNode)
        {
            string fullPath = string.Format(@"Map\Map\Map{0}\{1:D9}.img", (mapID / 100000000), mapID);
            mapImgNode = PluginManager.FindWz(fullPath);
            Wz_Image mapImg;
            if (mapImgNode != null
                && (mapImg = mapImgNode.GetValueEx<Wz_Image>(null)) != null
                && mapImg.TryExtract())
            {
                mapImgNode = mapImg.Node;
                return true;
            }
            else
            {
                mapImgNode = null;
                return false;
            }
        }

        public void TrySummonMob(BehaviorController controller)
        {
            if (controller == null || controller.BlockRevive) return;

            TrySummonMob(controller.Owner.LifeInfo.Revive, controller.ID, (int)controller.CurPos.X, (int)controller.CurPos.Y, 0, controller.Owner.Index + 1, controller.CurFoothold);
        }

        public void TrySummonMob(List<int> mobList, int parent, int x, int y, int z0, int z1, int f)
        {
            if (mobList.Count == 0) return;
            foreach (var summon in mobList)
            {
                if (summon != parent)
                {
                    SummonMob(summon, x, y, z0: z0, z1: z1, fh: f, flip: false);
                }
            }
        }

        public bool SummonMob(int id, int x, int y, int z0, int z1, int fh, bool flip, int? rx0 = null, int? rx1 = null, bool playRegenMotion = false, int count = 1)
        {
            if (count <= 0) return false;

            var path = $@"Mob\{id:D7}.img";
            var mobNode = PluginManager.FindWz(path);
            if (mobNode == null) return false;

            for (int i = 0; i < count; i++)
            {
                LifeItem mob = LifeItem.Create(id, LifeItem.LifeType.Mob, x, y, rx0, rx1, index: z1, flip: flip);
                // init controller
                mob.Controller = new BehaviorController(mob, FootholdManager, movementEnabled: this.EnableMobMovement, summoned: true, playRegenMotion: playRegenMotion)
                {
                    DownJumpEnabled = this.EnableMobDownJump,
                    SwimEnabled = this.CanSwim
                };
                mob.Controller.InitRandom(this.random);

                LoadSceneItemResource?.Invoke(mob);
                RequestAddToLayer(mob, mob.Controller.CurLayerFoothold);
            }
            return true;
        }

        public void ResetAllMobs()
        {
            var hs = new HashSet<int>();
            foreach (var life in this.Scene.Mobs)
            {
                if (life.Controller != null && life.Controller.CanDie)
                {
                    if (!hs.Add(life.Controller.ID))
                    {
                        life.Controller.PlayRegenSound = false; // 소리 테러 방지
                        life.Controller.PlayDieSound = false; // 소리 테러 방지
                    }
                    life.Controller.SetDied(blockRevive: true);
                }
            }
        }

        public bool SummonSkill(string name, int id, int x, int y, int l, int t, int r, int b, string aniPath, bool flip)
        {
            string img;
            if (id >= 80000000 && id < 90000000)
            {
                img = (id / 100).ToString();
            }
            else
            {
                img = (id / 10000).ToString();
            }
            var path = $@"Skill\{img}.img\skill\{id:D7}\{aniPath}";
            var skillNode = PluginManager.FindWz(path);
            var zindex = Scene.Fly.Skill.Slots.Count > 0 ? Scene.Fly.Skill.Slots.Max(s => s.Index) + 1 : 0;
            SkillItem skill = SkillItem.Create(name, id, x, y, l, t, r, b, index: zindex, flip, skillNode);
            if (skillNode != null && skill != null)
            {
                LoadSceneItemResource?.Invoke(skill);
                RequestAddToLayer(skill);
                return true;
            }
            else return false;
        }

        public bool SummonDraggableAniItem(string aniPath, int x, int y, int l, int t, int r, int b, bool flip, bool showRect)
        {
            var aniNode = PluginManager.FindWz(aniPath);
            var zindex = Scene.Fly.Skill.Slots.Count > 0 ? Scene.Fly.Skill.Slots.Max(s => s.Index) + 1 : 0;
            DraggableAniItem obj = DraggableAniItem.Create(x, y, l, t, r, b, index: zindex, flip, aniNode, showRect);
            if (aniNode != null && obj != null)
            {
                LoadSceneItemResource?.Invoke(obj);
                RequestAddToLayer(obj);
                return true;
            }
            else return false;
        }

        public void UnsummonDraggableItem(DraggableItem drag)
        {
            RequestRemoveFromLayer(drag);
        }

        private void RequestMoveLayer(LifeItem lifeItem, int prev, int next)
        {
            if (lifeItem == null || prev == 0 || next == 0 || prev == next) return;

            moveLayerQueue.Add(new Tuple<SceneItem, int, int>(lifeItem, prev, next));
        }

        private void RequestAddToLayer(LifeItem lifeItem, int foothold)
        {
            if (lifeItem == null || foothold == 0) return;

            addToLayerQueue.Add(new Tuple<SceneItem, int>(lifeItem, foothold));
        }

        private void RequestAddToLayer(DraggableItem drag)
        {
            if (drag == null) return;

            addToLayerQueue.Add(new Tuple<SceneItem, int>(drag, 0));
        }

        private void RequestRemoveFromLayer(SceneItem sceneItem)
        {
            if (sceneItem == null) return;

            removeFromLayerQueue.Add(sceneItem);
        }

        public void ExecuteQueue()
        {
            ExecuteMoveLayerQueue();
            ExecuteAddToLayerQueue();
            ExecuteRemoveFromLayerQueue();
        }

        private void ExecuteMoveLayerQueue()
        {
            foreach (var task in moveLayerQueue)
            {
                SceneItem target = task.Item1;
                int prev = task.Item2;
                int next = task.Item3;
                if (prev != -1)
                {
                    ContainerNode<FootholdItem> prevFHNode = FindFootholdByID(prev);
                    if (prevFHNode.Slots.Remove(target))
                    {
                        if (next != -1)
                        {
                            ContainerNode<FootholdItem> nextFHNode = FindFootholdByID(next);
                            nextFHNode.Slots.Add(target);
                        }
                        else
                        {
                            Scene.Fly.Sky.Slots.Add(target);
                        }
                    }
                }
                else
                {
                    if (Scene.Fly.Sky.Slots.Remove(target))
                    {
                        if (next != -1)
                        {
                            ContainerNode<FootholdItem> nextFHNode = FindFootholdByID(next);
                            nextFHNode.Slots.Add(target);
                        }
                        else
                        {
                            Scene.Fly.Sky.Slots.Add(target);
                        }
                    }
                }
            }
            moveLayerQueue.Clear();
        }

        private void ExecuteAddToLayerQueue()
        {
            foreach (var task in addToLayerQueue)
            {
                SceneItem target = task.Item1;
                int foothold = task.Item2;
                if (target is LifeItem || target is MobProjectileItem)
                {
                    ContainerNode<FootholdItem> fhNode;
                    if (foothold != -1 && (fhNode = FindFootholdByID(foothold)) != null)
                    {
                        fhNode.Slots.Add(target);
                    }
                    else
                    {
                        Scene.Fly.Sky.Slots.Add(target);
                    }
                }
                else if (target is DraggableItem)
                {
                    Scene.Fly.Skill.Slots.Add(target);
                }
            }
            addToLayerQueue.Clear();
        }

        private void ExecuteRemoveFromLayerQueue()
        {
            foreach (var target in removeFromLayerQueue)
            {
                if (target is LifeItem || target is MobProjectileItem)
                {
                    foreach (var fhNode in this.Scene.Layers.Nodes.OfType<LayerNode>()
                .SelectMany(layerNode => layerNode.Foothold.Nodes).OfType<ContainerNode<FootholdItem>>())
                    {
                        if (fhNode.Slots.Remove(target)) break;
                    }
                    Scene.Fly.Sky.Slots.Remove(target);
                }
                else if (target is DraggableItem)
                {
                    Scene.Fly.Skill.Slots.Remove(target);
                }
            }
            removeFromLayerQueue.Clear();
        }
    }
}
