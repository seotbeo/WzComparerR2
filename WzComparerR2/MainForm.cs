using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using static Microsoft.Xna.Framework.MathHelper;
using Timer = System.Timers.Timer;
using DevComponents.AdvTree;
using DevComponents.AdvTree.Display;
using DevComponents.DotNetBar;
using DevComponents.DotNetBar.Controls;

using WzComparerR2.Animation;
using WzComparerR2.CharaSim;
using WzComparerR2.CharaSimControl;
using WzComparerR2.Common;
using WzComparerR2.Comparer;
using WzComparerR2.Config;
using WzComparerR2.Controls;
using WzComparerR2.Encoders;
using WzComparerR2.PluginBase;
using WzComparerR2.WzLib;
using WzComparerR2.UnityLib.Wzjs;

namespace WzComparerR2
{
    public partial class MainForm : Office2007RibbonForm, PluginContextProvider
    {
        public MainForm()
        {
            InitializeComponent();
            this.InitializeWzQueryControl();
            this.InitializePictureBoxTimeline();
            this.InitializeSaveOptions();
            this.overlayWindow = this.InitializeOverlayControl();
#if NET6_0_OR_GREATER
            // https://learn.microsoft.com/en-us/dotnet/core/compatibility/fx-core#controldefaultfont-changed-to-segoe-ui-9pt
            this.Font = new Font("굴림", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(129)));
#endif
            Form.CheckForIllegalCrossThreadCalls = false;
            this.MinimumSize = new Size(600, 450);
            advTree1.AfterNodeSelect += new AdvTreeNodeEventHandler(advTree1_AfterNodeSelect_2);
            advTree2.AfterNodeSelect += new AdvTreeNodeEventHandler(advTree2_AfterNodeSelect_2);
            advTree2.BeforeExpand += PrefabTree_BeforeExpand;
            advTree3.BeforeExpand += PrefabTree_BeforeExpand;
            //new ImageDragHandler(this.pictureBox1).AttachEvents();
            RegisterPluginEvents();
            createStyleItems();
            initFields();
            loadUIState();
            GearGraphics.LoadFonts();
        }

        private void InitializeWzQueryControl()
        {
            var queryControl = new WzQueryControl(this.NavigateToWzQueryResult);
            queryControl.Location = new Point(0, 35);
            queryControl.Size = new Size(this.superTabControlPanel3.ClientSize.Width, Math.Max(0, this.superTabControlPanel3.ClientSize.Height - 35));
            queryControl.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.superTabControlPanel3.Controls.Add(queryControl);
        }

        private void NavigateToWzQueryResult(string fullPath)
        {
            Wz_Node wzNode = PluginManager.FindWz(fullPath.Replace("Base.wz", "Base"));
            if (wzNode == null)
            {
                MessageBoxEx.Show(this, "노드를 찾을 수 없습니다.");
                return;
            }

            //this.superTabControl1.SelectedTab = this.superTabItem1;
            this.RedirectToNode(wzNode);
        }

        private void InitializeSaveOptions()
        {
            var settings = new DevComponents.DotNetBar.ButtonItem
            {
                Text = "설정",
                Name = "buttonItemEditSaveOptions"
            };
            settings.Click += (sender, e) => this.ShowSaveOptions();
            this.buttonItemSaveWithOptions.SubItems.Add(settings);
            this.pictureBoxEx1.CustomSaveOptionsChanged += (sender, e) =>
            {
                this.buttonItemSaveWithOptions.Checked = this.pictureBoxEx1.CustomSaveEnabled;
                if (this.saveOptionsForm == null || this.saveOptionsForm.IsDisposed)
                {
                    return;
                }

                if (!this.pictureBoxEx1.CustomSaveEnabled)
                {
                    this.saveOptionsForm.Close();
                }
                else if (!this._updatingSaveOptions)
                {
                    this.saveOptionsForm.SetOptions(null, this.pictureBoxEx1.CustomSaveOptions);
                }
            };
        }

        private OverlayEditorToolWindow InitializeOverlayControl()
        {
            var overlayEditor = new OverlayEditorControl(this.pictureBoxEx1, () => this.buttonHitboxOverlay_Click(this, EventArgs.Empty));
            var previewHost = new Panel { Dock = DockStyle.Fill };
            this.panelEx2.Controls.Remove(this.pictureBoxEx1);
            previewHost.Controls.Add(this.pictureBoxEx1);
            previewHost.Controls.Add(overlayEditor);
            this.pictureBoxEx1.BringToFront();
            this.panelEx2.Controls.Add(previewHost);
            previewHost.BringToFront();
            var window = new OverlayEditorToolWindow(this, previewHost, overlayEditor);
            this.components.Add(window);
            this.Shown += (sender, e) => window.RestoreLayout();
            return window;
        }

        List<Wz_Structure> openedWz;
        StringLinker stringLinker;
        HistoryList<Node> historyNodeList;
        bool historySelecting;

        // ui event flags
        bool _updatingClbRootNode;
        bool _updatingPictureBoxTimeline;
        bool _seekingPictureBoxTimeline;
        bool _resumePictureBoxTimeline;
        bool _resizingPictureBoxTimeline;
        bool _updatingSaveOptions;

        //soundPlayer
        BassSoundPlayer soundPlayer;
        Timer soundTimer;
        bool timerChangeValue;

        //charaSim
        AfrmTooltip tooltipQuickView;
        CharaSimControlGroup charaSimCtrl;
        AdvTree lastSelectedTree;
        DefaultLevel skillDefaultLevel = DefaultLevel.Level0;
        int skillInterval = 32;

        //compare
        Thread compareThread;

        FrmGifClipOptions saveOptionsForm;
        readonly OverlayEditorToolWindow overlayWindow;

        private void initFields()
        {
            openedWz = new List<Wz_Structure>();
            stringLinker = new StringLinker();
            historyNodeList = new HistoryList<Node>();

            /*
            tooltipQuickView = new AfrmTooltip();
            tooltipQuickView = new AfrmTooltip();
            tooltipQuickView.Visible = false;
            tooltipQuickView.StringLinker = this.stringLinker;
            tooltipQuickView.KeyDown += new KeyEventHandler(afrm_KeyDown);
            tooltipQuickView.ShowID = true;
            tooltipQuickView.ShowMenu = true;
            */

            charaSimCtrl = new CharaSimControlGroup();
            charaSimCtrl.StringLinker = this.stringLinker;
            charaSimCtrl.Character = new Character();
            charaSimCtrl.Character.Name = "WzComparerR2";
            charaSimCtrl.UIItem.Visible = false;
            charaSimCtrl.UIItem.VisibleChanged += new EventHandler(afrm_VisibleChanged);
            charaSimCtrl.UIStat.Visible = false;
            charaSimCtrl.UIStat.VisibleChanged += new EventHandler(afrm_VisibleChanged);
            charaSimCtrl.UIEquip.Visible = false;
            charaSimCtrl.UIEquip.VisibleChanged += new EventHandler(afrm_VisibleChanged);

            tooltipQuickView = charaSimCtrl.TooltipQuickView;
            tooltipQuickView.Visible = false;
            tooltipQuickView.StringLinker = this.stringLinker;
            tooltipQuickView.KeyDown += new KeyEventHandler(afrm_KeyDown);
            tooltipQuickView.ShowID = true;
            tooltipQuickView.ShowMenu = true;

            string[] images = new string[] { "dir", "mp3", "num", "png", "str", "uol", "vector", "img", "rawdata", "convex", "video" };
            foreach (string img in images)
            {
                imageList1.Images.Add(img, (Image)Properties.Resources.ResourceManager.GetObject(img));
            }

            soundPlayer = new BassSoundPlayer();
            if (!soundPlayer.Init())
            {
                ManagedBass.Errors error = soundPlayer.GetLastError();
                MessageBoxEx.Show("Bass 사운드 플레이어 오류\r\n\r\nerrorCode : " + (int)error + "(" + error + ")", "오류");
            }
            soundTimer = new Timer(120d);
            soundTimer.Elapsed += new System.Timers.ElapsedEventHandler(soundTimer_Elapsed);
            soundTimer.Enabled = true;

            PluginBase.PluginManager.WzFileFinding += new FindWzEventHandler(CharaSimLoader_WzFileFinding);

            foreach (WzPngComparison comp in Enum.GetValues(typeof(WzPngComparison)))
            {
                cmbComparePng.Items.Add(comp);
            }
            cmbComparePng.SelectedItem = WzPngComparison.SizeAndDataLength;

            foreach (var i in Enum.GetValues(typeof(Wz_Type)))
            {
                if (i is Wz_Type wzType && wzType != Wz_Type.Unknown)
                {
                    this.clbRootNode.Items.Add(wzType.ToString(), true);
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            saveUIState();
        }

        private void saveUIState()
        {
            UIStateConfig.Default.WindowState = (int)this.WindowState;
            UIStateConfig.Default.WindowWidth = this.Size.Width;
            UIStateConfig.Default.WindowHeight = this.Size.Height;
            UIStateConfig.Default.RibbonExpanded = this.ribbonControl1.Expanded;
            UIStateConfig.Default.SelectedRibbonTabIndex = this.ribbonControl1.SelectedRibbonTabItem.Name.Last() - '0';
            UIStateConfig.Default.SplitterPosition1 = this.expandableSplitter1.SplitPosition;
            UIStateConfig.Default.SplitterPosition2 = this.expandableSplitter2.SplitPosition;
            UIStateConfig.Default.ColumnWidth3 = this.columnHeader3.Width.Absolute;
            UIStateConfig.Default.ColumnWidth4 = this.columnHeader4.Width.Absolute;
            UIStateConfig.Default.ColumnWidth5 = this.columnHeader5.Width.Absolute;
            UIStateConfig.Default.ColumnWidth6 = this.columnHeader6.Width;
            UIStateConfig.Default.ColumnWidth7 = this.columnHeader7.Width;
            UIStateConfig.Default.ColumnWidth8 = this.columnHeader8.Width;
            UIStateConfig.Default.ColumnWidth9 = this.columnHeader9.Width;
            UIStateConfig.Default.BarLayout = this.dotNetBarManager1.LayoutDefinition;
            this.overlayWindow.SaveLayout(UIStateConfig.Default);
            ConfigManager.Save();
        }

        private void loadUIState()
        {
            try
            {
                this.overlayWindow.LoadLayout(UIStateConfig.Default);
                this.WindowState = (FormWindowState)UIStateConfig.Default.WindowState.Value;
                this.Size = new Size(UIStateConfig.Default.WindowWidth, UIStateConfig.Default.WindowHeight);
                if(this.ribbonControl1.Expanded = UIStateConfig.Default.RibbonExpanded)
                {
                    switch(UIStateConfig.Default.SelectedRibbonTabIndex)
                    {
                        case 1: this.ribbonControl1.SelectedRibbonTabItem = this.ribbonTabItem1; break;
                        case 2: this.ribbonControl1.SelectedRibbonTabItem = this.ribbonTabItem2; break;
                        case 3: this.ribbonControl1.SelectedRibbonTabItem = this.ribbonTabItem3; break;
                        default: this.ribbonControl1.SelectFirstVisibleRibbonTab(); break;
                    }
                }
                this.expandableSplitter1.SplitPosition = UIStateConfig.Default.SplitterPosition1;
                this.expandableSplitter2.SplitPosition = UIStateConfig.Default.SplitterPosition2;
                this.columnHeader3.Width.Absolute = UIStateConfig.Default.ColumnWidth3;
                this.columnHeader4.Width.Absolute = UIStateConfig.Default.ColumnWidth4;
                this.columnHeader5.Width.Absolute = UIStateConfig.Default.ColumnWidth5;
                this.columnHeader6.Width = UIStateConfig.Default.ColumnWidth6;
                this.columnHeader7.Width = UIStateConfig.Default.ColumnWidth7;
                this.columnHeader8.Width = UIStateConfig.Default.ColumnWidth8;
                this.columnHeader9.Width = UIStateConfig.Default.ColumnWidth9;
                this.dotNetBarManager1.LayoutDefinition = UIStateConfig.Default.BarLayout;
            }
            catch (Exception ex)
            {
                this.WindowState = FormWindowState.Normal;
                this.Size = new Size(1200, 800); // = new Size(766, 520);
                this.ribbonControl1.Expanded = false; // = false;
                this.expandableSplitter1.SplitPosition = 468; // = 233;
                this.expandableSplitter2.SplitPosition = 230; // = 255;
                this.columnHeader3.Width.Absolute = 150;
                this.columnHeader4.Width.Absolute = 150;
                this.columnHeader5.Width.Absolute = 150;
                this.columnHeader6.Width = 80;
                this.columnHeader7.Width = 200; // = 100
                this.columnHeader8.Width = 600; // = 350
                this.columnHeader9.Width = 250; // = 150
                this.dotNetBarManager1.LayoutDefinition = "<dotnetbarlayout version=\"6\" zorder=\"7,8,1,0\"><docksite size=\"0\" dockingside=\"Top\" originaldocksitesize=\"0\" /><docksite size=\"182\" dockingside=\"Bottom\" originaldocksitesize=\"0\"><dockcontainer orientation=\"1\" w=\"0\" h=\"0\"><barcontainer w=\"1184\" h=\"179\"><bar name=\"bar1\" dockline=\"0\" layout=\"2\" dockoffset=\"0\" state=\"2\" dockside=\"4\" visible=\"true\"><items><item name=\"dockContainerItem1\" origBar=\"\" origPos=\"-1\" pos=\"0\" /></items></bar></barcontainer></dockcontainer></docksite><docksite size=\"0\" dockingside=\"Left\" originaldocksitesize=\"0\" /><docksite size=\"0\" dockingside=\"Right\" originaldocksitesize=\"0\" /><bars /></dotnetbarlayout>";
            }
        }

        /// <summary>
        /// 插件加载时执行的方法，用于初始化配置文件。
        /// </summary>
        internal void PluginOnLoad()
        {
            ConfigManager.RegisterAllSection(this.GetType().Assembly);
            var conf = ImageHandlerConfig.Default;
            //刷新最近打开文件列表
            refreshRecentDocItems();
            //读取CharaSim配置
            UpdateCharaSimSettings();
            //wz加载配置
            UpdateWzLoadingSettings();

            //杂项配置
            labelItemAutoSaveFolder.Text = ImageHandlerConfig.Default.AutoSavePictureFolder;
            buttonItemAutoSave.Checked = ImageHandlerConfig.Default.AutoSaveEnabled;
            comboBoxItemLanguage.SelectedIndex = Clamp(CharaSimConfig.Default.SelectedFontIndex, 0, comboBoxItemLanguage.Items.Count);


            //更新界面颜色
            styleManager1.ManagerStyle = WcR2Config.Default.MainStyle;
            UpdateButtonItemStyles();
            styleManager1.ManagerColorTint = WcR2Config.Default.MainStyleColor;
        }

        void UpdateCharaSimSettings()
        {
            var Setting = CharaSimConfig.Default;
            this.buttonItemAutoQuickView.Checked = Setting.AutoQuickView;
            tooltipQuickView.PreferredStringCopyMethod = Setting.Misc.PreferredStringCopyMethod;
            tooltipQuickView.SkillRender.ShowProperties = Setting.Skill.ShowProperties;
            tooltipQuickView.SkillRender.ShowObjectID = Setting.Skill.ShowID;
            tooltipQuickView.SkillRender.ShowDelay = Setting.Skill.ShowDelay;
            tooltipQuickView.SkillRender.ShowArea = Setting.Skill.ShowArea;
            tooltipQuickView.SkillRender.ShowReqSkill = Setting.Skill.ShowReqSkill;
            tooltipQuickView.SkillRender.DisplayCooltimeMSAsSec = Setting.Skill.DisplayCooltimeMSAsSec;
            tooltipQuickView.SkillRender.DisplayPermyriadAsPercent = Setting.Skill.DisplayPermyriadAsPercent;
            tooltipQuickView.SkillRender.IgnoreEvalError = Setting.Skill.IgnoreEvalError;
            tooltipQuickView.SkillRender.LevelViewMode = (SkillLevelViewMode)Setting.Skill.SkillLevelViewMode;

            this.skillDefaultLevel = Setting.Skill.DefaultLevel;
            this.skillInterval = Setting.Skill.IntervalLevel;
            tooltipQuickView.FamiliarRender.ShowObjectID = Setting.Gear.ShowID;
            tooltipQuickView.GearRender.ShowObjectID = Setting.Gear.ShowID;
            tooltipQuickView.GearRender.ShowSpeed = Setting.Gear.ShowWeaponSpeed;
            tooltipQuickView.GearRender.ShowLevelOrSealed = Setting.Gear.ShowLevelOrSealed;
            tooltipQuickView.GearRender.MaxStar25 = Setting.Gear.MaxStar25;
            tooltipQuickView.GearRender.ShowCosmetic = Setting.Gear.ShowCosmetic;
            tooltipQuickView.GearRender.ShowCashPurchasePrice = Setting.Gear.ShowPurchasePrice;
            tooltipQuickView.GearRender22.ShowObjectID = Setting.Gear.ShowID;
            tooltipQuickView.GearRender22.ShowSpeed = Setting.Gear.ShowWeaponSpeed;
            tooltipQuickView.GearRender22.ShowLevelOrSealed = Setting.Gear.ShowLevelOrSealed;
            tooltipQuickView.GearRender22.MaxStar25 = Setting.Gear.MaxStar25;
            tooltipQuickView.GearRender22.ShowCosmetic = Setting.Gear.ShowCosmetic;
            tooltipQuickView.GearRender22.ShowCashPurchasePrice = Setting.Gear.ShowPurchasePrice;
            tooltipQuickView.ItemRender.ShowObjectID = Setting.Item.ShowID;
            tooltipQuickView.ItemRender.LinkRecipeInfo = Setting.Item.LinkRecipeInfo;
            tooltipQuickView.ItemRender.LinkRecipeItem = Setting.Item.LinkRecipeItem;
            tooltipQuickView.ItemRender.ShowLevelOrSealed = Setting.Gear.ShowLevelOrSealed;
            tooltipQuickView.ItemRender.CosmeticHairColor = Setting.Item.CosmeticHairColor;
            tooltipQuickView.ItemRender.CosmeticFaceColor = Setting.Item.CosmeticFaceColor;
            tooltipQuickView.ItemRender.ShowDamageSkin = Setting.DamageSkin.ShowDamageSkin;
            tooltipQuickView.ItemRender.ShowDamageSkinID = Setting.DamageSkin.ShowDamageSkinID;
            tooltipQuickView.ItemRender.UseMiniSizeDamageSkin = Setting.DamageSkin.UseMiniSize;
            tooltipQuickView.ItemRender.AlwaysUseMseaFormatDamageSkin = Setting.DamageSkin.AlwaysUseMseaFormat;
            tooltipQuickView.ItemRender.DisplayUnitOnSingleLine = Setting.DamageSkin.DisplayUnitOnSingleLine;
            tooltipQuickView.ItemRender.DamageSkinNumber = Setting.DamageSkin.DamageSkinNumber;
            tooltipQuickView.ItemRender.ShowCashPurchasePrice = Setting.Item.ShowPurchasePrice;
            tooltipQuickView.ItemRender22.ShowObjectID = Setting.Item.ShowID;
            tooltipQuickView.ItemRender22.LinkRecipeInfo = Setting.Item.LinkRecipeInfo;
            tooltipQuickView.ItemRender22.LinkRecipeItem = Setting.Item.LinkRecipeItem;
            tooltipQuickView.ItemRender22.ShowLevelOrSealed = Setting.Gear.ShowLevelOrSealed;
            tooltipQuickView.ItemRender22.CosmeticHairColor = Setting.Item.CosmeticHairColor;
            tooltipQuickView.ItemRender22.CosmeticFaceColor = Setting.Item.CosmeticFaceColor;
            tooltipQuickView.ItemRender22.ShowDamageSkin = Setting.DamageSkin.ShowDamageSkin;
            tooltipQuickView.ItemRender22.ShowDamageSkinID = Setting.DamageSkin.ShowDamageSkinID;
            tooltipQuickView.ItemRender22.UseMiniSizeDamageSkin = Setting.DamageSkin.UseMiniSize;
            tooltipQuickView.ItemRender22.AlwaysUseMseaFormatDamageSkin = Setting.DamageSkin.AlwaysUseMseaFormat;
            tooltipQuickView.ItemRender22.DisplayUnitOnSingleLine = Setting.DamageSkin.DisplayUnitOnSingleLine;
            tooltipQuickView.ItemRender22.DamageSkinNumber = Setting.DamageSkin.DamageSkinNumber;
            tooltipQuickView.ItemRender22.ShowCashPurchasePrice = Setting.Item.ShowPurchasePrice;
            tooltipQuickView.MapRender.ShowMiniMap = Setting.Map.ShowMiniMap;
            tooltipQuickView.MapRender.ShowMiniMapMob = Setting.Map.ShowMiniMapMob;
            tooltipQuickView.MapRender.ShowMiniMapNpc = Setting.Map.ShowMiniMapNpc;
            tooltipQuickView.MapRender.ShowMiniMapPortal = Setting.Map.ShowMiniMapPortal;
            tooltipQuickView.MobRender.EnableWorldArchive = Setting.Misc.EnableWorldArchive;
            tooltipQuickView.NpcRender.ShowAllIllustAtOnce = Setting.Npc.ShowAllIllustAtOnce;
            tooltipQuickView.NpcRender.ShowNpcQuotes = Setting.Npc.ShowNpcQuotes;
            tooltipQuickView.NpcRender.EnableWorldArchive = Setting.Misc.EnableWorldArchive;
            tooltipQuickView.QuestRender.ShowObjectID = Setting.Quest.ShowID;
            tooltipQuickView.QuestRender.DefaultState = Setting.Quest.DefaultState;
            tooltipQuickView.QuestRender.ShowAllStates = Setting.Quest.ShowAllStates;

            tooltipQuickView.RecipeRender.ShowObjectID = Setting.Recipe.ShowID;

            tooltipQuickView.Enable22AniStyle = Setting.Misc.Enable22AniStyle;
            charaSimCtrl.UpdateSettings(Setting);
            GearGraphics.is22aniStyle = Setting.Misc.Enable22AniStyle;
        }

        void UpdateWzLoadingSettings()
        {
            var config = WcR2Config.Default;
            Encoding enc;
            try
            {
                enc = Encoding.GetEncoding(config.WzEncoding);
            }
            catch
            {
                enc = null;
            }
            Wz_Structure.DefaultEncoding = enc;
            Wz_Structure.DefaultAutoDetectExtFiles = config.AutoDetectExtFiles;
            Wz_Structure.DefaultImgCheckDisabled = config.ImgCheckDisabled;
        }

        private void UpdateClbRootNode()
        {
            clbRootNode.SuspendLayout();
            _updatingClbRootNode = true;
            var containList = Enumerable.Repeat(false, clbRootNode.Items.Count).ToList();
            foreach (var wzs in this.openedWz)
            {
                var files = wzs.wz_files.Concat(wzs.UnitySources
                    .OfType<UnityLib.Wzjs.Wzjs_Structure>()
                    .SelectMany(source => source.Files));
                foreach (Wz_File file in files)
                {
                    if (file.Node.Nodes.Count > 0)
                    {
                        var idx = clbRootNode.Items.IndexOf(file.Type.ToString());
                        if (idx >= 0 && idx < containList.Count)
                        {
                            containList[idx] = true;
                        }
                    }
                }
            }
            clbRootNode.SetItemChecked(0, true); // Base.wz
            for (int i = 1; i < containList.Count; i++)
            {
                clbRootNode.SetItemChecked(i, containList[i]);
            }
            _updatingClbRootNode = false;
            clbRootNode.ResumeLayout();
        }

        async Task AutomaticCheckUpdate()
        {
            var config = WcR2Config.Default;
            var updater = new Updater();
            try
            {
                await updater.QueryUpdateAsync();
                if (updater.UpdateAvailable)
                {
                    ToastNotification.Show(this, $"업데이트가 가능합니다. 버전: {updater.LatestVersionString}", 5000, eToastPosition.TopCenter);
                    var frmUpdater = new FrmUpdater(updater);
                    frmUpdater.LoadConfig(config);
                    frmUpdater.ShowDialog(this);
                }
            }
            catch
            {
                // ignore error
            }
        }

        void CharaSimLoader_WzFileFinding(object sender, FindWzEventArgs e)
        {
            string[] fullPath = null;
            if (!string.IsNullOrEmpty(e.FullPath)) //用fullpath作为输入参数
            {
                fullPath = e.FullPath.Split('/', '\\');
                e.WzType = Enum.TryParse<Wz_Type>(fullPath[0], true, out var wzType) ? wzType : Wz_Type.Unknown;
            }

            List<Wz_Node> preSearch = new List<Wz_Node>();
            if (e.WzType != Wz_Type.Unknown) //用wztype作为输入参数
            {
                IEnumerable<Wz_Structure> preSearchWz = e.WzFile?.WzStructure != null ?
                    Enumerable.Repeat(e.WzFile.WzStructure, 1) :
                    this.openedWz;
                foreach (var wzs in preSearchWz)
                {
                    Wz_File baseWz = null;
                    bool find = false;
                    foreach (Wz_File wz_f in wzs.wz_files)
                    {
                        if (wz_f.Type == e.WzType)
                        {
                            if (wz_f.Node.Nodes.Count <= 0)
                            {
                                continue;
                            }
                            preSearch.Add(wz_f.Node);
                            find = true;
                            //e.WzFile = wz_f;
                        }
                        if (wz_f.Type == Wz_Type.Base)
                        {
                            baseWz = wz_f;
                        }
                    }

                    // detect data.wz
                    if (baseWz != null && !find)
                    {
                        string key = e.WzType.ToString();
                        foreach (Wz_Node node in baseWz.Node.Nodes)
                        {
                            if (node.Text == key && node.Nodes.Count > 0)
                            {
                                preSearch.Add(node);
                            }
                        }
                    }
                }
                foreach (var structure in preSearchWz)
                {
                    foreach (var unity in structure.UnitySources.OfType<UnityLib.Wzjs.Wzjs_Structure>())
                    {
                        foreach (var file in unity.Files)
                        {
                            if (file.Type == e.WzType && file.Node.Nodes.Count > 0)
                                preSearch.Add(file.Node);
                        }
                    }
                }
            }

            if (fullPath == null || fullPath.Length <= 1)
            {
                if (e.WzType != Wz_Type.Unknown && preSearch.Count > 0) //返回wzFile
                {
                    e.WzNode = preSearch[0];
                    e.WzFile = preSearch[0].Value as Wz_File;
                }
                return;
            }

            if (preSearch.Count <= 0)
            {
                return;
            }

            foreach (var wzFileNode in preSearch)
            {
                var searchNode = wzFileNode;
                for (int i = 1; i < fullPath.Length && searchNode != null; i++)
                {
                    searchNode = searchNode.Nodes[fullPath[i]];
                    var img = searchNode.GetValueEx<Wz_Image>(null);
                    if (img != null)
                    {
                        searchNode = img.TryExtract() ? img.Node : null;
                    }
                }

                if (searchNode != null)
                {
                    e.WzNode = searchNode;
                    e.WzFile = wzFileNode.Value as Wz_File;
                    return;
                }
            }
            //寻找失败
            e.WzNode = null;
            e.WzFile = null;
        }

        #region 界面主题配置
        private void createStyleItems()
        {
            //添加菜单
            foreach (eStyle style in Enum.GetValues(typeof(eStyle)).OfType<eStyle>().Distinct())
            {
                var buttonItemStyle = new ButtonItem() { Tag = style, Text = style.ToString(), Checked = (styleManager1.ManagerStyle == style) };
                buttonItemStyle.Click += new EventHandler(buttonItemStyle_Click);
                this.buttonItemStyle.SubItems.Add(buttonItemStyle);
            }

            var styleColorPicker = new ColorPickerDropDown() { Text = "StyleColorTint", BeginGroup = true, SelectedColor = styleManager1.ManagerColorTint };
            styleColorPicker.SelectedColorChanged += new EventHandler(styleColorPicker_SelectedColorChanged);
            buttonItemStyle.SubItems.Add(styleColorPicker);
        }

        private void buttonItemStyle_Click(object sender, EventArgs e)
        {
            var style = (eStyle)((sender as ButtonItem).Tag);
            styleManager1.ManagerStyle = style;
            UpdateButtonItemStyles();
            ConfigManager.Reload();
            WcR2Config.Default.MainStyle = style;
            ConfigManager.Save();
        }

        private void UpdateButtonItemStyles()
        {
            foreach (BaseItem item in buttonItemStyle.SubItems)
            {
                ButtonItem buttonItem = item as ButtonItem;
                if (buttonItem != null)
                {
                    buttonItem.Checked = (buttonItem.Tag as eStyle?) == styleManager1.ManagerStyle;
                }
            }
        }

        private void styleColorPicker_SelectedColorChanged(object sender, EventArgs e)
        {
            var color = (sender as ColorPickerDropDown).SelectedColor;
            styleManager1.ManagerColorTint = color;
            ConfigManager.Reload();
            WcR2Config.Default.MainStyleColor = color;
            ConfigManager.Save();
        }
        #endregion

        #region 读取wz相关方法
        private Node createNode(Wz_Node wzNode, bool isArchiveTree = false)
        {
            if (wzNode == null)
                return null;

            Node parentNode = new Node(wzNode.Text) { Tag = new WeakReference(wzNode) };
            if (isArchiveTree && wzNode.Value is Wz_Image)
            {
                parentNode.ExpandVisibility = eNodeExpandVisibility.Hidden;
                return parentNode;
            }

            if (!isArchiveTree && wzNode.Value is UnityLib.Wzjs.Wzjs_Image prefab && prefab.IsPrefab)
            {
                parentNode.Nodes.Add(new Node("…"));
                return parentNode;
            }

            foreach (Wz_Node subNode in wzNode.Nodes)
            {
                Node subTreeNode = createNode(subNode, isArchiveTree);
                if (subTreeNode != null)
                    parentNode.Nodes.Add(subTreeNode);
            }
            return parentNode;
        }

        private void sortWzNode(Wz_Node wzNode)
        {
            this.sortWzNode(wzNode, WcR2Config.Default.SortWzByImgID);
        }

        private void sortWzNode(Wz_Node wzNode, bool sortByImgID)
        {
            if (wzNode.Nodes.Count > 1)
            {
                if (sortByImgID)
                {
                    wzNode.Nodes.SortByImgID();
                }
                else
                {
                    wzNode.Nodes.Sort();
                }
            }
            foreach (Wz_Node subNode in wzNode.Nodes)
            {
                sortWzNode(subNode, sortByImgID);
            }
        }
        #endregion

        #region wz提取右侧
        private void cmbItemAniNames_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (this.cmbItemAniNames.SelectedIndex > -1 && this.pictureBoxEx1.Items.Count > 0)
            {
                if (this.pictureBoxEx1.Items[0] is ISpineAnimator aniItem)
                {
                    string aniName = this.cmbItemAniNames.SelectedItem as string;
                    aniItem.SelectedAnimationName = aniName;
                    this.cmbItemAniNames.Tooltip = aniName;
                }
                else if ((this.pictureBoxEx1.Items[0] as Animation.MultiFrameAnimator) != null)
                {
                    string aniName = this.cmbItemAniNames.SelectedItem as string;
                    (this.pictureBoxEx1.Items[0] as Animation.MultiFrameAnimator).SelectedAnimationName = aniName;
                    this.cmbItemAniNames.Tooltip = aniName;
                }
                else if (this.pictureBoxEx1.Items[0] is FrameAnimator frameAni && this.cmbItemAniNames.SelectedItem is int selectedpage)
                {
                    if (frameAni.Data.Frames.Count == 1)
                    {
                        var png = frameAni.Data.Frames[0].Png;
                        if (png != null && png.ActualPages > 1 && 0 <= selectedpage && selectedpage < png.ActualPages
                            && frameAni.Data.Frames[0].Page != selectedpage)
                        {
                            this.pictureBoxEx1.ShowImage(png, selectedpage);
                        }
                    }
                }
                this.pictureBoxEx1.UpdateLength(0);
            }
        }

        private void cmbItemSkins_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (this.cmbItemSkins.SelectedIndex > -1 && this.pictureBoxEx1.Items.Count > 0)
            {
                if (this.pictureBoxEx1.Items[0] is ISpineAnimator aniItem)
                {
                    string skinName = this.cmbItemSkins.SelectedItem as string;
                    aniItem.SelectedSkin = skinName;
                    this.cmbItemSkins.Tooltip = skinName;
                }
                this.pictureBoxEx1.UpdateLength(0);
            }
        }

        private void buttonItemSaveImage_Click(object sender, EventArgs e)
        {
            this.OnSaveImage();
        }

        private void buttonItemSaveWithOptions_Click(object sender, EventArgs e)
        {
            this.pictureBoxEx1.SetCustomSaveEnabled(this.buttonItemSaveWithOptions.Checked);
            this.buttonItemSaveWithOptions.Checked = this.pictureBoxEx1.CustomSaveEnabled;
        }

        private Node handleUol(Node currentNode, string uolString)
        {
            if (currentNode == null || currentNode.Parent == null || string.IsNullOrEmpty(uolString))
                return null;
            string[] dirs = uolString.Split('/');
            currentNode = currentNode.Parent;

            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                if (dir == "..")
                {
                    currentNode = currentNode.Parent;
                }
                else
                {
                    bool find = false;
                    foreach (Node child in currentNode.Nodes)
                    {
                        if (child.Text == dir)
                        {
                            currentNode = child;
                            find = true;
                            break;
                        }
                    }
                    if (!find)
                        currentNode = null;
                }
                if (currentNode == null)
                    return null;
            }
            return currentNode;
        }

        private void labelItemAutoSaveFolder_Click(object sender, EventArgs e)
        {
            string dir = ImageHandlerConfig.Default.AutoSavePictureFolder;
            if (!string.IsNullOrEmpty(dir))
            {
                System.Diagnostics.Process.Start("explorer.exe", dir);
            }
        }

        private void buttonItemGif_Click(object sender, EventArgs e)
        {
            if (advTree3.SelectedNode == null)
                return;

            Wz_Node node = advTree3.SelectedNode.AsWzNode();
            string aniName = GetSelectedNodeImageName();
            if (this.pictureBoxEx1.IsPaused)
            {
                ResumePictureBox();
            }

            //添加到动画控件
            var spineDetectResult = SpineLoader.Detect(node);
            if (spineDetectResult.Success)
            {
                var spineData = this.pictureBoxEx1.LoadSpineAnimation(spineDetectResult);

                if (spineData != null)
                {
                    this.pictureBoxEx1.ShowAnimation(spineData);
                    var aniItem = this.pictureBoxEx1.Items[0] as ISpineAnimator;

                    this.cmbItemAniNames.Items.Clear();
                    this.cmbItemAniNames.Items.Add("");
                    this.cmbItemAniNames.Items.AddRange(aniItem.Animations.ToArray());
                    this.cmbItemAniNames.SelectedIndex = 0;

                    this.cmbItemSkins.Visible = true;
                    this.cmbItemSkins.Items.Clear();
                    this.cmbItemSkins.Items.AddRange(aniItem.Skins.ToArray());
                    this.cmbItemSkins.SelectedIndex = aniItem.Skins.IndexOf(aniItem.SelectedSkin);
                }
            }
            else if (node.Value is Wz_Video)
            {
                var origin = node.FindNodeByPath("origin").GetValueEx<Wz_Vector>(null);
                var videoFrameData = this.pictureBoxEx1.LoadVideo(node.Value as Wz_Video, origin);

                if (videoFrameData != null)
                {
                    this.pictureBoxEx1.ShowAnimation(videoFrameData);
                    this.cmbItemAniNames.Items.Clear();
                    this.cmbItemSkins.Visible = false;
                }
            }
            else
            {
                var options = (sender == this.buttonItemExtractGifEx) ? FrameAnimationCreatingOptions.ScanAllChildrenFrames: default;
                var frameData = this.pictureBoxEx1.LoadFrameAnimation(node, options);

                if (frameData != null)
                {
                    this.pictureBoxEx1.ShowAnimation(frameData);
                    this.cmbItemAniNames.Items.Clear();
                    this.cmbItemSkins.Visible = false;
                }
                else
                {
                    var multiData = this.pictureBoxEx1.LoadMultiFrameAnimation(node);

                    if (multiData != null)
                    {
                        this.pictureBoxEx1.ShowAnimation(multiData);
                        var aniItem = this.pictureBoxEx1.Items[0] as Animation.MultiFrameAnimator;

                        this.cmbItemAniNames.Items.Clear();
                        this.cmbItemAniNames.Items.AddRange(aniItem.Animations.ToArray());
                        this.cmbItemAniNames.SelectedIndex = 0;
                    }
                }
            }
            this.pictureBoxEx1.PictureName = aniName;
        }

        private void buttonItemGif2_Click(object sender, EventArgs e)
        {
            if (advTree3.SelectedNode == null)
                return;

            Wz_Node node = advTree3.SelectedNode.AsWzNode();
            if (this.pictureBoxEx1.IsPaused)
            {
                ResumePictureBox();
            }

            AnimationItem item = null;
            bool isPng = node.Value is Wz_Png;
            if (isPng)
            {
                var pngFrameData = this.pictureBoxEx1.LoadPngFrameAnimation(node);

                if (pngFrameData != null)
                {
                    item = new FrameAnimator(pngFrameData);
                }
            }
            else if (node.Value is Wz_Video video)
            {
                var origin = node.FindNodeByPath("origin").GetValueEx<Wz_Vector>(null);
                var videoFrameData = this.pictureBoxEx1.LoadVideo(video, origin);

                if (videoFrameData != null)
                {
                    item = new FrameAnimator(videoFrameData);
                }
            }
            else
            {
                var spineDetectResult = SpineLoader.Detect(node);
                if (spineDetectResult.Success)
                {
                    var spineData = this.pictureBoxEx1.LoadSpineAnimation(spineDetectResult);

                    if (spineData != null)
                    {
                        item = spineData.CreateAnimator() as AnimationItem;
                    }
                }
                else
                {
                    var options = (sender == this.buttonOverlayExtractGifEx) ? FrameAnimationCreatingOptions.ScanAllChildrenFrames : default;
                    var frameData = this.pictureBoxEx1.LoadFrameAnimation(node, options);

                    if (frameData != null)
                    {
                        item = new FrameAnimator(frameData);
                    }
                    else
                    {
                        var multiData = this.pictureBoxEx1.LoadMultiFrameAnimation(node);

                        if (multiData != null)
                        {
                            item = new MultiFrameAnimator(multiData);
                        }
                    }
                }
            }

            if (item != null)
            {
                this.pictureBoxEx1.AddOverlayLayer(item, node.FullPathToFile, node.Text, isPng);
                this.cmbItemAniNames.Items.Clear();
                this.cmbItemSkins.Visible = false;
            }
        }

        private void buttonMergeChatBalloonRing_Click(object sender, EventArgs e)
        {
            if (this.advTree3.SelectedNode == null)
            {
                return;
            }

            var node = this.advTree3.SelectedNode.AsWzNode();
            var multiData = this.pictureBoxEx1.LoadMultiFrameAnimation(node);
            if (multiData == null)
            {
                MessageBoxEx.Show("말풍선 반지 멀티프레임을 불러올 수 없습니다.", "말풍선 반지 합치기");
                return;
            }

            try
            {
                if (!this.pictureBoxEx1.ShowChatBalloonRingOverlay(multiData, node.FullPathToFile))
                {
                    MessageBoxEx.Show("필수 멀티프레임(nw, n, ne, w, c, e, sw, s, se)이 모두 있어야 합니다.", "말풍선 반지 합치기");
                    return;
                }
                this.cmbItemAniNames.Items.Clear();
                this.cmbItemSkins.Visible = false;
            }
            finally
            {
                this.pictureBoxEx1.DisposeAnimationItem(new MultiFrameAnimator(multiData));
            }
        }

        private string GetSelectedNodeImageName()
        {
            Wz_Node node = advTree3.SelectedNode.AsWzNode();

            string aniName;
            switch (ImageHandlerConfig.Default.ImageNameMethod.Value)
            {
                default:
                case ImageNameMethod.Default:
                    advTree3.PathSeparator = ".";
                    aniName = advTree3.SelectedNode.FullPath;
                    break;

                case ImageNameMethod.PathToImage:
                    aniName = node.FullPath.Replace('\\', '.');
                    break;

                case ImageNameMethod.PathToWz:
                    aniName = node.FullPathToFile.Replace('\\', '.');
                    break;
            }

            return aniName;
        }

        private void buttonItemGifSetting_Click(object sender, EventArgs e)
        {
            FrmGifSetting frm = new FrmGifSetting();
            frm.Load(ImageHandlerConfig.Default);
            frm.FFmpegBinPathHint = FFmpegEncoder.DefaultExecutionFileName;
            frm.FFmpegArgumentHint = FFmpegEncoder.DefaultArgumentFormat;
            frm.FFmpegDefaultExtensionHint = FFmpegEncoder.DefaultOutputFileExtension;
            if (frm.ShowDialog() == DialogResult.OK)
            {
                ConfigManager.Reload();
                frm.Save(ImageHandlerConfig.Default);
                ConfigManager.Save();
            }
        }

        private void buttonDisableOverlayAni_Click(object sender, EventArgs e)
        {
            if (this.pictureBoxEx1.ShowOverlayAni)
            {
                this.pictureBoxEx1.ShowOverlayAni = false;
                this.pictureBoxEx1.DisposeItemList();
            }
        }

        private void buttonHitboxOverlay_Click(object sender, EventArgs e)
        {
            if (this.pictureBoxEx1.ShowOverlayAni)
            {
                Wz_Node node = advTree3.SelectedNode?.AsWzNode() ?? null;
                var frameData = node == null ? null : this.pictureBoxEx1.LoadFrameAnimation(node, loadTexture: false);
                this.pictureBoxEx1.AddHitboxOverlay(frameData, node?.FullPathToFile);
            }
        }
        
        private void buttonItemAutoSave_Click(object sender, EventArgs e)
        {
            ConfigManager.Reload();
            ImageHandlerConfig.Default.AutoSaveEnabled = buttonItemAutoSave.Checked;
            ConfigManager.Save();
        }

        private void buttonItemAutoSaveFolder_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "그림을 자동으로 저장할 폴더를 선택하세요.";
                dlg.SelectedPath = ImageHandlerConfig.Default.AutoSavePictureFolder;
                if (DialogResult.OK == dlg.ShowDialog())
                {
                    labelItemAutoSaveFolder.Text = dlg.SelectedPath;
                    ConfigManager.Reload();
                    ImageHandlerConfig.Default.AutoSavePictureFolder = dlg.SelectedPath;
                    ConfigManager.Save();
                }
            }
        }

        private void buttonCaptureAni_Click(object sender, EventArgs e)
        {
            if (this.pictureBoxEx1.Items.Count <= 0) return;

            FrmCaptureAniOptions FrmAniCaptureOptions = new FrmCaptureAniOptions(this.pictureBoxEx1.MaxLength);
            CaptureAniOptions options = new CaptureAniOptions();

            if (FrmAniCaptureOptions.ShowDialog() == DialogResult.OK)
            {
                options = FrmAniCaptureOptions.GetValues();
            }
            else
            {
                return;
            }

            var clonedAniItem = this.pictureBoxEx1.Items.Select(aniItem => (AnimationItem)aniItem.Clone());
            var aniItemTime = this.pictureBoxEx1.ItemTimes;
            FrameAnimationData frameData = this.pictureBoxEx1.CaptureAnimation(clonedAniItem, aniItemTime, options.CaptureTime, applyCustomSaveOptions: true);

            if (frameData != null && frameData.Frames.Count == 1)
            {
                this.OnSavePngFile(frameData.Frames[0], captureTime: options.CaptureTime.ToString());
                this.pictureBoxEx1.DisposeAnimationItem(new FrameAnimator(frameData));
            }
            else
            {
                labelItemStatus.Text = "그림 저장 실패";
            }
        }

        private void InitializePictureBoxTimeline()
        {
            this.pictureBoxTimeline.MouseDown += (sender, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    this._seekingPictureBoxTimeline = true;
                    this._resumePictureBoxTimeline = this.pictureBoxEx1.IsPlaying;
                    this.PausePictureBox();
                }
            };
            this.pictureBoxTimeline.MouseUp += (sender, e) => this.EndPictureBoxTimelineSeek();
            this.ribbonBar5.MouseUp += (sender, e) => this.EndPictureBoxTimelineSeek();
            this.ribbonBar5.MouseWheel += (sender, e) =>
            {
                if (this.pictureBoxTimeline.Visible && this.pictureBoxTimeline.Enabled && this.pictureBoxTimeline.Bounds.Contains(e.Location))
                {
                    int steps = e.Delta / SystemInformation.MouseWheelScrollDelta;
                    this.pictureBoxTimeline.Value = (int)Math.Max(0, Math.Min(this.pictureBoxTimeline.Maximum, (long)this.pictureBoxTimeline.Value + steps));
                    if (e is HandledMouseEventArgs handled)
                    {
                        handled.Handled = true;
                    }
                }
            };
            this.pictureBoxTimeline.ValueChanged += (sender, e) =>
            {
                if (!this._updatingPictureBoxTimeline)
                {
                    this.pictureBoxEx1.SeekTime(this.pictureBoxTimeline.Value * 10);
                }
            };
            this.ribbonBar5.SizeChanged += (sender, e) => this.ResizePictureBoxTimeline();
            this.pictureBoxEx1.SizeChanged += (sender, e) => this.ResizePictureBoxTimeline();
            this.ribbonBar5.ItemLayoutUpdated += (sender, e) => this.ResizePictureBoxTimeline();
            var timelineTimer = new System.Windows.Forms.Timer(this.components) { Interval = 30 };
            timelineTimer.Tick += (sender, e) => this.UpdatePictureBoxTimeline();
            timelineTimer.Start();
            this.Shown += (sender, e) => this.ResizePictureBoxTimeline();
        }

        private void buttonItemPBPlay_Click(object sender, EventArgs e)
        {
            if (this.pictureBoxEx1.Items.Count <= 0)
            {
                return;
            }
            if (this.pictureBoxEx1.IsPlaying)
            {
                PausePictureBox();
            }
            else
            {
                ResumePictureBox();
            }
        }

        private void PausePictureBox()
        {
            this.pictureBoxEx1.DoPause();
            this.buttonItemPBPlay.Image = global::WzComparerR2.Properties.Resources.Play;
            this.buttonItemPBPlay.Tooltip = "재생";
            this.buttonItemPBGA1.Enabled = true;
            this.buttonItemPBGA2.Enabled = true;
            this.buttonItemPBGB1.Enabled = true;
            this.buttonItemPBGB2.Enabled = true;
        }

        private void ResumePictureBox()
        {
            this.pictureBoxEx1.DoResume();
            this.buttonItemPBPlay.Image = global::WzComparerR2.Properties.Resources.Pause;
            this.buttonItemPBPlay.Tooltip = "일시정지";
            this.buttonItemPBGA1.Enabled = false;
            this.buttonItemPBGA2.Enabled = false;
            this.buttonItemPBGB1.Enabled = false;
            this.buttonItemPBGB2.Enabled = false;
        }

        private void buttonItemPBGA1_Click(object sender, EventArgs e)
        {
            if (this.pictureBoxEx1.Items.Count <= 0)
            {
                return;
            }
            this.pictureBoxEx1.DoTimeUpdate(30);
        }

        private void buttonItemPBGA2_Click(object sender, EventArgs e)
        {
            if (this.pictureBoxEx1.Items.Count <= 0)
            {
                return;
            }
            this.pictureBoxEx1.DoTimeUpdate(360);
        }

        private void buttonItemPBGB1_Click(object sender, EventArgs e)
        {
            if (this.pictureBoxEx1.Items.Count <= 0)
            {
                return;
            }
            this.pictureBoxEx1.DoTimeUpdate(-30);
        }

        private void buttonItemPBGB2_Click(object sender, EventArgs e)
        {
            if (this.pictureBoxEx1.Items.Count <= 0)
            {
                return;
            }
            this.pictureBoxEx1.DoTimeUpdate(-360);
        }

        private void EndPictureBoxTimelineSeek()
        {
            if (!this._seekingPictureBoxTimeline)
            {
                return;
            }
            this._seekingPictureBoxTimeline = false;
            if (this._resumePictureBoxTimeline && this.pictureBoxEx1.Items.Count > 0)
            {
                this.ResumePictureBox();
            }
            this._resumePictureBoxTimeline = false;
        }

        private void ResizePictureBoxTimeline()
        {
            if (this._resizingPictureBoxTimeline)
            {
                return;
            }
            this._resizingPictureBoxTimeline = true;
            try
            {
                int availableWidth = Math.Min(this.ribbonBar5.ClientSize.Width, this.pictureBoxEx1.ClientSize.Width);
                int width = Math.Max(0, Math.Min(200, availableWidth - this.buttonItemPBGA2.Bounds.Right - 16));
                bool visible = width >= 32;
                if (this.pictureBoxTimeline.Visible != visible || (visible && this.pictureBoxTimeline.Width != width))
                {
                    this.pictureBoxTimeline.Visible = visible;
                    this.pictureBoxTimeline.Width = Math.Max(32, width);
                    this.ribbonBar5.RecalcLayout();
                }
            }
            finally
            {
                this._resizingPictureBoxTimeline = false;
            }
        }

        private void UpdatePictureBoxTimeline()
        {
            if (this._seekingPictureBoxTimeline && (Control.MouseButtons & MouseButtons.Left) == 0)
            {
                this.EndPictureBoxTimelineSeek();
            }
            if (!this.pictureBoxTimeline.Visible)
            {
                return;
            }
            this._updatingPictureBoxTimeline = true;
            try
            {
                int maximum = Math.Max(0, (this.pictureBoxEx1.MaxLength - 10) / 10);
                this.pictureBoxTimeline.Enabled = this.pictureBoxEx1.Items.Count > 0 && maximum > 0;
                this.pictureBoxTimeline.Maximum = Math.Max(1, maximum);
                if (!this._seekingPictureBoxTimeline)
                {
                    this.pictureBoxTimeline.Value = Math.Max(0, Math.Min(maximum, this.pictureBoxEx1.CurrentTime / 10));
                }
            }
            finally
            {
                this._updatingPictureBoxTimeline = false;
            }
        }

        private void ShowSaveOptions()
        {
            this.pictureBoxEx1.SetCustomSaveEnabled(true);
            if (!this.pictureBoxEx1.CustomSaveEnabled)
            {
                return;
            }
            if (this.saveOptionsForm != null && !this.saveOptionsForm.IsDisposed)
            {
                this.saveOptionsForm.Activate();
                return;
            }
            this.saveOptionsForm = new FrmGifClipOptions();
            this.saveOptionsForm.SetOptions(this.pictureBoxEx1.GetDefaultSaveOptions(), this.pictureBoxEx1.CustomSaveOptions);
            this.saveOptionsForm.OptionsChanged += (sender, e) =>
            {
                this._updatingSaveOptions = true;
                try
                {
                    this.pictureBoxEx1.SetCustomSaveOptions(this.saveOptionsForm.ClipOptionsNew);
                }
                finally
                {
                    this._updatingSaveOptions = false;
                }
            };
            this.saveOptionsForm.Show(this);
        }

        private void OnSaveImage()
        {
            if (this.pictureBoxEx1.Items.Count <= 0)
            {
                return;
            }

            var aniItem = this.pictureBoxEx1.Items;
            var aniItemTime = this.pictureBoxEx1.ItemTimes;
            if (this.pictureBoxEx1.ShowOverlayAni)
            {
                var visibleLayers = aniItem.OfType<OverlayAnimator>().Where(layer => layer.IsVisible).ToArray();
                if (visibleLayers.Length == 1 && IsStaticOverlayImage(visibleLayers[0]))
                {
                    this.OnSaveAnimationPngFile(visibleLayers[0]);
                    return;
                }
            }
            var frameData = (aniItem?.FirstOrDefault(item => item is FrameAnimator) as FrameAnimator)?.Data;
            if (aniItem.Count == 1 && frameData != null && frameData.Frames.Count == 1 
                && frameData.Frames[0].A0 == 255 && frameData.Frames[0].A1 == 255 && (frameData.Frames[0].Delay == 0 || pictureBoxEx1.ShowOverlayAni))
            {
                // save still picture as png
                if (this.pictureBoxEx1.CustomSaveEnabled)
                {
                    this.OnSaveAnimationPngFile(aniItem[0]);
                }
                else
                {
                    this.OnSavePngFile(frameData.Frames[0]);
                }
            }
            else if (aniItem.Count == 1 && 
                aniItem[0] is ISpineAnimator && aniItem[0].Length <= 0)
            {
                this.OnSaveAnimationPngFile(aniItem[0]);
            }
            else
            {
                // save as gif/apng
                this.OnSaveGifFile(aniItem, aniItemTime);
            }
        }

        private static bool IsStaticOverlayImage(OverlayAnimator layer)
        {
            if (!(layer.Source is FrameAnimator frame) || frame.Data.Frames.Count != 1)
            {
                return false;
            }

            var options = layer.Options;
            var image = frame.Data.Frames[0];
            return image.A0 == image.A1
                && options.AniOffset == 0
                && options.MaskingType == OverlayMaskingType.None
                && layer.MovementLength == 0
                && layer.RotationLength == 0
                && (!options.ScaleGradation || options.Scale == options.ScaleDst)
                && (!options.AlphaGradation || options.Alpha == options.AlphaDst);
        }

        private string GetPictureSaveName()
        {
            if (this.pictureBoxEx1.ShowOverlayAni)
            {
                var layer = this.pictureBoxEx1.Items.OfType<OverlayAnimator>().LastOrDefault(item => item.IsVisible);
                if (layer == null)
                {
                    return "중첩";
                }
                string name = layer.Name;
                if (!string.IsNullOrEmpty(layer.SourcePath))
                {
                    string[] parts = layer.SourcePath.Split('\\', '/');
                    int start = 0;
                    if (ImageHandlerConfig.Default.ImageNameMethod.Value != ImageNameMethod.PathToWz)
                    {
                        int imageIndex = Array.FindIndex(parts, part => part.EndsWith(".img", StringComparison.OrdinalIgnoreCase));
                        if (imageIndex >= 0)
                        {
                            start = imageIndex;
                        }
                    }
                    name = string.Join(".", parts.Skip(start));
                }
                return "중첩_" + name;
            }
            return this.pictureBoxEx1.PictureName;
        }

        private void OnSavePngFile(Frame frame, string captureTime = "")
        {
            if (frame.Png is UnityLib.Wzjs.UnityCanvas canvas && canvas.IsPageEmpty(frame.Page))
            {
                this.labelItemStatus.Text = "빈 텍스처 (0×0): 저장할 이미지가 없습니다.";
                return;
            }

            if (frame.Png != null)
            {
                var config = ImageHandlerConfig.Default;
                int page = frame.Page;
                string pngFileName = this.GetPictureSaveName() + (frame.Png.ActualPages > 1 ? $".{page}" : null) + ".png";

                if (config.AutoSaveEnabled)
                {
                    pngFileName = Path.Combine(config.AutoSavePictureFolder, string.Join("_", pngFileName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.None)));
                }
                else
                {
                    pngFileName = string.Join("_", pngFileName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.None));
                    var dlg = new SaveFileDialog();
                    dlg.Filter = "PNG (*.png)|*.png|모든 파일 (*.*)|*.*";
                    dlg.FileName = pngFileName;
                    if (dlg.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    pngFileName = dlg.FileName;
                }

                using (var bmp = frame.Png.ExtractPng(page))
                {
                    bmp.Save(pngFileName, System.Drawing.Imaging.ImageFormat.Png);
                }
                labelItemStatus.Text = "그림 저장 완료: " + pngFileName;
            }
            else if ((pictureBoxEx1.ShowOverlayAni || !string.IsNullOrEmpty(captureTime)) && frame.Texture != null) // 애니메이션 중첩
            {
                var config = ImageHandlerConfig.Default;
                string pngFileName = string.IsNullOrEmpty(captureTime) ? this.GetPictureSaveName() + ".png" : $"{this.GetPictureSaveName()}_{captureTime}.png";

                if (config.AutoSaveEnabled)
                {
                    pngFileName = Path.Combine(config.AutoSavePictureFolder, string.Join("_", pngFileName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.None)));
                }
                else
                {
                    pngFileName = string.Join("_", pngFileName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.None));
                    var dlg = new SaveFileDialog();
                    dlg.Filter = "PNG (*.png)|*.png|모든 파일 (*.*)|*.*";
                    dlg.FileName = pngFileName;
                    if (dlg.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    pngFileName = dlg.FileName;
                }

                byte[] frameData = new byte[frame.Texture.Width * frame.Texture.Height * 4];
                frame.Texture.GetData(frameData);
                var targetSize = new Point(frame.Texture.Width, frame.Texture.Height);
                unsafe
                {
                    fixed (byte* pFrameBuffer = frameData)
                    {
                        using (var bmp = new System.Drawing.Bitmap(targetSize.X, targetSize.Y, targetSize.X * 4, System.Drawing.Imaging.PixelFormat.Format32bppArgb, new IntPtr(pFrameBuffer)))
                        {
                            bmp.Save(pngFileName, System.Drawing.Imaging.ImageFormat.Png);
                        }
                    }
                }
                labelItemStatus.Text = "그림 저장 완료: " + pngFileName;
            }
            else
            {
                labelItemStatus.Text = "그림 저장 실패";
            }

        }

        private void OnSaveAnimationPngFile(AnimationItem aniItem)
        {
            var config = ImageHandlerConfig.Default;
            string aniName = this.pictureBoxEx1.ShowOverlayAni ? null : this.cmbItemAniNames.SelectedItem as string;
            string pngFileName = this.GetPictureSaveName()
                + (string.IsNullOrEmpty(aniName) ? "" : ("." + aniName))
                + ".png";

            if (config.AutoSaveEnabled)
            {
                pngFileName = Path.Combine(config.AutoSavePictureFolder,
                    string.Join("_", pngFileName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.None)));
            }
            else
            {
                var dlg = new SaveFileDialog();
                dlg.Filter = "PNG (*.png)|*.png|모든 파일 (*.*)|*.*";
                dlg.FileName = pngFileName;
                if (dlg.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                pngFileName = dlg.FileName;
            }

            var clonedAniItem = (AnimationItem)aniItem.Clone();
            if (this.pictureBoxEx1.SaveAsPng(clonedAniItem, pngFileName, config))
            {
                labelItemStatus.Text = "그림 저장 완료: " + pngFileName;
            }
            else
            {
                labelItemStatus.Text = "그림 저장 실패";
            }
        }
        
        private void OnSaveGifFile(IEnumerable<AnimationItem> aniItem, IEnumerable<Tuple<int, int>> aniItemTime)
        {
            var config = ImageHandlerConfig.Default;
            using var encoder = AnimateEncoderFactory.CreateEncoder(config);
            var cap = encoder.Compatibility;

            string aniName = this.pictureBoxEx1.ShowOverlayAni ? null : this.cmbItemAniNames.SelectedItem as string;
            string aniFileName = this.GetPictureSaveName()
                    + (string.IsNullOrEmpty(aniName) ? "" : ("." + aniName))
                    + cap.DefaultExtension;

            if (config.AutoSaveEnabled)
            {
                var fullFileName = Path.Combine(config.AutoSavePictureFolder, string.Join("_", aniFileName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.None)));
                int i = 1;
                while (File.Exists(fullFileName))
                {
                    fullFileName = Path.Combine(config.AutoSavePictureFolder, string.Format("{0}({1}){2}",
                        Path.GetFileNameWithoutExtension(aniFileName), i, Path.GetExtension(aniFileName)));
                    i++;
                }
                aniFileName = fullFileName;
            }
            else
            {
                aniFileName = string.Join("_", aniFileName.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.None));
                var dlg = new SaveFileDialog();
                string extensionFilter = string.Join(";", cap.SupportedExtensions.Select(ext => $"*{ext}"));
                dlg.Filter = string.Format("{0} 지원 파일({1})|{1}|모든 파일(*.*)|*.*", encoder.Name, extensionFilter);
                dlg.FileName = aniFileName;

                if (dlg.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                aniFileName = dlg.FileName;
            }

            var clonedAniItem = aniItem.Select(aniItem => (AnimationItem)aniItem.Clone());
            if (this.pictureBoxEx1.SaveAsGif(clonedAniItem, aniItemTime, aniFileName, config, encoder))
            {
                labelItemStatus.Text = "그림 저장 완료: " + aniFileName;
            }
        }
        #endregion

        #region File菜单的事件
        private void btnItemOpenWz_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Wz 열기";
                dlg.Filter = "MapleStory Data File(Base.wz, *.wz, *.ms, *.mn)|*.wz;*.ms;*.mn";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    Task.Run(() => openWz(dlg.FileName));
                }
            }
        }

        private void btnItemOpenUnityFolder_Click(object sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "Maplestory_Classic_Data 또는 Unity 번들 폴더를 선택하세요.";
                dialog.ShowNewFolderButton = false;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    string path = dialog.SelectedPath;
                    Task.Run(() => openWz(path));
                }
            }
        }

        private async void openWz(string wzFilePath)
        {
            foreach (Wz_Structure wzs in openedWz)
            {
                foreach (Wz_File wz_f in wzs.wz_files)
                {
                    if (string.Compare(wz_f.Header.FileName, wzFilePath, true) == 0)
                    {
                        MessageBoxEx.Show(this, "이미 열려있는 wz 파일입니다.", "오류");
                        return;
                    }
                }
            }

            Wz_Structure wz = new Wz_Structure();
            QueryPerformance.Start();
            labelItemStatus.Text = $"로드 중: {wzFilePath}";
            advTree1.BeginUpdate();
            try
            {
                btnItemOpenWz.Enabled = false;
                btnItemOpenUnityFolder.Enabled = false;
                btnItemOpenImg.Enabled = false;
                buttonItemClose.Enabled = false;
                buttonItemCloseAll.Enabled = false;
                buttonItemSearchWz.Enabled = false;
                buttonItemSearchString.Enabled = false;
                galleryContainerRecent.Enabled = false;
                string[] msFileExtensions = { ".ms", ".mn" };
                bool isUnityFolder = Directory.Exists(wzFilePath);
                if (isUnityFolder)
                {
                    var file = UnityLib.Wzjs.Wzjs_Structure.Open(wzFilePath, wz, openedWz.SelectMany(opened => opened.UnitySources.OfType<UnityLib.Wzjs.Wzjs_Structure>()));
                    if (file == null)
                    {
                        labelItemStatus.Text = "이미 열린 Unity 번들 폴더입니다.";
                        return;
                    }

                    wz.UnitySources.Add(file);
                    wz.WzNode = file.Node;
                    wz.img_number = file.ImageCount;
                }
                else if (string.Equals(Path.GetExtension(wzFilePath), ".bundle", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBoxEx.Show("Unity 폴더 열기에서 번들 폴더를 선택하세요.");
                    return;
                }
                else if (msFileExtensions.Any(ext => string.Equals(Path.GetExtension(wzFilePath), ext, StringComparison.OrdinalIgnoreCase)))
                {
                    wz.LoadMsFile(wzFilePath);
                }
                else if (wz.IsKMST1125WzFormat(wzFilePath))
                {
                    wz.LoadKMST1125DataWz(wzFilePath);
                    if (string.Equals(Path.GetFileName(wzFilePath), "Base.wz", StringComparison.OrdinalIgnoreCase))
                    {
                        string packsDir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(wzFilePath)), "Packs");
                        if (Directory.Exists(packsDir))
                        {
                            foreach (var ext in msFileExtensions)
                            {
                                foreach (var msFile in Directory.GetFiles(packsDir, $"*{ext}"))
                                {
                                    wz.LoadMsFile(msFile);
                                }
                            }
                        }
                    }
                }
                else
                {
                    wz.Load(wzFilePath, true);
                }
                
                if (WcR2Config.Default.SortWzOnOpened)
                {
                    sortWzNode(wz.WzNode);
                }
                Node node = createNode(wz.WzNode, isArchiveTree: true);
                node.Expand();
                advTree1.Nodes.Add(node);
                this.openedWz.Add(wz);
                OnWzOpened(new WzStructureEventArgs(wz)); //触发事件

                labelItemStatus.Text = $"로드 중: StringLinker 초기화 중";
                UpdateLanguageCombobox();
                if (!this.stringLinker.HasValues)
                {
                    UpdateStringLinker(null, (this.comboBoxItemPrefLan.SelectedItem as DevComponents.Editors.ComboItem)?.Tag as Wz_Node, doStopWatch: false);
                    //this.stringLinker.Load(findStringWz(), findItemWz(), findEtcWz(), findQuestWz());
                }
                QueryPerformance.End();
                labelItemStatus.Text = (this.stringLinker.HasValues ? "Wz 열기 완료: 소요 시간 " : "Wz 열기 완료, StringLinker가 초기화되지 않았습니다. 소요 시간 ") + (Math.Round(QueryPerformance.GetLastInterval(), 4) * 1000) + "ms, " + wz.img_number + " IMG";

                ConfigManager.Reload();
                WcR2Config.Default.RecentDocuments.Remove(wzFilePath);
                WcR2Config.Default.RecentDocuments.Insert(0, wzFilePath);
                ConfigManager.Save();
                refreshRecentDocItems();
                if (wz.wz_files.Any(file => file.IsImageScanFallback))
                {
                    this.BeginInvoke(new Action(() => ToastNotification.Show(this, "Wz 파일 형식을 해석할 수 없습니다.", null, 5000, eToastGlowColor.Red, eToastPosition.TopCenter)));
                }
            }
            catch (FileNotFoundException)
            {
                MessageBoxEx.Show("파일을 찾을 수 없습니다.", "오류");
            }
            catch (Exception ex)
            {
                MessageBoxEx.Show(ex.ToString(), "오류");
                wz.Clear();
            }
            finally
            {
                btnItemOpenWz.Enabled = true;
                btnItemOpenUnityFolder.Enabled = true;
                btnItemOpenImg.Enabled = true;
                buttonItemClose.Enabled = true;
                buttonItemCloseAll.Enabled = true;
                buttonItemSearchWz.Enabled = true;
                buttonItemSearchString.Enabled = true;
                galleryContainerRecent.Enabled = true;
                advTree1.EndUpdate();
                UpdateClbRootNode();
            }
        }

        private void btnItemOpenImg_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Img 열기...";
                dlg.Filter = "*.img|*.img|*.wz|*.wz";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    Task.Run(() => openImg(dlg.FileName));
                }
            }
        }

        private async void openImg(string imgFileName)
        {
            foreach (Wz_Structure wzs in openedWz)
            {
                foreach (Wz_File wz_f in wzs.wz_files)
                {
                    if (StringComparer.OrdinalIgnoreCase.Equals(wz_f.Header.FileName, imgFileName))
                    {
                        MessageBoxEx.Show("이미 열려있는 wz 파일입니다.", "오류");
                        return;
                    }
                }
            }

            Wz_Structure wz = new Wz_Structure();
            var sw = Stopwatch.StartNew();
            labelItemStatus.Text = $"로드 중: {imgFileName}";
            advTree1.BeginUpdate();
            try
            {
                btnItemOpenWz.Enabled = false;
                btnItemOpenUnityFolder.Enabled = false;
                btnItemOpenImg.Enabled = false;
                buttonItemClose.Enabled = false;
                buttonItemCloseAll.Enabled = false;
                buttonItemSearchWz.Enabled = false;
                buttonItemSearchString.Enabled = false;
                galleryContainerRecent.Enabled = false;
                wz.LoadImg(imgFileName);

                Node node = createNode(wz.WzNode, isArchiveTree: true);
                node.Expand();
                advTree1.Nodes.Add(node);
                this.openedWz.Add(wz);
                OnWzOpened(new WzStructureEventArgs(wz)); //触发事件
                sw.Stop();
                labelItemStatus.Text = $"Img 열기 완료: 소요 시간 {sw.ElapsedMilliseconds}ms";
                refreshRecentDocItems();
            }
            catch (FileNotFoundException)
            {
                MessageBoxEx.Show("파일을 찾을 수 없습니다.", "오류");
            }
            catch (Exception ex)
            {
                MessageBoxEx.Show(ex.ToString(), "오류");
                wz.Clear();
            }
            finally
            {
                btnItemOpenWz.Enabled = true;
                btnItemOpenUnityFolder.Enabled = true;
                btnItemOpenImg.Enabled = true;
                buttonItemClose.Enabled = true;
                buttonItemCloseAll.Enabled = true;
                buttonItemSearchWz.Enabled = true;
                buttonItemSearchString.Enabled = true;
                galleryContainerRecent.Enabled = true;
                advTree1.EndUpdate();
            }
        }

        private void buttonItemClose_Click(object sender, EventArgs e)
        {
            if (advTree1.SelectedNode == null)
            {
                MessageBoxEx.Show("닫을 wz 파일이 없습니다.", "오류");
                return;
            }
            Node baseWzNode = advTree1.SelectedNode;
            while (baseWzNode.Parent != null)
                baseWzNode = baseWzNode.Parent;
            if (baseWzNode.Text.ToLower() == "list.wz")
            {
                advTree1.Nodes.Remove(baseWzNode);
                labelItemStatus.Text = "List.wz는 사용되지 않습니다.";
                return;
            }

            var unityFile = baseWzNode.AsWzNode()?.Value as UnityLib.Wzjs.Wzjs_File;
            Wz_File wz_f = advTree1.SelectedNode.AsWzNode()?.GetNodeWzFile();
            if (wz_f == null && unityFile == null)
            {
                MessageBoxEx.Show("올바른 wz 파일을 선택하세요.", "오류");
                return;
            }
            Wz_Structure wz = unityFile?.WzStructure ?? wz_f.WzStructure;

            advTree1.Nodes.Remove(baseWzNode);

            listViewExWzDetail.Items.Clear();

            Wz_Image image = null;
            if (advTree2.Nodes.Count > 0
                && (image = advTree2.Nodes[0].AsWzNode()?.GetValue<Wz_Image>()) != null
                && (image.WzFile ?? image.OwnerNode.GetNodeWzFile())?.WzStructure == wz)
            {
                advTree2.Nodes.Clear();
            }

            if (advTree3.Nodes.Count > 0
                && (image = advTree3.Nodes[0].AsWzNode()?.GetNodeWzImage()) != null
                && (image.WzFile ?? image.OwnerNode.GetNodeWzFile())?.WzStructure == wz)
            {
                advTree3.Nodes.Clear();
            }

            OnWzClosing(new WzStructureEventArgs(wz));
            wz.Clear();
            if (this.openedWz.Remove(wz))
                labelItemStatus.Text = "Wz 닫기 완료";
            else
                labelItemStatus.Text = "Wz 닫기 실패: 알 수 없는 오류 발생";

            this.comboBoxItemPrefLan.Enabled = false;
            this.buttonItemApplyPrefLan.Enabled = false;
            UpdateLanguageCombobox();
        }

        private void buttonItemCloseAll_Click(object sender, EventArgs e)
        {
            advTree1.ClearAndDisposeAllNodes();
            advTree1.ClearLayoutCellInfo();
            advTree2.ClearAndDisposeAllNodes();
            advTree2.ClearLayoutCellInfo();
            advTree3.ClearAndDisposeAllNodes();
            advTree3.ClearLayoutCellInfo();
            foreach (Wz_Structure wz in openedWz)
            {
                OnWzClosing(new WzStructureEventArgs(wz));
                wz.Clear();
            }
            openedWz.Clear();
            CharaSimLoader.ClearAll();
            stringLinker.Clear();
            this.comboBoxItemPrefLan.Enabled = false;
            this.buttonItemApplyPrefLan.Enabled = false;
            labelItemStatus.Text = "모두 닫기 완료";
            GC.Collect();
        }

        private void refreshRecentDocItems()
        {
            List<BaseItem> items = new List<BaseItem>();
            foreach (BaseItem item in galleryContainerRecent.SubItems)
            {
                if (item is ButtonItem)
                {
                    items.Add(item);
                }
            }
            galleryContainerRecent.SubItems.RemoveRange(items.ToArray());
            items.Clear();

            foreach (var doc in WcR2Config.Default.RecentDocuments)
            {
                ButtonItem item = new ButtonItem() { Text = "&" + (items.Count + 1) + ". " + Path.GetFileName(doc), Tooltip = doc, Tag = doc };
                item.Click += new EventHandler(buttonItemRecentDocument_Click);
                items.Add(item);
            }
            galleryContainerRecent.SubItems.AddRange(items.ToArray());
        }

        void buttonItemRecentDocument_Click(object sender, EventArgs e)
        {
            ButtonItem btnItem = sender as ButtonItem;
            string path;
            if (btnItem == null || (path = btnItem.Tag as string) == null)
                return;
            Task.Run(() => openWz(path));
        }

        private void UpdateLanguageCombobox()
        {
            this.comboBoxItemPrefLan.Items.Clear();
            this.comboBoxItemPrefLan.Items.Add(new DevComponents.Editors.ComboItem() { Text = "기본" });
            if (this.openedWz.Count == 0) return;

            Wz_Node language = PluginManager.FindWz(Wz_Type.Language) ?? PluginManager.FindWz(Wz_Type.Etc)?.FindNodeByPath("Language");
            if (language?.Nodes.Count > 0)
            {
                this.comboBoxItemPrefLan.Items.AddRange(language.Nodes.Select(n =>
                {
                    var item = new DevComponents.Editors.ComboItem();
                    item.Text = n.Text;
                    item.Tag = n;
                    return item;
                }).ToArray());
                this.comboBoxItemPrefLan.Enabled = true;
                this.buttonItemApplyPrefLan.Enabled = true;
            }
            else
            {
                var stringRoot = PluginManager.FindWz(Wz_Type.String);
                if (stringRoot != null)
                {
                    this.comboBoxItemPrefLan.Items.AddRange(stringRoot.Nodes
                        .Where(n => n.Text.Length == 2 && n.Value == null && n.Nodes.Count > 0)
                        .Select(n =>
                        {
                            var item = new DevComponents.Editors.ComboItem();
                            item.Text = n.Text;
                            item.Tag = null;
                            return item;
                        }).ToArray());
                }
                if (this.comboBoxItemPrefLan.Items.Count > 1)
                {
                    this.comboBoxItemPrefLan.Items.RemoveAt(0);
                    this.comboBoxItemPrefLan.Enabled = true;
                    this.buttonItemApplyPrefLan.Enabled = true;
                }
            }

            ConfigManager.Reload();
            string preferredLanguage = WcR2Config.Default.PreferredLanguage;
            int index = this.comboBoxItemPrefLan.Items.Cast<DevComponents.Editors.ComboItem>().ToList().FindIndex(i => i.Text == preferredLanguage);
            this.comboBoxItemPrefLan.SelectedIndex = index >= 0 ? index : 0;
        }

        private void UpdateStringLinker(Wz_Node baseNode, Wz_Node updateNode, bool doStopWatch = true)
        {
            Wz_File stringWzFile = baseNode?.FindNodeByPath("String")?.GetNodeWzFile() ?? findWzByType(Wz_Type.String);
            Wz_File itemWzFile = baseNode?.FindNodeByPath("Item")?.GetNodeWzFile() ?? findWzByType(Wz_Type.Item);
            Wz_File etcWzFile = baseNode?.FindNodeByPath("Etc")?.GetNodeWzFile() ?? findWzByType(Wz_Type.Etc);
            Wz_File questWzFile = baseNode?.FindNodeByPath("Quest")?.GetNodeWzFile() ?? findWzByType(Wz_Type.Quest);
            Wz_File reactorWzFile = baseNode?.FindNodeByPath("Reactor")?.GetNodeWzFile() ?? findWzByType(Wz_Type.Reactor);

            Wz_Node stringNode = updateNode?.FindNodeByPath("String") ?? updateNode?.FindNodeByPath("String.img", true);
            Wz_Node itemNode = updateNode?.FindNodeByPath("Item") ?? updateNode?.FindNodeByPath("Item.img", true);
            Wz_Node etcNode = updateNode?.FindNodeByPath("Etc") ?? updateNode?.FindNodeByPath("Etc.img", true);
            Wz_Node questNode = updateNode?.FindNodeByPath("Quest") ?? updateNode?.FindNodeByPath("Quest.img", true);
            Wz_Node reactorNode = updateNode?.FindNodeByPath("Reactor") ?? updateNode?.FindNodeByPath("Reactor.img", true);

            string langType = (this.comboBoxItemPrefLan.SelectedItem as DevComponents.Editors.ComboItem)?.Text;
            if (!string.IsNullOrEmpty(langType) && langType != "기본")
            {
                if (stringWzFile?.Node?.FindNodeByPath(langType) is Wz_Node stringLangNode && stringLangNode != null)
                {
                    updateNode = null;
                }
                else
                {
                    langType = null;
                }
            }
            else
            {
                langType = null;
            }

            if (doStopWatch) QueryPerformance.Start();
            this.stringLinker.Clear();
            bool r = this.stringLinker.Load(stringWzFile, itemWzFile, etcWzFile, questWzFile, reactorWzFile, langType);
            if (updateNode != null)
            {
                r = stringLinker.Update(stringNode, itemNode, etcNode, questNode, reactorNode);
            }
            if (doStopWatch) QueryPerformance.End();
            if (r)
            {
                if (doStopWatch)
                {
                    double ms = (Math.Round(QueryPerformance.GetLastInterval(), 4) * 1000);
                    labelItemStatus.Text = $"StringLinker {(updateNode == null ? "초기화" : "업데이트")} 완료: 소요 시간 " + ms + "ms";
                }
                else
                {
                    labelItemStatus.Text = $"StringLinker {(updateNode == null ? "초기화" : "업데이트")} 완료";
                }
            }
            else
            {
                labelItemStatus.Text = $"StringLinker {(updateNode == null ? "초기화" : "업데이트")}에 실패했습니다.";
            }
        }
        #endregion

        #region wzView和提取的事件和方法
        private void advTree1_DragEnter(object sender, DragEventArgs e)
        {
            string[] types = e.Data.GetFormats();
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                foreach (string file in files)
                {
                    if (Path.GetExtension(file) != ".wz")
                    {
                        e.Effect = DragDropEffects.None;
                        return;
                    }
                }
                e.Effect = DragDropEffects.Move;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void advTree1_DragDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                foreach (string file in files)
                {
                    Task.Run(() => openWz(file));
                }
            }
        }

        private void advTree1_AfterNodeSelect(object sender, AdvTreeNodeEventArgs e)
        {
            Wz_Node selectedNode = e.Node.AsWzNode();

            if (selectedNode == null)
            {
                return;
            }

            if (selectedNode.FullPathToFile.Contains("Language"))
            {
                this.advTree1.ContextMenuStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
                this.toolStripMenuItem6,
                this.tsmi1UpdateStringLinker});
            }
            else if (this.advTree1.ContextMenuStrip.Items.Contains(this.tsmi1UpdateStringLinker))
            {
                for (int i = 0; i < 2; i++)
                {
                    this.advTree1.ContextMenuStrip.Items.RemoveAt(this.advTree1.ContextMenuStrip.Items.Count - 1);
                }
            }

            listViewExWzDetail.BeginUpdate();
            listViewExWzDetail.Items.Clear();

            if (selectedNode.Value == null)
            {
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Dir Name", Path.GetFileName(e.Node.Text) }));
                autoResizeColumns(listViewExWzDetail);
            }
            else if (selectedNode.Value is Wz_File wzFile)
            {
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "File Name", wzFile.Header.FileName }));
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "File Size", wzFile.Header.FileSize + " bytes" }));
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Copyright", wzFile.Header.Copyright }));
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Version", wzFile is UnityLib.Wzjs.Wzjs_File wzjsFile ? wzjsFile.Version : wzFile.GetMergedVersion().ToString() }));
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Wz Type", wzFile.IsSubDir ? "SubDir" : wzFile.Type.ToString() }));

                foreach (Wz_File subFile in wzFile.MergedWzFiles)
                {
                    listViewExWzDetail.Items.Add(" ");
                    listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "File Name", subFile.Header.FileName }));
                    listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "File Size", subFile.Header.FileSize + " bytes" }));
                    listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Copyright", subFile.Header.Copyright }));
                    listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Version", subFile.Header.WzVersion.ToString() }));
                }

                autoResizeColumns(listViewExWzDetail);
            }
            else if (selectedNode.Value is Wz_Image wzImage)
            {
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Image Name", wzImage.Name }));
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Image Size", wzImage.Size + " bytes" }));
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Image Offset", wzImage.Offset + " bytes" }));
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Path", wzImage.Node.FullPathToFile }));
                listViewExWzDetail.Items.Add(new ListViewItem(new string[] { "Check Sum", wzImage.Checksum.ToString() }));
                autoResizeColumns(listViewExWzDetail);

                advTree2.ClearAndDisposeAllNodes();
                //advTree2.Nodes.Clear();

                QueryPerformance.Start();
                try
                {
                    Exception ex;
                    if (wzImage.TryExtract(out ex))
                    {
                        advTree2.Nodes.Add(createNode(wzImage.Node));
                        advTree2.Nodes[0].Expand();
                        QueryPerformance.End();
                        double ms = (Math.Round(QueryPerformance.GetLastInterval(), 4) * 1000);

                        labelItemStatus.Text = "불러오기 완료: 소요 시간 " + ms + "ms";
                    }
                    else
                    {

                        labelItemStatus.Text = "불러오기 실패: " + ex.Message;
                    }
                }
                catch (Exception ex)
                {
                    labelItemStatus.Text = "불러오기 실패: " + ex.Message;
                }
            }
            listViewExWzDetail.EndUpdate();
        }

        private void autoResizeColumns(ListViewEx listView)
        {
            listView.AutoResizeColumns(ColumnHeaderAutoResizeStyle.ColumnContent);
            foreach (System.Windows.Forms.ColumnHeader column in listView.Columns)
            {
                column.Width += (int)(listView.Font.Size * 2);
            }
        }

        private void PrefabTree_BeforeExpand(object sender, AdvTreeNodeCancelEventArgs e)
        {
            if (e.Node.AsWzNode()?.Value is UnityLib.Wzjs.Wzjs_Image prefab && prefab.IsPrefab)
                e.Cancel = !PopulatePrefabNode(e.Node, prefab, showDetails: sender == advTree3);
        }

        private bool PopulatePrefabNode(Node node, UnityLib.Wzjs.Wzjs_Image prefab, bool showDetails = false)
        {
            if (node.Nodes.Count != 1 || node.Nodes[0].Tag != null)
                return true;

            if (!prefab.TryExtract(out var error))
            {
                labelItemStatus.Text = error?.Message;
                return false;
            }

            node.Nodes.Clear();
            foreach (Wz_Node child in prefab.Node.Nodes)
            {
                Node childNode = createNode(child);
                node.Nodes.Add(showDetails ? createNodeDetail(childNode) : childNode);
            }

            return true;
        }

        private void advTree2_NodeDoubleClick(object sender, TreeNodeMouseEventArgs e)
        {
            if (e.Node == null || e.Button != MouseButtons.Left)
                return;
            historyNodeList.Clear();
            advTree3.Nodes.Clear();

            var selectedNode = e.Node.AsWzNode();
            if (selectedNode != null)
            {
                advTree3.BeginUpdate();
                try
                {
                    if (selectedNode.Value is UnityLib.Wzjs.Wzjs_Image prefab && prefab.IsPrefab
                        && !PopulatePrefabNode(e.Node, prefab))
                        return;

                    var node = createNodeDetail(e.Node);
                    advTree3.Nodes.Add(node);
                    node.ExpandAll();
                    advTree3.SelectedNode = node;
                }
                finally
                {
                    advTree3.EndUpdate();
                }
            }
        }

        private Node createNodeDetail(Node parentNode)
        {
            if (parentNode.AsWzNode()?.Value is UnityLib.Wzjs.Wzjs_Image prefab && prefab.IsPrefab)
                PopulatePrefabNode(parentNode, prefab);

            Node newNode = new Node(parentNode.Text);
            newNode.Tag = parentNode.Tag;
            Wz_Node wzNode = newNode.AsWzNode();
            if (wzNode != null)
            {
                newNode.Cells.Add(new Cell(wzNode.Value == null ? "<" + parentNode.Nodes.Count + ">" : getValueString(wzNode.Value)));
                newNode.Cells.Add(new Cell(wzNode.Value == null ? null : wzNode.Value.GetType().Name));
                newNode.ImageKey = wzNode.Value == null ? "dir" : (getValueImageKey(wzNode.Value) ?? "num");
            }
            foreach (Node subNode in parentNode.Nodes)
            {
                newNode.Nodes.Add(createNodeDetail(subNode));
            }
            return newNode;
        }

        private string getValueString(object value)
        {
            switch (value)
            {
                case UnityLib.Wzjs.UnityCanvas:
                    return "UnityCanvas PNG";

                case Wz_Png png:
                    return $"PNG {png.Width}*{png.Height} ({(int)png.Format}{(png.Scale > 0 ? $", {png.Scale}" : null)})";

                case Wz_Vector vector:
                    return $"({vector.X}, {vector.Y})";

                case Wz_Uol uol:
                    return uol.Uol;

                case Wz_Sound sound:
                    return $"오디오 {sound.Ms}ms";

                case Wz_Image img:
                    return $"<{img.Node.Nodes.Count}>";

                case Wz_RawData rawData:
                    return $"rawdata {rawData.Length}";

                case Wz_Convex convex:
                    return $"convex [{convex.Points.Length}]";

                case Wz_Video video:
                    return $"video {video.Length}";

                default:
                    string cellVal = Convert.ToString(value);
                    if (cellVal != null && cellVal.Length > 50)
                    {
                        cellVal = cellVal.Substring(0, 50);
                    }
                    return cellVal;
            }
        }

        private string getValueImageKey(object value)
        {
            return value switch
            {
                string => "str",
                short or int or long or float or double=> "num",
                Wz_Png => "png",
                Wz_Vector => "vector",
                Wz_Uol => "uol",
                Wz_Sound sound => sound.SoundType == Wz_SoundType.Binary ? "rawdata" : "mp3",
                Wz_Image => "img",
                Wz_RawData => "rawdata",
                Wz_Convex => "convex",
                Wz_Video => "video",
                _ => null
            };
        }

        private void advTree3_AfterNodeSelect(object sender, AdvTreeNodeEventArgs e)
        {
            this.regionalPreview = null;
            this.cmbItemPngRegion.Visible = false;
            this.cmbItemPngRegion.Items.Clear();
            if (e.Node == null)
                return;

            if (!historySelecting && (historyNodeList.Count == 0 || e.Node != historyNodeList.Current))
            {
                historyNodeList.Add(e.Node);
            }
            else
            {
                historySelecting = false;
            }

            Wz_Node selectedNode = e.Node.AsWzNode();
            if (selectedNode == null)
                return;

            switch (selectedNode.Value)
            {
                case UnityLib.Classic.UnityPrefabNodeInfo prefabInfo:
                    textBoxX1.Text = prefabInfo.GetDetails();
                    break;

                case Wz_Png png:
                    var linkedNode = selectedNode.GetLinkedSourceNode(PluginManager.FindWz);
                    if (TryShowRegionalPreview(linkedNode.GetValueEx<Wz_Png>(null)))
                        break;

                    pictureBoxEx1.PictureName = GetSelectedNodeImageName();
                    pictureBoxEx1.ShowImage(png);
                    this.cmbItemAniNames.Items.Clear();
                    if (this.pictureBoxEx1.IsPaused)
                    {
                        ResumePictureBox();
                    }
                    if (png.ActualPages > 1)
                    {
                        for (int i = 0; i < png.ActualPages; i++)
                            this.cmbItemAniNames.Items.Add(i);
                        this.cmbItemAniNames.SelectedIndex = 0;
                    }

                    advTree3.PathSeparator = ".";
                    textBoxX1.Text = (png is UnityLib.Wzjs.UnityCanvas emptyCanvas && emptyCanvas.IsEmpty ? "빈 텍스처 (0×0)\r\n" : "") +
                        "dataLength: " + png.DataLength + " bytes\r\n" +
                        "offset: " + png.Offset + "\r\n" +
                        "size: " + png.Width + "*" + png.Height + "\r\n" +
                        "png format: " + png.Format + "(" + (int)png.Format + ")\r\n" +
                        "scale: " + png.Scale + "(x" + png.ActualScale + ")\r\n" +
                        "pages: " + png.Pages + "(" + png.ActualPages + ")\r\n" +
                        "unknown1: " + png.Unknown1;

                    var sourceNode = linkedNode;
                    if (sourceNode != selectedNode)
                    {
                        png = sourceNode.GetValueEx<Wz_Png>(null);
                        if (png != null)
                        {
                            string linkStr = Convert.ToString((selectedNode.Nodes["source"] ?? selectedNode.Nodes["_inlink"] ?? selectedNode.Nodes["_outlink"])?.Value);
                            if (linkStr != null && linkStr.Contains("\n") && !linkStr.Contains("\r\n"))
                            {
                                linkStr = linkStr.Replace("\n", "\r\n");
                            }
                            textBoxX1.AppendText("\r\n\r\n" + Convert.ToString(linkStr));

                            pictureBoxEx1.PictureName = GetSelectedNodeImageName();
                            pictureBoxEx1.ShowImage(png);
                            this.cmbItemAniNames.Items.Clear();
                            advTree3.PathSeparator = ".";
                            textBoxX1.AppendText("\r\n\r\ndataLength: " + png.DataLength + " bytes\r\n" +
                                "offset: " + png.Offset + "\r\n" +
                                "size: " + png.Width + "*" + png.Height + "\r\n" +
                                "png format: " + png.Format + "(" + (int)png.Format + ")\r\n" +
                                "scale: " + png.Scale + "(x" + png.ActualScale + ")\r\n" +
                                "pages: " + png.Pages + "(" + png.ActualPages + ")\r\n" +
                                "unknown1: " + png.Unknown1);
                        }
                    }
                    break;

                case Wz_Vector vector:
                    textBoxX1.Text = "x: " + vector.X + " px\r\n" +
                        "y: " + vector.Y + " px";
                    break;

                case Wz_Convex convex:
                    var sb = new StringBuilder();
                    for (int i = 0; i < convex.Points.Length; i++)
                    {
                        if (i > 0) sb.AppendLine();
                        sb.AppendFormat("({0}, {1})", convex.Points[i].X, convex.Points[i].Y);
                    }
                    textBoxX1.Text = sb.ToString();
                    break;

                case Wz_Uol uol:
                    textBoxX1.Text = "uolPath: " + uol.Uol;
                    break;

                case Wz_Sound sound:
                    preLoadSound(sound, selectedNode.Text);
                    textBoxX1.Text = "dataLength: " + sound.DataLength + " bytes\r\n" +
                        "offset: " + sound.Offset + "\r\n" +
                        "duration: " + sound.Ms + " ms\r\n" +
                        "channels: " + sound.Channels + "\r\n" +
                        "freq: " + sound.Frequency + " Hz\r\n" +
                        "type: " + sound.SoundType.ToString();
                    break;

                case Wz_Image:
                    //do nothing;
                    break;

                case Wz_RawData rawData:
                    textBoxX1.Text = "dataLength: " + rawData.Length + " bytes\r\n" +
                        "offset: " + rawData.Offset;
                    break;

                case Wz_Video video:
                    textBoxX1.Text = "dataLength: " + video.Length + " bytes\r\n" +
                        "offset: " + video.Offset;
                    if (this.pictureBoxEx1.ShowOverlayAni) break; // 애니메이션 중첩 중일때는 자동 video 미리보기 없음
                    var origin = selectedNode.FindNodeByPath("origin").GetValueEx<Wz_Vector>(null);
                    var videoFrameData = this.pictureBoxEx1.LoadVideo(video, origin);
                    pictureBoxEx1.PictureName = GetSelectedNodeImageName();
                    this.pictureBoxEx1.ShowAnimation(videoFrameData);
                    this.cmbItemAniNames.Items.Clear();
                    if (this.pictureBoxEx1.IsPaused)
                    {
                        ResumePictureBox();
                    }
                    break;

                default:
                    string valueStr = Convert.ToString(selectedNode.Value);
                    if (valueStr != null && valueStr.Contains("\n") && !valueStr.Contains("\r\n"))
                    {
                        valueStr = valueStr.Replace("\n", "\r\n");
                    }
                    textBoxX1.Text = Convert.ToString(valueStr);

                    switch (selectedNode.Text)
                    {
                        case "source":
                        case "_inlink":
                        case "_outlink":
                            {
                                var parentNode = selectedNode.ParentNode;
                                if (parentNode != null && parentNode.Value is Wz_Png)
                                {
                                    var linkNode = parentNode.GetLinkedSourceNode(PluginManager.FindWz);
                                    var png = linkNode.GetValueEx<Wz_Png>(null);

                                    if (png != null)
                                    {
                                        if (TryShowRegionalPreview(png))
                                            break;

                                        pictureBoxEx1.PictureName = GetSelectedNodeImageName();
                                        pictureBoxEx1.ShowImage(png);
                                        this.cmbItemAniNames.Items.Clear();
                                        advTree3.PathSeparator = ".";
                                        textBoxX1.AppendText("\r\n\r\ndataLength: " + png.DataLength + " bytes\r\n" +
                                            "offset: " + png.Offset + "\r\n" +
                                            "size: " + png.Width + "*" + png.Height + "\r\n" +
                                            "png format: " + png.Format + "(" + (int)png.Format + ")\r\n" +
                                            "scale: " + png.Scale + "(x" + png.ActualScale + ")\r\n" +
                                            "pages: " + png.Pages + "(" + png.ActualPages + ")");
                                    }
                                }
                            }
                            break;
                    }
                    break;
            }
        }

        private UnityLib.Wzjs.UnityCanvas regionalPreview;

        private bool TryShowRegionalPreview(Wz_Png png)
        {
            if (!(png is UnityLib.Wzjs.UnityCanvas canvas) || canvas.DefaultRegion == null
                || this.pictureBoxEx1.ShowOverlayAni)
                return false;

            foreach (string region in canvas.Regions)
                this.cmbItemPngRegion.Items.Add(region);
            this.cmbItemPngRegion.SelectedIndex = this.cmbItemPngRegion.Items.IndexOf(canvas.DefaultRegion);
            this.regionalPreview = canvas;
            this.cmbItemPngRegion.Visible = this.cmbItemPngRegion.Items.Count > 1;
            ShowRegionalPreview(canvas.DefaultRegion);
            return true;
        }

        private void cmbItemPngRegion_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (this.cmbItemPngRegion.SelectedItem is string region && !this.pictureBoxEx1.ShowOverlayAni)
                ShowRegionalPreview(region);
        }

        private void ShowRegionalPreview(string region)
        {
            if (this.regionalPreview == null || !this.regionalPreview.TryGetVariant(region, out var png))
                return;

            this.cmbItemAniNames.Items.Clear();
            this.pictureBoxEx1.PictureName = GetSelectedNodeImageName();
            this.pictureBoxEx1.ShowImage(png);
            if (this.pictureBoxEx1.IsPaused)
                ResumePictureBox();
            if (png.ActualPages > 1)
            {
                for (int page = 0; page < png.ActualPages; page++)
                    this.cmbItemAniNames.Items.Add(page);
                this.cmbItemAniNames.SelectedIndex = 0;
            }

            this.advTree3.PathSeparator = ".";
            this.textBoxX1.Text = "dataLength: " + png.DataLength + " bytes\r\n" +
                "offset: " + png.Offset + "\r\n" +
                "size: " + png.Width + "*" + png.Height + "\r\n" +
                "png format: " + png.Format + "(" + (int)png.Format + ")\r\n" +
                "scale: " + png.Scale + "(x" + png.ActualScale + ")\r\n" +
                "pages: " + png.Pages + "(" + png.ActualPages + ")\r\n" +
                "unknown1: " + png.Unknown1 + "\r\n" +
                "region: " + region;
        }

        private void pictureBox1_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            /*
            if (pictureBox1.Image != null && e.Button == MouseButtons.Left)
            {
                string tempFile = Path.Combine(Path.GetTempPath(), Convert.ToString(pictureBox1.Tag));
                switch (Path.GetExtension(tempFile))
                {
                    case ".png":
                        pictureBox1.Image.Save(tempFile, System.Drawing.Imaging.ImageFormat.Png);
                        System.Diagnostics.Process.Start(tempFile);
                        break;
                    case ".gif":
                        pictureBox1.Image.Save(tempFile, System.Drawing.Imaging.ImageFormat.Gif);
                        System.Diagnostics.Process.Start(tempFile);
                        break;
                    default:
                        MessageBoxEx.Show("不识别的文件名：" + tempFile, "喵~");
                        break;
                }
            }*/
        }

        private void listViewExString_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                this.listViewExStringFind();
            }
        }

        private void listViewExString_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                this.listViewExStringFind();
            }
            else if (e.KeyCode == Keys.C && e.Control)
            {
                this.listViewExStringCopy();
            }
        }

        private void listViewExStringFind()
        {
            if (listViewExString.SelectedItems.Count == 0 || advTree1.Nodes.Count == 0)
            {
                return;
            }
            string id = listViewExString.SelectedItems[0].Text;
            string nodePath = listViewExString.SelectedItems[0].SubItems[3].Text;
            List<string[]> objPathList = detectObjPathByStringPath(id, nodePath);

            //分离wz路径和img路径
            foreach (string[] fullPath in objPathList)
            {
                //寻找所有可能的wzfile
                List<Wz_Node> allWzFile = new List<Wz_Node>();
                Wz_Type wzType = ParseType(fullPath[0]);
                foreach (var wzs in this.openedWz)
                {
                    foreach (var wzf in wzs.wz_files)
                    {
                        if (wzf.Type == wzType && wzf.OwnerWzFile == null)
                        {
                            allWzFile.Add(wzf.Node);
                        }
                    }
                    foreach (var unity in wzs.UnitySources.OfType<UnityLib.Wzjs.Wzjs_Structure>())
                    {
                        foreach (var wzf in unity.Files)
                        {
                            if (wzf.Type == wzType && wzf.OwnerWzFile == null)
                            {
                                allWzFile.Add(wzf.Node);
                            }
                        }
                    }
                }

                //开始搜索
                foreach (var wzFileNode in allWzFile)
                {
                    Wz_Node node = SearchNode(wzFileNode, fullPath, 1);
                    if (node != null)
                    {
                        OnSelectedWzNode(node); //遇到第一个 选中 返回
                        return;
                    }
                }
            }

            //失败
            string path;
            if (objPathList.Count == 1)
            {
                path = string.Join("\\", objPathList[0]);
            }
            else
            {
                path = "(" + objPathList.Count + ")개 노드";
            }
            labelItemStatus.Text = "imageNode 불러오기 실패: " + path;
        }

        private Wz_Node SearchNode(Wz_Node parent, string[] path, int startIndex)
        {
            if (startIndex >= path.Length)
            {
                return null;
            }
            if (parent.Value is Wz_Image)
            {
                Wz_Image img = parent.GetValue<Wz_Image>();
                if (!img.TryExtract())
                {
                    return null;
                }
                parent = img.Node;
            }
            string nodeName = path[startIndex];
            if (!string.IsNullOrEmpty(nodeName))
            {
                Wz_Node child = parent.FindNodeByPath(false, true, nodeName);
                if (child != null)
                {
                    return (startIndex == path.Length - 1) ? child : SearchNode(child, path, startIndex + 1);
                }
            }
            else //遍历全部
            {
                foreach (Wz_Node child in parent.Nodes)
                {
                    if (child.Nodes.Count == 0) //只过滤文件夹 未来有需求再改
                    {
                        continue;
                    }
                    Wz_Node find = SearchNode(child, path, startIndex + 1);
                    if (find != null)
                    {
                        return (startIndex == path.Length - 1) ? null : find;
                    }

                }
            }

            return null;
        }

        private bool OnSelectedWzNode(Wz_Node wzNode)
        {
            Wz_File wzFile = wzNode.GetNodeWzFile();
            string[] path = wzNode.FullPathToFile.Split('\\');
            if (wzFile == null)
            {
                return false;
            }

            Node treeNode = findWzFileTreeNode(wzFile);
            if (treeNode == null)
            {
                return false;
            }

            bool insideImage = false;

            for (int i = 1; i < path.Length; i++)
            {
                Node find = null;
                foreach (Node child in treeNode.Nodes)
                {
                    if (child.Text == path[i])
                    {
                        find = child;
                        break;
                    }
                }
                if (find == null)
                {
                    return false;
                }

                if (find.AsWzNode()?.Value is Wz_Image)
                {
                    advTree1.SelectedNode = find;
                    if (advTree2.Nodes.Count > 0)
                    {
                        treeNode = advTree2.Nodes[0];
                        insideImage = true;
                    }
                    else
                    {
                        return false;
                    }
                }
                else
                {
                    treeNode = find;
                }
            }

            if (insideImage)
            {
                advTree2.SelectedNode = treeNode;
            }
            else
            {
                advTree1.SelectedNode = treeNode;
            }
            return true;
        }

        private void listViewExStringCopy()
        {
            if (listViewExString.SelectedItems.Count == 0 || advTree1.Nodes.Count == 0)
            {
                return;
            }

            StringBuilder sb = new StringBuilder();
            foreach (ListViewItem.ListViewSubItem item in listViewExString.SelectedItems[0].SubItems)
            {
                sb.Append(item.Text).Append(" ");
            }
            sb.Remove(sb.Length - 1, 1);
            Clipboard.SetText(sb.ToString(), TextDataFormat.UnicodeText);
            labelItemStatus.Text = "클립보드에 복사되었습니다.";
        }

        private List<string[]> detectObjPathByStringPath(string id, string stringNodePath)
        {
            List<string[]> pathList = new List<string[]>();

            List<string> wzPath = new List<string>();
            List<string> imagePath = new List<string>();

            Action addPath = () =>
            {
                List<string> fullPath = new List<string>(wzPath.Count + imagePath.Count);
                fullPath.AddRange(wzPath);
                fullPath.AddRange(imagePath);
                pathList.Add(fullPath.ToArray());
            };

            string[] pathArray = stringNodePath.Split('\\');
            switch (pathArray[0])
            {
                case "Cash.img":
                case "Consume.img":
                case "Etc.img":
                case "Pet.img":
                    wzPath.Add("Item");
                    wzPath.Add(pathArray[0].Substring(0, pathArray[0].IndexOf(".img")));
                    if (pathArray[0] == "Pet.img")
                    {
                        wzPath.Add(id.TrimStart('0') + ".img");
                    }
                    else
                    {
                        id = id.PadLeft(8, '0');
                        wzPath.Add(id.Substring(0, 4) + ".img");
                        imagePath.Add(id);
                    }
                    addPath();
                    break;

                case "Ins.img": //KMST1066
                    wzPath.Add("Item");
                    wzPath.Add("Install");
                    wzPath.Add("");
                    id = id.PadLeft(8, '0');
                    imagePath.Add(id);
                    for (int len = 4; len <= 6; len++)
                    {
                        wzPath[2] = id.Substring(0, len) + ".img";
                        addPath();
                    }
                    break;

                case "Eqp.img":
                    wzPath.Add("Character");
                    if (pathArray[2] == "Taming")
                    {
                        wzPath.Add("TamingMob");
                    }
                    else if (pathArray[2] != "Skin")
                    {
                        wzPath.Add(pathArray[2]);
                    }
                    wzPath.Add(id.PadLeft(8, '0') + ".img");
                    addPath();
                    //往往这个不靠谱。。 加一个任意门备用
                    wzPath[1] = "";
                    addPath();
                    break;

                case "Map.img":
                    id = id.PadLeft(9, '0');
                    wzPath.AddRange(new string[] { "Map", "Map", "Map" + id[0], id + ".img" });
                    addPath();
                    break;

                case "Mob.img":
                    wzPath.Add("Mob");
                    wzPath.Add(id.PadLeft(7, '0') + ".img");
                    addPath();
                    break;

                case "Npc.img":
                    wzPath.Add("Npc");
                    wzPath.Add(id.PadLeft(7, '0') + ".img");
                    addPath();
                    break;

                case "Skill.img":
                    id = id.PadLeft(7, '0');
                    wzPath.Add("Skill");
                    //old skill
                    wzPath.Add(id.Substring(0, id.Length - 4) + ".img");
                    imagePath.Add("skill");
                    imagePath.Add(id);
                    addPath();
                    if (Regex.IsMatch(id, @"80\d{6}")) //kmst new skill
                    {
                        wzPath[1] = id.Substring(0, 6) + ".img";
                        addPath();
                    }
                    break;

                case "0910.img":
                    wzPath.Add("Item");
                    wzPath.Add("Special");
                    wzPath.Add("0910.img");
                    imagePath.Add(id);
                    addPath();
                    break;

                case "SetItemInfo.img":
                    wzPath.Add("Etc");
                    wzPath.Add("SetItemInfo.img");
                    imagePath.Add(id);
                    addPath();
                    break;

                case "QuestData":
                    wzPath.Add("Quest");
                    wzPath.Add("QuestData");
                    wzPath.Add($"{id}.img");
                    addPath();
                    break;

                case "QuestInfo.img":
                    wzPath.Add("Quest");
                    wzPath.Add("QuestInfo.img");
                    imagePath.Add($"{id}");
                    addPath();
                    break;

                case "AchievementData":
                    wzPath.Add("Etc");
                    wzPath.Add("Achievement");
                    wzPath.Add("AchievementData");
                    wzPath.Add($"{id}.img");
                    addPath();
                    break;

                case "Reactor":
                    wzPath.Add("Reactor");
                    wzPath.Add($"{id.PadLeft(7, '0')}.img");
                    addPath();
                    break;

                default:
                    break;
            }

            return pathList;
        }

        /// <summary>
        /// 通过给定的wz名称，在advTree1中寻找第一个对应的wz_file节点。
        /// </summary>
        /// <param Name="wzName">要寻找的wz名称，不包含".wz"后缀。</param>
        /// <returns></returns>
        private Node findWzFileTreeNode(string wzName)
        {
            Wz_Type type = ParseType(wzName);
            if (type == Wz_Type.Unknown)
            {
                return null;
            }

            foreach (var wzs in this.openedWz)
            {
                foreach (var wzf in wzs.wz_files)
                {
                    if (wzf.Type == type)
                    {
                        Node node = findWzFileTreeNode(wzf);
                        if (node != null)
                        {
                            return node;
                        }
                    }
                }
            }

            return null;
        }

        private Wz_Type ParseType(string wzName)
        {
            Wz_Type type;
            try
            {
                type = (Wz_Type)Enum.Parse(typeof(Wz_Type), wzName, true);
            }
            catch
            {
                type = Wz_Type.Unknown;
            }

            return type;
        }

        private Node findWzFileTreeNode(Wz_File wzFile)
        {
            foreach (Node baseNode in advTree1.Nodes)
            {
                Wz_File wz_f = baseNode.AsWzNode()?.Value as Wz_File;
                if (wz_f != null)
                {
                    if (wz_f == wzFile)
                    {
                        return baseNode;
                    }
                    else if (wz_f.Type == Wz_Type.Base)
                    {
                        foreach (Node wzNode in baseNode.Nodes)
                        {
                            if ((wz_f = wzNode.AsWzNode()?.Value as Wz_File) != null && wz_f == wzFile)
                            {
                                return wzNode;
                            }
                        }
                    }
                }
            }
            return null;
        }

        private Node findChildTreeNode(Node parent, string[] path)
        {
            if (parent == null || path == null)
                return null;
            for (int i = 0; i < path.Length; i++)
            {
                bool find = false;
                foreach (Node subNode in parent.Nodes)
                {
                    if (subNode.Text == path[i])
                    {
                        parent = subNode;
                        find = true;
                        break;
                    }
                }
                if (!find)
                {
                    return null;
                }
            }
            return parent;
        }
        #endregion

        #region contextMenuStrip1
        private void tsmi1Sort_Click(object sender, EventArgs e)
        {
            if (openedWz.Count > 0)
            {
                var sw = Stopwatch.StartNew();
                advTree1.BeginUpdate();
                try
                {
                    advTree1.ClearAndDisposeAllNodes();
                    foreach (Wz_Structure wz in openedWz)
                    {
                        sortWzNode(wz.WzNode);
                        Node node = createNode(wz.WzNode, isArchiveTree: true);
                        node.Expand();
                        advTree1.Nodes.Add(node);
                    }
                }
                finally
                {
                    advTree1.EndUpdate();
                    sw.Stop();
                }
                GC.Collect();
                labelItemStatus.Text = $"정렬 완료: 소요 시간 {sw.ElapsedMilliseconds}ms";
            }
            else
            {
                labelItemStatus.Text = "정렬 실패: 열린 wz 파일이 없음";
            }
        }

        private void tsmi1Export_Click(object sender, EventArgs e)
        {
            Wz_Image img = advTree1.SelectedNode?.AsWzNode()?.GetValue<Wz_Image>();
            if (img == null)
            {
                MessageBoxEx.Show("내보낼 img를 선택하세요.");
                return;
            }
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.DefaultExt = ".img";
            dlg.FileName = img.Name;
            dlg.Filter = "IMG (*.img)|*.img";
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                FileStream fs = null;
                try
                {
                    fs = new FileStream(dlg.FileName, FileMode.Create, FileAccess.Write);
                    var s = img.OpenRead();
                    s.Position = 0;
                    s.CopyTo(fs);
                    fs.Close();
                    labelItemStatus.Text = "내보내기 완료: " + img.Name;
                }
                catch (Exception ex)
                {
                    fs?.Close();
                    MessageBoxEx.Show(ex.ToString(), "오류");
                }
            }
        }

        private void tsmi1DumpAsXml_Click(object sender, EventArgs e)
        {
            Wz_Image img = advTree1.SelectedNode?.AsWzNode()?.GetValue<Wz_Image>();
            if (img == null)
            {
                MessageBoxEx.Show("XML로 내보낼 img를 선택하세요.");
                return;
            }
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.DefaultExt = ".xml";
            dlg.Filter = "XML (*.xml)|*.xml";
            dlg.FileName = img.Node.FullPathToFile.Replace('\\', '.') + ".xml";
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                FileStream fs = null;
                try
                {
                    fs = new FileStream(dlg.FileName, FileMode.Create, FileAccess.Write);
                    var xsetting = new XmlWriterSettings()
                    {
                        CloseOutput = false,
                        Indent = true,
                        Encoding = Encoding.UTF8,
                        CheckCharacters = true,
                        NewLineChars = Environment.NewLine,
                        NewLineOnAttributes = false,
                    };
                    var writer = XmlWriter.Create(fs, xsetting);
                    writer.WriteStartDocument(true);
                    img.Node.DumpAsXml(writer);
                    writer.WriteEndDocument();
                    writer.Close();

                    labelItemStatus.Text = "XML로 내보내기 완료: " + img.Name;
                }
                catch (Exception ex)
                {
                    MessageBoxEx.Show(ex.ToString(), "오류");
                }
                finally
                {
                    if (fs != null)
                    {
                        fs.Close();
                    }
                }
            }
        }

        private void tsmi1UpdateStringLinker_Click(object sender, EventArgs e)
        {
            UpdateStringLinker(null, advTree1.SelectedNode?.AsWzNode());
        }
        #endregion

        #region Tools菜单事件和方法
        private void buttonItemSearchWz_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(textBoxItemSearchWz.Text))
                return;
            if (comboBoxItem1.SelectedIndex == -1)
            {
                comboBoxItem1.SelectedIndex = 0;
            }

            switch (comboBoxItem1.SelectedIndex)
            {
                case 0:
                    searchAdvTree(advTree1, 0, textBoxItemSearchWz.Text, checkBoxItemExact1.Checked, checkBoxItemRegex1.Checked);
                    break;
                case 1:
                    searchAdvTree(advTree2, 0, textBoxItemSearchWz.Text, checkBoxItemExact1.Checked, checkBoxItemRegex1.Checked);
                    break;
                case 2:
                    searchAdvTree(advTree3, 1, textBoxItemSearchWz.Text, checkBoxItemExact1.Checked, checkBoxItemRegex1.Checked);
                    break;
                case 3: //full path
                    searchAdvTreeFullPath(textBoxItemSearchWz.Text);
                    break;
                case 4:
                    searchAdvTreeEx(advTree3, 0, 1, textBoxItemSearchWz.Text);
                    break;
            }
        }

        private void searchAdvTree(AdvTree advTree, int cellIndex, string searchText, bool exact, bool regex)
        {
            if (string.IsNullOrEmpty(searchText))
                return;

            try
            {
                Node searchNode = searchAdvTree(advTree, cellIndex, searchText, exact, regex, true);
                advTree.SelectedNode = searchNode;
                if (searchNode == null)
                    MessageBoxEx.Show("검색 결과가 없습니다.", "오류");
            }
            catch (Exception ex)
            {
                MessageBoxEx.Show(this, ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void searchAdvTreeEx(AdvTree advTree, int cellIndex1, int cellIndex2, string searchText)
        {
            if (string.IsNullOrEmpty(searchText))
                return;

            try
            {
                if (advTree.Nodes.Count == 0)
                    return;

                Node searchNode = null;

                // split input by ','
                var searchText1 = "^" + searchText.Split(',')[0] + "$";
                var searchText2 = "^" + searchText.Split(',')[1] + "$";

                if (string.IsNullOrEmpty(searchText2))
                    return;

                Regex r1 = new Regex(searchText1, RegexOptions.IgnoreCase);
                Regex r2 = new Regex(searchText2, RegexOptions.IgnoreCase);

                foreach (var node in findNextNode(advTree))
                {
                    if (node != null && node.Cells.Count > Math.Max(cellIndex1, cellIndex2) && r1.IsMatch(node.Cells[cellIndex1].Text) && r2.IsMatch(node.Cells[cellIndex2].Text))
                    {
                        searchNode = node;
                        break;
                    }
                }

                advTree.SelectedNode = searchNode;
                if (searchNode == null)
                    MessageBoxEx.Show("검색 결과가 없습니다.", "오류");
            }
            catch (Exception ex)
            {
                MessageBoxEx.Show(this, ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private Node searchAdvTree(AdvTree advTree, int cellIndex, string searchText, bool exact, bool isRegex, bool ignoreCase)
        {
            if (advTree.Nodes.Count == 0)
                return null;

            if (isRegex)
            {
                Regex r = new Regex(searchText, ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None);
                foreach (var node in findNextNode(advTree))
                {
                    if (node != null && node.Cells.Count > cellIndex && r.IsMatch(node.Cells[cellIndex].Text))
                    {
                        return node;
                    }
                }
            }
            else
            {
                string[] pattern = searchText.Split('\\');
                foreach (var node in findNextNode(advTree))
                {
                    if (checkSearchNodeText(node, cellIndex, pattern, exact, ignoreCase))
                    {
                        return node;
                    }
                }
            }
            
            return null;
        }

        private void searchAdvTreeFullPath(string fullPath)
        {
            string[] pathSegments = fullPath.Split('/');

            bool isNodePathMatches(string pathSegment, string nodeName, StringComparison stringComparison)
            {
                if (string.Equals(pathSegment, nodeName, stringComparison))
                {
                    return true;
                }
                int pathExtIndex = pathSegment.LastIndexOf('.');
                int nodeExtIndex = nodeName.LastIndexOf(".");
                if (pathExtIndex != -1 || nodeExtIndex != -1)
                {
                    ReadOnlySpan<char> pathWithoutExt = pathExtIndex == -1 ? pathSegment.AsSpan() : pathSegment.AsSpan(0, pathExtIndex);
                    ReadOnlySpan<char> nodeWithoutExt = nodeExtIndex == -1 ? nodeName.AsSpan() : nodeName.AsSpan(0, nodeExtIndex);
                    return pathWithoutExt.Equals(nodeWithoutExt, stringComparison);
                }
                return false;
            }

            IEnumerable<(Node result, int resultPathLevel)> searchNode(Node treeNode, int pathLevel)
            {
                string pathSegment = pathSegments[pathLevel];
                if (isNodePathMatches(pathSegment, treeNode.Text, StringComparison.OrdinalIgnoreCase))
                {
                    if (treeNode.Nodes.Count == 0 || pathLevel == pathSegments.Length - 1)
                    {
                        yield return (treeNode, pathLevel);
                    }
                    foreach (Node childNode in treeNode.Nodes)
                    {
                        foreach (var resultTuple in searchNode(childNode, pathLevel + 1))
                        {
                            yield return resultTuple;
                        }
                    }
                }
            }

            foreach (var node in findNextNode(this.advTree1))
            {
                foreach ((Node result, int resultPathLevel) in searchNode(node, 0))
                {
                    if (resultPathLevel == pathSegments.Length - 1)
                    {
                        this.advTree1.SelectedNode = node;
                        return;
                    }

                    var wzNode = result.AsWzNode();
                    if (wzNode != null && wzNode.Value is Wz_Image wzImg && wzImg.TryExtract(out _))
                    {
                        // find remaining path in wzImg
                        wzNode = wzImg.Node;
                        for (int i = resultPathLevel + 1; i < pathSegments.Length; i++)
                        {
                            string pathSegment = pathSegments[i];
                            wzNode = wzNode.Nodes.FirstOrDefault(child => isNodePathMatches(pathSegment, child.Text, StringComparison.OrdinalIgnoreCase));
                            if (wzNode == null)
                            {
                                break;
                            }
                        }
                        if (wzNode != null && this.OnSelectedWzNode(wzNode))
                        {
                            return;
                        }
                    }
                }
            }

            this.advTree1.SelectedNode = null;
            MessageBoxEx.Show(this, "검색 결과가 없습니다.");
        }

        private IEnumerable<Node> findNextNode(AdvTree advTree)
        {
            var node = advTree.SelectedNode;
            if (node == null)
            {
                node = advTree.Nodes[0];
                yield return node;
            }

            var levelStack = new Stack<int>();
            int index = node.Index + 1;

            while (true)
            {
                if (node.Nodes.Count > 0)
                {
                    levelStack.Push(index);
                    index = 0;
                    yield return node = node.Nodes[index++];
                    continue;
                }

                NodeCollection owner;

                while (index >= (owner = (node.Parent?.Nodes ?? advTree.Nodes)).Count)
                {
                    node = node.Parent;
                    if (node == null)
                    {
                        yield break;
                    }
                    if (levelStack.Count > 0)
                    {
                        index = levelStack.Pop();
                    }
                    else
                    {
                        index = node.Index + 1;
                    }
                }

                yield return node = owner[index++];
            }
        }

        private bool checkSearchNodeText(Node node, int cellIndex, string[] searchTextArray, bool exact, bool ignoreCase)
        {
            if (node == null || searchTextArray == null || searchTextArray.Length == 0)
                return false;
            for (int i = searchTextArray.Length - 1; i >= 0; i--)
            {
                if (node == null || node.Cells.Count <= cellIndex)
                    return false;
                if (exact)
                {
                    if (string.Compare(node.Cells[cellIndex].Text, searchTextArray[i], ignoreCase) != 0)
                        return false;
                }
                else
                {
                    if (ignoreCase ? node.Cells[cellIndex].Text.IndexOf(searchTextArray[i], StringComparison.CurrentCultureIgnoreCase) < 0 :
                        !node.Cells[cellIndex].Text.Contains(searchTextArray[i]))
                        return false;
                }

                node = node.Parent;
            }
            return true;
        }

        private void textBoxItemSearchWz_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                if (!buttonItemSearchWz.Enabled) return;
                buttonItemSearchWz_Click(buttonItemSearchWz, EventArgs.Empty);
            }
        }

        private void buttonItemSearchString_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(textBoxItemSearchString.Text))
                return;

            if (!this.stringLinker.HasValues)
            {
                UpdateStringLinker(null, null);
            }
            if (comboBoxItem2.SelectedIndex < 0)
                comboBoxItem2.SelectedIndex = 0;

            List<Dictionary<int, StringResult>> dicts = new List<Dictionary<int, StringResult>>();
            switch (comboBoxItem2.SelectedIndex)
            {
                case 0:
                    dicts.Add(stringLinker.StringEqp);
                    dicts.Add(stringLinker.StringItem);
                    dicts.Add(stringLinker.StringMap);
                    dicts.Add(stringLinker.StringMob);
                    dicts.Add(stringLinker.StringNpc);
                    dicts.Add(stringLinker.StringQuest);
                    dicts.Add(stringLinker.StringSkill);
                    dicts.Add(stringLinker.StringSetItem);
                    dicts.Add(stringLinker.StringAchievement);
                    dicts.Add(stringLinker.StringReactor);
                    break;
                case 1:
                    dicts.Add(stringLinker.StringEqp);
                    break;
                case 2:
                    dicts.Add(stringLinker.StringItem);
                    break;
                case 3:
                    dicts.Add(stringLinker.StringMap);
                    break;
                case 4:
                    dicts.Add(stringLinker.StringMob);
                    break;
                case 5:
                    dicts.Add(stringLinker.StringNpc);
                    break;
                case 6:
                    dicts.Add(stringLinker.StringQuest);
                    break;
                case 7:
                    dicts.Add(stringLinker.StringSkill);
                    break;
                case 8:
                    dicts.Add(stringLinker.StringSetItem);
                    break;
                case 9:
                    dicts.Add(stringLinker.StringAchievement);
                    break;
                case 10:
                    dicts.Add(stringLinker.StringReactor);
                    break;
            }

            listViewExString.BeginUpdate();
            try
            {
                listViewExString.Items.Clear();
                IEnumerable<KeyValuePair<int, StringResult>> results = searchStringLinker(dicts, textBoxItemSearchString.Text, checkBoxItemExact2.Checked, checkBoxItemRegex2.Checked);
                foreach (KeyValuePair<int, StringResult> kv in results)
                {
                    string[] item = new string[] { kv.Key.ToString(), kv.Value.Name, kv.Value.Desc, kv.Value.FullPath };
                    listViewExString.Items.Add(new ListViewItem(item));
                }
            }
            catch (Exception ex)
            {
                MessageBoxEx.Show(ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                listViewExString.EndUpdate();
            }            
        }

        private bool TryLoadStringWz()
        {
            foreach (Wz_Structure wz in openedWz)
            {
                foreach (Wz_File file in wz.wz_files)
                {
                    if (file.Type == Wz_Type.String && this.stringLinker.Load(file, null, null, null, null))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private Wz_File findWzByType(Wz_Type type)
        {
            foreach (Wz_Structure wz in openedWz)
            {
                foreach (Wz_File file in wz.wz_files)
                {
                    if (file.Type == type && file.Node.Nodes.Count > 0)
                    {
                        return file;
                    }
                }
                foreach (var unity in wz.UnitySources.OfType<UnityLib.Wzjs.Wzjs_Structure>())
                {
                    foreach (var file in unity.Files)
                    {
                        if (file.Type == type && file.Node.Nodes.Count > 0)
                        {
                            return file;
                        }
                    }
                }
            }
            return null;
        }

        private IEnumerable<KeyValuePair<int, StringResult>> searchStringLinker(IEnumerable<Dictionary<int, StringResult>> dicts, string key, bool exact, bool isRegex)
        {
            string[] match = key.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Regex re = null;
            if (isRegex)
            {
                re = new Regex(key, RegexOptions.IgnoreCase);
            }

            foreach (Dictionary<int, StringResult> dict in dicts)
            {
                foreach (KeyValuePair<int, StringResult> kv in dict)
                {
                    if (exact)
                    {
                        if (kv.Key.ToString() == key || kv.Value.Name == key)
                            yield return kv;
                    }
                    else if (isRegex)
                    {
                        if (re.IsMatch(kv.Key.ToString()) || (!string.IsNullOrEmpty(kv.Value.Name) && re.IsMatch(kv.Value.Name)))
                        {
                            yield return kv;
                        }
                    }
                    else
                    {
                        string id = kv.Key.ToString();
                        bool r = true;
                        foreach (string str in match)
                        {
                            if (!(id.Contains(str) || (!string.IsNullOrEmpty(kv.Value.Name) && kv.Value.Name.Contains(str))))
                            {
                                r = false;
                                break;
                            }
                        }
                        if (r)
                        {
                            yield return kv;
                        }
                    }
                }
            }
        }

        private void textBoxItemSearchString_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                if (!buttonItemSearchString.Enabled) return;
                buttonItemSearchString_Click(buttonItemSearchString, EventArgs.Empty);
            }
        }

        private void buttonItemSelectStringWz_Click(object sender, EventArgs e)
        {
            UpdateStringLinker(advTree1.SelectedNode?.AsWzNode(), null);
        }

        private void buttonItemClearStringWz_Click(object sender, EventArgs e)
        {
            stringLinker.Clear();
            labelItemStatus.Text = "StringLinker 정리 완료";
        }

        private void buttonItemApplyPrefLan_Click(object sender, EventArgs e)
        {
            var selectedItem = this.comboBoxItemPrefLan.SelectedItem as DevComponents.Editors.ComboItem;
            UpdateStringLinker(null, selectedItem.Tag as Wz_Node);
            WcR2Config.Default.PreferredLanguage = selectedItem.Text;
            ConfigManager.Save();
        }

        private void buttonItemPatcher_Click(object sender, EventArgs e)
        {
            foreach (Form form in Application.OpenForms)
            {
                if (form is FrmPatcher && !form.IsDisposed)
                {
                    form.Show();
                    form.BringToFront();
                    return;
                }
            }
            FrmPatcher patcher = new FrmPatcher();
            var config = WcR2Config.Default;
            var defaultEnc = config?.WzEncoding?.Value ?? 0;
            if (defaultEnc != 0)
            {
                patcher.PatcherNoticeEncoding = Encoding.GetEncoding(defaultEnc);
            }
            patcher.Owner = this;
            patcher.Show();
        }
        #endregion

        #region soundPlayer相关事件
        private void preLoadSound(Wz_Sound sound, string soundName)
        {
            byte[] data = sound.ExtractSound();
            if (data == null || data.Length <= 0)
            {
                return;
            }
            soundPlayer.PreLoad(data);
            labelItemSoundTitle.Text = soundName;

            switch (sound.SoundType)
            {
                case Wz_SoundType.Mp3: soundName += ".mp3"; break;
                case Wz_SoundType.Pcm: soundName += ".wav"; break;
                case Wz_SoundType.Ogg: soundName += ".ogg"; break;
            }
            soundPlayer.PlayingSoundName = soundName;
            labelItemSoundTitle.Tooltip = soundName;
        }

        private void sliderItemSoundTime_ValueChanged(object sender, EventArgs e)
        {
            if (!timerChangeValue)
                soundPlayer.SoundPosition = sliderItemSoundTime.Value;
        }

        private void sliderItemSoundVol_ValueChanged(object sender, EventArgs e)
        {
            soundPlayer.Volume = sliderItemSoundVol.Value;
        }

        private void buttonItemLoadSound_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                List<string> supportExt = new List<string>();
                supportExt.Add("오디오 파일 (*.mp3;*.ogg;*.wav)|*.mp3;*.ogg;*.wav");
                foreach (string ext in this.soundPlayer.GetPluginSupportedExt())
                {
                    supportExt.Add(ext);
                }
                supportExt.Add("모든 파일 (*.*)|*.*");

                dlg.Title = "오디오 파일 열기";
                dlg.Filter = string.Join("|", supportExt.ToArray());
                dlg.Multiselect = false;

                if (DialogResult.OK == dlg.ShowDialog())
                {
                    loadCostumSoundFile(dlg.FileName);
                }
            }
        }

        private void buttonItemSoundPlay_Click(object sender, EventArgs e)
        {
            if (soundPlayer.State == PlayState.Playing)
            {
                soundPlayer.Pause();
                buttonItemSoundPlay.Image = WzComparerR2.Properties.Resources.Play;
                //buttonItemSoundPlay.Text = " Play";
            }
            else if (soundPlayer.State == PlayState.Paused)
            {
                soundPlayer.Resume();
                //buttonItemSoundPlay.Text = "Pause";
                buttonItemSoundPlay.Image = WzComparerR2.Properties.Resources.Pause;
            }
            else
            {
                soundPlayer.Play();
                //buttonItemSoundPlay.Text = "Pause";
                buttonItemSoundPlay.Image = WzComparerR2.Properties.Resources.Pause;
            }
        }

        private void buttonItemSoundStop_Click(object sender, EventArgs e)
        {
            soundPlayer.Stop();
            //buttonItemSoundPlay.Text = " Play";
            buttonItemSoundPlay.Image = WzComparerR2.Properties.Resources.Play;
        }

        private void buttonItemSoundSave_Click(object sender, EventArgs e)
        {
            byte[] data = soundPlayer.Data;
            if (data == null)
                return;

            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.AddExtension = true;
                dlg.Title = "저장할 폴더 선택";
                dlg.Filter = "모든 파일 (*.*)|*.*";
                dlg.AddExtension = false;
                dlg.FileName = soundPlayer.PlayingSoundName;
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    FileStream fs = null;
                    try
                    {
                        fs = new FileStream(dlg.FileName, FileMode.Create);
                        fs.Write(data, 0, data.Length);

                        MessageBoxEx.Show("저장 성공");
                    }
                    catch (Exception ex)
                    {
                        MessageBoxEx.Show("저장 실패\r\n\r\n" + ex.ToString(), "오류");
                    }
                    finally
                    {
                        if (fs != null)
                        {
                            fs.Close();
                        }
                    }
                }
            }
        }

        private void checkBoxItemSoundLoop_CheckedChanged(object sender, CheckBoxChangeEventArgs e)
        {
            soundPlayer.Loop = checkBoxItemSoundLoop.Checked;
        }

        private void soundTimer_Elapsed(object sender, System.Timers.ElapsedEventArgs e)
        {
            TimeSpan currentTime = TimeSpan.FromSeconds(soundPlayer.SoundPosition);
            TimeSpan totalTime = TimeSpan.FromSeconds(soundPlayer.SoundLength);
            labelItemSoundTime.Text = string.Format("{0:d2}:{1:d2}:{2:d2}.{3:d3} / {4:d2}:{5:d2}:{6:d2}.{7:d3}",
                currentTime.Hours, currentTime.Minutes, currentTime.Seconds, currentTime.Milliseconds,
                totalTime.Hours, totalTime.Minutes, totalTime.Seconds, totalTime.Milliseconds);
            timerChangeValue = true;
            sliderItemSoundTime.Maximum = (int)totalTime.TotalSeconds;
            sliderItemSoundTime.Value = (int)currentTime.TotalSeconds;
            timerChangeValue = false;
        }

        private void ribbonBar3_DragEnter(object sender, DragEventArgs e)
        {
            string[] types = e.Data.GetFormats();
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Move;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void ribbonBar3_DragDrop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                loadCostumSoundFile(files[0]);
            }
        }

        private void loadCostumSoundFile(string fileName)
        {
            CustomSoundFile soundFile = new CustomSoundFile(fileName, 0, (int)(new FileInfo(fileName).Length));
            soundPlayer.PreLoad(soundFile);
            soundPlayer.PlayingSoundName = Path.GetFileName(fileName);
            labelItemSoundTitle.Text = "(외부파일) " + soundPlayer.PlayingSoundName;
            labelItemSoundTitle.Tooltip = fileName;
        }
        #endregion

        #region contextMenuStrip2
        private void tsmi2SaveAs_Click(object sender, EventArgs e)
        {
            object item = advTree3.SelectedNode?.AsWzNode()?.Value;

            if (item == null)
                return;

            if (item is string str)
            {
                SaveFileDialog dlg = new SaveFileDialog();
                dlg.FileName = advTree3.SelectedNode.Text;
                if (!dlg.FileName.Contains("."))
                {
                    dlg.FileName += ".txt";
                }
                dlg.Filter = "모든 파일 (*.*)|*.*";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        File.WriteAllText(dlg.FileName, str);
                        this.labelItemStatus.Text = "문서 저장 완료";
                    }
                    catch (Exception ex)
                    {
                        MessageBoxEx.Show("문서 저장 실패\r\n" + ex.ToString(), "오류");
                    }
                }
            }
            else if (item is IMapleStoryBlob blob)
            {
                SaveFileDialog dlg = new SaveFileDialog();
                dlg.FileName = advTree3.SelectedNode.Text;
                if (!dlg.FileName.Contains(".") && blob is Wz_Sound wzSound)
                {
                    switch (wzSound.SoundType)
                    {
                        case Wz_SoundType.Mp3: dlg.FileName += ".mp3"; break;
                        case Wz_SoundType.Pcm: dlg.FileName += ".pcm"; break;
                        case Wz_SoundType.Ogg: dlg.FileName += ".ogg"; break;
                    }
                }
                dlg.Filter = "모든 파일 (*.*)|*.*";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        byte[] data = new byte[blob.Length];
                        blob.CopyTo(data, 0);
                        using (var f = File.Create(dlg.FileName))
                        {
                            f.Write(data, 0, data.Length);
                            f.Flush();
                        }
                        this.labelItemStatus.Text = "파일 저장 완료";
                    }
                    catch (Exception ex)
                    {
                        MessageBoxEx.Show("파일 저장 실패\r\n" + ex.ToString(), "오류");
                    }
                }
            }
            else if (item is Wz_Png png)
            {
                SaveFileDialog dlg = new SaveFileDialog();
                dlg.Title = "원본 데이터 저장";
                dlg.FileName = advTree3.SelectedNode.Text + ".bin";
                dlg.Filter = "모든 파일 (*.*)|*.*";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        using (var dataReader = png.UnsafeOpenRead())
                        using (var outputFile = dlg.OpenFile())
                        {
                            dataReader.CopyTo(outputFile);
                        }
                        this.labelItemStatus.Text = "파일 저장 완료";
                    }
                    catch (Exception ex)
                    {
                        MessageBoxEx.Show("파일 저장 실패\r\n" + ex.ToString(), "오류");
                    }
                }
            }
        }

        private void tsmi2HandleUol_Click(object sender, EventArgs e)
        {
            Wz_Uol uol = advTree3.SelectedNode?.AsWzNode()?.Value as Wz_Uol;
            if (uol == null)
            {
                labelItemStatus.Text = "Uol 노드가 선택되어 있지 않습니다.";
                return;
            }

            Node uolNode = handleUol(advTree3.SelectedNode, uol.Uol);
            if (uolNode == null)
            {
                labelItemStatus.Text = "Uol 대상 노드를 찾을 수 없습니다.";
                return;
            }
            else
            {
                advTree3.SelectedNode = uolNode;
            }
        }

        private void tsmi2ExpandAll_Click(object sender, EventArgs e)
        {
            if (advTree3.SelectedNode == null)
                return;
            advTree3.BeginUpdate();
            advTree3.SelectedNode.ExpandAll();
            advTree3.SelectedNode.Expand();
            advTree3.EndUpdate();
        }

        private void tsmi2CollapseAll_Click(object sender, EventArgs e)
        {
            if (advTree3.SelectedNode == null)
                return;
            advTree3.BeginUpdate();
            advTree3.SelectedNode.Collapse();
            advTree3.SelectedNode.CollapseAll();
            advTree3.EndUpdate();
        }

        private void tsmi2ExpandLevel_Click(object sender, EventArgs e)
        {
            if (advTree3.SelectedNode == null)
                return;

            advTree3.BeginUpdate();
            foreach (Node node in getEqualLevelNode(advTree3.SelectedNode))
            {
                node.Expand();
            }
            advTree3.EndUpdate();
        }

        private void tsmi2CollapseLevel_Click(object sender, EventArgs e)
        {
            if (advTree3.SelectedNode == null)
                return;

            advTree3.BeginUpdate();
            foreach (Node node in getEqualLevelNode(advTree3.SelectedNode))
            {
                node.Collapse();
            }
            advTree3.EndUpdate();
        }

        private IEnumerable<Node> getEqualLevelNode(Node currentNode)
        {
            if (currentNode == null)
                yield break;
            int level = currentNode.Level;
            Node parent = currentNode;
            while (parent != null && parent.Parent != null)
            {
                parent = parent.Parent;
            }
            Queue<Node> nodeList = new Queue<Node>();
            nodeList.Enqueue(parent);
            for (int i = 0; i < level; i++)
            {
                int count = nodeList.Count;
                for (int j = 0; j < count; j++)
                {
                    Node node = nodeList.Dequeue();
                    foreach (Node child in node.Nodes)
                        nodeList.Enqueue(child);
                }
            }

            while (nodeList.Count > 0)
            {
                yield return nodeList.Dequeue();
            }
        }

        private void tsmi2ExpandType_Click(object sender, EventArgs e)
        {
            if (advTree3.SelectedNode == null)
                return;

            advTree3.BeginUpdate();
            foreach (Node node in getEqualTypeNode(advTree3.SelectedNode))
            {
                node.Expand();
            }
            advTree3.EndUpdate();
        }

        private void tsmi2CollapseType_Click(object sender, EventArgs e)
        {
            if (advTree3.SelectedNode == null)
                return;

            advTree3.BeginUpdate();
            foreach (Node node in getEqualTypeNode(advTree3.SelectedNode))
            {
                node.Collapse();
            }
            advTree3.EndUpdate();
        }

        private IEnumerable<Node> getEqualTypeNode(Node currentNode)
        {
            if (currentNode == null)
                yield break;
            Type type = currentNode.AsWzNode()?.Value?.GetType();
            Node parent = currentNode;
            while (parent != null && parent.Parent != null)
            {
                parent = parent.Parent;
            }
            Queue<Node> nodeList = new Queue<Node>();
            nodeList.Enqueue(parent);
            while (nodeList.Count > 0)
            {
                int count = nodeList.Count;
                for (int i = 0; i < count; i++)
                {
                    Node node = nodeList.Dequeue();
                    if (node.AsWzNode()?.Value?.GetType() == type)
                    {
                        yield return node;
                    }
                    foreach (Node child in node.Nodes)
                        nodeList.Enqueue(child);
                }
            }
        }

        private void tsmi2Prev_Click(object sender, EventArgs e)
        {
            if (historyNodeList.PrevCount > 0)
            {
                historySelecting = true;
                advTree3.SelectedNode = historyNodeList.MovePrev();
            }
        }

        private void tsmi2Next_Click(object sender, EventArgs e)
        {
            if (historyNodeList.NextCount > 0)
            {
                historySelecting = true;
                advTree3.SelectedNode = historyNodeList.MoveNext();
            }
        }

        private void tsmi2CopyFullPath_Click(object sender, EventArgs e)
        {
            var selectedWzNode = advTree3.SelectedNode.AsWzNode();
            if (selectedWzNode != null)
            {
                string fullPath = selectedWzNode.FullPathToFile.Replace('\\', '/');
                Clipboard.SetText(fullPath);
                ToastNotification.Show(this, "현재 선택한 노드의 전체 경로를 복사했습니다.", 1000, eToastPosition.TopCenter);
            }
        }

        private void contextMenuStrip2_Opening(object sender, CancelEventArgs e)
        {
            var node = advTree3.SelectedNode.AsWzNode();
            tsmi2SaveAs.Visible = false;
            tsmi2HandleUol.Visible = false;
            if (node != null)
            {
                if (node.Value is Wz_Sound || node.Value is Wz_Png || node.Value is string || node.Value is Wz_RawData || node.Value is Wz_Video)
                {
                    tsmi2SaveAs.Visible = true;
                    tsmi2SaveAs.Enabled = true;
                }
                else if (node.Value is Wz_Uol)
                {
                    tsmi2HandleUol.Visible = true;
                }
                else
                {
                    tsmi2SaveAs.Visible = true;
                    tsmi2SaveAs.Enabled = false;
                }
            }
        }
        #endregion

        #region charaSim相关
        private void buttonItemQuickView_Click(object sender, EventArgs e)
        {
            quickView();
        }

        private void advTree1_AfterNodeSelect_2(object sender, AdvTreeNodeEventArgs e)
        {
            lastSelectedTree = advTree1;
            if (buttonItemAutoQuickView.Checked)
            {
                quickView(advTree1.SelectedNode);
            }
        }

        private void advTree2_AfterNodeSelect_2(object sender, AdvTreeNodeEventArgs e)
        {
            lastSelectedTree = advTree2;
            if (buttonItemAutoQuickView.Checked)
            {
                quickView(advTree2.SelectedNode);
            }
        }

        private void quickView()
        {
            if (lastSelectedTree != null)
            {
                quickView(lastSelectedTree.SelectedNode);
            }
        }

        private void quickView(Node node)
        {
            Wz_Node selectedNode = node.AsWzNode();
            if (selectedNode == null)
            {
                return;
            }

            Wz_Image image;

            Wz_File wzf = selectedNode.GetNodeWzFile();
            if (wzf == null)
            {
                labelItemStatus.Text = "Wz 파일의 노드를 불러올 수 없습니다.";
                return;
            }

            if (!this.stringLinker.HasValues)
            {
                UpdateStringLinker(null, null);
            }

            object obj = null;
            switch (wzf.Type)
            {
                case Wz_Type.Character:
                    if ((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract())
                        return;
                    CharaSimLoader.LoadSetItemsIfEmpty();
                    CharaSimLoader.LoadAstraSubWeaponsIfEmpty();
                    CharaSimLoader.LoadDestinyWeaponsIfEmpty();
                    CharaSimLoader.LoadExclusiveEquipsIfEmpty();
                    CharaSimLoader.LoadCommoditiesIfEmpty();
                    if (selectedNode.FullPathToFile.Contains("Familiar"))
                    {
                        var familiar = Familiar.CreateFromNode(image.Node, PluginManager.FindWz);
                        obj = familiar;
                    }
                    else
                    {
                        var gear = Gear.CreateFromNode(image.Node, PluginManager.FindWz);
                        obj = gear;
                    }
                        break;
                case Wz_Type.Item:
                    CharaSimLoader.LoadCommoditiesIfEmpty();
                    Wz_Node itemNode = selectedNode;
                    if (Regex.IsMatch(itemNode.FullPathToFile, @"^Item\\(Cash|Consume|Etc|Install|Cash)\\\d{4,6}.img\\\d+$") || Regex.IsMatch(itemNode.FullPathToFile, @"^Item\\Special\\0910.img\\\d+$"))
                    {
                        var item = Item.CreateFromNode(itemNode, PluginManager.FindWz);
                        obj = item;
                    }
                    else if (Regex.IsMatch(itemNode.FullPathToFile, @"^Item\\Pet\\\d{7}.img"))
                    {
                        if (CharaSimLoader.LoadedSetItems.Count == 0) //宠物 预读套装
                        {
                            CharaSimLoader.LoadSetItemsIfEmpty();
                        }
                        if ((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract())
                            return;
                        var item = Item.CreateFromNode(image.Node, PluginManager.FindWz);
                        obj = item;
                    }

                    break;
                case Wz_Type.Skill:
                    Wz_Node skillNode = selectedNode;
                    //模式路径分析
                    if (Regex.IsMatch(skillNode.FullPathToFile, @"^Skill\d*\\Recipe_\d+.img\\\d+$"))
                    {
                        Recipe recipe = Recipe.CreateFromNode(skillNode);
                        obj = recipe;
                    }
                    else if (Regex.IsMatch(skillNode.FullPathToFile, @"^Skill\d*\\\d+.img\\skill\\\d+$"))
                    {
                        Skill skill = Skill.CreateFromNode(skillNode, PluginManager.FindWz);
                        obj = skill;
                    }
                    break;

                case Wz_Type.Map:
                    if ((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract())
                        return;
                    var map = Map.CreateFromNode(image.Node, PluginManager.FindWz);
                    obj = map;
                    break;

                case Wz_Type.Mob:
                    if ((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract())
                        return;
                    var mob = Mob.CreateFromNode(image.Node, PluginManager.FindWz);
                    obj = mob;
                    break;

                case Wz_Type.Morph:
                    if ((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract())
                        return;
                    var morph = Morph.CreateFromNode(image.Node, PluginManager.FindWz);
                    obj = morph;
                    break;

                case Wz_Type.Npc:
                    if ((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract())
                        return;
                    var npc = Npc.CreateFromNode(image.Node, PluginManager.FindWz, getSpineDefaultFunc: this.pictureBoxEx1.GetSpineDefault);
                    obj = npc;
                    break;

                case Wz_Type.Quest:
                    Quest quest = null;
                    if (!((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract()))
                        quest = Quest.CreateFromNode(image.Node, PluginManager.FindWz);
                    else if (quest == null)
                    {
                        Wz_Node questInfoNode = selectedNode;
                        var m = Regex.Match(questInfoNode.FullPathToFile, @"^Quest\\QuestInfo.img\\(\d+)$");
                        int questID = 0;
                        if (m.Success && Int32.TryParse(m.Result("$1"), out questID))
                        {
                            quest = Quest.CreateFromNode(questInfoNode, PluginManager.FindWz, fromInfoNode: questID);
                        }
                    }
                    obj = quest;
                    break;

                case Wz_Type.Reactor:
                    if ((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract())
                        return;
                    var reactor = Reactor.CreateFromNode(image.Node, PluginManager.FindWz);
                    obj = reactor;
                    break;

                case Wz_Type.Etc:
                    CharaSimLoader.LoadSetItemsIfEmpty();
                    Wz_Node setItemNode = selectedNode;
                    if (Regex.IsMatch(setItemNode.FullPathToFile, @"^Etc\\SetItemInfo.img\\-?\d+$"))
                    {
                        SetItem setItem;
                        if (!CharaSimLoader.LoadedSetItems.TryGetValue(Convert.ToInt32(selectedNode.Text), out setItem))
                            return;
                        obj = setItem;
                    }
                    else if (Regex.IsMatch(selectedNode.FullPathToFile, @"^Etc\\Achievement\\AchievementData\\(\d+).img$"))
                    {
                        if ((image = selectedNode.GetValue<Wz_Image>()) == null || !image.TryExtract())
                            return;
                        Achievement achievement = Achievement.CreateFromNode(image.Node, PluginManager.FindWz);
                        obj = achievement;
                    }
                    break;
            }

            if (obj != null)
            {
                bool alreadySetTexts = false;
                int node_id = -1;
                string fileName = null;
                string altAutoDesc = null;
                StringResult sr = new StringResult();
                Dictionary<int, StringResult> sr_dict = null;
                StringResult waSr = new StringResult();
                StringBuilder npcQuoteSb = new StringBuilder();

                // dispose bitmaps no longer in use
                if (tooltipQuickView.TargetItem is IDisposable disposable)
                {
                    disposable.Dispose();
                }
                switch (obj)
                {
                    case Familiar familiar:
                        sr_dict = stringLinker.StringMob;
                        node_id = familiar.FamiliarID;
                        fileName = "familiar_" + node_id + ".png";
                        break;

                    case Gear gear:
                        sr_dict = stringLinker.StringEqp;
                        node_id = gear.ItemID;
                        fileName = node_id + ".png";
                        break;

                    case Item item:
                        sr_dict = stringLinker.StringItem;
                        node_id = item.ItemID;
                        fileName = node_id + ".png";
                        break;

                    case Recipe recipe:
                        sr_dict = stringLinker.StringSkill;
                        node_id = recipe.RecipeID;
                        fileName = "recipe_" + node_id + ".png";
                        break;

                    case Skill skill:
                        switch (this.skillDefaultLevel)
                        {
                            case DefaultLevel.Level0: skill.Level = 0; break;
                            case DefaultLevel.Level1: skill.Level = 1; break;
                            case DefaultLevel.LevelMax: skill.Level = skill.MaxLevel; break;
                            case DefaultLevel.LevelMaxWithCO: skill.Level = skill.MaxLevel + 2; break;
                        }

                        sr_dict = stringLinker.StringSkill;
                        node_id = skill.SkillID;
                        fileName = "skill_" + node_id + ".png";
                        break;

                    case Map map:
                        sr_dict = stringLinker.StringMap;
                        node_id = map.MapID;
                        fileName = node_id + ".png";
                        break;

                    case Mob mob:
                        if (CharaSimConfig.Default.Misc.EnableWorldArchive)
                        {
                            if (stringLinker == null || !stringLinker.StringWorldArchiveMob.TryGetValue(mob.ID, out waSr))
                            {
                                waSr = new StringResult();
                            }
                        }

                        sr_dict = stringLinker.StringMob;
                        node_id = mob.ID;
                        fileName = node_id + ".png";
                        break;

                    case Morph morph:
                        node_id = morph.ID;
                        fileName = "morph_" + node_id + ".png";
                        break;

                    case Npc npc:
                        if (CharaSimConfig.Default.Misc.EnableWorldArchive)
                        {
                            if (stringLinker == null || !stringLinker.StringWorldArchiveNpc.TryGetValue(npc.ID, out waSr))
                            {
                                waSr = new StringResult();
                            }
                            if (CharaSimConfig.Default.Npc.ShowNpcQuotes)
                            {
                                NpcQuote quote = NpcQuote.CreateFromNode(npc.ID, stringLinker);
                                if (quote != null)
                                {
                                    foreach (var kvp in quote.NQuote)
                                        npcQuoteSb.AppendLine($"n{kvp.Key}: {kvp.Value}");
                                    foreach (var kvp in quote.FQuote)
                                        npcQuoteSb.AppendLine($"f{kvp.Key}: {kvp.Value}");
                                    foreach (var kvp in quote.WQuote)
                                        npcQuoteSb.AppendLine($"w{kvp.Key}: {kvp.Value}");
                                    foreach (var kvp in quote.DQuote)
                                        npcQuoteSb.AppendLine($"d{kvp.Key}: {kvp.Value}");
                                    foreach (var kvp in quote.SpecialQuote)
                                        npcQuoteSb.AppendLine($"s{kvp.Key}: {kvp.Value}");
                                }
                            }
                        }

                        sr_dict = stringLinker.StringNpc;
                        node_id = npc.ID;
                        fileName = node_id + ".png";
                        break;

                    case Quest quest:
                        quest.State = tooltipQuickView.QuestRender.DefaultState;

                        tooltipQuickView.NodeName = quest.Name;
                        tooltipQuickView.Desc = string.Join("\r\n", quest.Desc.Where(t => !string.IsNullOrEmpty(t)));
                        if (quest.Desc.Count() == 3)
                        {
                            tooltipQuickView.QuestAvailable = quest.Desc[0];
                            tooltipQuickView.QuestProgress = quest.Desc[1];
                            tooltipQuickView.QuestComplete = quest.Desc[2];
                        }
                        else
                        {
                            tooltipQuickView.QuestAvailable = "";
                            tooltipQuickView.QuestProgress = "";
                            tooltipQuickView.QuestComplete = "";
                        }
                        tooltipQuickView.Pdesc = quest.DemandBase;
                        tooltipQuickView.Hdesc = quest.DemandSummary;
                        tooltipQuickView.AutoDesc = quest.PlaceSummary;
                        tooltipQuickView.DescLeftAlign = quest.Summary;
                        alreadySetTexts = true;

                        node_id = quest.ID;
                        fileName = node_id + ".png";
                        break;

                    case SetItem setItem:
                        sr_dict = stringLinker.StringSetItem;
                        node_id = setItem.SetItemID;
                        fileName = node_id + ".png";
                        break;

                    case Achievement achievement:
                        sr_dict = stringLinker.StringAchievement;
                        node_id = achievement.ID;
                        fileName = node_id + ".png";
                        altAutoDesc = string.Join("\r\n", achievement.Missions);
                        break;
                }
                if (stringLinker == null || !(sr_dict?.TryGetValue(node_id, out sr) ?? false))
                {
                    sr = new StringResult();
                    sr.Name = "(null)";
                }

                tooltipQuickView.TargetItem = obj;
                tooltipQuickView.ImageFileName = fileName;
                tooltipQuickView.NodeID = node_id;
                if (!alreadySetTexts)
                {
                    tooltipQuickView.NodeName = sr.Name;
                    tooltipQuickView.Desc = sr.Desc;
                    tooltipQuickView.Pdesc = sr.Pdesc ?? waSr.Desc;
                    tooltipQuickView.AutoDesc = altAutoDesc ?? sr.AutoDesc ?? npcQuoteSb.ToString();
                    tooltipQuickView.Hdesc = sr["h"];
                    tooltipQuickView.DescLeftAlign = sr["desc_leftalign"];
                }

                tooltipQuickView.Refresh();
                tooltipQuickView.HideOnHover = false;
                tooltipQuickView.Show();
            }
        }

        private void comboBoxItemLanguage_SelectedIndexChanged(object sender, EventArgs e)
        {
            DevComponents.Editors.ComboItem item = comboBoxItemLanguage.SelectedItem as DevComponents.Editors.ComboItem;

            if (item != null)
            {
                GearGraphics.SetFontFamily("돋움");
                ConfigManager.Reload();
                CharaSimConfig.Default.SelectedFontIndex = comboBoxItemLanguage.SelectedIndex;
                ConfigManager.Save();
            }
        }

        private void buttonItemClearSetItems_Click(object sender, EventArgs e)
        {
            int count = CharaSimLoader.LoadedSetItems.Count;
            CharaSimLoader.LoadedSetItems.Clear();
            CharaSimLoader.LoadedAstraSubWeapons.Clear();
            labelItemStatus.Text = "세트 아이템 " + count + "개 정리 완료";
        }

        private void buttonItemClearExclusiveEquips_Click(object sender, EventArgs e)
        {
            int count = CharaSimLoader.LoadedExclusiveEquips.Count;
            CharaSimLoader.LoadedExclusiveEquips.Clear();
            labelItemStatus.Text = "중복 착용 불가 아이템 " + count + "개 정리 완료";
        }

        private void buttonItemClearCommodities_Click(object sender, EventArgs e)
        {
            int count = CharaSimLoader.LoadedCommoditiesBySN.Count;
            CharaSimLoader.LoadedCommoditiesBySN.Clear();
            CharaSimLoader.LoadedCommoditiesByItemId.Clear();
            foreach (var dict in CharaSimLoader.LoadedCommodityPricesByItemId)
            {
                dict.Clear();
            }
            labelItemStatus.Text = "캐시 아이템 " + count + "개 정리 완료";
        }

        private void buttonItemCharItem_CheckedChanged(object sender, EventArgs e)
        {
            if (buttonItemCharItem.Checked)
                this.charaSimCtrl.UIItem.Refresh();
            this.charaSimCtrl.UIItem.Visible = buttonItemCharItem.Checked;
        }

        private void btnWorldArchiveBrowser_Click(object sender, EventArgs e)
        {
            if (PluginManager.FindWz(Wz_Type.Base) == null)
            {
                ToastNotification.Show(this, $"오류: Base.wz를 먼저 열어주세요.", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }
            if (openedWz.Count > 1)
            {
                ToastNotification.Show(this, $"오류: Base.wz가 둘 이상 열려 있습니다.", null, 4000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }
            Wz_Node etcWaNode = PluginManager.FindWz(Wz_Type.Etc)?.FindNodeByPath("worldArchive.img");
            Wz_Node waUiNode = PluginManager.FindWz(Wz_Type.UI)?.FindNodeByPath("UIworldArchive.img");
            if (etcWaNode == null || waUiNode == null)
            {
                ToastNotification.Show(this, $"오류: 클라이언트에서 월드 아카이브 정보를 찾을 수 없습니다.", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }
            foreach (Form form in Application.OpenForms)
            {
                if (form is FrmWorldArchiveBrowser && !form.IsDisposed)
                {
                    form.Show();
                    form.BringToFront();
                    return;
                }
            }
            FrmWorldArchiveBrowser frmWorldArchiveBrowser = new FrmWorldArchiveBrowser(this);
            frmWorldArchiveBrowser.SetStringLinker(this.stringLinker);
            frmWorldArchiveBrowser.SetWzNodes(etcWaNode, waUiNode, PluginManager.FindWz(Wz_Type.Mob), PluginManager.FindWz(Wz_Type.Npc));
            frmWorldArchiveBrowser.ResetState();
            frmWorldArchiveBrowser.Show();
        }

        public void RedirectToNode(Wz_Node node)
        {
            if (OnSelectedWzNode(node))
            {
                tooltipQuickView.BringToFront();
            }
        }

        private void buttonItemAddItem_Click(object sender, EventArgs e)
        {
            bool success;

            success = this.charaSimCtrl.UIItem.AddItem(this.tooltipQuickView.TargetItem as ItemBase);
            if (!success)
            {
                labelItemStatus.Text = "선택된 아이템이 없거나 더 이상 넣을 수 없습니다.";
            }
        }

        private void afrm_KeyDown(object sender, KeyEventArgs e)
        {
            AfrmTooltip frm = sender as AfrmTooltip;
            if (frm == null)
                return;

            bool doMove = true;
            Skill skill = frm.TargetItem as Skill;
            if (skill != null)
            {
                switch (e.KeyCode)
                {
                    case Keys.Oemplus:
                    case Keys.Add:
                        skill.Level += 1;
                        frm.Refresh();
                        return;

                    case Keys.OemMinus:
                    case Keys.Subtract:
                        skill.Level -= 1;
                        frm.Refresh();
                        return;

                    case Keys.PageDown:
                        if (!frm.SkillRender.ShowSkillValuesByJob)
                        {
                            skill.PerJobIndex += 1;
                            frm.Refresh();
                        }
                        break;

                    case Keys.PageUp:
                        if (!frm.SkillRender.ShowSkillValuesByJob)
                        {
                            skill.PerJobIndex -= 1;
                            frm.Refresh();
                        }
                        break;

                    case Keys.End:
                        frm.SkillRender.ShowSkillValuesByJob = !frm.SkillRender.ShowSkillValuesByJob;
                        frm.Refresh();
                        break;

                    case Keys.OemOpenBrackets:
                        skill.Level -= this.skillInterval;
                        frm.Refresh();
                        return;
                    case Keys.OemCloseBrackets:
                        skill.Level += this.skillInterval;
                        frm.Refresh();
                        return;

                    case Keys.Right:
                        if (!e.Control)
                        {
                            skill.ComparisonLevel += 1;
                            doMove = false;
                            frm.Refresh();
                            return;
                        }
                        break;
                    case Keys.Left:
                        if (!e.Control)
                        {
                            skill.ComparisonLevel -= 1;
                            doMove = false;
                            frm.Refresh();
                            return;
                        }
                        break;
                }
            }

            Quest quest = frm.TargetItem as Quest;
            if (quest != null && !frm.QuestRender.ShowAllStates)
            {
                switch (e.KeyCode)
                {
                    case Keys.Right:
                        if (!e.Control)
                        {
                            quest.State += 1;
                            doMove = false;
                            frm.Refresh();
                            return;
                        }
                        break;
                    case Keys.Oemplus:
                    case Keys.Add:
                        quest.State += 1;
                        frm.Refresh();
                        return;

                    case Keys.Left:
                        if (!e.Control)
                        {
                            quest.State -= 1;
                            doMove = false;
                            frm.Refresh();
                            return;
                        }
                        break;
                    case Keys.OemMinus:
                    case Keys.Subtract:
                        quest.State -= 1;
                        frm.Refresh();
                        return;
                }
            }


            Npc npc = frm.TargetItem as Npc;
            if (npc != null)
            {
                switch (e.KeyCode)
                {
                    case Keys.Oemplus:
                    case Keys.Add:
                        npc.IllustIndex += 1;
                        frm.Refresh();
                        return;

                    case Keys.OemMinus:
                    case Keys.Subtract:
                        npc.IllustIndex -= 1;
                        frm.Refresh();
                        return;
                }
            }

            switch (e.KeyCode)
            {
                case Keys.Escape:
                    frm.Hide();
                    return;
                case Keys.Up:
                    if (doMove) frm.Top -= 1;
                    return;
                case Keys.Down:
                    if (doMove) frm.Top += 1;
                    return;
                case Keys.Left:
                    if (doMove) frm.Left -= 1;
                    return;
                case Keys.Right:
                    if (doMove) frm.Left += 1;
                    return;
            }
        }

        private void afrm_VisibleChanged(object sender, EventArgs e)
        {
            if (sender is AfrmItem)
            {
                buttonItemCharItem.Checked = ((AfrmItem)sender).Visible;
            }
            else if (sender is AfrmStat)
            {
                buttonItemCharaStat.Checked = ((AfrmStat)sender).Visible;
            }
            else if (sender is AfrmEquip)
            {
                buttonItemCharaEquip.Checked = ((AfrmEquip)sender).Visible;
            }
        }

        private void buttonItemCharaStat_CheckedChanged(object sender, EventArgs e)
        {
            if (buttonItemCharaStat.Checked)
            {
                this.charaSimCtrl.UIStat.Refresh();
            }
            this.charaSimCtrl.UIStat.Visible = buttonItemCharaStat.Checked;
        }

        private void buttonItemCharaEquip_CheckedChanged(object sender, EventArgs e)
        {
            if (buttonItemCharaEquip.Checked)
            {
                this.charaSimCtrl.UIEquip.Refresh();
            }
            this.charaSimCtrl.UIEquip.Visible = buttonItemCharaEquip.Checked;
        }

        private void buttonItemQuickViewSetting_Click(object sender, EventArgs e)
        {
            using (FrmQuickViewSetting frm = new FrmQuickViewSetting())
            {
                frm.Load(CharaSimConfig.Default);

                if (frm.ShowDialog() == DialogResult.OK)
                {
                    ConfigManager.Reload();
                    frm.Save(CharaSimConfig.Default);
                    ConfigManager.Save();
                    UpdateCharaSimSettings();
                }
            }
        }
        #endregion

        #region 实现插件接口
        Office2007RibbonForm PluginContextProvider.MainForm
        {
            get { return this; }
        }

        DotNetBarManager PluginContextProvider.DotNetBarManager
        {
            get { return this.dotNetBarManager1; }
        }

        IList<Wz_Structure> PluginContextProvider.LoadedWz
        {
            get { return new System.Collections.ObjectModel.ReadOnlyCollection<Wz_Structure>(this.openedWz); }
        }

        Wz_Node PluginContextProvider.SelectedNode1
        {
            get { return advTree1.SelectedNode.AsWzNode(); }
        }

        Wz_Node PluginContextProvider.SelectedNode2
        {
            get { return advTree2.SelectedNode.AsWzNode(); }
        }

        Wz_Node PluginContextProvider.SelectedNode3
        {
            get { return advTree3.SelectedNode.AsWzNode(); }
        }

        bool PluginContextProvider.SelectNode(Wz_Node node)
        {
            if (node == null)
            {
                return false;
            }
            if (this.InvokeRequired)
            {
                return (bool)this.Invoke(new Func<Wz_Node, bool>(((PluginContextProvider)this).SelectNode), node);
            }
            return this.OnSelectedWzNode(node);
        }

        private EventHandler<WzNodeEventArgs> selectedNode1Changed;
        private EventHandler<WzNodeEventArgs> selectedNode2Changed;
        private EventHandler<WzNodeEventArgs> selectedNode3Changed;
        private EventHandler<WzStructureEventArgs> wzOpened;
        private EventHandler<WzStructureEventArgs> wzClosing;

        event EventHandler<WzNodeEventArgs> PluginContextProvider.SelectedNode1Changed
        {
            add { selectedNode1Changed += value; }
            remove { selectedNode1Changed -= value; }
        }

        event EventHandler<WzNodeEventArgs> PluginContextProvider.SelectedNode2Changed
        {
            add { selectedNode2Changed += value; }
            remove { selectedNode2Changed -= value; }
        }

        event EventHandler<WzNodeEventArgs> PluginContextProvider.SelectedNode3Changed
        {
            add { selectedNode3Changed += value; }
            remove { selectedNode3Changed -= value; }
        }

        event EventHandler<WzStructureEventArgs> PluginContextProvider.WzOpened
        {
            add { wzOpened += value; }
            remove { wzOpened -= value; }
        }

        event EventHandler<WzStructureEventArgs> PluginContextProvider.WzClosing
        {
            add { wzClosing += value; }
            remove { wzClosing -= value; }
        }

        StringLinker PluginContextProvider.DefaultStringLinker
        {
            get { return this.stringLinker; }
        }

        AlphaForm PluginContextProvider.DefaultTooltipWindow
        {
            get { return this.tooltipQuickView; }
        }

        eStyle PluginContextProvider.MainStyle
        {
            get { return this.styleManager1.ManagerStyle; }
        }

        private EventHandler mainStyleChanged;

        event EventHandler PluginContextProvider.MainStyleChanged
        {
            add { mainStyleChanged += value; }
            remove { mainStyleChanged -= value; }
        }

        private void RegisterPluginEvents()
        {
            advTree1.AfterNodeSelect += advTree1_AfterNodeSelect_Plugin;
            advTree2.AfterNodeSelect += advTree2_AfterNodeSelect_Plugin;
            advTree3.AfterNodeSelect += advTree3_AfterNodeSelect_Plugin;
        }

        private void advTree1_AfterNodeSelect_Plugin(object sender, AdvTreeNodeEventArgs e)
        {
            if (selectedNode1Changed != null)
            {
                var wzNode = ((PluginContextProvider)(this)).SelectedNode1;
                var args = new WzNodeEventArgs(wzNode);
                selectedNode1Changed(this, args);
            }
        }

        private void advTree2_AfterNodeSelect_Plugin(object sender, AdvTreeNodeEventArgs e)
        {
            if (selectedNode2Changed != null)
            {
                var wzNode = ((PluginContextProvider)(this)).SelectedNode2;
                var args = new WzNodeEventArgs(wzNode);
                selectedNode2Changed(this, args);
            }
        }

        private void advTree3_AfterNodeSelect_Plugin(object sender, AdvTreeNodeEventArgs e)
        {
            if (selectedNode3Changed != null)
            {
                var wzNode = ((PluginContextProvider)(this)).SelectedNode3;
                var args = new WzNodeEventArgs(wzNode);
                selectedNode3Changed(this, args);
            }
        }

        protected virtual void OnWzOpened(WzStructureEventArgs e)
        {
            if (wzOpened != null)
            {
                wzOpened(this, e);
            }
        }

        protected virtual void OnWzClosing(WzStructureEventArgs e)
        {
            if (wzClosing != null)
            {
                wzClosing(this, e);
            }
        }
        #endregion

        private void btnEasyCompare_Click(object sender, EventArgs e)
        {
            if (compareThread != null)
            {
                compareThread.Suspend();
                if (DialogResult.Yes == MessageBoxEx.Show("진행중인 비교 작업이 있습니다. 중단하시겠습니까?", "경고", MessageBoxButtons.YesNoCancel))
                {
                    compareThread.Resume();
                    compareThread.Abort();
                }
                else
                {
                    compareThread.Resume();
                }
                return;
            }

            if (openedWz.Count < 2)
            {
                MessageBoxEx.Show("비교할 두 개 이상의 Wz 파일을 선택하세요.", "오류");
                return;
            }

            var unityNew = openedWz[0].UnitySources.OfType<UnityLib.Wzjs.Wzjs_Structure>().FirstOrDefault();
            var unityOld = openedWz[1].UnitySources.OfType<UnityLib.Wzjs.Wzjs_Structure>().FirstOrDefault();

            if ((unityNew == null) != (unityOld == null))
            {
                MessageBoxEx.Show("WZ와 Unity 간 비교는 지원하지 않습니다.", "오류");
                return;
            }

            FolderBrowserDialog dlg = new FolderBrowserDialog();
            dlg.Description = "저장할 폴더를 선택하세요.";

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                Dictionary<string, bool> selectedNodes = new Dictionary<string, bool>();
                for (int i = 0; i < clbRootNode.Items.Count; i++)
                {
                    string item = clbRootNode.Items[i].ToString();
                    bool isChecked = clbRootNode.GetItemChecked(i);
                    selectedNodes[item] = isChecked;
                }
                string preferredLanguage = (this.comboBoxItemPrefLan.SelectedItem as DevComponents.Editors.ComboItem)?.Text;
                clbRootNode.Visible = false;
                compareThread = new Thread(() =>
                {
                    System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
                    EasyComparer comparer = new EasyComparer();
                    comparer.SelectedNodes = selectedNodes;
                    comparer.UnityTooltipLanguage = preferredLanguage;
                    comparer.PngComparison = (WzPngComparison)cmbComparePng.SelectedItem;
                    comparer.ResolvePngLink = chkResolvePngLink.Checked;
                    comparer.OutputPng = chkOutputPng.Checked;
                    comparer.OutputAddedImg = chkOutputAddedImg.Checked;
                    comparer.OutputRemovedImg = chkOutputRemovedImg.Checked;
                    if (chkOutputAll.Checked)
                    {
                        comparer.OutputGearTooltip = true;
                        comparer.OutputItemTooltip = true;
                        comparer.OutputMapTooltip = true;
                        comparer.OutputMobTooltip = true;
                        comparer.OutputNpcTooltip = true;
                        comparer.OutputQuestTooltip = true;
                        comparer.OutputAchvTooltip = true;
                        comparer.OutputSkillTooltip = true;
                    }
                    else
                    {
                        comparer.OutputGearTooltip = chkOutputGearTooltip.Checked;
                        comparer.OutputItemTooltip = chkOutputItemTooltip.Checked;
                        comparer.OutputMapTooltip = chkOutputMapTooltip.Checked;
                        comparer.OutputMobTooltip = chkOutputMobTooltip.Checked;
                        comparer.OutputNpcTooltip = chkOutputNpcTooltip.Checked;
                        comparer.OutputQuestTooltip = chkOutputQuestTooltip.Checked;
                        comparer.OutputAchvTooltip = chkOutputAchvTooltip.Checked;
                        comparer.OutputSkillTooltip = chkOutputSkillTooltip.Checked;
                    }
                    comparer.HashPngFileName = chkHashPngFileName.Checked;
                    comparer.StateInfoChanged += new EventHandler(comparer_StateInfoChanged);
                    comparer.StateDetailChanged += new EventHandler(comparer_StateDetailChanged);
                    comparer.ColorTable = new List<System.Drawing.Color>()
                    {
                        CustomCSSConfig.Default.BackgroundColor,
                        CustomCSSConfig.Default.NormalTextColor,
                        CustomCSSConfig.Default.ChangedBackgroundColor,
                        CustomCSSConfig.Default.AddedBackgroundColor,
                        CustomCSSConfig.Default.RemovedBackgroundColor,
                        CustomCSSConfig.Default.ChangedTextColor,
                        CustomCSSConfig.Default.AddedTextColor,
                        CustomCSSConfig.Default.RemovedTextColor,
                        CustomCSSConfig.Default.HyperlinkColor
                    };
                    try
                    {
                        if (unityNew != null)
                        {
                            while (true)
                            {
                                string txt = string.Format("Unity 파일 :\r\n\r\n  신버전: {0} (V{1})\r\n  구버전: {2} (V{3})\r\n\r\nYes를 누르시면 비교가 시작되고, No를 누르시면 신버전과 구버전을 뒤집을 수 있습니다.",
                                    unityNew.BundleDirectory,
                                    unityNew.ClientVersion,
                                    unityOld.BundleDirectory,
                                    unityOld.ClientVersion);
                                switch (MessageBoxEx.Show(txt, "Unity 비교", MessageBoxButtons.YesNoCancel))
                                {
                                    case DialogResult.Yes:
                                        comparer.EasyCompareWzFiles((Wz_File)unityNew.Node.Value, (Wz_File)unityOld.Node.Value, dlg.SelectedPath);
                                        return;

                                    case DialogResult.No:
                                        Wzjs_Structure tmp = unityNew;
                                        unityNew = unityOld;
                                        unityOld = tmp;
                                        break;

                                    case DialogResult.Cancel:
                                    default:
                                        return;
                                }
                            }
                        }

                        Wz_File fileNew = openedWz[0].wz_files[0];
                        Wz_File fileOld = openedWz[1].wz_files[0];

                        while (true)
                        {
                            string txt = string.Format("Wz 파일 :\r\n\r\n  신버전 : {0} (V{1})\r\n  구버전 : {2} (V{3})\r\n\r\nYes를 누르시면 비교가 시작되고, No를 누르시면 신버전과 구버전을 뒤집을 수 있습니다.",
                                fileNew.Header.FileName,
                                fileNew.GetMergedVersion(),
                                fileOld.Header.FileName,
                                fileOld.GetMergedVersion()
                                );
                            switch (MessageBoxEx.Show(txt, "Wz 비교", MessageBoxButtons.YesNoCancel))
                            {
                                case DialogResult.Yes:
                                    comparer.EasyCompareWzFiles(fileNew, fileOld, dlg.SelectedPath);
                                    return;

                                case DialogResult.No:
                                    Wz_File tmp = fileNew;
                                    fileNew = fileOld;
                                    fileOld = tmp;
                                    break;

                                case DialogResult.Cancel:
                                default:
                                    return;
                            }
                        }

                    }
                    catch (ThreadAbortException)
                    {
                        MessageBoxEx.Show(this, "비교가 중단되었습니다.", "오류");
                    }
                    catch (Exception ex)
                    {
                        MessageBoxEx.Show(this, "비교가 중단되었습니다." + ex.ToString(), "오류");
                    }
                    finally
                    {
                        sw.Stop();
                        compareThread = null;
                        labelXComp1.Text = (unityNew == null ? "Wz" : "Unity") + " 비교 완료: 소요 시간 " + sw.Elapsed.ToString();
                        labelXComp2.Text = "";
                    }
                });
                compareThread.Priority = ThreadPriority.Highest;
                compareThread.Start();
            }
        }

        private void chkOutputAll_CheckedChanged(object sender, EventArgs e)
        {
            bool enable = !this.chkOutputAll.Checked;
            this.chkOutputGearTooltip.Enabled = enable;
            this.chkOutputItemTooltip.Enabled = enable;
            this.chkOutputMapTooltip.Enabled = enable;
            this.chkOutputMobTooltip.Enabled = enable;
            this.chkOutputNpcTooltip.Enabled = enable;
            this.chkOutputQuestTooltip.Enabled = enable;
            this.chkOutputAchvTooltip.Enabled = enable;
            this.chkOutputSkillTooltip.Enabled = enable;
        }

        void comparer_StateDetailChanged(object sender, EventArgs e)
        {
            EasyComparer comp = sender as EasyComparer;
            if (comp != null)
            {
                labelXComp2.Text = comp.StateDetail;
            }
        }

        void comparer_StateInfoChanged(object sender, EventArgs e)
        {
            EasyComparer comp = sender as EasyComparer;
            if (comp != null)
            {
                labelXComp1.Text = comp.StateInfo;
            }
        }

        private void btnRootNode_Click(object sender, EventArgs e)
        {
            clbRootNode.Visible = !clbRootNode.Visible;
        }

        private void clbRootNode_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_updatingClbRootNode) return;

            if (e.Index == clbRootNode.Items.IndexOf("Base"))
            {
                if (e.NewValue == CheckState.Unchecked)
                    ToastNotification.Show(this, "Base.wz는 선택 해제할 수 없습니다.", null, 1000, eToastGlowColor.Red, eToastPosition.TopCenter);
                e.NewValue = CheckState.Checked;
            }

            if (e.Index == clbRootNode.Items.IndexOf("String"))
            {
                if (e.NewValue == CheckState.Unchecked)
                    ToastNotification.Show(this, "String.wz 선택 해제 시 툴팁이 출력되지 않습니다.", null, 1000, eToastGlowColor.Green, eToastPosition.TopCenter);
            }
        }

        private void buttonItemAbout_Click(object sender, EventArgs e)
        {
            new FrmAbout().ShowDialog();
        }

        private void btnExportSkill_Click(object sender, EventArgs e)
        {
            FolderBrowserDialog dlg = new FolderBrowserDialog();
            dlg.Description = "내보내고자 하는 폴더를 선택하세요.";
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                if (!this.stringLinker.HasValues)
                    UpdateStringLinker(null, null);

                DBConnection conn = new DBConnection(this.stringLinker);
                DataSet ds = conn.GenerateSkillTable();
                foreach (DataTable dt in ds.Tables)
                {
                    FileStream fs = new FileStream(Path.Combine(dlg.SelectedPath, dt.TableName + ".csv"), FileMode.Create);
                    StreamWriter sw = new StreamWriter(fs, Encoding.UTF8);
                    conn.OutputCsv(sw, dt);
                    sw.Close();
                    fs.Dispose();
                }
                MessageBoxEx.Show("내보내기 완료");
            }
        }

        private async void btnSkillTooltipExport_Click(object sender, EventArgs e)
        {
            if (PluginManager.FindWz(Wz_Type.Base) == null)
            {
                ToastNotification.Show(this, $"오류: Base.wz를 먼저 열어주세요.", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }
            if (openedWz.Count > 1)
            {
                ToastNotification.Show(this, $"오류: Base.wz가 둘 이상 열려 있습니다.", null, 4000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }
            using (FrmSkillTooltipExport frm = new FrmSkillTooltipExport())
            {
                frm.skillNode = PluginManager.FindWz(Wz_Type.Skill);
                if (frm.ShowDialog() == DialogResult.OK)
                {
                    var Setting = CharaSimConfig.Default;
                    List<int> selectedJob = frm.SelectedJobCodes;
                    string exportedFolder = frm.ExportFolderPath;
                    labelX2.Text = "내보내는 중";
                    System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
                    try
                    {
                        sw.Start();
                        btnSkillTooltipExport.Enabled = false;
                        await Task.Run(() =>
                        {
                            if (!this.stringLinker.HasValues)
                                UpdateStringLinker(null, null);

                            // Initialize VCore Dictionary
                            Dictionary<int, List<int>> FifthJobSkillToJobID = new Dictionary<int, List<int>>();
                            Wz_Node vCoreData = PluginManager.FindWz("Etc\\VcoreNew.img\\vSkill\\CoreData") ?? PluginManager.FindWz("Etc\\VCore.img\\CoreData");
                            if (vCoreData != null)
                            {
                                foreach (Wz_Node data in vCoreData.Nodes)
                                {
                                    Wz_Node connectSkill = data.FindNodeByPath("connectSkill").ResolveUol();
                                    Wz_Node jobIDValue = data.FindNodeByPath("job").ResolveUol();
                                    List<int> applicableJobID = new List<int>();
                                    foreach (Wz_Node jobID in jobIDValue.Nodes)
                                    {
                                        applicableJobID.Add(jobID.GetValueEx<int>(0));
                                    }
                                    if (connectSkill == null)
                                    {
                                        int skillIDValue = data.FindNodeByPath("spCoreOption\\effect\\skill_id").ResolveUol().GetValueEx<int>(0);
                                        if (!FifthJobSkillToJobID.ContainsKey(skillIDValue)) FifthJobSkillToJobID.Add(skillIDValue, [0]);
                                    }
                                    else
                                    {
                                        foreach (Wz_Node skillID in connectSkill.Nodes)
                                        {
                                            int skillIDValue = skillID.GetValueEx<int>(0);
                                            if (skillIDValue > 0 && !FifthJobSkillToJobID.ContainsKey(skillIDValue))
                                            {
                                                FifthJobSkillToJobID.Add(skillIDValue, applicableJobID);
                                            }
                                        }
                                    }
                                }
                            }
                            SkillTooltipRender2 tooltip = new SkillTooltipRender2();
                            tooltip.StringLinker = this.stringLinker;
                            tooltip.ShowObjectID = Setting.Skill.ShowID;
                            tooltip.ShowDelay = Setting.Skill.ShowDelay;
                            tooltip.IgnoreEvalError = Setting.Skill.IgnoreEvalError;
                            tooltip.LevelViewMode = (SkillLevelViewMode)Setting.Skill.SkillLevelViewMode;
                            tooltip.Enable22AniStyle = Setting.Misc.Enable22AniStyle;
                            foreach (var i in selectedJob)
                            {
                                var jobImg = PluginManager.FindWz($"Skill\\{i:D3}.img\\skill");
                                if (jobImg == null)
                                {
                                    continue;
                                }
                                foreach (var j in jobImg.Nodes)
                                {
                                    StringResult sr;
                                    string skillName;
                                    if (tooltip.StringLinker == null || !tooltip.StringLinker.StringSkill.TryGetValue(int.Parse(j.Text), out sr))
                                    {
                                        sr = new StringResultSkill();
                                        sr.Name = "(null)";
                                    }
                                    skillName = sr.Name;
                                    labelX2.Text = string.Format("내보내는 중: {0} - {1}", j.Text, skillName);
                                    Skill skill = Skill.CreateFromNode(j, PluginManager.FindWz);
                                    if (skill != null)
                                    {
                                        skill.Level = skill.MaxLevel;
                                        tooltip.Skill = skill;
                                    }
                                    else
                                    {
                                        continue;
                                    }
                                    Bitmap resultImage = tooltip.Render();
                                    string categoryPath = "";
                                    if (FifthJobSkillToJobID.ContainsKey(int.Parse(j.Text)))
                                    {
                                        categoryPath = ItemStringHelper.GetFifthJobName(int.Parse(j.Text), FifthJobSkillToJobID[int.Parse(j.Text)]);
                                    }
                                    else
                                    {
                                        categoryPath = ItemStringHelper.GetJobName(i) ?? "기타";
                                    }
                                    if (!Directory.Exists(Path.Combine(exportedFolder, categoryPath)))
                                    {
                                        Directory.CreateDirectory(Path.Combine(exportedFolder, categoryPath));
                                    }
                                    string imageName = Path.Combine(exportedFolder, categoryPath, "스킬_" + j.Text + "_" + RemoveInvalidFileNameChars(skillName) + ".png");
                                    if (File.Exists(imageName)) File.Delete(imageName);
                                    resultImage.Save(imageName, System.Drawing.Imaging.ImageFormat.Png);
                                    resultImage.Dispose();
                                }
                                if (FifthJobSkillToJobID.Count > 0)
                                {
                                    foreach (var kvp in FifthJobSkillToJobID)
                                    {
                                        if (kvp.Value.Contains(i))
                                        {
                                            var skillNode = PluginManager.FindWz($"Skill\\{kvp.Key / 10000}.img\\skill\\{kvp.Key}");
                                            if (skillNode == null)
                                            {
                                                continue;
                                            }
                                            StringResult sr;
                                            string skillName;
                                            if (tooltip.StringLinker == null || !tooltip.StringLinker.StringSkill.TryGetValue(int.Parse(skillNode.Text), out sr))
                                            {
                                                sr = new StringResultSkill();
                                                sr.Name = "(null)";
                                            }
                                            skillName = sr.Name;
                                            labelX2.Text = string.Format("내보내는 중: {0} - {1}", skillNode.Text, skillName);
                                            Skill skill = Skill.CreateFromNode(skillNode, PluginManager.FindWz);
                                            if (skill != null)
                                            {
                                                skill.Level = skill.MaxLevel;
                                                tooltip.Skill = skill;
                                            }
                                            else
                                            {
                                                continue;
                                            }
                                            Bitmap resultImage = tooltip.Render();
                                            string categoryPath = ItemStringHelper.GetFifthJobName(kvp.Key, kvp.Value) ?? "기타";
                                            if (!Directory.Exists(Path.Combine(exportedFolder, categoryPath)))
                                            {
                                                Directory.CreateDirectory(Path.Combine(exportedFolder, categoryPath));
                                            }
                                            string imageName = Path.Combine(exportedFolder, categoryPath, "스킬_" + skillNode.Text + "_" + RemoveInvalidFileNameChars(skillName) + ".png");
                                            if (File.Exists(imageName)) File.Delete(imageName);
                                            resultImage.Save(imageName, System.Drawing.Imaging.ImageFormat.Png);
                                            resultImage.Dispose();
                                        }
                                    }
                                }
                            }
                        });
                    }
                    catch (Exception ex)
                    {
                        MessageBoxEx.Show(ex.ToString(), "오류");
                    }
                    finally
                    {
                        sw.Stop();
                        btnSkillTooltipExport.Enabled = true;
                        labelX2.Text = "내보내기 완료. 소요 시간: " + sw.Elapsed.ToString();
                    }
                    labelItemStatus.Text = "내보내기 완료: " + exportedFolder;

                }
            }
        }

        private void btnCustomCSS_Click(object sender, EventArgs e)
        {
            ConfigManager.Reload();
            var Setting = CustomCSSConfig.Default;
            using (FrmCustomCSS frm = new FrmCustomCSS())
            {
                frm.LoadConfig(Setting);
                if (frm.ShowDialog() == DialogResult.OK)
                {
                    frm.SaveConfig(Setting);
                    ConfigManager.Save();
                }
            }
        }

        private void btnExportSkillOption_Click(object sender, EventArgs e)
        {
            FolderBrowserDialog dlg = new FolderBrowserDialog();
            dlg.Description = "내보내고자 하는 폴더를 선택하세요.";
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                if (!this.stringLinker.HasValues)
                    UpdateStringLinker(null, null);

                DBConnection conn = new DBConnection(this.stringLinker);
                conn.ExportSkillOption(dlg.SelectedPath);
                MessageBoxEx.Show("내보내기 완료");
            }
        }

        private void buttonItemAutoQuickView_Click(object sender, EventArgs e)
        {
            ConfigManager.Reload();
            CharaSimConfig.Default.AutoQuickView = buttonItemAutoQuickView.Checked;
            ConfigManager.Save();
        }

        private void panelExLeft_SizeChanged(object sender, EventArgs e)
        {
            if (this.WindowState != FormWindowState.Minimized)
            {
                if (panelExLeft.Tag is int)
                {
                    int oldHeight = (int)panelExLeft.Tag;
                    advTree1.Height = (int)(1.0 * advTree1.Height / oldHeight * panelExLeft.Height);
                }
                panelExLeft.Tag = panelExLeft.Height;
            }
        }

        private void buttonItem1_Click(object sender, EventArgs e)
        {
#if DEBUG
            var wz = PluginManager.FindWz(Wz_Type.Npc);
            foreach (var node1 in wz.Nodes)
            {
                if (node1.Text.Contains("_Canvas"))
                {
                    continue;
                }

                Wz_Image img = node1.GetValue<Wz_Image>();
                if (img != null && img.TryExtract())
                {
                    var c = img.Node?.FindNodeByPath("info")?.FindNodeByPath("component")?.FindNodeByPath("hair").GetValueEx<int>(0);
                    if (c > 99999)
                    {
                        Debug.WriteLine($"{img.Node.Text}, {c}");
                    }
                }
            }
#endif
        }

        private void labelItemStatus_TextChanged(object sender, EventArgs e)
        {
            ribbonBar2.RecalcLayout();
        }

        private void btnNodeBack_Click(object sender, EventArgs e)
        {

        }

        private void btnNodeForward_Click(object sender, EventArgs e)
        {

        }

        private void buttonItemUpdate_Click(object sender, EventArgs e)
        {
            var frm = new FrmUpdater();
            frm.LoadConfig(WcR2Config.Default);
            frm.ShowDialog();
        }

        private void btnItemOptions_Click(object sender, System.EventArgs e)
        {
            var frm = new FrmOptions();
            frm.Load(WcR2Config.Default);
            if (frm.ShowDialog() == DialogResult.OK)
            {
                ConfigManager.Reload();
                frm.Save(WcR2Config.Default);
                ConfigManager.Save();
                UpdateWzLoadingSettings();
            }
        }

        private void colorPickerPicBoxBgColor_SelectedColorChanged(object sender, EventArgs e)
        {
            this.pictureBoxEx1.BackColor = ((ColorPickerDropDown)sender).SelectedColor;
        }

        private async void MainForm_Shown(object sender, EventArgs e)
        {
            if (WcR2Config.Default.AutoDetectUpdate)
            {
                await this.AutomaticCheckUpdate();
            }
        }

        private static string RemoveInvalidFileNameChars(string fileName)
        {
            if (String.IsNullOrEmpty(fileName)) return "Unknown";
            string invalidChars = new string(System.IO.Path.GetInvalidFileNameChars());
            string regexPattern = $"[{Regex.Escape(invalidChars)}]";
            return Regex.Replace(fileName, regexPattern, "_");
        }
    }

    #region 内部用扩展方法
    internal static partial class Ext
    {
        public static Wz_Node AsWzNode(this Node node)
        {
            return (node?.Tag as WeakReference)?.Target as Wz_Node;
        }

        public static void ClearLayoutCellInfo(this AdvTree advTree)
        {
            var bindingPrivateField = BindingFlags.NonPublic | BindingFlags.Instance;
            {
                var field1 = advTree.GetType().GetField("Ֆ", bindingPrivateField);
                var obj1 = field1.GetValue(advTree);
                if (obj1 != null)
                {
                    var field2 = obj1.GetType().BaseType.GetField("ӹ", bindingPrivateField);
                    var obj2 = field2.GetValue(obj1);
                    if (obj2 != null)
                    {
                        var field3 = obj2.GetType().GetField("ܦ", bindingPrivateField);
                        var obj3 = field3.GetValue(obj2);
                        if (obj3 != null)
                        {
                            field3.SetValue(obj2, null);
                        }
                    }
                }
            }

            {
                var display = advTree.NodeDisplay as NodeTreeDisplay;
                if (display != null)
                {
                    var field4 = display.GetType().GetField("☼", bindingPrivateField);
                    var obj4 = field4.GetValue(display) as NodeCellRendererEventArgs;
                    if (obj4 != null)
                    {
                        obj4.Node = null;
                        obj4.Cell = null;
                    }
                }
            }
        }
    }
    #endregion
}
