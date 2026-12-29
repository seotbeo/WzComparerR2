using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using WzComparerR2.WzLib;
using WzComparerR2.MapRender.Particles;
using WzComparerR2.Common;
using WzComparerR2.MapRender.Config;
using WzComparerR2.MapRender.Patches2;
using WzComparerR2.MapRender.UI;
using WzComparerR2.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Form = System.Windows.Forms.Form;
using JLChnToZ.IMEHelper;

#region USING_EK
using EmptyKeys.UserInterface;
using KeyBinding = EmptyKeys.UserInterface.Input.KeyBinding;
using RelayCommand = EmptyKeys.UserInterface.Input.RelayCommand;
using KeyCode = EmptyKeys.UserInterface.Input.KeyCode;
using ModifierKeys = EmptyKeys.UserInterface.Input.ModifierKeys;
using ServiceManager = EmptyKeys.UserInterface.Mvvm.ServiceManager;
using WzComparerR2.MapRender.Effects;
using WzComparerR2.Animation;
using WzComparerR2.PluginBase;
using System.Threading;
#endregion

namespace WzComparerR2.MapRender
{
    public partial class FrmMapRender2 : Game
    {
        public FrmMapRender2()
        {
            graphics = new GraphicsDeviceManager(this);
            graphics.DeviceCreated += Graphics_DeviceCreated;
            graphics.DeviceResetting += Graphics_DeviceResetting;
            graphics.GraphicsProfile = GraphicsProfile.HiDef;

            this.MaxElapsedTime = TimeSpan.MaxValue;
            this.IsFixedTimeStep = false;
            this.TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60);
            this.InactiveSleepTime = TimeSpan.FromSeconds(1.0 / 30);
            this.IsMouseVisible = true;
            this.Exiting += (o, e) => this.OnExiting();

            this.Content = new WcR2ContentManager(this.Services);
            this.patchVisibility = new PatchVisibility();
            this.patchVisibility.FootHoldVisible = false;
            this.patchVisibility.LadderRopeVisible = false;
            this.patchVisibility.SkyWhaleVisible = false;
            this.patchVisibility.IlluminantClusterPathVisible = false;
            this.patchVisibility.SpringPortalPathVisible = false;
            this.patchVisibility.PortalRangeVisible = false;
            this.patchVisibility.ObstacleAreaVisible = false;
            this.patchVisibility.MobHitboxVisible = false;
            this.patchVisibility.CaptureRectVisible = false;

            var form = Form.FromHandle(this.Window.Handle) as Form;
            form.Load += Form_Load;
            form.GotFocus += Form_GotFocus;
            form.LostFocus += Form_LostFocus;
            form.FormClosing += Form_FormClosing;
            form.FormClosed += Form_FormClosed;

            this.imeHelper = new IMEHandler(this, true);
            this.Exiting += (o, e) => this.imeHelper.Dispose();
            this.Disposed += (o, e) => this.imeHelper.Dispose();
            GameExt.FixKeyboard(this);
        }

        private void Form_Load(object sender, EventArgs e)
        {
            var form = (Form)sender;
            form.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            form.SetDesktopLocation(0, 0);
        }

        private void Form_GotFocus(object sender, EventArgs e)
        {
            ApplyAudioMute(false);
        }

        private void Form_LostFocus(object sender, EventArgs e)
        {
            ApplyAudioMute(this.muteOnLeaveFocus);
        }

        private void Form_FormClosing(object sender, System.Windows.Forms.FormClosingEventArgs e)
        {
            GameExt.ReleaseKeyboard(this);
        }

        private void Form_FormClosed(object sender, System.Windows.Forms.FormClosedEventArgs e)
        {
            GameExt.EnsureGameExit(this);
        }

        private void Graphics_DeviceCreated(object sender, EventArgs e)
        {
            this.engine = new WcR2Engine(this.GraphicsDevice,
                graphics.PreferredBackBufferWidth,
                graphics.PreferredBackBufferHeight);

            WcR2Engine.FixEKBugs();

            (this.engine.AssetManager as WcR2AssetManager).DefaultContentManager = this.Content as WcR2ContentManager;
        }

        private void Graphics_DeviceResetting(object sender, EventArgs e)
        {
            // fix DXGI error 0x887A0001 on gamewindow resizing
            WzComparerR2.Rendering.D2DFactory.Instance.ReleaseContext(graphics.GraphicsDevice);
        }

        public StringLinker StringLinker { get; set; }

        GraphicsDeviceManager graphics;
        Wz_Image mapImg;
        RenderEnv renderEnv;
        MapData mapData;
        ResourceLoader resLoader;
        MeshBatcher batcher;
        LightRenderer lightRenderer;
        PatchVisibility patchVisibility;

        bool prepareCapture;
        bool captureViewPortOnly;
        bool ForceCaptureWithResolution;
        bool showFootholdBoundary;
        bool enableMobMovement;
        bool enableMobDownJump;
        bool mobMovementPaused;
        bool objRemoveMode;
        Task captureTask;
        Resolution resolution;
        float opacity;
        bool muteOnLeaveFocus;
        readonly CancellationTokenSource audioLifetime = new System.Threading.CancellationTokenSource();

        List<ItemRect> allItems = new List<ItemRect>();
        List<ItemRect> allDraggableItems = new List<ItemRect>();
        List<KeyValuePair<SceneItem, MeshItem>> drawableItemsCache = new List<KeyValuePair<SceneItem, MeshItem>>();
        MapRenderUIRoot ui;
        Tooltip2 tooltip;
        WcR2Engine engine;

        public MapRenderTimer Timer { get; } = new MapRenderTimer();

        CoroutineManager cm;
        FpsCounter fpsCounter;
        readonly List<IDisposable> attachedEvent = new List<IDisposable>();
        IMEHandler imeHelper;

        bool isUnloaded;
        bool isExiting;

        CaptureRectItem CaptureRectItem = new CaptureRectItem();
        Rectangle CaptureRect
        {
            get { return this.CaptureRectItem?.Rect ?? Rectangle.Empty; }
            set { this.CaptureRectItem.Rect = value; }
        }

        UIOptions _uiOptionsInstance;
        UIOptions UIOptionsInstance
        {
            get
            {
                if (_uiOptionsInstance == null)
                {
                    _uiOptionsInstance = CreateUIOptions();
                }
                return _uiOptionsInstance;
            }
        }

        protected override void Initialize()
        {

            //init services
            this.Services.AddService<Random>(new Random());
            this.Services.AddService<IRandom>(new ParticleRandom(this.Services.GetService<Random>()));
            this.Services.AddService<IMEHandler>(this.imeHelper);

            ServiceManager.Instance.AddService<IMEHandler>(this.imeHelper);

            //init components
            this.renderEnv = new RenderEnv(this, this.graphics);
            this.batcher = new MeshBatcher(this.GraphicsDevice) { CullingEnabled = true };
            this.lightRenderer = new LightRenderer(this.GraphicsDevice);
            this.resLoader = new ResourceLoader(this.Services);
            this.resLoader.PatchVisibility = this.patchVisibility;
            this.ui = new MapRenderUIRoot();
            this.BindingUIInput();
            this.tooltip = new Tooltip2(this.Content);
            this.tooltip.StringLinker = this.StringLinker;
            this.cm = new CoroutineManager(this);
            this.cm.StartCoroutine(OnStart()); //entry
            this.Components.Add(cm);
            this.fpsCounter = new FpsCounter(this) { UseStopwatch = true };
            this.Components.Add(fpsCounter);

            this.ApplySetting();
            SwitchResolution(Resolution.Window_1366_768);
            base.Initialize();

            //init UI teleport
            this.ui.Teleport.Sl = this.StringLinker;
            this.ui.WorldMap.StringLinker = this.StringLinker;
        }

        protected override void OnActivated(object sender, EventArgs args)
        {
            base.OnActivated(sender, args);
        }

        protected override void OnDeactivated(object sender, EventArgs args)
        {
            base.OnDeactivated(sender, args);
        }

        private UIOptions CreateUIOptions()
        {
            var uiWnd = new UIOptions
            {
                DataContext = new UIOptionsDataModel(),
                Visibility = EmptyKeys.UserInterface.Visibility.Hidden,
                Parent = this.ui
            };

            uiWnd.OK += UIOption_OK;
            uiWnd.Cancel += UIOption_Cancel;
            uiWnd.ResetSCRect += UIOption_ResetSCRect;
            uiWnd.ChkForceClickEvent += UIOption_ChkForceClickEvent;
            uiWnd.Visible += UiWnd_Visible;

            this.ui.Windows.Add(uiWnd);

            return uiWnd;
        }

        private void BindingUIInput()
        {
            //键盘事件
            //切换分辨率
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => SwitchResolution()), KeyCode.Enter, ModifierKeys.Alt));

            //开关小地图
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.ui.Minimap.Toggle()), KeyCode.M, ModifierKeys.None) { IsRepeatEnabled = true });
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.ui.WorldMap.Toggle()), KeyCode.W, ModifierKeys.None) { IsRepeatEnabled = true });

            //选项界面
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ =>
            {
                UIOptionsInstance.Toggle();
            }), KeyCode.Escape, ModifierKeys.None));

            //截图
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => { if (CanCapture()) prepareCapture = true; captureViewPortOnly = false; }), KeyCode.Scroll, ModifierKeys.None));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => { if (CanCapture()) prepareCapture = true; captureViewPortOnly = true; }), KeyCode.S, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.patchVisibility.CaptureRectVisible = !this.patchVisibility.CaptureRectVisible), KeyCode.S, ModifierKeys.None));

            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => { renderEnv.Camera.AdjustRectEnabled = !renderEnv.Camera.AdjustRectEnabled; }), KeyCode.U, ModifierKeys.Control));

            //몬스터 제어
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.mapData?.ResetAllMobs()), KeyCode.R, ModifierKeys.None));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.mobMovementPaused = !this.mobMovementPaused), KeyCode.P, ModifierKeys.None));

            //소환된 스킬 제거 모드
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => SetRemoveSkillState()), KeyCode.Delete, ModifierKeys.None));

            //层隐藏
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.patchVisibility.BackVisible = !this.patchVisibility.BackVisible), KeyCode.D1, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.patchVisibility.ReactorVisible = !this.patchVisibility.ReactorVisible), KeyCode.D2, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.patchVisibility.ObjVisible = !this.patchVisibility.ObjVisible), KeyCode.D3, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.patchVisibility.TileVisible = !this.patchVisibility.TileVisible), KeyCode.D4, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.patchVisibility.NpcVisible = !this.patchVisibility.NpcVisible), KeyCode.D5, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ =>
            {
                if (!this.patchVisibility.MobVisible)
                {
                    this.patchVisibility.MobVisible = true;
                }
                else if (!this.patchVisibility.MobHitboxVisible)
                {
                    this.patchVisibility.MobHitboxVisible = true;
                }
                else
                {
                    this.patchVisibility.MobVisible = false;
                    this.patchVisibility.MobHitboxVisible = false;
                }
            }), KeyCode.D6, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ =>
            {
                var visible = this.patchVisibility.FootHoldVisible;
                this.patchVisibility.FootHoldVisible = !visible;
                this.patchVisibility.LadderRopeVisible = !visible;
                this.patchVisibility.SkyWhaleVisible = !visible;
                this.patchVisibility.IlluminantClusterPathVisible = !visible;
                this.patchVisibility.SpringPortalPathVisible = !visible;
                this.patchVisibility.PortalRangeVisible = !visible;
                this.patchVisibility.ObstacleAreaVisible = !visible;
            }), KeyCode.D7, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ =>
            {
                var portals = this.mapData.Scene.Portals;
                if (!this.patchVisibility.PortalVisible)
                {
                    this.patchVisibility.PortalVisible = true;
                    this.patchVisibility.PortalInEditMode = false;
                    foreach (var item in portals)
                    {
                        item.View.IsEditorMode = false;
                    }
                    this.patchVisibility.IlluminantClusterVisible = true;
                }
                else if (!this.patchVisibility.PortalInEditMode)
                {
                    this.patchVisibility.PortalInEditMode = true;
                    foreach (var item in portals)
                    {
                        item.View.IsEditorMode = true;
                    }
                    this.patchVisibility.IlluminantClusterVisible = false;
                }
                else
                {
                    this.patchVisibility.PortalVisible = false;
                }
            }), KeyCode.D8, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.patchVisibility.FrontVisible = !this.patchVisibility.FrontVisible), KeyCode.D9, ModifierKeys.Control));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.patchVisibility.EffectVisible = !this.patchVisibility.EffectVisible), KeyCode.D0, ModifierKeys.Control));
            //移动操作
            #region 移动操作
            {
                //键盘移动
                int boostMoveFlag = 0;
                var direction1 = Vector2.Zero;

                Action<Vector2> calcKeyboardMoveDir = dir =>
                {
                    if (dir.X != 0)
                    {
                        var preMove = dir.X * 10 * (boostMoveFlag != 0 ? 3 : 1);

                        if (Math.Sign(preMove) * Math.Sign(direction1.X) == -1
                            && Math.Abs(direction1.X) <= Math.Abs(preMove))
                        {
                            direction1.X = 0;
                        }
                        else
                        {
                            direction1.X += preMove;
                        }
                    }
                    if (dir.Y != 0)
                    {
                        var preMove = dir.Y * 10 * (boostMoveFlag != 0 ? 3 : 1);

                        if (Math.Sign(preMove) * Math.Sign(direction1.Y) == -1
                            && Math.Abs(direction1.Y) <= Math.Abs(preMove))
                        {
                            direction1.Y = 0;
                        }
                        else
                        {
                            direction1.Y += preMove;
                        }
                    }
                };

                //键盘动量减速
                Action keyboardMoveSlowDown = () =>
                {
                    if (direction1.X > 2 || direction1.X < -2) direction1.X *= 0.98f;
                    else direction1.X = 0;
                    if (direction1.Y > 2 || direction1.Y < 2) direction1.Y *= 0.98f;
                    else direction1.Y = 0;
                };

                EmptyKeys.UserInterface.Input.KeyEventHandler keyEv;
                var keyApplied = new Dictionary<KeyCode, bool>();

                keyEv = (o, e) =>
                {
                    if (EmptyKeys.UserInterface.Input.InputManager.Current.FocusedElement is EmptyKeys.UserInterface.Controls.Primitives.TextBoxBase)
                    {
                        return;
                    }

                    switch (e.Key)
                    {
                        case KeyCode.Up:
                            calcKeyboardMoveDir(new Vector2(0, -1));
                            break;
                        case KeyCode.Down:
                            calcKeyboardMoveDir(new Vector2(0, 1));
                            break;
                        case KeyCode.Left:
                            calcKeyboardMoveDir(new Vector2(-1, 0));
                            break;
                        case KeyCode.Right:
                            calcKeyboardMoveDir(new Vector2(1, 0));
                            break;

                        case KeyCode.LeftControl:
                            boostMoveFlag |= 0x01;
                            this.ui.OnCtrlKeyDown();
                            break;
                        case KeyCode.RightControl:
                            boostMoveFlag |= 0x02;
                            this.ui.OnCtrlKeyDown();
                            break;

                        default:
                            return;
                    }
                    keyApplied[e.Key] = true;
                    e.Handled = true;
                };
                this.ui.PreviewKeyDown += keyEv;
                this.attachedEvent.Add(EventDisposable(keyEv, _ev => this.ui.PreviewKeyDown -= _ev));

                keyEv = (o, e) =>
                {
                    switch (e.Key)
                    {
                        case KeyCode.Up:
                        case KeyCode.Down:
                        case KeyCode.Left:
                        case KeyCode.Right:
                            if (keyApplied.TryGetValue(e.Key, out bool pressed) && pressed)
                            {
                                keyApplied[e.Key] = false;
                                e.Handled = true;
                            }
                            break;

                        case KeyCode.LeftControl:
                            boostMoveFlag &= ~0x01;
                            this.ui.OnCtrlKeyUp();
                            break;
                        case KeyCode.RightControl:
                            boostMoveFlag &= ~0x02;
                            this.ui.OnCtrlKeyUp();
                            break;
                    }
                };
                this.ui.PreviewKeyUp += keyEv;
                this.attachedEvent.Add(EventDisposable(keyEv, _ev => this.ui.PreviewKeyUp -= _ev));

                //鼠标移动
                bool isMouseDown = false;
                var direction2 = Vector2.Zero;

                Action<EmptyKeys.UserInterface.Input.MouseEventArgs> calcMouseMoveDir = e =>
                {
                    var mousePos = e.GetPosition();
                    Vector2 vec = new Vector2(2 * mousePos.X / this.ui.Width - 1, 2 * mousePos.Y / this.ui.Height - 1);
                    var distance = vec.Length();
                    if (distance >= 0.4f)
                    {
                        vec *= (distance - 0.4f) / distance;
                    }
                    else
                    {
                        vec = Vector2.Zero;
                    }
                    direction2 = vec * 20;
                };

                EmptyKeys.UserInterface.Input.MouseEventHandler mouseEv;
                EmptyKeys.UserInterface.Input.MouseButtonEventHandler mouseBtnEv;

                mouseBtnEv = (o, e) =>
                {
                    if (e.ChangedButton == EmptyKeys.UserInterface.Input.MouseButton.Right)
                    {
                        isMouseDown = true;
                        calcMouseMoveDir(e);
                    }
                };
                this.ui.MouseDown += mouseBtnEv;
                this.attachedEvent.Add(EventDisposable(mouseBtnEv, _ev => this.ui.MouseDown -= _ev));

                mouseEv = (o, e) =>
                {
                    if (isMouseDown)
                    {
                        calcMouseMoveDir(e);
                    }
                };
                this.ui.MouseMove += mouseEv;
                this.attachedEvent.Add(EventDisposable(mouseEv, _ev => this.ui.MouseMove -= _ev));

                mouseBtnEv = (o, e) =>
                {
                    if (e.ChangedButton == EmptyKeys.UserInterface.Input.MouseButton.Right)
                    {
                        isMouseDown = false;
                        direction2 = Vector2.Zero;
                    }
                };
                this.ui.MouseUp += mouseBtnEv;
                this.attachedEvent.Add(EventDisposable(mouseBtnEv, _ev => this.ui.MouseUp -= _ev));

                EmptyKeys.UserInterface.Input.MouseWheelEventHandler mouseWheelEv;

                mouseWheelEv = (o, e) =>
                {
                    if (!EmptyKeys.UserInterface.Input.Keyboard.IsControlPressed || e.Delta == 0) return;

                    var beforeMousePos = this.renderEnv.Camera.CameraToWorld(this.renderEnv.Input.MousePosition).ToVector2();

                    this.renderEnv.Camera.ZoomLevel += (int)Math.Round(e.Delta / 120f);
                    this.renderEnv.Camera.ZoomLevel = MathHelper.Clamp(this.renderEnv.Camera.ZoomLevel, -20, 20);

                    var afterMousePos = this.renderEnv.Camera.CameraToWorld(this.renderEnv.Input.MousePosition).ToVector2();
                    this.renderEnv.Camera.Center += (beforeMousePos - afterMousePos) * this.renderEnv.Camera.Scale;
                };

                this.ui.MouseWheel += mouseWheelEv;
                this.attachedEvent.Add(EventDisposable(mouseWheelEv, _ev => this.ui.MouseWheel -= _ev));

                //更新事件
                EventHandler ev = (o, e) =>
                {
                    this.renderEnv.Camera.Center += direction1 + direction2 * ((boostMoveFlag != 0) ? 3 : 1);
                    keyboardMoveSlowDown();
                    SetCameraChangedEffect(this.renderEnv.Camera.Center / this.renderEnv.Camera.Scale);
                };
                this.ui.InputUpdated += ev;
                this.attachedEvent.Add(EventDisposable(ev, _ev => this.ui.InputUpdated -= _ev));
            }
            #endregion

            //点击事件
            var disposable = UIHelper.RegisterClickEvent<SceneItem>(this.ui, this.ui.ContentControl,
                (sender, point) =>
                {
                    var cameraScale = this.renderEnv.Camera.Scale;
                    int x = (int)(point.X / cameraScale);
                    int y = (int)(point.Y / cameraScale);
                    var mouseTarget = this.allItems.Reverse<ItemRect>().FirstOrDefault(item =>
                    {
                        return item.rect.Contains(x, y) && (item.item is PortalItem || item.item is IlluminantClusterItem || item.item is ReactorItem || item.item is LifeItem || item.item is DraggableItem);
                    });
                    if (mouseTarget.item is DraggableItem) return null;
                    return mouseTarget.item;
                },
                onClick: this.OnSceneItemClick);
            this.attachedEvent.Add(disposable);

            var disposable_draggableItemEvent = UIHelper.RegisterClickEvent<DraggableItem>(this.ui, this.ui.ContentControl,
                (sender, point) =>
                {
                    var cameraScale = this.renderEnv.Camera.Scale;
                    int x = (int)(point.X / cameraScale);
                    int y = (int)(point.Y / cameraScale);
                    var mouseTarget = this.allDraggableItems.Reverse<ItemRect>().FirstOrDefault(item =>
                    {
                        return item.rect.Contains(x, y) && (item.item is DraggableItem);
                    });
                    return mouseTarget.item as DraggableItem;
                },
                onMouseDown: this.OnDraggableItemMouseDown,
                onMouseMove: this.OnDraggableItemMouseMove,
                onMouseEnter: this.OnDraggableItemMouseEnter,
                onMouseLeave: this.OnDraggableItemMouseLeave,
                onClick: this.OnDraggableItemClick);
            this.attachedEvent.Add(disposable_draggableItemEvent);

            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => {
                if (this.ui.Visibility == Visibility.Visible)
                {
                    this.ui.ChatBox.TextBoxChat.Focus();
                }
            }), KeyCode.Enter, ModifierKeys.None));
            this.ui.InputBindings.Add(new KeyBinding(new RelayCommand(_ => this.ui.ChatBox.Toggle()), KeyCode.Oem3, ModifierKeys.None));
            this.ui.WorldMap.MapSpotClick += WorldMap_MapSpotClick;
            this.ui.Minimap.ReturnToTownClick += (_, _) =>
            {
                var retMapID = this.mapData?.ReturnMap;
                if (retMapID != null && retMapID != 999999999 && retMapID != this.mapData.ID)
                {
                    this.WorldMap_MapSpotClick(this.ui.Minimap, new UIWorldMap2.MapSpotEventArgs(retMapID.Value));
                }
            };
            this.ui.Teleport.SelectedMapGo += Teleport_SelectedMapGo;
            this.ui.ChatBox.TextBoxChat.TextSubmit += ChatBox_TextSubmit;
        }

        private void UIOption_OK(object sender, EventArgs e)
        {
            var wnd = sender as UIOptions;
            var data = wnd.DataContext as UIOptionsDataModel;
            SaveOptionData(data);
            wnd.Hide();

            ApplySetting();
        }

        private void UIOption_Cancel(object sender, EventArgs e)
        {
            var wnd = sender as UIOptions;
            wnd.Hide();
        }
        
        private void UIOption_ResetSCRect(object sender, EventArgs e)
        {
            var wnd = sender as UIOptions;
            var data = wnd.DataContext as UIOptionsDataModel;
            ResetCaptureRect();
            LoadCaptureRectOptionData(data);
        }

        private void UIOption_ChkForceClickEvent(object sender, EventArgs e)
        {
            var wnd = sender as UIOptions;
            var data = wnd.DataContext as UIOptionsDataModel;
            this.ForceCaptureWithResolution = data.ForceCaptureWithResolution;
            if (data.ForceCaptureWithResolution)
            {
                ResetCaptureRect();
                LoadCaptureRectOptionData(data);
            }
        }
        
        private void UiWnd_Visible(object sender, RoutedEventArgs e)
        {
            var wnd = sender as UIOptions;
            var data = wnd.DataContext as UIOptionsDataModel;
            LoadOptionData(data);
            wnd.EnableButtons();
        }

        private void SpineSelector_Visible(object sender, RoutedEventArgs e)
        {
            UISpineSelector wnd = sender as UISpineSelector;
            wnd.Left = (int)Math.Max(0, (this.ui.Width - wnd.Width) / 2);
            wnd.Top = (int)Math.Max(0, (this.ui.Height - wnd.Height) / 2);
        }

        private void WorldMap_MapSpotClick(object sender, UIWorldMap2.MapSpotEventArgs e)
        {
            int mapID = e.MapID;

            var callback = new EmptyKeys.UserInterface.Input.RelayCommand<MessageBoxResult>(r =>
            {
                if (r == MessageBoxResult.OK)
                {
                    this.MoveToPortal(mapID, "sp");
                }
            });

            StringResult sr = null;
            this.StringLinker?.StringMap.TryGetValue(mapID, out sr);
            string mapName = sr?["mapName"] ?? "(null)";
            int last = (mapName.LastOrDefault(c => c >= '가' && c <= '힣') - '가') % 28;
            //var message = string.Format("是否传送到地图\r\n{0} ({1})？", sr?.Name ?? "null", mapID);
            var message = mapName + (last == 0 || last == 8 ? "" : "으") + "로 이동하시겠습니까?";
            MessageBox.Show(message, "", MessageBoxButton.OKCancel, callback, false);
        }

        private void Teleport_SelectedMapGo(object sender, UITeleport.SelectedMapGoEventArgs e)
        {
            int mapID = e.MapID;
            this.MoveToPortal(mapID, "sp");
        }

        private void ChatBox_TextSubmit(object sender, TextEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(e.Text))
            {
                if (e.Text.StartsWith("/"))
                {
                    ChatCommand(e.Text);
                }
                else
                {
                    this.ui.ChatBox.AppendTextNormal("MapRender: " + e.Text);
                }
            }
        }

        private async void ChatCommand(string command)
        {
            string[] arguments = command.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (arguments.Length <= 0)
            {
                return;
            }

            switch (arguments[0].ToLower())
            {
                case "/help":
                case "/?":
                    this.ui.ChatBox.AppendTextHelp(@"/help : 도움말 표시");
                    this.ui.ChatBox.AppendTextHelp(@"/map (mapID) : 해당 맵으로 이동");
                    this.ui.ChatBox.AppendTextHelp(@"/back : 이전 맵으로 이동");
                    this.ui.ChatBox.AppendTextHelp(@"/home : 마을로 귀환");
                    this.ui.ChatBox.AppendTextHelp(@"/history [maxCount] : 방문 기록 보기");
                    this.ui.ChatBox.AppendTextHelp(@"/minimap : 미니맵 설정");
                    this.ui.ChatBox.AppendTextHelp(@"/scene : 장면 설정");
                    this.ui.ChatBox.AppendTextHelp(@"/skill : 스킬 소환");
                    this.ui.ChatBox.AppendTextHelp(@"/spine : Spine 애니메이션 지정 창 열기");
                    this.ui.ChatBox.AppendTextHelp(@"/summon : 몬스터 소환");
                    this.ui.ChatBox.AppendTextHelp(@"/quest : 퀘스트 설정");
                    this.ui.ChatBox.AppendTextHelp(@"/questex : 퀘스트 키의 값 설정");
                    this.ui.ChatBox.AppendTextHelp(@"/date : 시각 설정");
                    this.ui.ChatBox.AppendTextHelp(@"/multibgm : Multi BGM 설정");
                    break;

                case "/map":
                    int toMapID;
                    if (arguments.Length > 1 && Int32.TryParse(arguments[1], out toMapID) && toMapID > -1)
                    {
                        this.MoveToPortal(toMapID, "sp");
                    }
                    else
                    {
                        this.ui.ChatBox.AppendTextSystem($"정확한 맵 ID를 입력하세요.");
                    }
                    break;

                case "/back":
                    if (this.viewHistory.Count > 0)
                    {
                        this.MoveToLastMap();
                    }
                    else
                    {
                        this.ui.ChatBox.AppendTextSystem($"이전 맵이 없습니다.");
                    }
                    break;

                case "/home":
                    var retMapID = this.mapData?.ReturnMap;
                    if (retMapID == null || retMapID == 999999999)
                    {
                        this.ui.ChatBox.AppendTextSystem($"마을로 귀환할 수 없습니다.");
                    }
                    else
                    {
                        this.MoveToPortal(retMapID, "sp");
                    }
                    break;

                case "/history":
                    int historyCount;
                    if (!(arguments.Length > 1
                        && Int32.TryParse(arguments[1], out historyCount)
                        && historyCount > 0))
                    {
                        historyCount = 5;
                    }
                    this.ui.ChatBox.AppendTextHelp($"방문한 맵 개수: ({this.viewHistory.Count})");
                    var node = this.viewHistory.Last;
                    while (node != null && historyCount > 0)
                    {
                        StringResult sr = null;
                        if (node.Value != null && this.StringLinker != null)
                        {
                            this.StringLinker.StringMap.TryGetValue(node.Value.MapID, out sr);
                        }
                        this.ui.ChatBox.AppendTextHelp($"  {sr?.Name ?? "(null)"}({node.Value.MapID})");

                        node = node.Previous;
                        historyCount--;
                    }
                    break;
                    
                case "/minimap":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    var canvasList = this.mapData?.MiniMap?.ExtraCanvas;
                    switch (arguments.ElementAtOrDefault(1))
                    {
                        case "list":
                            this.ui.ChatBox.AppendTextHelp($"미니맵: {string.Join(", ", canvasList?.Keys)}");
                            break;

                        case "set":
                            string canvasName = arguments.ElementAtOrDefault(2);
                            if (canvasList != null && canvasList.TryGetValue(canvasName, out Texture2D canvas))
                            {
                                this.ui.Minimap.MinimapCanvas = engine.Renderer.CreateTexture(canvas);
                                this.ui.ChatBox.AppendTextHelp($"미니맵 변경 완료: {canvasName}");
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($"미니맵을 찾을 수 없습니다: {canvasName}");
                            }
                            break;

                        default:
                            this.ui.ChatBox.AppendTextHelp(@"/minimap list : 미니맵 목록 보기");
                            this.ui.ChatBox.AppendTextHelp(@"/minimap set (canvasName) : 해당 미니맵으로 변경");
                            break;
                    }
                    break;

                case "/scene":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    switch (arguments.ElementAtOrDefault(1))
                    {
                        case "tag":
                            switch (arguments.ElementAtOrDefault(2))
                            {
                                case "list":
                                    var mapTags = GetSceneContainers(this.mapData?.Scene)
                                        .SelectMany(container => container.Slots)
                                        .Where(sceneItem => sceneItem.Tags != null && sceneItem.Tags.Length > 0)
                                        .SelectMany(sceneItem => sceneItem.Tags)
                                        .Distinct()
                                        .OrderBy(tag => tag)
                                        .ToList();
                                    this.ui.ChatBox.AppendTextHelp($"태그 목록: {string.Join(", ", mapTags)}");
                                    break;
                                case "info":
                                    var visibleTags = this.patchVisibility.TagsVisible.Where(kv => kv.Value).Select(kv => kv.Key).ToList();
                                    var hiddenTags = this.patchVisibility.TagsVisible.Where(kv => !kv.Value).Select(kv => kv.Key).ToList();
                                    this.ui.ChatBox.AppendTextHelp($"태그 기본 표시 상태: {this.patchVisibility.DefaultTagVisible}");
                                    this.ui.ChatBox.AppendTextHelp($"보인 태그: {string.Join(", ", visibleTags)}");
                                    this.ui.ChatBox.AppendTextHelp($"숨긴 태그: {string.Join(", ", hiddenTags)}");
                                    break;
                                case "show":
                                    string[] tags = arguments.Skip(3).ToArray();
                                    if (tags.Length > 0)
                                    {
                                        foreach (var tag in tags)
                                        {
                                            this.patchVisibility.SetTagVisible(tag, true);
                                        }
                                        this.ui.ChatBox.AppendTextHelp($"태그 보이기 완료: {string.Join(", ", tags)}");
                                    }
                                    else
                                    {
                                        this.ui.ChatBox.AppendTextSystem("태그를 입력해주세요.");
                                    }
                                    break;
                                case "hide":
                                    tags = arguments.Skip(3).ToArray();
                                    if (tags.Length > 0)
                                    {
                                        foreach (var tag in tags)
                                        {
                                            this.patchVisibility.SetTagVisible(tag, false);
                                        }
                                        this.ui.ChatBox.AppendTextHelp($"태그 숨기기 완료: {string.Join(", ", tags)}");
                                    }
                                    else
                                    {
                                        this.ui.ChatBox.AppendTextSystem("태그를 입력해주세요.");
                                    }
                                    break;
                                case "reset":
                                    tags = arguments.Skip(3).ToArray();
                                    if (tags.Length > 0)
                                    {
                                        this.patchVisibility.ResetTagVisible(tags);
                                        this.ui.ChatBox.AppendTextHelp($"태그 표시 상태 재설정 완료: {string.Join(", ", tags)}");
                                    }
                                    else
                                    {
                                        this.ui.ChatBox.AppendTextSystem("태그를 입력해주세요.");
                                    }
                                    break;
                                case "reset-all":
                                    this.patchVisibility.ResetTagVisible();
                                    this.ui.ChatBox.AppendTextHelp($"모든 태그 표시 상태 재설정 완료");
                                    break;
                                case "set-default":
                                    if (bool.TryParse(arguments.ElementAtOrDefault(3), out bool isVisible))
                                    {
                                        this.patchVisibility.DefaultTagVisible = isVisible;
                                        this.ui.ChatBox.AppendTextHelp($"태그 기본 표시 상태 설정 완료: {isVisible}");
                                    }
                                    else
                                    {
                                        this.ui.ChatBox.AppendTextSystem("정확한 기본값을 입력하세요.");
                                    }
                                    break;
                                default:
                                    this.ui.ChatBox.AppendTextHelp(@"/scene tag list : 태그 목록 보기");
                                    this.ui.ChatBox.AppendTextHelp(@"/scene tag info : 현재 태그 표시 상태 확인");
                                    this.ui.ChatBox.AppendTextHelp(@"/scene tag show (tagName)... : 해당 태그 보이기");
                                    this.ui.ChatBox.AppendTextHelp(@"/scene tag hide (tagName)... : 해당 태그 숨기기");
                                    this.ui.ChatBox.AppendTextHelp(@"/scene tag reset (tagName)... : 해당 태그 표시 상태 재설정");
                                    this.ui.ChatBox.AppendTextHelp(@"/scene tag reset-all : 모든 태그 표시 상태 재설정");
                                    this.ui.ChatBox.AppendTextHelp(@"/scene tag set-default (true/false) : 태그 기본 표시 상태 설정");
                                    break;
                            }
                            break;

                        default:
                            this.ui.ChatBox.AppendTextHelp(@"/scene tag : 태그 표시 상태 설정");
                            break;
                    }
                    break;

                case "/date":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    switch (arguments.ElementAtOrDefault(1))
                    {
                        case "list":
                            List<Tuple<long, long>> dateList = this.mapData?.Scene.Npcs.SelectMany(item => item.Date).ToList() ?? new();
                            this.ui.ChatBox.AppendTextHelp($"관련된 시각 개수: ({dateList.Count()})");
                            foreach (Tuple<long, long> item in dateList)
                            {
                                this.ui.ChatBox.AppendTextHelp($"  {item.Item1} - {item.Item2}");
                            }
                            break;

                        case "set":
                            if (DateTime.TryParseExact(arguments.ElementAtOrDefault(2), "yyyyMMddHHmm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime datetime))
                            {
                                this.mapData.Date = datetime;
                                this.mapData.PreloadResource(resLoader);
                                this.ui.ChatBox.AppendTextSystem($"렌더링 기준 시각을 {datetime}(으)로 변경했습니다.");
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($"정확한 시각을 입력하세요.");
                            }
                            break;

                        default:
                            this.ui.ChatBox.AppendTextHelp(@"/date list : 관련된 시간 목록 보기");
                            this.ui.ChatBox.AppendTextHelp(@"/date set (yyyyMMddHHmm) : 렌더링 기준 시각 설정");
                            break;
                    }
                    break;

                case "/multibgm":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    switch (arguments.ElementAtOrDefault(1))
                    {
                        case "list":
                            if (!string.IsNullOrEmpty(this.mapData?.Bgm))
                            {
                                var path = new List<string>() { "Sound" };
                                path.AddRange(this.mapData.Bgm.Split('/'));
                                path[1] += path[1].Contains(".img") ? "" : ".img";
                                var bgmNode = PluginBase.PluginManager.FindWz(string.Join("\\", path));
                                var subNodes = bgmNode?.Nodes ?? new Wz_Node.WzNodeCollection(null);
                                this.ui.ChatBox.AppendTextHelp($"Multi BGM 개수: {subNodes.Count}");
                                foreach (Wz_Node subNode in subNodes)
                                {
                                    this.ui.ChatBox.AppendTextHelp($"  {subNode.Text}");
                                }
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextHelp($"Multi BGM 개수: 0");
                            }
                            break;

                        case "set":
                            if (this.sceneManagerState != SceneManagerState.Running || this.audioLifetime.IsCancellationRequested)
                            {
                                break;
                            }
                            string bgmName = string.Join(" ", arguments.Skip(2));
                            try
                            {
                                Music multiBgm = LoadBgm(this.mapData?.Bgm, bgmName);
                                if (multiBgm == null)
                                {
                                    this.ui.ChatBox.AppendTextHelp($"정확한 Multi BGM을 입력하세요.");
                                }
                                else if (await SwitchBgm(multiBgm, this.mapData, 1000))
                                {
                                    this.ui.ChatBox.AppendTextSystem($"Multi BGM을 {bgmName}(으)로 변경했습니다.");
                                }
                            }
                            catch (Exception)
                            {
                            }
                            break;

                        default:
                            this.ui.ChatBox.AppendTextHelp(@"/multibgm list : Multi BGM 목록 보기");
                            this.ui.ChatBox.AppendTextHelp(@"/multibgm set (multiBgm) : 해당 Multi BGM 재생");
                            break;
                    }
                    break;

                case "/quest":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    switch (arguments.ElementAtOrDefault(1))
                    {
                        case "list":
                            List<QuestInfo> questList = this.mapData?.Scene.Back.Slots.OfType<BackItem>().SelectMany(item => item.Quest)
                                .Concat(this.mapData.Scene.Layers.Nodes.SelectMany(l => ((LayerNode)l).Obj.Slots.OfType<ObjItem>().SelectMany(item => item.Quest)))
                                .Concat(this.mapData.Scene.Npcs.SelectMany(item => item.Quest))
                                .Concat(this.mapData.Scene.Front.Slots.OfType<BackItem>().SelectMany(item => item.Quest))
                                .Concat(GetSceneContainers(this.mapData.Scene).SelectMany(container => container.Slots).OfType<ParticleItem>().SelectMany(item => item.Quest))
                                .Concat(GetSceneContainers(this.mapData.Scene).SelectMany(container => container.Slots).OfType<ParticleItem>().SelectMany(item => item.SubItems).SelectMany(item => item.Quest))
                                .Distinct().ToList() ?? new();
                            this.ui.ChatBox.AppendTextHelp($"관련된 퀘스트 개수: ({questList.Count()})");
                            foreach (QuestInfo item in questList)
                            {
                                Wz_Node questInfoNode = PluginBase.PluginManager.FindWz($@"Quest\QuestData\{item.ID}.img\QuestInfo")
                                    ?? PluginBase.PluginManager.FindWz($@"Quest\QuestInfo.img\{item.ID}");
                                string questName = questInfoNode?.Nodes["name"].GetValueEx<string>(null) ?? "null";
                                this.ui.ChatBox.AppendTextHelp($"  {questName}({item.ID}) / {item.State}");
                            }
                            break;

                        case "set":
                            if (Int32.TryParse(arguments.ElementAtOrDefault(2), out int questID) && questID > -1 && Int32.TryParse(arguments.ElementAtOrDefault(3), out int questState) && questState >= -1 && questState <= 2)
                            {
                                this.patchVisibility.SetQuestVisible(questID, questState);
                                this.mapData.PreloadResource(resLoader);
                                Wz_Node questInfoNode = PluginBase.PluginManager.FindWz($@"Quest\QuestData\{questID}.img\QuestInfo")
                                    ?? PluginBase.PluginManager.FindWz($@"Quest\QuestInfo.img\{questID}");
                                string questName = questInfoNode?.Nodes["name"].GetValueEx<string>(null) ?? "null";
                                this.ui.ChatBox.AppendTextSystem($"{questName}({questID})의 상태를 {questState}(으)로 변경했습니다.");
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($"정확한 퀘스트 상태를 입력하세요.");
                            }
                            break;

                        default:
                            this.ui.ChatBox.AppendTextHelp(@"/quest list : 관련된 퀘스트 목록 보기");
                            this.ui.ChatBox.AppendTextHelp(@"/quest set (questID) (questState) : 해당 퀘스트의 상태 설정");
                            break;
                    }
                    break;

                case "/questex":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    switch (arguments.ElementAtOrDefault(1))
                    {
                        case "list":
                            List<QuestExInfo> questList = this.mapData?.Scene.Layers.Nodes.SelectMany(l => ((LayerNode)l).Obj.Slots.OfType<ObjItem>().SelectMany(item => item.Questex))
                                .Distinct().ToList() ?? new();
                            this.ui.ChatBox.AppendTextHelp($"관련된 퀘스트 키 개수: ({questList.Count()})");
                            foreach (QuestExInfo item in questList)
                            {
                                Wz_Node questInfoNode = PluginBase.PluginManager.FindWz($@"Quest\QuestData\{item.ID}.img\QuestInfo")
                                    ?? PluginBase.PluginManager.FindWz($@"Quest\QuestInfo.img\{item.ID}");
                                string questName = questInfoNode?.Nodes["name"].GetValueEx<string>(null) ?? "null";
                                this.ui.ChatBox.AppendTextHelp($"  {questName}({item.ID}) / 키:{item.Key}, 기본값:{item.State}");
                            }
                            break;

                        case "set":
                            string qkey = arguments.ElementAtOrDefault(3);
                            if (Int32.TryParse(arguments.ElementAtOrDefault(2), out int questID) && questID > -1 && Int32.TryParse(arguments.ElementAtOrDefault(4), out int questState) && questState >= -1 && qkey != null)
                            {
                                this.patchVisibility.SetQuestVisible(questID, qkey, questState);
                                this.mapData.PreloadResource(resLoader);
                                Wz_Node questInfoNode = PluginBase.PluginManager.FindWz($@"Quest\QuestData\{questID}.img\QuestInfo")
                                    ?? PluginBase.PluginManager.FindWz($@"Quest\QuestInfo.img\{questID}");
                                string questName = questInfoNode?.Nodes["name"].GetValueEx<string>(null) ?? "null";
                                this.ui.ChatBox.AppendTextSystem($"{questName}({questID}, 키={qkey})의 값을 {questState}(으)로 변경했습니다.");
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($"정확한 퀘스트 ID, 키, 값을 입력하세요.");
                            }
                            break;

                        default:
                            this.ui.ChatBox.AppendTextHelp(@"/questex list : 관련된 퀘스트 키 목록 보기");
                            this.ui.ChatBox.AppendTextHelp(@"/questex set (questID) (key) (questState) : 해당 퀘스트 키의 값 설정");
                            break;
                    }
                    break;

                case "/spine":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    var uiSpineSelector = this.ui.Windows.OfType<UISpineSelector>().FirstOrDefault();
                    if (uiSpineSelector == null)
                    {
                        uiSpineSelector = new UISpineSelector();
                        uiSpineSelector.Visible += SpineSelector_Visible;
                        uiSpineSelector.Visibility = EmptyKeys.UserInterface.Visibility.Visible;
                        this.ui.Windows.Add(uiSpineSelector);
                        uiSpineSelector.Parent = this.ui;
                        uiSpineSelector.Hide();
                    }

                    var back = this.mapData?.Scene.Back.Slots.OfType<BackItem>().Where(item => item.View.Animator is ISpineAnimator)
                        .Concat(this.mapData.Scene.Front.Slots.OfType<BackItem>().Where(item => item.View.Animator is ISpineAnimator)).ToList().AsReadOnly()
                        ?? new List<BackItem>().AsReadOnly();
                    var obj = this.mapData?.Scene.Layers.Nodes.OfType<LayerNode>()
                        .Select(layerNode => (IReadOnlyList<ObjItem>)layerNode.Obj.Slots.OfType<ObjItem>()
                            .Where(item => item.View.Animator is ISpineAnimator)
                            .ToList().AsReadOnly()).ToList().AsReadOnly()
                            ?? new List<IReadOnlyList<ObjItem>>().AsReadOnly();
                    uiSpineSelector.LoadTabContents(back, obj);

                    uiSpineSelector.Show();
                    break;

                case "/summon":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    {
                        CommandParser cp = new CommandParser(CommandParser.SummonSpecs, arguments);
                        string si = cp.GetPositional(0);
                        string sx = cp.GetPositional(1);
                        string sy = cp.GetPositional(2);
                        bool flip = cp.HasFlag("Flip");
                        bool regen = cp.HasFlag("Regen");
                        List<string> xRange = cp.GetOption("xRange");

                        if (string.Equals(si, "preset", StringComparison.OrdinalIgnoreCase))
                        {
                            var mapID = this.mapData.ID ?? 0;
                            IReadOnlyList<string> presets;
                            if (SummonPreset.MapPresets.TryGetValue(mapID, out presets))
                            {
                                if (string.Equals(sx, "list", StringComparison.OrdinalIgnoreCase))
                                {
                                    int i = 1;
                                    this.ui.ChatBox.AppendTextHelp($"프리셋 개수: ({presets.Count})");
                                    foreach (var preset in presets)
                                    {
                                        this.ui.ChatBox.AppendTextHelp($"{i++}: {preset}");
                                    }
                                }
                                else if (int.TryParse(sx, out int presetIndex))
                                {
                                    if (presetIndex >= 1 && presetIndex <= presets.Count && SummonPreset.AllPresets.TryGetValue(presets[presetIndex - 1], out var summons))
                                    {
                                        foreach (var summon in summons)
                                        {
                                            this.mapData.SummonMob(summon.MobID, summon.X, summon.Y, z0: summon.Z0, z1: summon.Z1, fh: summon.Foothold, flip: summon.Flip, playRegenMotion: summon.Regen);
                                        }
                                        this.ui.ChatBox.AppendTextSystem($@"{presetIndex}번 프리셋이 적용되었습니다.");
                                    }
                                    else
                                    {
                                        this.ui.ChatBox.AppendTextSystem($@"올바르지 않은 프리셋 번호입니다.");
                                    }
                                }
                                else
                                {
                                    this.ui.ChatBox.AppendTextHelp(@"/summon preset list : 프리셋 목록 보기");
                                    this.ui.ChatBox.AppendTextHelp(@"/summon preset (x) : x번 프리셋 실행");
                                }
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($@"현재 맵에 사용 가능한 프리셋이 없습니다.");
                            }
                        }
                        else if (int.TryParse(si, out int mobID))
                        {
                            int count = 1;
                            var countOption = cp.GetOption("Count");
                            if (countOption.Count > 0 && int.TryParse(countOption[0], out int tc))
                            {
                                count = MathHelper.Clamp(tc, 1, 25000);
                            }
                            int x, y;
                            if (!int.TryParse(sx, out x) || !int.TryParse(sy, out y))
                            {
                                var p = this.renderEnv.Camera.CameraToWorld(renderEnv.Input.MousePosition);
                                x = p.X;
                                y = p.Y;
                            }
                            int? rx0 = null, rx1 = null;
                            if (xRange.Count == 2 && int.TryParse(xRange[0], out int trx0) && int.TryParse(xRange[1], out int trx1) && trx0 < trx1)
                            {
                                rx0 = trx0;
                                rx1 = trx1;
                            }
                            StringResult sr;
                            string mobName = string.Empty;
                            if (this.StringLinker != null)
                            {
                                this.StringLinker.StringMob.TryGetValue(mobID, out sr);
                                mobName = sr?.Name ?? "(null)";
                            }
                            if (this.mapData.SummonMob(mobID, x, y, rx0: rx0, rx1: rx1, z0: 0, z1: 0, fh: -1, flip: flip, playRegenMotion: regen, count: count))
                            {
                                this.ui.ChatBox.AppendTextSystem($@"몬스터가 소환되었습니다. {mobName}({mobID}){(count > 1 ? $"×{count}" : "")}");
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($@"몬스터를 찾지 못했습니다. ({mobID})");
                            }
                        }
                        else
                        {
                            this.ui.ChatBox.AppendTextHelp(@"/summon (mobID) : 마우스 위치에 mobID 몬스터 소환");
                            this.ui.ChatBox.AppendTextHelp(@"/summon (mobID) (x) (y) : x, y 위치에 mobID 몬스터 소환");
                            this.ui.ChatBox.AppendTextHelp(@"/summon preset : 몬스터 소환 프리셋 사용");
                            this.ui.ChatBox.AppendTextHelp(@"[-f/--flip] : 좌우 반전으로 소환");
                            this.ui.ChatBox.AppendTextHelp(@"[-r/--regen] : 소환 시 리젠 모션 재생");
                            this.ui.ChatBox.AppendTextHelp(@"[-x/--xrange] : 이동 가능 범위 지정");
                            this.ui.ChatBox.AppendTextHelp(@"[-c/--count (개수)] : 소환할 몬스터 수 지정");
                        }
                    }
                    break;

                case "/skill":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    {
                        CommandParser cp = new CommandParser(CommandParser.SkillSpecs, arguments);
                        string si = cp.GetPositional(0);
                        string sp = cp.GetPositional(1);
                        List<string> pos = cp.GetOption("Pos");
                        List<string> range = cp.GetOption("Range");
                        bool flip = cp.HasFlag("Flip");
                        if (string.Equals(si, "janus", StringComparison.OrdinalIgnoreCase))
                        {
                            if (!int.TryParse(sp, out int level) || level < 1 || level > 3)
                            {
                                level = 1;
                            }
                            int janusID = 500001002 + level - 1;
                            var aniPath = $@"summon/stand";

                            int x, y;
                            if (pos.Count != 2 || !int.TryParse(pos[0], out x) || !int.TryParse(pos[1], out y))
                            {
                                var p = this.renderEnv.Camera.CameraToWorld(renderEnv.Input.MousePosition);
                                x = p.X;
                                y = p.Y;
                            }

                            int[][] ltrb = [[-280, -415, 280, 145], [-255, -390, 255, 120], [-235, -370, 235, 100]];
                            var rangePath = $@"Skill\50000.img\skill\{janusID:D7}\summon\attack1\info\range";
                            var rangeNode = PluginManager.FindWz(rangePath);
                            Wz_Vector lt, rb;
                            if ((lt = rangeNode?.FindNodeByPath("lt").GetValueEx<Wz_Vector>(null)) != null)
                            {
                                ltrb[level - 1][0] = lt.X;
                                ltrb[level - 1][1] = lt.Y;
                            }
                            if ((rb = rangeNode?.FindNodeByPath("rb").GetValueEx<Wz_Vector>(null)) != null)
                            {
                                ltrb[level - 1][2] = rb.X;
                                ltrb[level - 1][3] = rb.Y;
                            }
                            int l = ltrb[level - 1][0];
                            int t = ltrb[level - 1][1];
                            int r = ltrb[level - 1][2];
                            int b = ltrb[level - 1][3];

                            StringResult sr;
                            string skillName = string.Empty;
                            if (this.StringLinker != null)
                            {
                                this.StringLinker.StringSkill.TryGetValue(janusID, out sr);
                                skillName = sr?.Name ?? "(null)";
                            }
                            if (this.mapData.SummonSkill(skillName, janusID, x, y, l, t, r, b, aniPath, flip: flip))
                            {
                                this.ui.ChatBox.AppendTextSystem($@"스킬이 추가되었습니다. {skillName}({janusID}), 경로: {aniPath}");
                                if (l >= r || t >= b)
                                {
                                    this.ui.ChatBox.AppendTextWarning($@"스킬 범위를 자동으로 찾을 수 없거나 잘못된 스킬 범위가 입력되어, 이미지 크기를 스킬 범위로 간주합니다.");
                                }
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($@"스킬을 찾지 못했습니다. ({janusID}), 경로: {aniPath}");
                            }
                        }
                        else if (int.TryParse(si, out int skillID))
                        {
                            int x, y;
                            if (pos.Count != 2 || !int.TryParse(pos[0], out x) || !int.TryParse(pos[1], out y))
                            {
                                var p = this.renderEnv.Camera.CameraToWorld(renderEnv.Input.MousePosition);
                                x = p.X;
                                y = p.Y;
                            }

                            int l, t, r, b ;
                            if (range.Count != 4 ||
                                !int.TryParse(range[0], out l) || !int.TryParse(range[1], out t) ||
                                !int.TryParse(range[2], out r) || !int.TryParse(range[3], out b))
                            {
                                l = 0; t = 0; r = 0; b = 0;
                                string img;
                                if (skillID >= 80000000 && skillID < 90000000)
                                {
                                    img = (skillID / 100).ToString();
                                }
                                else
                                {
                                    img = (skillID / 10000).ToString();
                                }
                                var rangePath = $@"Skill\{img}.img\skill\{skillID:D7}\common";
                                var rangeNode = PluginManager.FindWz(rangePath);
                                Wz_Vector lt, rb;
                                if ((lt = rangeNode?.FindNodeByPath("lt").GetValueEx<Wz_Vector>(null)) != null)
                                {
                                    l = lt.X;
                                    t = lt.Y;
                                }
                                if ((rb = rangeNode?.FindNodeByPath("rb").GetValueEx<Wz_Vector>(null)) != null)
                                {
                                    r = rb.X;
                                    b = rb.Y;
                                }
                            }

                            StringResult sr;
                            string skillName = string.Empty;
                            if (this.StringLinker != null)
                            {
                                this.StringLinker.StringSkill.TryGetValue(skillID, out sr);
                                skillName = sr?.Name ?? "(null)";
                            }
                            if (this.mapData.SummonSkill(skillName, skillID, x, y, l, t, r, b, sp, flip: flip))
                            {
                                this.ui.ChatBox.AppendTextSystem($@"스킬이 추가되었습니다. {skillName}({skillID}), 경로: {sp}");
                                if (l >= r || t >= b)
                                {
                                    this.ui.ChatBox.AppendTextWarning($@"스킬 범위를 자동으로 찾을 수 없거나 잘못된 스킬 범위가 입력되어, 이미지 크기를 스킬 범위로 간주합니다.");
                                }
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($@"스킬을 찾지 못했습니다. ({skillID}), 경로: {sp}");
                            }
                        }
                        else
                        {
                            this.ui.ChatBox.AppendTextHelp(@"/skill janus (1/2/3) : 마우스 위치에 솔 야누스 새벽 1/2/3단계 소환");
                            this.ui.ChatBox.AppendTextHelp(@"/skill (skillID) (aniPath) : 마우스 위치에 skillID 스킬 소환, aniPath 애니메이션 경로");
                            this.ui.ChatBox.AppendTextHelp(@"[-r/--range] (Left) (Top) (Right) (Bottom) : 상하좌우 범위 지정");
                            this.ui.ChatBox.AppendTextHelp(@"[-p/--pos] (x) (y) : 소환될 x, y 위치 지정");
                            this.ui.ChatBox.AppendTextHelp(@"[-f/--flip] : 좌우 반전으로 소환");
                        }
                    }
                    break;

                case "/ani":
                    if (this.mapData == null)
                    {
                        this.ui.ChatBox.AppendTextSystem("맵이 로드되지 않았습니다.");
                        break;
                    }
                    {
                        CommandParser cp = new CommandParser(CommandParser.AniSpecs, arguments);
                        string sp = cp.GetPositional(0);
                        List<string> pos = cp.GetOption("Pos");
                        List<string> range = cp.GetOption("Range");
                        bool flip = cp.HasFlag("Flip");
                        bool showRect = range.Count > 0;
                        if (!string.IsNullOrEmpty(sp))
                        {
                            int x, y;
                            if (pos.Count != 2 || !int.TryParse(pos[0], out x) || !int.TryParse(pos[1], out y))
                            {
                                var p = this.renderEnv.Camera.CameraToWorld(renderEnv.Input.MousePosition);
                                x = p.X;
                                y = p.Y;
                            }

                            int l = 0, t = 0, r = 0, b = 0;
                            bool hasRangeCoordinates = range.Any(value => !string.IsNullOrEmpty(value));
                            bool invalidRange = hasRangeCoordinates &&
                                (range.Count != 4 ||
                                !int.TryParse(range[0], out l) || !int.TryParse(range[1], out t) ||
                                !int.TryParse(range[2], out r) || !int.TryParse(range[3], out b) ||
                                l >= r || t >= b);
                            if (invalidRange)
                            {
                                l = 0; t = 0; r = 0; b = 0;
                            }

                            if (this.mapData.SummonDraggableAniItem(sp, x, y, l, t, r, b, flip: flip, showRect: showRect))
                            {
                                this.ui.ChatBox.AppendTextSystem($@"오브젝트가 추가되었습니다. 경로: {sp}");
                                if (invalidRange)
                                {
                                    this.ui.ChatBox.AppendTextWarning($@"잘못된 범위가 입력되어, 이미지 크기를 범위로 간주합니다.");
                                }
                            }
                            else
                            {
                                this.ui.ChatBox.AppendTextSystem($@"""오브젝트를 찾지 못했습니다. 경로: {sp}");
                            }
                        }
                        else
                        {
                            this.ui.ChatBox.AppendTextHelp(@"/ani (aniPath) : 마우스 위치에 애니메이션 추가, aniPath 애니메이션 경로");
                            this.ui.ChatBox.AppendTextHelp(@"[-r/--range] [Left Top Right Bottom] : 상하좌우 범위 지정 후 범위 표시, 좌표 생략 시 이미지 크기 사용");
                            this.ui.ChatBox.AppendTextHelp(@"[-p/--pos] (x) (y) : 소환될 x, y 위치 지정");
                            this.ui.ChatBox.AppendTextHelp(@"[-f/--flip] : 좌우 반전으로 소환");
                        }
                    }
                    break;

                default:
                    this.ui.ChatBox.AppendTextSystem($"알 수 없는 명령어: {arguments[0]}");
                    break;
            }
        }

        protected override void LoadContent()
        {
            base.LoadContent();
            this.ui.LoadContent(this.Content);
            this.renderEnv.Fonts.LoadContent(this.Content);
            this.isUnloaded = false;
        }

        protected override void Update(GameTime gameTime)
        {
            for (int i = this.soundEffects.Count - 1; i >= 0; i--)
            {
                var sound = this.soundEffects[i];
                if (!sound.IsActive)
                {
                    sound.Dispose();
                    this.soundEffects.RemoveAt(i);
                }
            }
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            opacity = MathHelper.Clamp(opacity, 0f, 1f);

            if (opacity <= 0)
            {
                this.GraphicsDevice.Clear(Color.Black);
            }
            else
            {
                if (prepareCapture)
                {
                    Capture(gameTime);
                }

                Color bgColor = Color.Black;
                var config = MapRenderConfig.Default;
                if (ColorWConverter.TryParse(config?.ScreenshotBackgroundColor?.Value, out var colorW))
                {
                    bgColor = new Color(colorW.PackedValue);
                }
                Color bgColorPMA = bgColor.A switch
                {
                    255 => bgColor,
                    0 => Color.Transparent,
                    _ => Color.FromNonPremultiplied(bgColor.ToVector4()),
                };
                this.GraphicsDevice.Clear(bgColorPMA);
                if (this.mapData != null)
                {
                    DrawScene(gameTime);
                    DrawTooltipItems(gameTime);
                }
                this.ui.Draw(gameTime.ElapsedGameTime.TotalMilliseconds);
                this.tooltip.Draw(gameTime, renderEnv);
                if (opacity < 1f)
                {
                    this.renderEnv.Sprite.Begin(blendState: BlendState.NonPremultiplied);
                    var rect = new Rectangle(0, 0, this.renderEnv.Camera.Width, this.renderEnv.Camera.Height);
                    this.renderEnv.Sprite.FillRectangle(rect, new Color(Color.Black, 1 - opacity));
                    this.renderEnv.Sprite.End();
                }
            }

            base.Draw(gameTime);
        }

        #region 截图相关

        private bool CanCapture()
        {
            return (captureTask == null || captureTask.IsCompleted) && !prepareCapture;
        }

        private void Capture(GameTime gameTime)
        {
            if (this.mapData == null)
            {
                prepareCapture = false;
                return;
            }

            var oldTarget = GraphicsDevice.GetRenderTargets();

            //检查显卡支持纹理大小
            var maxTextureWidth = 4096;
            var maxTextureHeight = 4096;

            Rectangle originalWorldRect = this.renderEnv.Camera.WorldRect;
            Rectangle oldRect = originalWorldRect;
            int originalZoomLevel = this.renderEnv.Camera.ZoomLevel;
            // 보이는 화면만 캡쳐
            if (captureViewPortOnly)
            {
                var scale = this.renderEnv.Camera.Scale;
                oldRect = new Rectangle((int)(this.renderEnv.Camera.Center.X - this.renderEnv.Camera.Width / 2 / scale), (int)(this.renderEnv.Camera.Center.Y - this.renderEnv.Camera.Height / 2 / scale),
                    (int)(this.renderEnv.Camera.Width / scale), (int)(this.renderEnv.Camera.Height / scale));
            }
            // 스크린샷 커스텀 범위
            else if (!(this.CaptureRect.IsEmpty || this.CaptureRect.Width == 0 || this.CaptureRect.Height == 0))
            {
                oldRect = this.CaptureRect;
            }
            int width = Math.Min(oldRect.Width, maxTextureWidth);
            int height = Math.Min(oldRect.Height, maxTextureHeight);
            this.renderEnv.Camera.UseWorldRect = true;
            this.renderEnv.Camera.ZoomLevel = 0;

            var target2d = new RenderTarget2D(this.GraphicsDevice, width, height, false, SurfaceFormat.Bgra32, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            PngEffect pngEffect = null;

            Color bgColor = Color.Black;
            var config = MapRenderConfig.Default;
            if (ColorWConverter.TryParse(config?.ScreenshotBackgroundColor?.Value, out var colorW))
            {
                bgColor = new Color(colorW.PackedValue);
            }
            Color bgColorPMA = bgColor.A switch
            {
                255 => bgColor,
                0 => Color.Transparent,
                _ => Color.FromNonPremultiplied(bgColor.ToVector4()),
            };

            //计算一组截图区
            int horizonBlock = (int)Math.Ceiling(1.0 * oldRect.Width / width);
            int verticalBlock = (int)Math.Ceiling(1.0 * oldRect.Height / height);
            byte[,][] picBlocks = new byte[horizonBlock, verticalBlock][];
            for (int j = 0; j < verticalBlock; j++)
            {
                for (int i = 0; i < horizonBlock; i++)
                {
                    //计算镜头区域
                    this.renderEnv.Camera.WorldRect = new Rectangle(
                        oldRect.X + i * width,
                        oldRect.Y + j * height,
                        width,
                        height);

                    //绘制
                    GraphicsDevice.SetRenderTarget(target2d);
                    GraphicsDevice.Clear(bgColorPMA);
                    DrawScene(gameTime);
                    //保存
                    if (bgColor.A == 255)
                    {
                        Texture2D t2d = target2d;
                        byte[] data = new byte[target2d.Width * target2d.Height * 4];
                        t2d.GetData(data);
                        picBlocks[i, j] = data;
                    }
                    else
                    {
                        if (pngEffect == null)
                        {
                            pngEffect = new PngEffect(this.GraphicsDevice);
                            pngEffect.AlphaMixEnabled = false;
                        }
                        using var texture = new RenderTarget2D(this.GraphicsDevice, width, height, false, SurfaceFormat.Bgra32, DepthFormat.None);
                        using var sb = new SpriteBatch(this.GraphicsDevice);
                        this.GraphicsDevice.SetRenderTarget(texture);
                        this.GraphicsDevice.Clear(Color.Transparent);
                        sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp, null, null, pngEffect, null);
                        sb.Draw(target2d, Vector2.Zero, Color.White);
                        sb.End();
                        byte[] data = new byte[texture.Width * texture.Height * 4];
                        texture.GetData(data);
                        picBlocks[i, j] = data;
                    }
                }
            }
            pngEffect?.Dispose();
            target2d.Dispose();

            //this.renderEnv.Camera.WorldRect = oldRect;
            this.renderEnv.Camera.WorldRect = originalWorldRect;
            this.renderEnv.Camera.UseWorldRect = false;
            this.renderEnv.Camera.ZoomLevel = originalZoomLevel;

            GraphicsDevice.SetRenderTargets(oldTarget);
            prepareCapture = false;

            captureTask = Task.Factory.StartNew(() =>
                SaveTexture(picBlocks, oldRect.Width, oldRect.Height, width, height, bgColor.A == 255)
            );
        }

        private void SaveTexture(byte[,][] picBlocks, int mapWidth, int mapHeight, int blockWidth, int blockHeight, bool resetAlphaChannel)
        {
            //组装
            byte[] mapData = new byte[mapWidth * mapHeight * 4];
            for (int j = 0; j < picBlocks.GetLength(1); j++)
            {
                for (int i = 0; i < picBlocks.GetLength(0); i++)
                {
                    byte[] data = picBlocks[i, j];

                    Rectangle blockRect = new Rectangle();
                    blockRect.X = i * blockWidth;
                    blockRect.Y = j * blockHeight;
                    blockRect.Width = Math.Min(mapWidth - blockRect.X, blockWidth);
                    blockRect.Height = Math.Min(mapHeight - blockRect.Y, blockHeight);

                    int length = blockRect.Width * 4;
                    if (blockRect.X == 0 && blockRect.Width == mapWidth) //整块复制
                    {
                        int startIndex = mapWidth * 4 * blockRect.Y;
                        Buffer.BlockCopy(data, 0, mapData, startIndex, blockRect.Width * blockRect.Height * 4);
                    }
                    else //逐行扫描
                    {
                        int offset = 0;
                        for (int y = blockRect.Top, y0 = blockRect.Bottom; y < y0; y++)
                        {
                            int startIndex = (y * mapWidth + blockRect.X) * 4;
                            Buffer.BlockCopy(data, offset, mapData, startIndex, length);
                            offset += blockWidth * 4;
                        }
                    }
                }
            }

            if (resetAlphaChannel)
            {
                for (int i = 0; i < mapData.Length; i += 4)
                {
                    mapData[i + 3] = 255;
                }
            }

            try
            {
                using System.Drawing.Bitmap bitmap = new System.Drawing.Bitmap(
                    mapWidth,
                    mapHeight,
                    mapWidth * 4,
                    System.Drawing.Imaging.PixelFormat.Format32bppArgb,
                    Marshal.UnsafeAddrOfPinnedArrayElement(mapData, 0));

                string outputFileName = DateTime.Now.ToString("yyyyMMddHHmmssfff") + "_" + (this.mapData?.ID ?? 0).ToString("D9") + ".png";
                bitmap.Save(outputFileName, System.Drawing.Imaging.ImageFormat.Png);

                this.cm.StartCoroutine(cm.Post((v) =>
                {
                    v.ui.ChatBox.AppendTextHelp($"스크린샷을 저장했습니다: {v.outputFileName} ({mapWidth}×{mapHeight})");
                }, new
                {
                    this.ui,
                    outputFileName
                }));
            }
            catch
            {
            }
        }

        private void SetRemoveSkillState()
        {
            if (this.mapData?.Scene?.Fly.Skill.Slots.Count > 0)
            {
                this.objRemoveMode = !this.objRemoveMode;
                if (this.objRemoveMode)
                {
                    //this.ui.ChatBox.AppendTextHelp(@"소환된 스킬 클릭 시 삭제할 수 있습니다.");
                }
                else
                {
                }
            }
        }
        #endregion

        #region 配置文件相关
        private void ApplySetting()
        {
            var config = MapRenderConfig.Default;
            this.muteOnLeaveFocus = config.MuteOnLeaveFocus;
            ApplyAudioMute(this.audioMuted);
            Music.GlobalVolume = config.Volume;
            this.renderEnv.Camera.AdjustRectEnabled = config.ClipMapRegion;
            if (config.TopBarVisible)
            {
                this.ui.TopBar.Show();
            }
            else
            {
                this.ui.TopBar.Hide();
            }
            this.ui.Minimap.CameraRegionVisible = config.Minimap_CameraRegionVisible;
            this.ui.WorldMap.UseImageNameAsInfoName = config.WorldMap_UseImageNameAsInfoName;
            this.ui.WorldMap.MapArea.ShowPathImage = config.WorldMap_ShowPathImage;
            this.batcher.D2DEnabled = config.UseD2dRenderer;
            (this.Content as WcR2ContentManager).UseD2DFont = config.UseD2dRenderer;
            this.ForceCaptureWithResolution = config.ForceCaptureWithResolution;
            this.showFootholdBoundary = config.ShowFootholdBoundary;
            this.enableMobMovement = config.EnableMobMovement;
            this.enableMobDownJump = config.EnableMobDownJump;
            if (this.mapData != null)
            {
                this.mapData.EnableMobMovement = this.enableMobMovement;
                this.mapData.EnableMobDownJump = this.enableMobDownJump;
            }
        }

        private void LoadOptionData(UIOptionsDataModel model)
        {
            var config = MapRenderConfig.Default;
            model.SelectedFont = config.DefaultFontIndex;
            model.Volume = Music.GlobalVolume;
            model.MuteOnLeaveFocus = config.MuteOnLeaveFocus;
            model.ClipMapRegion = renderEnv.Camera.AdjustRectEnabled;
            model.UseD2dRenderer = config.UseD2dRenderer;
            model.NpcNameVisible = this.patchVisibility.NpcNameVisible;
            model.MobNameVisible = this.patchVisibility.MobNameVisible;
            model.TopBarVisible = this.ui.TopBar.Visibility == EmptyKeys.UserInterface.Visibility.Visible;
            model.ScreenshotBackgroundColor = config.ScreenshotBackgroundColor;
            model.Minimap_CameraRegionVisible = this.ui.Minimap.CameraRegionVisible;
            model.WorldMap_UseImageNameAsInfoName = this.ui.WorldMap.UseImageNameAsInfoName;
            model.WorldMap_ShowPathImage = this.ui.WorldMap.MapArea.ShowPathImage;
            model.ForceCaptureWithResolution = config.ForceCaptureWithResolution;
            model.ShowFootholdBoundary = config.ShowFootholdBoundary;
            model.EnableMobMovement = config.EnableMobMovement;
            model.EnableMobDownJump = config.EnableMobDownJump;
            LoadCaptureRectOptionData(model);
        }

        private void SaveOptionData(UIOptionsDataModel model)
        {
            WzComparerR2.Config.ConfigManager.Reload();
            var config = MapRenderConfig.Default;
            config.DefaultFontIndex = model.SelectedFont;
            config.Volume = model.Volume;
            config.MuteOnLeaveFocus = model.MuteOnLeaveFocus;
            config.ClipMapRegion = model.ClipMapRegion;
            config.UseD2dRenderer = model.UseD2dRenderer;
            this.patchVisibility.NpcNameVisible = model.NpcNameVisible;
            this.patchVisibility.MobNameVisible = model.MobNameVisible;
            config.TopBarVisible = model.TopBarVisible;
            config.ScreenshotBackgroundColor = model.ScreenshotBackgroundColor;
            config.Minimap_CameraRegionVisible = model.Minimap_CameraRegionVisible;
            config.WorldMap_UseImageNameAsInfoName = model.WorldMap_UseImageNameAsInfoName;
            config.WorldMap_ShowPathImage = model.WorldMap_ShowPathImage;
            config.ForceCaptureWithResolution = model.ForceCaptureWithResolution;
            config.ShowFootholdBoundary = model.ShowFootholdBoundary;
            config.EnableMobMovement = model.EnableMobMovement;
            config.EnableMobDownJump = model.EnableMobDownJump;
            WzComparerR2.Config.ConfigManager.Save();

            if (int.TryParse(model.ScLeft, out int left) && int.TryParse(model.ScTop, out int top)
                && int.TryParse(model.ScRight, out int right) && int.TryParse(model.ScBottom, out int bottom))
                this.CaptureRect = new Rectangle(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        private void LoadCaptureRectOptionData(UIOptionsDataModel model)
        {
            if (this.CaptureRect.IsEmpty)
            {
                Rectangle src = this.renderEnv.Camera.WorldRect;

                model.ScLeft = src.Left.ToString();
                model.ScTop = src.Top.ToString();
                model.ScRight = src.Right.ToString();
                model.ScBottom = src.Bottom.ToString();

                this.CaptureRect = src;
            }
            else
            {
                model.ScLeft = this.CaptureRect.Left.ToString();
                model.ScTop = this.CaptureRect.Top.ToString();
                model.ScRight = this.CaptureRect.Right.ToString();
                model.ScBottom = this.CaptureRect.Bottom.ToString();
            }
        }

        private void ResetCaptureRect()
        {
            // 해상도 기준으로 스크린샷 최소 크기 조절
            if (this.ForceCaptureWithResolution)
            {
                Rectangle src = this.renderEnv.Camera.WorldRect;
                if (src.Width < this.renderEnv.Camera.Width)
                {
                    src.X -= (this.renderEnv.Camera.Width - src.Width) / 2;
                    src.Width = this.renderEnv.Camera.Width;
                }
                if (src.Height < this.renderEnv.Camera.Height)
                {
                    src.Y -= (this.renderEnv.Camera.Height - src.Height) / 2;
                    src.Height = this.renderEnv.Camera.Height;
                }
                this.CaptureRect = src;
            }
            else this.CaptureRect = new Rectangle();
        }
        #endregion

        protected override void UnloadContent()
        {
            base.UnloadContent();

            if (!this.isUnloaded)
            {
                this.audioLifetime.Cancel();
                ClearSoundEffects();
                this.Timer.Clear();
                this.mapData?.DisposeParticleResources();
                this.tooltip?.Dispose();
                this.resLoader?.Unload();
                this.ui?.UnloadContents();
                this.Content.Unload();
                this.imeHelper?.Dispose();
                this.bgm = null;
                this.mapImg = null;
                this.mapData = null;
                this.isUnloaded = true;
            }
        }

        private void OnExiting()
        {
            if (this.isExiting)
            {
                return;
            }

            this.ui?.WorldMap.CloseDropDowns();
            this.batcher?.Dispose();
            this.batcher = null;
            this.renderEnv?.Dispose();
            this.renderEnv = null;
            this.lightRenderer?.Dispose();
            this.lightRenderer = null;
            this.engine = null;

            foreach (var disposable in this.attachedEvent)
            {
                disposable.Dispose();
            }
            this.attachedEvent.Clear();
            this.ui?.InputBindings.Clear();

            GameExt.RemoveKeyboardEvent(this);
            GameExt.RemoveMouseStateCache();
            WcR2Engine.Unload();
            ServiceManager.Instance.RemoveService<IMEHandler>();
            this.isExiting = true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.UnloadContent();
                this.OnExiting();
            }
            base.Dispose(disposing);
        }

        private void ClearSoundEffects()
        {
            foreach (var sound in this.soundEffects)
            {
                sound.Dispose();
            }
            this.soundEffects.Clear();
        }

        private void SwitchResolution()
        {
            var r = (Resolution)(((int)this.resolution + 1) % 4);
            SwitchResolution(r);
            ResetCaptureRect();
        }

        private void SwitchResolution(Resolution r)
        {
            Form gameWindow = (Form)Form.FromHandle(this.Window.Handle);
            switch (r)
            {
                case Resolution.Window_800_600:
                case Resolution.Window_1024_768:
                case Resolution.Window_1366_768:
                    gameWindow.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
                    break;
                case Resolution.WindowFullScreen:
                    gameWindow.SetDesktopLocation(0, 0);
                    gameWindow.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
                    break;
                default:
                    r = Resolution.Window_800_600;
                    goto case Resolution.Window_800_600;
            }

            this.resolution = r;
            this.renderEnv.Camera.DisplayMode = (int)r;
            this.ui.Width = this.renderEnv.Camera.Width;
            this.ui.Height = this.renderEnv.Camera.Height;
            engine.Renderer.ResetNativeSize();
        }

        private IDisposable EventDisposable<TDelegate>(TDelegate arg, Action<TDelegate> action)
        {
            return new Disposable<TDelegate>(action, arg);
        }

        enum Resolution
        {
            Window_800_600 = 0,
            Window_1024_768 = 1,
            Window_1366_768 = 2,
            WindowFullScreen = 3,
        }

        struct ItemRect
        {
            public SceneItem item;
            public Rectangle rect;
        }

        class Disposable<TDelegate> : IDisposable
        {
            public Disposable(Action<TDelegate> action, TDelegate arg)
            {
                this.Action = action;
                this.Arg = arg;
            }

            public readonly Action<TDelegate> Action;
            public readonly TDelegate Arg;

            public void Dispose()
            {
                this.Action?.Invoke(this.Arg);
            }
        }
    }
}
