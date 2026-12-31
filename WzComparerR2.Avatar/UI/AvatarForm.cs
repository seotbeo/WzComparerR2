using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevComponents.DotNetBar;
using DevComponents.Editors;
using DevComponents.DotNetBar.Controls;
using WzComparerR2.CharaSim;
using WzComparerR2.Common;
using WzComparerR2.WzLib;
using WzComparerR2.PluginBase;
using WzComparerR2.Config;
using WzComparerR2.Controls;
using WzComparerR2.AvatarCommon;
using System.IO;

#if NET6_0_OR_GREATER
using WzComparerR2.OpenAPI;
#endif

namespace WzComparerR2.Avatar.UI
{
    internal partial class AvatarForm : DevComponents.DotNetBar.OfficeForm
    {
        public AvatarForm()
        {
            InitializeComponent();
            this.avatar = new AvatarCanvas();
            this.animator = new Animator();
            // virtual comboboxes for item effects, not shown
            this.cmbEffectFrames = new DevComponents.DotNetBar.Controls.ComboBoxEx[AvatarCanvas.LayerSlotLength];
            this.cmbActionEffects = new DevComponents.DotNetBar.Controls.ComboBoxEx[AvatarCanvas.LayerSlotLength];
            for (int i = 0; i < AvatarCanvas.LayerSlotLength; i++)
            {
                var t1 = new DevComponents.DotNetBar.Controls.ComboBoxEx();
                t1.SelectedIndexChanged += new System.EventHandler(this.cmbEffectFrames_SelectedIndexChanged);
                cmbEffectFrames[i] = t1;

                var t2 = new DevComponents.DotNetBar.Controls.ComboBoxEx();
                t2.SelectedIndexChanged += new System.EventHandler(this.cmbActionEffect_SelectedIndexChanged);
                cmbActionEffects[i] = t2;
            }
            this.panelDockContainer2.Controls.Remove(this.chkHairShade); // disable chkHairShade
            this.chkShowWeaponEffect.Checked = true;
            this.chkShowWeaponJumpEffect.Checked = true;
            btnReset_Click(btnReset, EventArgs.Empty);
            FillWeaponIdx();
            FillEarSelection();

#if NET6_0_OR_GREATER
            // https://learn.microsoft.com/en-us/dotnet/core/compatibility/fx-core#controldefaultfont-changed-to-segoe-ui-9pt
            this.Font = new Font("굴림", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(129)));
            this.btnCharac.SubItems.Add(this.btnAPI);
#endif
        }

        public SuperTabControlPanel GetTabPanel()
        {
            this.TopLevel = false;
            this.Dock = DockStyle.Fill;
            this.FormBorderStyle = FormBorderStyle.None;
            this.DoubleBuffered = true;
            var pnl = new SuperTabControlPanel();
            pnl.Controls.Add(this);
            pnl.Padding = new System.Windows.Forms.Padding(1);
            this.Visible = true;
            return pnl;
        }

        public Entry PluginEntry { get; set; }

        AvatarCanvas avatar;
        bool inited;
        string partsTag;
        bool suspendUpdate;
        bool needUpdate;
        bool isUpdatingBtnItem;
        Animator animator;
        private string avatarBackgroundPath;
        // virtual comboboxes for item effects, not shown
        private DevComponents.DotNetBar.Controls.ComboBoxEx[] cmbActionEffects;
        private DevComponents.DotNetBar.Controls.ComboBoxEx[] cmbEffectFrames;
        private bool updatingActionEffect = false;
#if NET6_0_OR_GREATER
        private NexonOpenAPI API;
        private string APIregion;
#endif

        /// <summary>
        /// wz1节点选中事件。
        /// </summary>
        public void OnSelectedNode1Changed(object sender, WzNodeEventArgs e)
        {
            if (PluginEntry.Context.SelectedTab != PluginEntry.Tab || e.Node == null
                || this.btnLock.Checked)
            {
                return;
            }

            Wz_File file = e.Node.GetNodeWzFile();
            if (file == null)
            {
                return;
            }

            switch (file.Type)
            {
                case Wz_Type.Character: //读取装备
                    Wz_Image wzImg = e.Node.GetValue<Wz_Image>();
                    if (wzImg != null && wzImg.TryExtract())
                    {
                        this.SuspendUpdateDisplay();
                        LoadPart(wzImg.Node);
                        this.ResumeUpdateDisplay();
                    }
                    break;
            }
        }

        /// <summary>
        /// wz2节点选中事件。
        /// </summary>
        public void OnSelectedNode2Changed(object sender, WzNodeEventArgs e)
        {
            if (PluginEntry.Context.SelectedTab != PluginEntry.Tab || e.Node == null
                || this.btnLock.Checked)
            {
                return;
            }

            Wz_File file = e.Node.GetNodeWzFile();
            if (file == null)
            {
                return;
            }

            switch (file.Type)
            {
                case Wz_Type.Skill:
                    Wz_Node skillNode = e.Node;
                    if (Int32.TryParse(skillNode.Text, out int skillID))
                    {
                        int tamingMobID = skillNode.Nodes["vehicleID"].GetValueEx<int>(0);
                        if (tamingMobID == 0)
                        {
                            tamingMobID = PluginBase.PluginManager.FindWz(string.Format(@"Skill\RidingSkillInfo.img\{0:D7}\vehicleID", skillID)).GetValueEx<int>(0);
                        }
                        if (tamingMobID != 0)
                        {
                            var tamingMobNode = PluginBase.PluginManager.FindWz(string.Format(@"Character\TamingMob\{0:D8}.img", tamingMobID));
                            if (tamingMobNode != null)
                            {
                                this.SuspendUpdateDisplay();
                                RemoveChairPart();
                                LoadTamingPart(tamingMobNode, BitmapOrigin.CreateFromNode(skillNode.Nodes["icon"], PluginBase.PluginManager.FindWz), skillID, true);
                                this.ResumeUpdateDisplay();
                            }
                        }
                    }
                    break;

                case Wz_Type.Item: // should sync with LoadCode()
                    Wz_Node itemNode = e.Node;
                    if (Int32.TryParse(itemNode.Text, out int itemID))
                    {
                        bool removeTamingPart = true;
                        Wz_Vector brm = null;

                        int tamingMobID = itemNode.FindNodeByPath("info\\tamingMob").GetValueEx<int>(0);
                        if (tamingMobID == 0)
                        {
                            tamingMobID = itemNode.FindNodeByPath("info\\customChair\\self\\tamingMob").GetValueEx<int>(0);
                        }
                        if (tamingMobID != 0)
                        {
                            brm = itemNode.FindNodeByPath("info\\group\\sit\\0\\bodyRelMove").GetValueEx<Wz_Vector>(null);
                            var tamingMobNode = PluginBase.PluginManager.FindWz(string.Format(@"Character\TamingMob\{0:D8}.img", tamingMobID));
                            if (tamingMobNode != null)
                            {
                                removeTamingPart = false;

                                this.SuspendUpdateDisplay();
                                RemoveChairPart();
                                LoadTamingPart(tamingMobNode, BitmapOrigin.CreateFromNode(tamingMobNode.FindNodeByPath("info\\icon"), PluginBase.PluginManager.FindWz), tamingMobID, false, brm);
                                this.ResumeUpdateDisplay();
                            }
                        }
                        
                        brm = itemNode.FindNodeByPath("info\\bodyRelMove").GetValueEx<Wz_Vector>(null);
                        bool isSitActionExists = itemNode.FindNodeByPath("info\\sitAction").GetValueEx<string>(null) != null;
                        if (itemID / 10000 == 301 || itemID / 1000 == 5204 || brm != null || isSitActionExists) // 의자 아이템, 아이템 코드나 bodyRelMove과 sitAction 속성 유무로 결정
                        {
                            bool fb = false;
                            if (brm == null)
                            {
                                fb = false;
                            }
                            else if (isSitActionExists)
                            {
                                fb = true;
                            }

                            this.SuspendUpdateDisplay();
                            if (removeTamingPart) RemoveTamingPart();
                            LoadChairPart(itemNode, BitmapOrigin.CreateFromNode(itemNode.FindNodeByPath("info\\icon"), PluginBase.PluginManager.FindWz), itemID, brm, fb);
                            this.ResumeUpdateDisplay();
                        }

                        if (itemID / 10000 == 501) // effect items
                        {
                            this.SuspendUpdateDisplay();
                            LoadEffectPart(itemNode);
                            this.ResumeUpdateDisplay();
                        }
                    }
                    break;
            }
        }

        public void OnWzClosing(object sender, WzStructureEventArgs e)
        {
            bool hasChanged = false;
            for (int i = 0; i < avatar.Parts.Length; i++)
            {
                var part = avatar.Parts[i];
                if (part != null)
                {
                    var wzFile = part.Node.GetNodeWzFile();
                    if (wzFile != null && e.WzStructure.wz_files.Contains(wzFile))//将要关闭文件 移除
                    {
                        avatar.Parts[i] = null;
                        hasChanged = true;
                    }
                }
            }

            if (hasChanged)
            {
                this.FillAvatarParts();
                UpdateDisplay();
            }
        }

        /// <summary>
        /// 初始化纸娃娃资源。
        /// </summary>
        private bool AvatarInit()
        {
            this.inited = this.avatar.LoadZ()
                && this.avatar.LoadActions()
                && this.avatar.LoadEmotions();

            if (this.inited)
            {
                this.FillBodyAction();
                this.FillEmotion();
            }
            return this.inited;
        }

        /// <summary>
        /// 加载装备部件。
        /// </summary>
        /// <param name="imgNode"></param>
        private void LoadPart(Wz_Node imgNode)
        {
            if (!this.inited && !this.AvatarInit() && imgNode == null)
            {
                return;
            }

            AvatarPart part = this.avatar.AddPart(imgNode);
            if (part != null)
            {
                if (part == this.avatar.Taming)
                {
                    RemoveChairPart();
                }
                OnNewPartAdded(part);
                FillAvatarParts();
                UpdateDisplay();
            }
        }

        /// <summary>
        /// TamingMob 파트를 삭제합니다.
        /// </summary>
        private void RemoveTamingPart()
        {
            this.avatar.RemoveTamingPart();
            this.cmbTamingFrame.Items.Clear();
            this.cmbActionTaming.Items.Clear();
        }

        /// <summary>
        /// TamingMob 파트를 로드합니다.
        /// </summary>
        /// <param name="brm">BodyRelMove 정보입니다.</param>
        private void LoadTamingPart(Wz_Node imgNode, BitmapOrigin forceIcon, int forceID, bool isSkill, Wz_Vector brm = null)
        {
            if (!this.inited && !this.AvatarInit() && imgNode == null)
            {
                return;
            }

            ChairPart part = this.avatar.AddTamingPart(imgNode, forceIcon, forceID, isSkill, brm);
            if (part != null)
            {
                OnNewPartAdded(part);
                FillAvatarParts();
                UpdateDisplay();
            }
        }

        /// <summary>
        /// 의자 아이템 파트를 삭제합니다.
        /// </summary>
        private void RemoveChairPart()
        {
            bool resetEmotion = this.avatar.Chair?.IsRandomEffectChair == true;
            this.avatar.RemoveChairPart();
            if (resetEmotion)
            {
                SelectEmotion("default");
            }
            this.cmbGroupChair.Items.Clear();
            this.cmbGroupChair.Enabled = false;
            this.cmbRandomChair.Items.Clear();
            this.cmbRandomChair.Enabled = false;
        }

        /// <summary>
        /// 의자 아이템 파트를 로드합니다.
        /// </summary>
        /// <param name="brm">BodyRelMove 정보입니다.</param>
        private void LoadChairPart(Wz_Node imgNode, BitmapOrigin forceIcon, int forceID, Wz_Vector brm, bool forceAct)
        {
            if (!this.inited && !this.AvatarInit() && imgNode == null)
            {
                return;
            }

            ChairPart part = this.avatar.AddChairPart(imgNode, forceIcon, forceID, brm, forceAct);
            if (part != null)
            {
                if (part.GroupCount > 0)
                {
                    this.cmbGroupChair.Enabled = true;
                    FillComboItems(this.cmbGroupChair, 1, part.GroupCount);
                }
                else this.cmbGroupChair.Enabled = false;

                OnNewPartAdded(part);
                FillAvatarParts();
                UpdateDisplay();
            }
        }

        /// <summary>
        /// 이펙트 아이템 파트를 로드합니다.
        /// </summary>
        private void LoadEffectPart(Wz_Node imgNode)
        {
            if (!this.inited && !this.AvatarInit() && imgNode == null)
            {
                return;
            }

            AvatarPart part = this.avatar.AddEffectPart(imgNode);
            if (part != null)
            {
                OnNewPartAdded(part);
                FillAvatarParts();
                UpdateDisplay();
            }
        }

        private void OnNewPartAdded(AvatarPart part)
        {
            if (part == null)
            {
                return;
            }

            if (part == avatar.Body) //同步head
            {
                int headID = 10000 + part.ID.Value % 10000;
                if (avatar.Head == null || avatar.Head.ID != headID)
                {
                    var headImgNode = PluginBase.PluginManager.FindWz(string.Format("Character\\{0:D8}.img", headID));
                    if (headImgNode != null)
                    {
                        this.avatar.AddPart(headImgNode);
                    }
                }
            }
            else if (part == avatar.Head) //同步body
            {
                int bodyID = part.ID.Value % 10000;
                if (avatar.Body == null || avatar.Body.ID != bodyID)
                {
                    var bodyImgNode = PluginBase.PluginManager.FindWz(string.Format("Character\\{0:D8}.img", bodyID));
                    if (bodyImgNode != null)
                    {
                        this.avatar.AddPart(bodyImgNode);
                    }
                }
            }
            else if (part == avatar.Face) //同步表情
            {
                this.avatar.LoadEmotions();
                FillEmotion();
            }
            else if (part == avatar.Taming) //同步座驾动作
            {
                this.avatar.LoadTamingActions();
                FillTamingAction();
                SetTamingDefaultBodyAction();
                SetTamingDefault();
            }
            else if (part == avatar.Chair)
            {
                FillRandomChair();
                SetChairDefault();
                ApplyRandomChairSelection();
            }
            else if (part == avatar.Weapon) //同步武器类型
            {
                FillWeaponTypes();
            }
            else if (part == avatar.Pants || part == avatar.Coat) //隐藏套装
            {
                if (avatar.Longcoat != null)
                {
                    avatar.Longcoat.Visible = false;
                }
            }
            else if (part == avatar.Longcoat) //还是。。隐藏套装
            {
                if (avatar.Pants != null && avatar.Pants.Visible
                    || avatar.Coat != null && avatar.Coat.Visible)
                {
                    avatar.Longcoat.Visible = false;
                }
            }

            if (part.EffectNode != null || part == avatar.Chair || part == avatar.Effect) // load Effects
            {
                this.updatingActionEffect = true;
                this.avatar.LoadAllEffects();
                FillEffectAction();
                this.updatingActionEffect = false;

                if (this.chkBodyPlay.Checked)
                {
                    SyncBodyEffect();
                }
                if (this.chkTamingPlay.Checked)
                {
                    SyncTamingEffect();
                }
            }
        }

        private void SuspendUpdateDisplay()
        {
            this.suspendUpdate = true;
            this.needUpdate = false;
        }

        private void ResumeUpdateDisplay()
        {
            if (this.suspendUpdate)
            {
                this.suspendUpdate = false;
                if (this.needUpdate)
                {
                    this.UpdateDisplay();
                }
            }
        }

        /// <summary>
        /// 更新画布。
        /// </summary>
        private void UpdateDisplay()
        {
            if (suspendUpdate)
            {
                this.needUpdate = true;
                return;
            }

            if (FindCustomOrigin(out Point origin))
            {
                this.txtCustomOriginX.Enabled = true;
                this.txtCustomOriginY.Enabled = true;
                this.chkCustomOriginObj0.Enabled = true;
                this.chkCustomOriginObj1.Enabled = true;
                SetTxtCustomOrigin(origin);
            }
            else
            {
                this.txtCustomOriginX.Enabled = false;
                this.txtCustomOriginY.Enabled = false;
                this.chkCustomOriginObj0.Enabled = false;
                this.chkCustomOriginObj1.Enabled = false;
            }

            string newPartsTag = GetAllPartsTag();
            if (this.partsTag != newPartsTag)
            {
                this.partsTag = newPartsTag;
                this.avatarContainer1.ClearAllCache();
                this.avatar.ClearSkinCache();
            }

            ComboItem selectedItem;
            //同步角色动作
            selectedItem = this.cmbActionBody.SelectedItem as ComboItem;
            this.avatar.ActionName = selectedItem != null ? selectedItem.Text : null;
            //同步表情
            selectedItem = this.cmbEmotion.SelectedItem as ComboItem;
            this.avatar.EmotionName = selectedItem != null ? selectedItem.Text : null;
            //同步骑宠动作
            selectedItem = this.cmbActionTaming.SelectedItem as ComboItem;
            this.avatar.TamingActionName = selectedItem != null ? selectedItem.Text : null;

            //获取动作帧
            this.GetSelectedBodyFrame(out int bodyFrame, out _);
            this.GetSelectedEmotionFrame(out int emoFrame, out _);
            this.GetSelectedTamingFrame(out int tamingFrame, out _);
            this.GetSelectedEffectFrames(out int[] effectFrames, out _);

            //获取武器状态
            selectedItem = this.cmbWeaponType.SelectedItem as ComboItem;
            this.avatar.WeaponType = selectedItem != null ? Convert.ToInt32(selectedItem.Text) : 0;

            selectedItem = this.cmbWeaponIdx.SelectedItem as ComboItem;
            this.avatar.WeaponIndex = selectedItem != null ? Convert.ToInt32(selectedItem.Text) : 0;

            //获取耳朵状态
            selectedItem = this.cmbEar.SelectedItem as ComboItem;
            this.avatar.EarType = selectedItem != null ? Convert.ToInt32(selectedItem.Text) : 0;

            if (bodyFrame < 0 && emoFrame < 0 && tamingFrame < 0)
            {
                return;
            }

            string actionTag = string.Format("{0}:{1},{2}:{3},{4}:{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16}:{17}:{18}",
                this.avatar.ActionName,
                bodyFrame,
                this.avatar.EmotionName,
                emoFrame,
                this.avatar.TamingActionName,
                tamingFrame,
                this.avatar.HairCover ? 1 : 0,
                this.avatar.ShowHairShade ? 1 : 0,
                this.avatar.ShowWeaponEffect ? 1 : 0,
                this.avatar.ShowWeaponJumpEffect ? 1 : 0,
                this.avatar.HideBody ? 1 : 0,
                this.avatar.EarType,
                this.avatar.WeaponType,
                this.avatar.WeaponIndex,
                this.avatar.GroupChair,
                this.avatar.Chair?.RandomChair,
                this.avatar.CustomOriginString,
                string.Join("_", effectFrames),
                string.Join("_", this.avatar.EffectVisibles));

            if (!avatarContainer1.HasCache(actionTag))
            {
                try
                {
                    var actionFrames = avatar.GetActionFrames(avatar.ActionName);
                    var bone = avatar.CreateFrame(bodyFrame, emoFrame, tamingFrame, effectFrames);
                    var layers = avatar.CreateFrameLayers(bone);
                    avatarContainer1.AddCache(actionTag, layers);
                }
                catch
                {
                }
            }

            avatarContainer1.SetKey(actionTag);
        }

        private string GetAllPartsTag()
        {
            string[] partsID = new string[avatar.Parts.Length];
            for (int i = 0; i < avatar.Parts.Length; i++)
            {
                var part = avatar.Parts[i];
                if (part != null && part.Visible)
                {
                    partsID[i] = (part.IsSkill ? "s" : "") + part.ID.ToString();
                    if (part.IsMixing)
                    {
                        partsID[i] += "+" + part.MixColor + "*" + part.MixOpacity;
                    }

                    bool prismValid = part.PrismData.IsValid(PrismDataCollection.PrismDataType.Default);
                    bool prism2Valid = part.PrismData.IsValid(PrismDataCollection.PrismDataType.WeaponEffect);
                    if (prismValid)
                    {
                        var prismData = part.PrismData.Get(PrismDataCollection.PrismDataType.Default);
                        partsID[i] += $"+{prismData.Type}h{prismData.Hue}s{prismData.Saturation}v{prismData.Brightness}{(prismData.ConvertPureBlack ? "PB" : "")}";
                    }
                    if (prism2Valid)
                    {
                        if (!prismValid)
                        {
                            partsID[i] += $"+0h0s100v100";
                        }
                        var prismData = part.PrismData.Get(PrismDataCollection.PrismDataType.WeaponEffect);
                        partsID[i] += $"+{prismData.Type}h{prismData.Hue}s{prismData.Saturation}v{prismData.Brightness}{(prismData.ConvertPureBlack ? "PB" : "")}";
                    }
                }
            }

            string ret = string.Join(",", partsID);
            if (!string.IsNullOrEmpty(this.avatar.CustomOriginString))
            {
                ret += $",{this.avatar.CustomOriginString}";
            }
            return ret;
        }

        void AddPart(string imgPath)
        {
            Wz_Node imgNode = PluginManager.FindWz(imgPath);
            if (imgNode != null)
            {
                this.avatar.AddPart(imgNode);
            }
        }

        private void SelectBodyAction(string actionName)
        {
            if (!this.chkBodyPlay.Checked && this.chkTamingPlay.Checked && this.avatar.Chair != null)
            {
                this.chkBodyPlay.Checked = true;
            }

            for (int i = 0; i < cmbActionBody.Items.Count; i++)
            {
                ComboItem item = cmbActionBody.Items[i] as ComboItem;
                if (item != null && item.Text == actionName)
                {
                    cmbActionBody.SelectedIndex = i;
                    return;
                }
            }
        }

        /// <summary>
        /// Body 액션을 선택된 프레임으로 고정합니다.
        /// </summary>
        /// <param name="actionName">고정할 Body Action의 이름</param>
        /// <param name="idx">고정할 프레임 번호</param>
        private void FixBodyAction(string actionName, int Idx)
        {
            this.SelectBodyAction(actionName);

            if (this.chkBodyPlay.Checked)
            {
                this.chkBodyPlay.Checked = false;
            }

            if (Idx >= 0)
            {
                this.cmbBodyFrame.SelectedIndex = Idx;
            }
        }

        /// <summary>
        /// cmbActionEffects의 각 콤보 박스에 대하여, actionName과 같은 이름을 가진 아이템을 선택합니다.
        /// <br/>actionName과 같은 이름을 가진 아이템이 없다면, defalut, effect, effect2와 같은 이름을 가진 아이템을 선택합니다.
        /// </summary>
        private void SelectEffectAction(string actionName)
        {
            for (int j = 0; j < cmbActionEffects.Count(); j++)
            {
                var defaultIdx = -1;
                for (int i = 0; i < cmbActionEffects[j].Items.Count; i++)
                {
                    ComboItem item = cmbActionEffects[j].Items[i] as ComboItem;
                    if (item != null && item.Text == actionName)
                    {
                        cmbActionEffects[j].SelectedIndex = i;
                        defaultIdx = -1;
                        break;
                    }
                    if (item != null && (item.Text == "default" || item.Text == "effect" || item.Text == "effect2"))
                    {
                        defaultIdx = i;
                        continue;
                    }
                }
                if (defaultIdx > -1)
                {
                    cmbActionEffects[j].SelectedIndex = defaultIdx;
                }
            }
        }

        private void SelectEmotion(string emotionName)
        {
            for (int i = 0; i < cmbEmotion.Items.Count; i++)
            {
                ComboItem item = cmbEmotion.Items[i] as ComboItem;
                if (item != null && item.Text == emotionName)
                {
                    cmbEmotion.SelectedIndex = i;
                    return;
                }
            }
        }

        private void SelectEmotionByIndex(int emotionIdx)
        {
            cmbEmotion.SelectedIndex = emotionIdx + 1;
        }

        /// <summary>
        /// Emotion을 선택된 프레임으로 고정합니다.
        /// </summary>
        /// <param name="emotionName">고정할 Emotion의 이름</param>
        /// <param name="idx">고정할 프레임 번호</param>
        private void FixEmotion(string emotionName, int Idx)
        {
            this.SelectEmotion(emotionName);

            if (this.chkEmotionPlay.Checked)
            {
                this.chkEmotionPlay.Checked = false;
            }

            if (Idx >= 0)
            {
                this.cmbEmotionFrame.SelectedIndex = Idx;
            }
        }

        #region 同步界面
        private void FillBodyAction()
        {
            var oldSelection = cmbActionBody.SelectedItem as ComboItem;
            int? newSelection = null;
            int? stand1 = null;
            cmbActionBody.BeginUpdate();
            cmbActionBody.Items.Clear();
            foreach (var action in this.avatar.Actions)
            {
                ComboItem cmbItem = new ComboItem(action.Name);
                switch (action.Level)
                {
                    case 0:
                        cmbItem.FontStyle = FontStyle.Bold;
                        cmbItem.ForeColor = Color.Indigo;
                        break;

                    case 1:
                        cmbItem.ForeColor = Color.Indigo;
                        break;
                }
                cmbItem.Tag = action;
                cmbActionBody.Items.Add(cmbItem);

                if (newSelection == null && oldSelection != null)
                {
                    if (cmbItem.Text == oldSelection.Text)
                    {
                        newSelection = cmbActionBody.Items.Count - 1;
                    }
                }
                if (cmbItem.Text == "stand1")
                {
                    stand1 = cmbActionBody.Items.Count - 1;
                }
            }

            if (cmbActionBody.Items.Count > 0)
            {
                cmbActionBody.SelectedIndex = newSelection ?? (stand1 ?? 0);
            }

            cmbActionBody.EndUpdate();
        }

        private void FillEmotion()
        {
            FillComboItems(cmbEmotion, avatar.Emotions);
        }

        private void FillTamingAction()
        {
            FillComboItems(cmbActionTaming, avatar.TamingActions);
        }

        /// <summary>
        /// 이펙트 동작 이름(AvatarCanvas의 EffectActions의 값)으로 cmbActionEffects를 채웁니다.
        /// </summary>
        private void FillEffectAction()
        {
            for (int i = 0; i < cmbActionEffects.Length; i++)
            {
                FillComboItems(cmbActionEffects[i], avatar.EffectActions[i]);
            }

            var selectedItem = this.cmbActionBody.SelectedItem as ComboItem;
            SelectEffectAction(selectedItem.Text);

            this.SuspendUpdateDisplay();
            FillEffectFrame();
            this.ResumeUpdateDisplay();
            UpdateDisplay();
        }

        private void FillWeaponTypes()
        {
            List<int> weaponTypes = avatar.GetCashWeaponTypes();
            FillComboItems(cmbWeaponType, weaponTypes.ConvertAll(i => i.ToString()));
        }

        private void SetTamingDefaultBodyAction()
        {
            string actionName;
            var tamingAction = (this.cmbActionTaming.SelectedItem as ComboItem)?.Text;
            switch (tamingAction)
            {
                case "ladder":
                case "rope":
                    actionName = tamingAction;
                    break;
                default:
                    actionName = "sit";
                    break;
            }
            SelectBodyAction(actionName);
        }

        private void SetTamingDefault()
        {
            if (this.avatar.Taming != null)
            {
                var tamingAction =  (this.cmbActionTaming.SelectedItem as ComboItem)?.Text;
                if (tamingAction != null)
                {
                    string forceAction = this.avatar.Taming.Node.FindNodeByPath($@"characterAction\{tamingAction}").GetValueEx<string>(null);
                    if (forceAction != null)
                    {
                        this.SelectBodyAction(forceAction);
                    }

                    string forceEmotion = this.avatar.Taming.Node.FindNodeByPath($@"characterEmotion\{tamingAction}").GetValueEx<string>(null);
                    if (forceEmotion != null)
                    {
                        this.SelectEmotion(forceEmotion);
                    }
                    else
                    {
                        this.SelectEmotion("default");
                    }
                }
            }
        }

        /// <summary>
        /// 의자 아이템의 기본 캐릭터 동작을 지정합니다.<br/>기본값 sit 또는 sitAction으로 설정된 값
        /// </summary>
        private void SetChairDefault()
        {
            if (this.avatar.Chair != null)
            {
                string forceAction = string.Empty;
                Wz_Node sitActionNode = this.avatar.Chair.Node.FindNodeByPath("info\\sitAction");
                if (sitActionNode != null)
                {
                    forceAction = sitActionNode.GetValueEx<string>(string.Empty);
                }
                else if (this.avatar.Chair.Node.FindNodeByPath("info\\removeBody").GetValueEx<int>(0) != 0)
                {
                    forceAction = "hideBody";
                }
                else if (this.avatar.Chair.CustomChairType == CustomChairType.ScaleAvatarChair)
                {
                    forceAction = "stand1";
                }
                if (string.IsNullOrEmpty(forceAction) && this.avatar.Taming == null)
                {
                    forceAction = "sit";
                }

                int fixFrameIdx = this.avatar.Chair.Node.FindNodeByPath("info\\fixFrameIdx").GetValueEx<int>(-1);
                if (fixFrameIdx < 0) fixFrameIdx = this.avatar.Chair.Node.FindNodeByPath("info\\fixActionFrame").GetValueEx<int>(-1);
                if (!string.IsNullOrEmpty(forceAction))
                {
                    if (fixFrameIdx >= 0)
                    {
                        this.FixBodyAction(forceAction, fixFrameIdx);
                    }
                    else
                    {
                        this.SelectBodyAction(forceAction);
                    }
                }

                if (this.avatar.Taming == null)
                {
                    int forceEmotion = this.avatar.Chair.Node.FindNodeByPath("info\\sitEmotion").GetValueEx<int>(0);
                    string forceEmotionName = forceEmotion < AvatarCanvas.EmotionTable.Count ? AvatarCanvas.EmotionTable[forceEmotion] : string.Empty;
                    if (!string.IsNullOrEmpty(forceEmotionName))
                        this.FixEmotion(forceEmotionName, -1);
                }
            }
        }

        /// <summary>
        /// 更新当前显示部件列表。
        /// </summary>
        private void FillAvatarParts()
        {
            if (this.avatar.Chair == null)
            {
                this.cmbRandomChair.Items.Clear();
                this.cmbRandomChair.Enabled = false;
            }

            itemPanel1.BeginUpdate();
            itemPanel1.Items.Clear();
            foreach (var part in avatar.Parts)
            {
                if (part != null)
                {
                    var btn = new AvatarPartButtonItem(part.ID.Value, part.IsMixing ? part.MixColor : (int?)null, part.IsMixing ? part.MixOpacity : (int?)null, part.HasWhiteMixColor,
                        part.PrismData);
                    this.SetButtonText(part, btn);
                    if (part == avatar.Body || part == avatar.Head || part == avatar.Face || part == avatar.Hair)
                    {
                        using Bitmap icon = part.Icon.Bitmap == null ? null : new Bitmap(part.Icon.Bitmap);
                        btn.SetIcon(icon, part.HasPrism);
                    }
                    else
                    {
                        var prismData = part.PrismData.Get(PrismDataCollection.PrismDataType.Default);
                        using Bitmap icon = Prism.Apply(part.Icon.Bitmap, prismData, sourceFormat: part.Icon.SourceFormat);
                        btn.SetIcon(icon, part.HasPrism);
                    }
                    btn.Tag = part;
                    btn.Checked = part.Visible;
                    btn.btnItemShow.Click += BtnItemShow_Click;
                    btn.btnItemDel.Click += BtnItemDel_Click;
                    btn.btnItemReset.Click += BtnItemReset_Click;
                    btn.btnChangePrismIndex.Click += BtnChangePrismIndex_Click;
                    btn.chkShowEffect.Click += ChkShowEffect_Click;
                    btn.CheckedChanged += Btn_CheckedChanged;
                    btn.rdoMixColor0.CheckedChanged += RadioMixColor0_CheckedChanged;
                    btn.rdoMixColor1.CheckedChanged += RadioMixColor1_CheckedChanged;
                    btn.rdoMixColor2.CheckedChanged += RadioMixColor2_CheckedChanged;
                    btn.rdoMixColor3.CheckedChanged += RadioMixColor3_CheckedChanged;
                    btn.rdoMixColor4.CheckedChanged += RadioMixColor4_CheckedChanged;
                    btn.rdoMixColor5.CheckedChanged += RadioMixColor5_CheckedChanged;
                    btn.rdoMixColor6.CheckedChanged += RadioMixColor6_CheckedChanged;
                    btn.rdoMixColor7.CheckedChanged += RadioMixColor7_CheckedChanged;
                    btn.rdoMixColor8.CheckedChanged += RadioMixColor8_CheckedChanged;
                    btn.rdoPrismType0.CheckedChanged += RadioPrismType_CheckedChanged;
                    btn.rdoPrismType1.CheckedChanged += RadioPrismType_CheckedChanged;
                    btn.rdoPrismType2.CheckedChanged += RadioPrismType_CheckedChanged;
                    btn.rdoPrismType3.CheckedChanged += RadioPrismType_CheckedChanged;
                    btn.rdoPrismType4.CheckedChanged += RadioPrismType_CheckedChanged;
                    btn.rdoPrismType5.CheckedChanged += RadioPrismType_CheckedChanged;
                    btn.rdoPrismType6.CheckedChanged += RadioPrismType_CheckedChanged;
                    btn.sliderMixRatio.ValueChanged += SliderMixRatio_ValueChanged;
                    btn.sliderHue.ValueChanged += SliderHue_ValueChanged;
                    btn.sliderSaturation.ValueChanged += SliderSaturation_ValueChanged;
                    btn.sliderBrightness.ValueChanged += SliderBrightness_ValueChanged;
                    btn.labelHue.MouseDown += LabelHue_MouseDown;
                    btn.labelSaturation.MouseDown += LabelSaturation_MouseDown;
                    btn.labelBrightness.MouseDown += LabelBrightness_MouseDown;
                    btn.chkConvertPureBlack.CheckedChanged += ChkConvertPureBlack_CheckedChanged;
                    itemPanel1.Items.Add(btn);
                }
            }
            itemPanel1.EndUpdate();
        }

        private void BtnItemShow_Click(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                btn.Checked = !btn.Checked;
            }
        }

        private void BtnItemDel_Click(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    int index = Array.IndexOf(this.avatar.Parts, part);
                    if (index > -1)
                    {
                        if (part == this.avatar.Chair)
                        {
                            RemoveChairPart();
                        }
                        else
                        {
                            this.avatar.Parts[index] = null;
                        }
                        if (!this.avatar.Parts.Any(p => p != null && p.CustomOriginMap.Count > 0))
                        {
                            this.avatar.ClearCustomOrigin();
                        }
                        this.FillAvatarParts();
                        this.UpdateDisplay();
                    }
                }
            }
        }

        private void BtnItemReset_Click(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                this.isUpdatingBtnItem = true;

                var part = btn.Tag as AvatarPart;
                btn.Reset(part.ID ?? 0, part.HasWhiteMixColor);

                this.UpdateDisplay();
                this.SetButtonText(part, btn);
                using Bitmap icon = new Bitmap(part.Icon.Bitmap);
                btn.SetIcon(icon);

                this.isUpdatingBtnItem = false;
            }
        }

        private void BtnChangePrismIndex_Click(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                this.isUpdatingBtnItem = true;

                var part = btn.Tag as AvatarPart;
                var enumLen = Enum.GetValues(typeof(PrismDataCollection.PrismDataType)).Length;
                btn.PrismIndex = (btn.PrismIndex + 1) % enumLen;
                btn.PrismIndexChanged(btn.PrismIndex);
                btn.SetPrism(part.ID ?? 0);

                this.isUpdatingBtnItem = false;
            }
        }

        private void ChkShowEffect_Click(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                part.EffectVisible = btn.chkShowEffect.Checked;
                if (part != null)
                {
                    int index = Array.IndexOf(this.avatar.Parts, part);
                    if (index > -1)
                    {
                        this.avatar.EffectVisibles[index] = btn.chkShowEffect.Checked;
                        this.UpdateDisplay();
                    }
                }
            }
        }

        private void Btn_CheckedChanged(object sender, EventArgs e)
        {
            var btn = sender as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    part.Visible = btn.Checked;
                    this.UpdateDisplay();
                }
            }
        }

        private void RadioMixColor0_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 0);
            }
        }

        private void RadioMixColor1_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 1);
            }
        }

        private void RadioMixColor2_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 2);
            }
        }

        private void RadioMixColor3_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 3);
            }
        }

        private void RadioMixColor4_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 4);
            }
        }

        private void RadioMixColor5_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 5);
            }
        }

        private void RadioMixColor6_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 6);
            }
        }

        private void RadioMixColor7_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 7);
            }
        }

        private void RadioMixColor8_CheckedChanged(object sender, EventArgs e)
        {
            if ((sender as CheckBoxItem).Checked)
            {
                RadioMixColor_CheckedChanged(sender, 8);
            }
        }

        private void RadioMixColor_CheckedChanged(object sender, int mixColor)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    part.MixColor = mixColor;
                    if (this.isUpdatingBtnItem) return;
                    this.UpdateDisplay();
                    this.SetButtonText(part, btn);
                }
            }
        }

        private void SliderMixRatio_ValueChanged(object sender, EventArgs e)
        {
            var slider = sender as SliderItem;
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    part.MixOpacity = slider.Value;
                    if (this.isUpdatingBtnItem) return;
                    this.UpdateDisplay();
                    this.SetButtonText(part, btn);
                }
            }
        }

        private void RadioPrismType_CheckedChanged(object sender, EventArgs e)
        {
            var radio = sender as CheckBoxItem;
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    btn.PrismTypeChanged(radio.Name[radio.Name.Length - 1] - '0');
                    if (this.isUpdatingBtnItem) return;
                    this.UpdateDisplay();
                    this.SetButtonText(part, btn);
                    if (part != avatar.Head && btn.PrismIndex == 0)
                    {
                        var iconPrismData = part.PrismData.Get(PrismDataCollection.PrismDataType.Default);
                        using Bitmap icon = Prism.Apply(part.Icon.Bitmap, iconPrismData, sourceFormat: part.Icon.SourceFormat);
                        btn.SetIcon(icon, part.HasPrism);
                    }
                }
            }
        }

        private void SliderHue_ValueChanged(object sender, EventArgs e)
        {
            var slider = sender as SliderItem;
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    btn.PrismHueChanged(slider.Value);
                    if (this.isUpdatingBtnItem) return;
                    this.UpdateDisplay();
                    this.SetButtonText(part, btn);
                    if (part != avatar.Head && btn.PrismIndex == 0)
                    {
                        var iconPrismData = part.PrismData.Get(PrismDataCollection.PrismDataType.Default);
                        using Bitmap icon = Prism.Apply(part.Icon.Bitmap, iconPrismData, sourceFormat: part.Icon.SourceFormat);
                        btn.SetIcon(icon, part.HasPrism);
                    }

                    var labelHue = btn.SubItems.OfType<LabelItem>().FirstOrDefault(Item => Item.Name.Contains("Hue"));
                    labelHue.Text = $"색조({slider.Value})";
                }
            }
        }

        private void SliderSaturation_ValueChanged(object sender, EventArgs e)
        {
            var slider = sender as SliderItem;
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    btn.PrismSaturationChanged(slider.Value + 100);
                    if (this.isUpdatingBtnItem) return;
                    this.UpdateDisplay();
                    this.SetButtonText(part, btn);
                    if (part != avatar.Head && btn.PrismIndex == 0)
                    {
                        var iconPrismData = part.PrismData.Get(PrismDataCollection.PrismDataType.Default);
                        using Bitmap icon = Prism.Apply(part.Icon.Bitmap, iconPrismData, sourceFormat: part.Icon.SourceFormat);
                        btn.SetIcon(icon, part.HasPrism);
                    }

                    var labelSaturation = btn.SubItems.OfType<LabelItem>().FirstOrDefault(Item => Item.Name.Contains("Saturation"));
                    labelSaturation.Text = $"채도({(slider.Value + 100 > 100 ? "+" : "")}{slider.Value + 100 - 100})";
                }
            }
        }

        private void SliderBrightness_ValueChanged(object sender, EventArgs e)
        {
            var slider = sender as SliderItem;
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    btn.PrismBrightnessChanged(slider.Value + 100);
                    if (this.isUpdatingBtnItem) return;
                    this.UpdateDisplay();
                    this.SetButtonText(part, btn);
                    if (part != avatar.Head && btn.PrismIndex == 0)
                    {
                        var iconPrismData = part.PrismData.Get(PrismDataCollection.PrismDataType.Default);
                        using Bitmap icon = Prism.Apply(part.Icon.Bitmap, iconPrismData, sourceFormat: part.Icon.SourceFormat);
                        btn.SetIcon(icon, part.HasPrism);
                    }

                    var labelBrightness = btn.SubItems.OfType<LabelItem>().FirstOrDefault(Item => Item.Name.Contains("Brightness"));
                    labelBrightness.Text = $"명도({(slider.Value + 100 > 100 ? "+" : "")}{slider.Value + 100 - 100})";
                }
            }
        }

        private void LabelHue_MouseDown(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var slider = btn.sliderHue;
                slider.Value = 0;
            }
        }

        private void LabelSaturation_MouseDown(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var slider = btn.sliderSaturation;
                slider.Value = 0;
            }
        }

        private void LabelBrightness_MouseDown(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var slider = btn.sliderBrightness;
                slider.Value = 0;
            }
        }
        
        private void ChkConvertPureBlack_CheckedChanged(object sender, EventArgs e)
        {
            var btn = (sender as BaseItem).Parent as AvatarPartButtonItem;
            if (btn != null)
            {
                var part = btn.Tag as AvatarPart;
                if (part != null)
                {
                    btn.PrismConvertPureBlackChanged(btn.chkConvertPureBlack.Checked);
                    if (this.isUpdatingBtnItem) return;
                    this.UpdateDisplay();
                    this.SetButtonText(part, btn);
                    if (part != avatar.Head && btn.PrismIndex == 0)
                    {
                        var iconPrismData = part.PrismData.Get(PrismDataCollection.PrismDataType.Default);
                        using Bitmap icon = Prism.Apply(part.Icon.Bitmap, iconPrismData, sourceFormat: part.Icon.SourceFormat);
                        btn.SetIcon(icon, part.HasPrism);
                    }
                }
            }
        }

        private void SetButtonText(AvatarPart part, AvatarPartButtonItem btn)
        {
            itemPanel1.BeginUpdate();
            var stringLinker = this.PluginEntry.Context.DefaultStringLinker;
            StringResult sr;
            string text;
            if (part.ID != null && (stringLinker.StringEqp.TryGetValue(part.ID.Value, out sr) || stringLinker.StringSkill.TryGetValue(part.ID.Value, out sr) || stringLinker.StringItem.TryGetValue(part.ID.Value, out sr)))
            {
                text = string.Format("{0}\r\n{1}{2}", sr.Name, part.IsSkill ? "s" : "", part.ID);
                if (part.IsMixing)
                {
                    text = string.Format("{0}\r\n{1} {2} : {3} {4}\r\n{5}+{6}*{7}",
                        Regex.Replace(sr.Name, "^([^ ]+색 )?", "믹스 "),
                        GetColorName(part.ID.Value),
                        100 - part.MixOpacity,
                        GetMixColorName(part.MixColor, part.ID.Value),
                        part.MixOpacity,
                        part.ID,
                        part.MixColor,
                        part.MixOpacity);
                }
                if (part.HasPrism)
                {
                    text = sr.Name;
                    if (part.PrismData.IsValid(PrismDataCollection.PrismDataType.Default))
                    {
                        var prismData = part.PrismData.Get(PrismDataCollection.PrismDataType.Default);
                        text += string.Format("\r\n{0}\r\n색조 {1}, 채도 {2}, 명도 {3}\r\n{4}+{5}h{6}s{7}v{8}{9}",
                            prismData.GetColorType(),
                            prismData.Hue,
                            $"{(prismData.Saturation > 100 ? "+" : "")}{prismData.Saturation - 100}",
                            $"{(prismData.Brightness > 100 ? "+" : "")}{prismData.Brightness - 100}",
                            part.ID,
                            prismData.Type,
                            prismData.Hue,
                            prismData.Saturation,
                            prismData.Brightness,
                            (prismData.ConvertPureBlack ? "PB" : ""));
                    }
                    if (part.PrismData.IsValid(PrismDataCollection.PrismDataType.WeaponEffect))
                    {
                        var prismData2 = part.PrismData.Get(PrismDataCollection.PrismDataType.WeaponEffect);
                        text += string.Format("\r\n무기 이펙트: {0}\r\n색조 {1}, 채도 {2}, 명도 {3}\r\n{4}+{5}h{6}s{7}v{8}{9}",
                        prismData2.GetColorType(),
                        prismData2.Hue,
                        $"{(prismData2.Saturation > 100 ? "+" : "")}{prismData2.Saturation - 100}",
                        $"{(prismData2.Brightness > 100 ? "+" : "")}{prismData2.Brightness - 100}",
                        part.ID,
                        prismData2.Type,
                        prismData2.Hue,
                        prismData2.Saturation,
                        prismData2.Brightness,
                        (prismData2.ConvertPureBlack ? "PB" : ""));
                    }
                }
            }
            else
            {
                text = string.Format("{0}\r\n{1}", "(null)", part.ID == null ? "-" : part.ID.ToString());
            }
            if (!part.HasImage && part.EffectNode == null)
            {
                text += " (외형 없음)";
            }
            btn.Text = text;
            btn.NeedRecalcSize = true;
            btn.Refresh();
            itemPanel1.EndUpdate();
        }

        private string GetColorName(int ID)
        {
            GearType type = Gear.GetGearType(ID);
            if (Gear.IsFace(type))
            {
                return GetMixColorName(ID / 100 % 10, ID);
            }
            if (Gear.IsHair(type))
            {
                return GetMixColorName(ID % 10, ID);
            }
            return null;
        }

        private string GetMixColorName(int mixColor, int baseID)
        {
            GearType type = Gear.GetGearType(baseID);
            if (Gear.IsFace(type))
            {
                return AvatarPartButtonItem.LensColors[mixColor];
            }
            if (Gear.IsHair(type))
            {
                return AvatarPartButtonItem.HairColors[mixColor];
            }
            return null;
        }

        private void FillBodyActionFrame()
        {
            ComboItem actionItem = cmbActionBody.SelectedItem as ComboItem;
            if (actionItem != null)
            {
                var frames = avatar.GetActionFrames(actionItem.Text);

                string[] repeatMidActionList = ["stand1", "stand2", "alert"];
                bool repeatMidAction = repeatMidActionList.Contains(frames.FirstOrDefault().Action);
                FillComboItems(cmbBodyFrame, frames, repeatMidAction);
            }
            else
            {
                cmbBodyFrame.Items.Clear();
            }
        }

        private void FillEmotionFrame()
        {
            ComboItem emotionItem = cmbEmotion.SelectedItem as ComboItem;
            if (emotionItem != null)
            {
                var frames = avatar.GetFaceFrames(emotionItem.Text);
                FillComboItems(cmbEmotionFrame, frames);
            }
            else
            {
                cmbEmotionFrame.Items.Clear();
            }
        }

        private void FillTamingActionFrame()
        {
            ComboItem actionItem = cmbActionTaming.SelectedItem as ComboItem;
            if (actionItem != null)
            {
                var frames = avatar.GetTamingFrames(actionItem.Text);
                FillComboItems(cmbTamingFrame, frames);
            }
            else
            {
                cmbTamingFrame.Items.Clear();
            }
        }

        /// <summary>
        /// cmbEffectFrames에 이펙트의 프레임을 ActionFrame[]으로 불러옵니다.
        /// </summary>
        private void FillEffectFrame()
        {
            for (int i = 0; i < this.cmbEffectFrames.Length; i++)
            {
                ComboItem actionItem = cmbActionEffects[i].SelectedItem as ComboItem;
                if (actionItem != null)
                {
                    ActionFrame[] frames = avatar.GetEffectFrames(actionItem.Text, i);
                    FillComboItems(cmbEffectFrames[i], frames);
                }
                else
                {
                    cmbEffectFrames[i].Items.Clear();
                }
            }
        }

        private void FillWeaponIdx()
        {
            FillComboItems(cmbWeaponIdx, 0, 4);
        }

        private void FillEarSelection()
        {
            FillComboItems(cmbEar, 0, 4);
        }

        private void FillComboItems(ComboBoxEx comboBox, int start, int count)
        {
            List<ComboItem> items = new List<ComboItem>(count);
            for (int i = 0; i < count; i++)
            {
                ComboItem item = new ComboItem();
                item.Text = (start + i).ToString();
                items.Add(item);
            }
            FillComboItems(comboBox, items);
        }

        private void FillComboItems(ComboBoxEx comboBox, IEnumerable<string> items)
        {
            List<ComboItem> _items = new List<ComboItem>();
            foreach (var itemText in items)
            {
                ComboItem item = new ComboItem();
                item.Text = itemText;
                _items.Add(item);
            }
            FillComboItems(comboBox, _items);
        }

        private void FillComboItems(ComboBoxEx comboBox, IEnumerable<ActionFrame> frames, bool repeatMidAction = false)
        {
            List<ComboItem> items = new List<ComboItem>();
            int i = 0;
            foreach (var f in frames)
            {
                ComboItem item = new ComboItem();
                item.Text = (i++).ToString();
                item.Tag = f;
                items.Add(item);
            }

            if (repeatMidAction && items.Count == 3)
            {
                items.Add(items[1]);
            }

            FillComboItems(comboBox, items);
        }

        private void FillComboItems(ComboBoxEx comboBox, IEnumerable<ComboItem> items)
        {
            //保持原有选项
            var oldSelection = comboBox.SelectedItem as ComboItem;
            int? newSelection = null;
            comboBox.BeginUpdate();
            comboBox.Items.Clear();

            foreach (var item in items)
            {
                comboBox.Items.Add(item);

                if (newSelection == null && oldSelection != null)
                {
                    if (item.Text == oldSelection.Text)
                    {
                        newSelection = comboBox.Items.Count - 1;
                    }
                }
            }

            //恢复原有选项
            if (comboBox.Items.Count > 0)
            {
                comboBox.SelectedIndex = newSelection ?? 0;
            }

            comboBox.EndUpdate();
        }

        private bool GetSelectedActionFrame(ComboBoxEx comboBox, out int frameIndex, out ActionFrame actionFrame)
        {
            var selectedItem = comboBox.SelectedItem as ComboItem;
            if (selectedItem != null
                && int.TryParse(selectedItem.Text, out frameIndex)
                && selectedItem?.Tag is ActionFrame _actionFrame)
            {
                actionFrame = _actionFrame;
                return true;
            }
            else
            {
                frameIndex = -1;
                actionFrame = null;
                return false;
            }
        }

        private bool GetSelectedBodyFrame(out int frameIndex, out ActionFrame actionFrame)
        {
            return this.GetSelectedActionFrame(this.cmbBodyFrame, out frameIndex, out actionFrame);
        }

        private bool GetSelectedEmotionFrame(out int frameIndex, out ActionFrame actionFrame)
        {
            return this.GetSelectedActionFrame(this.cmbEmotionFrame, out frameIndex, out actionFrame);
        }

        private bool GetSelectedTamingFrame(out int frameIndex, out ActionFrame actionFrame)
        {
            return this.GetSelectedActionFrame(this.cmbTamingFrame, out frameIndex, out actionFrame);
        }

        private bool GetSelectedEffectFrames(out int[] frameIndex, out ActionFrame[] actionFrame)
        {
            var frameIndexs = new List<int>();
            var actionFrames = new List<ActionFrame>();
            foreach (var cmb in this.cmbEffectFrames)
            {
                this.GetSelectedActionFrame(cmb, out int fi, out ActionFrame af);
                frameIndexs.Add(fi);
                actionFrames.Add(af);
            }
            frameIndex = frameIndexs.ToArray();
            actionFrame = actionFrames.ToArray();
            return frameIndex.Count(x => x >= 0) > 0 && actionFrame.Count(x => x != null) > 0;
        }
        #endregion

        private void cmbActionBody_SelectedIndexChanged(object sender, EventArgs e)
        {
            this.SuspendUpdateDisplay();
            FillBodyActionFrame();

            this.updatingActionEffect = true;
            var selectedItem = this.cmbActionBody.SelectedItem as ComboItem;
            SelectEffectAction(selectedItem.Text); // effect action is bounded to body action
            FillEffectFrame();
            this.updatingActionEffect = false;

            this.ResumeUpdateDisplay();
            UpdateDisplay();
        }

        private void cmbActionBody_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !cmbActionBody.DroppedDown)
            {
                cmbActionBody.DroppedDown = true;
            }
        }


        private void cmbActionBody_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && cmbActionBody.DroppedDown)
            {
                cmbActionBody.DroppedDown = false;
            }
        }
        private void cmbEmotion_SelectedIndexChanged(object sender, EventArgs e)
        {
            this.SuspendUpdateDisplay();
            FillEmotionFrame();
            this.ResumeUpdateDisplay();
            UpdateDisplay();
        }

        private void cmbEmotion_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !cmbEmotion.DroppedDown)
            {
                cmbEmotion.DroppedDown = true;
            }
        }

        private void cmbEmotion_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && cmbEmotion.DroppedDown)
            {
                cmbEmotion.DroppedDown = false;
            }
        }

        private void cmbActionTaming_SelectedIndexChanged(object sender, EventArgs e)
        {
            this.SuspendUpdateDisplay();
            FillTamingActionFrame();
            SetTamingDefaultBodyAction();
            SetTamingDefault();
            this.ResumeUpdateDisplay();
            UpdateDisplay();
        }

        private void cmbActionTaming_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !cmbActionTaming.DroppedDown)
            {
                cmbActionTaming.DroppedDown = true;
            }
        }

        private void cmbActionTaming_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && cmbActionBody.DroppedDown)
            {
                cmbActionBody.DroppedDown = false;
            }
            if (cmbActionTaming.DroppedDown)
            {
                cmbActionTaming.DroppedDown = false;
            }
        }

        private void cmbActionEffect_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (this.updatingActionEffect) return;
            this.SuspendUpdateDisplay();
            FillEffectFrame();
            this.ResumeUpdateDisplay();
            UpdateDisplay();
        }

        private void cmbBodyFrame_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateDisplay();
        }

        private void cmbEmotionFrame_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateDisplay();
        }

        private void cmbTamingFrame_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateDisplay();
        }

        private void cmbEffectFrames_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateDisplay();
        }

        private void cmbWeaponType_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateDisplay();
        }

        private void cmbWeaponIdx_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateDisplay();
        }

        private void cmbEar_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateDisplay();
        }

        private void ApplyRandomChairSelection()
        {
            var chair = this.avatar.Chair;
            if (chair?.CustomChairType == CustomChairType.RandomTamingMobChair)
            {
                int id = chair.RandomChairInfoNode?.FindNodeByPath(chair.RandomChair ?? string.Empty).GetValueEx<int>(0) ?? 0;
                var node = id == 0 ? null : PluginManager.FindWz(string.Format(@"Character\TamingMob\{0:D8}.img", id));
                if (node != null)
                {
                    var part = this.avatar.AddTamingPart(node, BitmapOrigin.CreateFromNode(node.FindNodeByPath("info\\icon"), PluginManager.FindWz), id, false);
                    if (part != null)
                    {
                        OnNewPartAdded(part);
                    }
                }
            }
            if (chair?.IsRandomEffectChair == true)
            {
                string forceEmotion = chair.RandomChairFace;
                if (!string.IsNullOrEmpty(forceEmotion))
                {
                    SelectEmotion(forceEmotion);
                }
                else
                {
                    SelectEmotion("default");
                }
            }
        }

        private void FillRandomChair()
        {
            this.cmbRandomChair.Items.Clear();
            var chair = this.avatar.Chair;
            foreach (var key in chair?.RandomChairKeys ?? Enumerable.Empty<string>())
            {
                this.cmbRandomChair.Items.Add(new ComboItem(key) { Tag = key });
            }
            this.cmbRandomChair.Enabled = this.cmbRandomChair.Items.Count > 0;
            if (this.cmbRandomChair.Enabled)
            {
                this.cmbRandomChair.SelectedIndex = 0;
            }
        }

        private void cmbRandomChair_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (this.avatar.Chair == null || this.cmbRandomChair.SelectedItem is not ComboItem item) return;
            string key = item.Tag as string;
            if (this.avatar.Chair.RandomChair == key) return;

            this.SuspendUpdateDisplay();
            this.avatar.Chair.RandomChair = key;
            ApplyRandomChairSelection();
            FillAvatarParts();
            this.updatingActionEffect = true;
            this.avatar.LoadEffects(AvatarCanvas.IndexChairLayer1);
            foreach (int i in new[] { AvatarCanvas.IndexChairLayer1, AvatarCanvas.IndexChairLayer2, AvatarCanvas.IndexRandomChairLayer1, AvatarCanvas.IndexRandomChairLayer2 })
            {
                FillComboItems(this.cmbActionEffects[i], this.avatar.EffectActions[i]);
                var actionItem = this.cmbActionEffects[i].SelectedItem as ComboItem;
                FillComboItems(this.cmbEffectFrames[i], actionItem == null ? Enumerable.Empty<ActionFrame>() : this.avatar.GetEffectFrames(actionItem.Text, i));
            }
            this.updatingActionEffect = false;
            SyncTamingEffect();
            this.ResumeUpdateDisplay();
            UpdateDisplay();
        }

        private void cmbGroupChair_SelectedIndexChanged(object sender, EventArgs e)
        {
            this.SuspendUpdateDisplay();
            var part = this.avatar.GroupChairChanged((Convert.ToInt32((sender as ComboBoxEx).Text) - 1).ToString());
            if (part != null)
            {
                OnNewPartAdded(part);
                FillAvatarParts();
            }
            FillEffectFrame();
            this.ResumeUpdateDisplay();
            UpdateDisplay();
        }

        private void chkBodyPlay_CheckedChanged(object sender, EventArgs e)
        {
            setBodyDelay();
        }

        public void setBodyDelay()
        {
            if (chkBodyPlay.Checked)
            {
                if (!this.timer1.Enabled)
                {
                    AnimateStart();
                }

                if (this.GetSelectedBodyFrame(out _, out var actionFrame) && actionFrame.AbsoluteDelay > 0)
                {
                    this.animator.BodyDelay = actionFrame.AbsoluteDelay;
                }
                setEffectDelay(false);
            }
            else
            {
                this.animator.BodyDelay = -1;
                setEffectDelay(true);
                TimerEnabledCheck();
            }
        }

        public void setTamingDelay()
        {
            if (chkTamingPlay.Checked)
            {
                if (!this.timer1.Enabled)
                {
                    AnimateStart();
                }

                if (this.GetSelectedTamingFrame(out _, out var actionFrame) && actionFrame.AbsoluteDelay > 0)
                {
                    this.animator.TamingDelay = actionFrame.AbsoluteDelay;
                }
                setChairDelay(false);
            }
            else
            {
                this.animator.TamingDelay = -1;
                setChairDelay(true);
                TimerEnabledCheck();
            }
        }

        public void setEffectDelay(bool init = false)
        {
            if (init)
            {
                for (int i = 0; i < this.animator.EffectDelay.Length; i++)
                {
                    if (i == AvatarCanvas.IndexChairLayer1 || i == AvatarCanvas.IndexChairLayer2
                        || i == AvatarCanvas.IndexChairEffectLayer1 || i == AvatarCanvas.IndexChairEffectLayer2
                        || i == AvatarCanvas.IndexRandomChairLayer1 || i == AvatarCanvas.IndexRandomChairLayer2)
                        continue;

                    this.animator.EffectDelay[i] = -1;
                }
            }
            else
            {
                bool effects = this.GetSelectedEffectFrames(out _, out var effectFrame);
                if (effects)
                {
                    for (int i = 0; i < effectFrame.Length; i++)
                    {
                        if (i == AvatarCanvas.IndexChairLayer1 || i == AvatarCanvas.IndexChairLayer2
                            || i == AvatarCanvas.IndexChairEffectLayer1 || i == AvatarCanvas.IndexChairEffectLayer2
                            || i == AvatarCanvas.IndexRandomChairLayer1 || i == AvatarCanvas.IndexRandomChairLayer2)
                            continue;

                        if (effectFrame[i]?.AbsoluteDelay > 0)
                        {
                            this.animator.EffectDelay[i] = effectFrame[i].AbsoluteDelay;
                        }
                    }
                }
            }
        }

        public void setChairDelay(bool init = false)
        {
            var index = new[] { AvatarCanvas.IndexChairLayer1, AvatarCanvas.IndexChairLayer2, AvatarCanvas.IndexChairEffectLayer1, AvatarCanvas.IndexChairEffectLayer2, AvatarCanvas.IndexRandomChairLayer1, AvatarCanvas.IndexRandomChairLayer2 };

            if (init)
            {
                foreach (int i in index)
                {
                    this.animator.EffectDelay[i] = -1;
                }
            }
            else
            {
                bool effects = this.GetSelectedEffectFrames(out _, out var effectFrame);
                if (effects)
                {
                    foreach (int i in index)
                    {
                        if (effectFrame[i]?.AbsoluteDelay > 0)
                        {
                            this.animator.EffectDelay[i] = effectFrame[i].AbsoluteDelay;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Body 프레임과 의자를 제외한 ItemEffect 프레임을 모두 0으로 맞춥니다.
        /// </summary>
        private void SyncBodyEffect()
        {
            if (this.cmbBodyFrame.Items.Count > 0)
            {
                this.cmbBodyFrame.SelectedIndex = 0;
            }

            for (int i = 0; i < cmbEffectFrames.Length; i++)
            {
                if (i == AvatarCanvas.IndexChairLayer1 || i == AvatarCanvas.IndexChairLayer2
                    || i == AvatarCanvas.IndexChairEffectLayer1 || i == AvatarCanvas.IndexChairEffectLayer2
                    || i == AvatarCanvas.IndexRandomChairLayer1 || i == AvatarCanvas.IndexRandomChairLayer2)
                    continue;

                if (this.cmbEffectFrames[i].Items.Count > 0)
                {
                    this.cmbEffectFrames[i].SelectedIndex = 0;
                }
            }

            setBodyDelay();
        }

        /// <summary>
        /// TamingMob 프레임과 의자의 프레임을 모두 0으로 맞춥니다.
        /// </summary>
        private void SyncTamingEffect()
        {
            var index = new[] { AvatarCanvas.IndexChairLayer1, AvatarCanvas.IndexChairLayer2, AvatarCanvas.IndexChairEffectLayer1, AvatarCanvas.IndexChairEffectLayer2, AvatarCanvas.IndexRandomChairLayer1, AvatarCanvas.IndexRandomChairLayer2 };

            if (this.cmbTamingFrame.Items.Count > 0)
            {
                this.cmbTamingFrame.SelectedIndex = 0;
            }

            foreach (int i in index)
            {
                if (this.cmbEffectFrames[i].Items.Count > 0)
                {
                    this.cmbEffectFrames[i].SelectedIndex = 0;
                }
            }

            setTamingDelay();
        }

        private void chkEmotionPlay_CheckedChanged(object sender, EventArgs e)
        {
            if (chkEmotionPlay.Checked)
            {
                if (!this.timer1.Enabled)
                {
                    AnimateStart();
                }

                if (this.GetSelectedEmotionFrame(out _, out var actionFrame) && actionFrame.AbsoluteDelay > 0)
                {
                    this.animator.EmotionDelay = actionFrame.AbsoluteDelay;
                }
            }
            else
            {
                this.animator.EmotionDelay = -1;
                TimerEnabledCheck();
            }
        }

        private void chkTamingPlay_CheckedChanged(object sender, EventArgs e)
        {
            setTamingDelay();
        }

        private void chkHairCover_CheckedChanged(object sender, EventArgs e)
        {
            avatar.HairCover = chkHairCover.Checked;
            UpdateDisplay();
        }

        private void chkHairShade_CheckedChanged(object sender, EventArgs e)
        {
            avatar.ShowHairShade = chkHairShade.Checked;
            UpdateDisplay();
        }

        private void chkShowWeaponEffect_CheckedChanged(object sender, EventArgs e)
        {
            avatar.ShowWeaponEffect = chkShowWeaponEffect.Checked;
            UpdateDisplay();
        }

        private void chkShowWeaponJumpEffect_CheckedChanged(object sender, EventArgs e)
        {
            avatar.ShowWeaponJumpEffect = chkShowWeaponJumpEffect.Checked;
            UpdateDisplay();
        }

        private void chkHideBody_CheckedChanged(object sender, EventArgs e)
        {
            avatar.HideBody = chkHideBody.Checked;
            UpdateDisplay();
        }

        private void chkApplyBRM_CheckedChanged(object sender, EventArgs e)
        {
            avatar.ApplyBRM = chkApplyBRM.Checked;
            this.avatarContainer1.ClearAllCache();
            this.avatar.ClearSkinCache();
            UpdateDisplay();
        }

        private void btnBodyFloating_Click(object sender, EventArgs e)
        {
            if (this.cmbActionBody.Items.Count <= 0 || this.avatar.Body == null || this.avatar.Head == null)
            {
                //ToastNotification.Show(this, $"캐릭터가 없습니다", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }

            var btn = sender as ButtonX;
            var curAction = this.cmbActionBody.SelectedItem.ToString();
            var nextAction = "";
            switch (curAction)
            {
                case "stand1_floating":
                    nextAction = "stand1";
                    break;
                case "stand2_floating":
                    nextAction = "stand2";
                    break;

                case "stand2":
                case "walk2":
                    nextAction = "stand2_floating";
                    break;

                default:
                    nextAction = "stand1_floating";
                    break;
            }

            var index = this.cmbActionBody.FindString(nextAction);
            if (index > -1)
            {
                this.cmbActionBody.SelectedIndex = index;
            }
            else
            {
                ToastNotification.Show(this, $"{nextAction} 동작을 찾을 수 없습니다.", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
            }
        }
        
        private void TxtCustomOrigin_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode is Keys.Left or Keys.Right or Keys.Down or Keys.Up)
            {
                e.IsInputKey = true;
            }
        }

        private void TxtCustomOrigin_KeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not DevComponents.Editors.IntegerInput input
                || !(e.KeyCode is Keys.Left or Keys.Right or Keys.Down or Keys.Up))
                return;

            int step = input.Increment;
            int dir = (input.Tag as string) == "X" ? -1 : 1;

            switch (e.KeyCode)
            {
                case Keys.Left:
                case Keys.Down:
                    dir *= -1;
                    break;

                case Keys.Right:
                case Keys.Up:
                    break;

                default:
                    return;
            }
            input.Value = Math.Min(input.MaxValue, Math.Max(input.MinValue, input.Value + step * dir));

            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        private void ChkCustomOriginObj_ValueChanged(object sender, EventArgs e)
        {
            if (FindCustomOrigin(out Point origin))
            {
                SetTxtCustomOrigin(origin);
                UpdateDisplay();
            }
        }

        private void TxtCustomOriginX_ValueChanged(object sender, EventArgs e)
        {
            int x = txtCustomOriginX.Value;

            int id = -1;
            if (this.chkCustomOriginObj0.Checked)
            {
                id = 0;
            }
            else if (this.chkCustomOriginObj1.Checked)
            {
                id = 1;
            }
            if (this.avatar.CustomOrigin.ContainsKey(id.ToString()))
            {
                var prev = this.avatar.CustomOrigin[id.ToString()];
                var next = new Point(x, prev.Y);
                this.avatar.CustomOrigin[id.ToString()] = next;
                SetTxtCustomOrigin(next);
                UpdateDisplay();
            }
        }

        private void TxtCustomOriginY_ValueChanged(object sender, EventArgs e)
        {
            int y = txtCustomOriginY.Value;

            int id = -1;
            if (this.chkCustomOriginObj0.Checked)
            {
                id = 0;
            }
            else if (this.chkCustomOriginObj1.Checked)
            {
                id = 1;
            }
            if (this.avatar.CustomOrigin.ContainsKey(id.ToString()))
            {
                var prev = this.avatar.CustomOrigin[id.ToString()];
                var next = new Point(prev.X, y);
                this.avatar.CustomOrigin[id.ToString()] = next;
                SetTxtCustomOrigin(next);
                UpdateDisplay();
            }
        }

        private bool FindCustomOrigin(out Point origin)
        {
            origin = Point.Empty;
            int id = -1;
            if (this.chkCustomOriginObj0.Checked)
            {
                id = 0;
            }
            else if (this.chkCustomOriginObj1.Checked)
            {
                id = 1;
            }
            if (this.avatar.CustomOrigin.ContainsKey(id.ToString()))
            {
                origin = this.avatar.CustomOrigin[id.ToString()];
                return true;
            }
            else
            {
                return false;
            }
        }

        private void SetTxtCustomOrigin(Point origin)
        {
            this.txtCustomOriginX.Value = origin.X;
            this.txtCustomOriginY.Value = origin.Y;
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            this.animator.Elapse(timer1.Interval);
            this.AnimateUpdate();
            int interval = this.animator.NextFrameDelay;

            if (interval <= 0)
            {
                this.timer1.Stop();
            }
            else
            {
                this.timer1.Interval = interval;
            }
        }

        private void AnimateUpdate()
        {
            this.SuspendUpdateDisplay();
            this.animator.SuspendUpdate();

            var beforeTamingFrameIdx = cmbTamingFrame.SelectedIndex;

            if (this.animator.BodyDelay == 0 && FindNextFrame(cmbBodyFrame) && this.GetSelectedBodyFrame(out _, out var bodyFrame))
            {
                this.animator.BodyDelay = bodyFrame.AbsoluteDelay;
            }

            if (this.animator.EmotionDelay == 0 && FindNextFrame(cmbEmotionFrame) && this.GetSelectedEmotionFrame(out _, out var emoFrame))
            {
                this.animator.EmotionDelay = emoFrame.AbsoluteDelay;
            }

            if (this.animator.TamingDelay == 0 && FindNextFrame(cmbTamingFrame) && this.GetSelectedTamingFrame(out _, out var tamingFrame))
            {
                this.animator.TamingDelay = tamingFrame.AbsoluteDelay;
            }

            for (int i = 0; i < this.cmbEffectFrames.Length; i++)
            {
                if (this.animator.EffectDelay[i] == 0 && FindNextFrame(cmbEffectFrames[i]) && this.GetSelectedActionFrame(cmbEffectFrames[i], out _, out var effectFrame))
                {
                    this.animator.EffectDelay[i] = effectFrame.AbsoluteDelay;
                }
            }

            this.animator.TrigUpdate();
            this.ResumeUpdateDisplay();
        }

        private void AnimateStart()
        {
            TimerEnabledCheck();
            if (timer1.Enabled)
            {
                AnimateUpdate();
            }
        }

        private void TimerEnabledCheck()
        {
            if (chkBodyPlay.Checked || chkEmotionPlay.Checked || chkTamingPlay.Checked)
            {
                if (!this.timer1.Enabled)
                {
                    this.timer1.Interval = 1;
                    this.timer1.Start();
                }
            }
            else
            {
                AnimateStop();
            }
        }

        private void AnimateStop()
        {
            chkBodyPlay.Checked = false;
            chkEmotionPlay.Checked = false;
            chkTamingPlay.Checked = false;
            this.timer1.Stop();
        }

        private bool FindNextFrame(ComboBoxEx cmbFrames)
        {
            ComboItem item = cmbFrames.SelectedItem as ComboItem;
            if (item == null)
            {
                if (cmbFrames.Items.Count > 0)
                {
                    cmbFrames.SelectedIndex = 0;
                    return true;
                }
                else
                {
                    return false;
                }
            }

            int selectedIndex = cmbFrames.SelectedIndex;
            int i = selectedIndex;
            do
            {
                i = (++i) % cmbFrames.Items.Count;
                item = cmbFrames.Items[i] as ComboItem;
                if (item != null && item.Tag is ActionFrame actionFrame && actionFrame.AbsoluteDelay > 0)
                {
                    cmbFrames.SelectedIndex = i;
                    return true;
                }
            }
            while (i != selectedIndex);

            return false;
        }

        private void btnCode_Click(object sender, EventArgs e)
        {
            var dlg = new AvatarCodeForm();
            string code = GetAllPartsTag();
            dlg.CodeText = code;
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                if (dlg.CodeText != code && !string.IsNullOrEmpty(dlg.CodeText))
                {
                    LoadCode(dlg.CodeText, dlg.LoadType);
                }
            }
        }

        private void btnMale_Click(object sender, EventArgs e)
        {
            if (this.avatar.Parts.All(part => part == null) 
                || MessageBoxEx.Show("기본 남자 캐릭터를 불러오시겠습니까?", "확인") == DialogResult.OK)
            {
                LoadCode("2000,12000,20000,30000,1040036,1060026", 0);
            }
        }

        private void btnFemale_Click(object sender, EventArgs e)
        {
            if (this.avatar.Parts.All(part => part == null)
                || MessageBoxEx.Show("기본 여자 캐릭터를 불러오시겠습니까?", "확인") == DialogResult.OK)
            {
                LoadCode("2000,12000,21000,31000,1041046,1061039", 0);
            }
        }

        private async void btnAPI_Click(object sender, EventArgs e)
        {
#if NET6_0_OR_GREATER
            if (PluginManager.FindWz(Wz_Type.Base) == null)
            {
                ToastNotification.Show(this, $"오류: Base.wz 파일을 열 수 없습니다.", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }

            var dlg = new AvatarAPIForm(APIregion);

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                var key = ((string)WcR2Config.Default.NexonOpenAPIKey).Trim();
                if (string.IsNullOrEmpty(key))
                {
                    ToastNotification.Show(this, $"설정에서 API Key를 입력해주세요.", null, 3000, eToastGlowColor.Red, eToastPosition.TopCenter);
                    return;
                }

                try
                {
                    APIregion = dlg.selectedRegion;
                    if (this.API == null || !this.API.CheckSameAPIKey(key) || !this.API.CheckRegion(APIregion))
                    {
                        this.API = new NexonOpenAPI(key, APIregion);
                    }

                    var name = dlg.CharaName;
                    var ocid = await this.API.GetCharacterOCID(name);

                    if (string.IsNullOrEmpty(ocid))
                    {
                        throw new Exception("받은 ocid가 없습니다.");
                    }

                    if (dlg.Type1)
                    {
                        await Type1(ocid);
                    }
                    else
                    {
                        await Type2(ocid);
                    }
                }
                catch (Exception ex)
                {
                    ToastNotification.Show(this, $"오류: {ex.Message}", null, 3000, eToastGlowColor.Red, eToastPosition.TopCenter);
                }
            }

            async Task Type1(string ocid) // 외형 기준
            {
                UnpackedAvatarData res = await this.API.GetAvatarResult(ocid);

                var mixFace = int.Parse(res.MixFaceRatio) != 0 ? $"+{res.MixFaceColor}*{res.MixFaceRatio}" : "";
                var mixHair = int.Parse(res.MixHairRatio) != 0 ? $"+{res.MixHairColor}*{res.MixHairRatio}" : "";

                for (int i = 0; i < this.cmbEar.Items.Count; i++)
                {
                    if ((this.cmbEar.Items[i] as ComboItem).Text == res.EarType.ToString())
                    {
                        this.cmbEar.SelectedIndex = i;
                        break;
                    }
                }

                var code = $"20{res.Skin}, 120{res.Skin + GetPrismCode(res.SkinPrismInfo)}, {res.Face + mixFace}, {res.Hair + mixHair}," +
                    $"{res.Cap + GetPrismCode(res.CapPrismInfo)}," +
                    $"{res.FaceAcc + GetPrismCode(res.FaceAccPrismInfo)}," +
                    $"{res.EyeAcc + GetPrismCode(res.EyeAccPrismInfo)}," +
                    $"{res.EarAcc + GetPrismCode(res.EarAccPrismInfo)}," +
                    $"{res.Coat + GetPrismCode(res.CoatPrismInfo)}," +
                    $"{res.Pants + GetPrismCode(res.PantsPrismInfo)}," +
                    $"{res.Shoes + GetPrismCode(res.ShoesPrismInfo)}," +
                    $"{res.Gloves + GetPrismCode(res.GlovesPrismInfo)}," +
                    $"{res.Cape + GetPrismCode(res.CapePrismInfo)}," +
                    $"{res.Shield + GetPrismCode(res.ShieldPrismInfo)}," +
                    $"{res.Weapon + GetPrismCode(res.WeaponPrismInfo)}," +
                    $"{res.CashWeapon + GetPrismCode(res.WeaponPrismInfo)}," +
                    $"{res.Ring1},{res.Ring2},{res.Ring3},{res.Ring4}," +
                    GetCustomOriginCode(res);
                LoadCode(code, 0);

                this.SuspendUpdateDisplay();
                var curAction = this.cmbActionBody.SelectedItem.ToString();
                var hand = 1;
                switch (res.WeaponMotionType)
                {
                    case 0:
                    case 1: // 한손
                        this.cmbWeaponType.SelectedIndex = this.cmbWeaponType.Items.Count > 0 ? 0 : -1;
                        break;

                    case 2: // 두손
                        hand = 2;
                        this.cmbWeaponType.SelectedIndex = this.cmbWeaponType.Items.Count > 0 ? 0 : -1;
                        break;

                    case 3: // 건
                        if (res.WeaponMotionType == 3)
                        {
                            for (int i = 0; i < this.cmbWeaponType.Items.Count; i++)
                            {
                                if ((this.cmbWeaponType.Items[i] as ComboItem).Text == "49")
                                {
                                    this.cmbWeaponType.SelectedIndex = i;
                                    break;
                                }
                            }
                        }
                        break;

                    default:
                        break;
                }
                if (Regex.Match(curAction, @"^walk").Success)
                {
                    for (int i = 0; i < this.cmbActionBody.Items.Count; i++)
                    {
                        if ((this.cmbActionBody.Items[i] as ComboItem).Text == $"walk{hand}")
                        {
                            this.cmbActionBody.SelectedIndex = i;
                            break;
                        }
                    }
                }
                else if (Regex.Match(curAction, @"^stand").Success)
                {
                    for (int i = 0; i < this.cmbActionBody.Items.Count; i++)
                    {
                        if ((this.cmbActionBody.Items[i] as ComboItem).Text == $"stand{hand}")
                        {
                            this.cmbActionBody.SelectedIndex = i;
                            break;
                        }
                    }
                }

                this.chkShowWeaponEffect.Checked = res.ShowWeaponEffect;
                this.chkShowWeaponJumpEffect.Checked = res.ShowWeaponJumpEffect;
                foreach (var item in this.itemPanel1.Items)
                {
                    if (item is AvatarPartButtonItem button && button.Tag is AvatarPart part)
                    {
                        if (part != null && part == this.avatar.Cape)
                        {
                            if (part.EffectVisible != res.ShowCapeEffect)
                            {
                                button.chkShowEffect.Checked = res.ShowCapeEffect;
                                part.EffectVisible = res.ShowCapeEffect;
                                this.avatar.EffectVisibles[11] = res.ShowCapeEffect;
                            }
                        }
                    }
                }

                // 표정 얼굴장식
                if (!string.IsNullOrEmpty(res.EmotionFaceAcc))
                {
                    Wz_Node infoRootNode = PluginManager.FindWz($@"Etc\EmotionFaceAccInfo.img");
                    Wz_Node infoNode = infoRootNode?.FindNodeByPath($@"{res.EmotionFaceAcc}\fixedEmotion") ?? null;
                    var fixedEmotion = infoNode.GetValueEx<string>("");
                    if (!string.IsNullOrEmpty(fixedEmotion))
                    {
                        var info = fixedEmotion.Split('/');
                        var emotionName = info[0];
                        var faceFrame = 0;
                        if (info.Length > 1)
                        {
                            int.TryParse(info[1], out faceFrame);
                        }

                        this.FixEmotion(emotionName, faceFrame);
                    }
                }
                this.ResumeUpdateDisplay();

                if (res.UnknownVer)
                {
                    throw new Exception($"알려지지 않은 코드 버전입니다. (버전: {res.Version})");
                }
            }

            async Task Type2(string ocid) // 장비창 기준
            {
                LoadedAvatarData res = await this.API.GetAvatarResult2(ocid);

                var skinID = FindIDFromString(res.SkinInfo["SkinName"], gender: 2);
                var faceID = FindIDFromString(res.FaceInfo["FaceName"], gender: res.Gender);
                var hairID = FindIDFromString(res.HairInfo["HairName"], gender: res.Gender);

                if (string.IsNullOrEmpty(skinID))
                {
                    throw new Exception($"캐릭터를 접속해서 갱신해주세요.");
                }

                if (!string.IsNullOrEmpty(faceID) && faceID.Length == 5)
                    faceID = faceID.Remove(2, 1).Insert(2, Array.IndexOf(AvatarCanvas.FaceColor, res.FaceInfo["BaseColor"]).ToString());
                if (!string.IsNullOrEmpty(hairID) && hairID.Length == 5)
                    hairID = hairID.Remove(4, 1).Insert(4, Array.IndexOf(AvatarCanvas.HairColor, res.HairInfo["BaseColor"]).ToString());

                var mixFace = !string.IsNullOrEmpty(res.FaceInfo["MixColor"]) ? $"+{Array.IndexOf(AvatarCanvas.FaceColor, res.FaceInfo["MixColor"])}*{res.FaceInfo["MixRate"]}" : "";
                var mixHair = !string.IsNullOrEmpty(res.HairInfo["MixColor"]) ? $"+{Array.IndexOf(AvatarCanvas.HairColor, res.HairInfo["MixColor"])}*{res.HairInfo["MixRate"]}" : "";

                LoadCode($"{skinID},{faceID + mixFace},{hairID + mixHair}", 0);
                foreach (var list in new[] { res.ItemList, res.CashBaseItemList, res.CashPresetItemList })
                {
                    if (list.Count > 0)
                        LoadCode(string.Join(",", list), 1);
                }
            }
#else
            ToastNotification.Show(this, $".NET 6.0 이상에서만 실행 가능합니다.", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
            return;
#endif
        }

#if NET6_0_OR_GREATER
        private string GetPrismCode(OpenAPI.PrismInfo prism, bool alwaysReturnCode = false)
        {
            if (prism.Valid)
            {
                if (prism.Brightness > 0 && prism.Saturation > 0 && prism.Hue >= 0)
                {
                    return $"+{prism.ColorType}h{prism.Hue}s{prism.Saturation}v{prism.Brightness}{(prism.ConvertPureBlack ? "PB" : "")}";
                }
                else
                {
                    return $"+0h0s100v100";
                }
            }
            return "";
        }

        private string GetPrismCode(OpenAPI.PrismInfoCollection prisms)
        {
            var ret = "";
            ret += GetPrismCode(prisms.Prism1, true);
            ret += GetPrismCode(prisms.Prism2);
            return ret;
        }

        private string GetCustomOriginCode(UnpackedAvatarData data)
        {
            List<string> ret = new();
            for (int i = 0; i < data.CustomOrigin.Length; i++)
            {
                CustomOriginInfo cur = data.CustomOrigin[i];
                if (cur.Valid)
                {
                    ret.Add($"co{i}x{cur.Origin.X}y{cur.Origin.Y}");
                }
            }
            return string.Join(",", ret);
        }
#endif

        private void btnReset_Click(object sender, EventArgs e)
        {
            this.avatarContainer1.ResetOrigin();
            this.avatarContainer1.Invalidate();
        }

        private void btnZoom_Click(object sender, EventArgs e)
        {
            if (this.avatar.Parts.Count(p => p != null) > 0)
            {
                this.avatarContainer1.ChangeScale();
            }
        }

        private void btnAvatarBackground_PopupOpen(object sender, PopupOpenEventArgs e)
        {
            var oldItems = this.btnAvatarBackground.SubItems.Cast<BaseItem>().Where(item => item.Tag is AvatarBackgroundInfo).ToArray();
            foreach (var item in oldItems)
            {
                this.btnAvatarBackground.SubItems.Remove(item);
                item.Dispose();
            }

            const string cosmeticPath = "UI/UIWindowCosmetic.img/prismColorUI";
            Wz_Node cosmeticNode = PluginManager.FindWz(cosmeticPath);
            Wz_Vector avatarpos = cosmeticNode?.FindNodeByPath("avatarpos").GetValueEx<Wz_Vector>(null);
            Point origin = avatarpos == null ? new Point(222, 317) : new Point(avatarpos.X, avatarpos.Y);
            var backgrounds = FindAvatarBackgrounds(cosmeticNode, cosmeticPath, "layer:preview_back", origin);
            if (backgrounds.Count == 0)
            {
                const string previewPath = "UI/UIWindow2.img/ColoringPrism/Preview";
                backgrounds = FindAvatarBackgrounds(PluginManager.FindWz(previewPath), previewPath, "", new Point(200, 290));
            }

            int insertIndex = this.btnAvatarBackground.SubItems.Count;
            foreach (var background in backgrounds)
            {
                var item = new ButtonItem
                {
                    Name = "btnAvatarBackground" + background.Index,
                    Text = "배경 " + (background.Index + 1),
                    BeginGroup = insertIndex == 2,
                    OptionGroup = "AvatarBackground",
                    Tag = background,
                };
                item.Click += AvatarBackground_Click;
                this.btnAvatarBackground.SubItems.Insert(insertIndex++, item);
            }
            UpdateAvatarBackgroundChecks();
        }

        private List<AvatarBackgroundInfo> FindAvatarBackgrounds(Wz_Node parent, string parentPath, string prefix, Point origin)
        {
            var backgrounds = new List<AvatarBackgroundInfo>();
            if (parent == null) return backgrounds;

            foreach (Wz_Node node in parent.Nodes)
            {
                if (!node.Text.StartsWith(prefix, StringComparison.Ordinal) || !int.TryParse(node.Text.Substring(prefix.Length), out int index) || index < 0) continue;
                var sourceNode = node.HandleFullUol(PluginManager.FindWz)?.GetLinkedSourceNode(PluginManager.FindWz);
                if (sourceNode?.Value is not Wz_Png) continue;

                backgrounds.Add(new AvatarBackgroundInfo
                {
                    Path = parentPath + "/" + node.Text,
                    Origin = origin,
                    Index = index
                });
            }
            return backgrounds.OrderBy(background => background.Index).ToList();
        }

        private void AvatarBackground_Click(object sender, EventArgs e)
        {
            var background = (AvatarBackgroundInfo)((ButtonItem)sender).Tag;
            if (this.avatarBackgroundPath == background.Path)
            {
                this.avatarContainer1.SetPreviewBackground(new BitmapOrigin());
                this.avatarBackgroundPath = null;
                UpdateAvatarBackgroundChecks();
                return;
            }

            Wz_Node node = PluginManager.FindWz(background.Path);
            if (node == null) return;

            BitmapOrigin image = BitmapOrigin.CreateFromNode(node, PluginManager.FindWz);
            if (image.Bitmap == null) return;

            image.Origin = background.Origin;
            this.avatarContainer1.ResetOrigin();
            this.avatarContainer1.SetPreviewBackground(image);
            this.avatarBackgroundPath = background.Path;
            UpdateAvatarBackgroundChecks();
        }

        private void btnAvatarBackgroundMosaic_Click(object sender, EventArgs e)
        {
            this.avatarContainer1.SetMosaicBackground(this.btnAvatarBackgroundMosaic.Checked);
            UpdateAvatarBackgroundChecks();
        }

        private void colorPickerAvatarBackground_SelectedColorChanged(object sender, EventArgs e)
        {
            Color color = this.colorPickerAvatarBackground.SelectedColor;
            if (color.IsEmpty) return;
            this.avatarContainer1.SetColorBackground(color);
            UpdateAvatarBackgroundChecks();
        }

        private void UpdateAvatarBackgroundChecks()
        {
            this.btnAvatarBackgroundMosaic.Checked = this.avatarContainer1.ShowMosaic;
            foreach (BaseItem item in this.btnAvatarBackground.SubItems)
            {
                if (item is ButtonItem button && item.Tag is AvatarBackgroundInfo background)
                {
                    button.Checked = this.avatarBackgroundPath == background.Path;
                }
            }
        }

        private sealed class AvatarBackgroundInfo
        {
            public string Path { get; set; }
            public Point Origin { get; set; }
            public int Index { get; set; }
        }

        private void btnSaveAsGif_Click(object sender, EventArgs e)
        {
            if (this.avatar.Body == null || this.avatar.Head == null)
            {
                MessageBoxEx.Show("캐릭터가 없습니다.");
                return;
            }

            SaveGif(sender, e, chkBodyPlay.Checked, chkEmotionPlay.Checked, chkTamingPlay.Checked);
        }

        private void SaveGif(object sender, EventArgs e, bool isBodyPlayingChecked = true, bool isEmotionPlayingChecked = true, bool isTamingPlayingChecked = true, string outputFileName = null)
        { 
            bool bodyPlaying = isBodyPlayingChecked && cmbBodyFrame.Items.Count > 1;
            bool emoPlaying = isEmotionPlayingChecked && cmbEmotionFrame.Items.Count > 1;
            bool tamingPlaying = isTamingPlayingChecked && cmbTamingFrame.Items.Count > 1;
            bool effectPlaying = (bodyPlaying || (isTamingPlayingChecked && avatar.Chair != null)) ? (GetSelectedEffectFrames(out int[] frameIndex, out ActionFrame[] actionFrame) ? true : false) : false;

            int aniCount = new[] { bodyPlaying, emoPlaying, tamingPlaying }.Count(b => b);
            int effectCount = effectPlaying ? 1 : 0;
            aniCount += effectCount; // add effect parts

            if (aniCount == 0)
            {
                this.GetSelectedBodyFrame(out int bodyFrame, out _);
                this.GetSelectedEmotionFrame(out int emoFrame, out _);
                this.GetSelectedTamingFrame(out int tamingFrame, out _);
                this.GetSelectedEffectFrames(out int[] effectFrames, out _);

                if (string.IsNullOrEmpty(outputFileName))
                {
                    // no animation is playing, save as png
                    var dlg = new SaveFileDialog()
                    {
                        Title = "Save avatar frame",
                        Filter = "PNG (*.png)|*.png|*.*|*.*",
                        FileName = string.Format("avatar{0}{1}{2}.png",
                            string.IsNullOrEmpty(avatar.ActionName) ? "" : ("_" + avatar.ActionName + "(" + bodyFrame + ")"),
                            string.IsNullOrEmpty(avatar.EmotionName) ? "" : ("_" + avatar.EmotionName + "(" + emoFrame + ")"),
                            string.IsNullOrEmpty(avatar.TamingActionName) ? "" : ("_" + avatar.TamingActionName + "(" + tamingFrame + ")"))
                    };

                    if (dlg.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    outputFileName = dlg.FileName;
                }
                else
                {
                    outputFileName += ".png";
                }

                var bone = this.avatar.CreateFrame(bodyFrame, emoFrame, tamingFrame, effectFrames);
                var frame = this.avatar.DrawFrame(bone);
                frame.Bitmap.Save(outputFileName, System.Drawing.Imaging.ImageFormat.Png);
            }
            else
            {
                // get default encoder
                var config = ImageHandlerConfig.Default;
                using var encoder = AnimateEncoderFactory.CreateEncoder(config);
                var cap = encoder.Compatibility;

                string extensionFilter = string.Join(";", cap.SupportedExtensions.Select(ext => $"*{ext}"));

                if (string.IsNullOrEmpty(outputFileName))
                {
                    var dlg = new SaveFileDialog()
                    {
                        Title = "Save avatar",
                        Filter = string.Format("{0} 지원 파일({1})|{1}|모든 파일(*.*)|*.*", encoder.Name, extensionFilter),
                        FileName = string.Format("avatar{0}{1}{2}{3}",
                        string.IsNullOrEmpty(avatar.ActionName) ? "" : ("_" + avatar.ActionName),
                        string.IsNullOrEmpty(avatar.EmotionName) ? "" : ("_" + avatar.EmotionName),
                        string.IsNullOrEmpty(avatar.TamingActionName) ? "" : ("_" + avatar.TamingActionName),
                        cap.DefaultExtension)
                    };

                    if (dlg.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    outputFileName = dlg.FileName;
                }
                else
                {
                    outputFileName += cap.DefaultExtension;
                }

                //string outputFileName = dlg.FileName;
                string framesDirName = Path.Combine(Path.GetDirectoryName(outputFileName), Path.GetFileNameWithoutExtension(outputFileName) + ".frames");
                if (config.SavePngFramesEnabled && !Directory.Exists(framesDirName))
                {
                    Directory.CreateDirectory(framesDirName);
                }

                var actPlaying = new[] { bodyPlaying, emoPlaying, tamingPlaying };
                var actFrames = new[] { cmbBodyFrame, cmbEmotionFrame, cmbTamingFrame }
                    .Select((cmb, i) =>
                    {
                        if (actPlaying[i])
                        {
                            return cmb.Items.OfType<ComboItem>().Select(cmbItem => new
                            {
                                index = int.Parse(cmbItem.Text),
                                actionFrame = cmbItem.Tag as ActionFrame,
                            }).ToArray();
                        }
                        else if (this.GetSelectedActionFrame(cmb, out var index, out var actionFrame))
                        {
                            return new[] { new { index, actionFrame } };
                        }
                        else
                        {
                            return null;
                        }
                    }).ToArray();
                var effectActFrames = cmbEffectFrames // get ActionFrame array from effect combobox
                    .Select((cmb, i) =>
                    {
                        if (effectPlaying && avatar.IsPartEffectVisible(i)) // effect playing is bounded to body playing or taming playing with Chair part
                        {
                            return cmb.Items.OfType<ComboItem>().Select(cmbItem => new
                            {
                                index = int.Parse(cmbItem.Text),
                                actionFrame = cmbItem.Tag as ActionFrame,
                            }).ToArray();
                        }
                        else if (this.GetSelectedActionFrame(cmb, out var index, out var actionFrame))
                        {
                            return new[] { new { index, actionFrame } };
                        }
                        else
                        {
                            return null;
                        }
                    }).ToArray();

                var gifLayer = new GifLayer();

                if (aniCount == 1 && !cap.IsFixedFrameRate && !effectPlaying)
                {
                    int aniActIndex = Array.FindIndex(actPlaying, b => b);
                    for (int fIdx = 0, fCnt = actFrames[aniActIndex].Length; fIdx < fCnt; fIdx++)
                    {
                        int[] actionIndices = new int[] { -1, -1, -1 };
                        int delay = 0;
                        for (int i = 0; i < actFrames.Length; i++)
                        {
                            var act = actFrames[i];
                            if (i == aniActIndex)
                            {
                                actionIndices[i] = act[fIdx].index;
                                delay = act[fIdx].actionFrame.AbsoluteDelay;
                            }
                            else if (act != null)
                            {
                                actionIndices[i] = act[0].index;
                            }
                        }
                        var bone = this.avatar.CreateFrame(actionIndices[0], actionIndices[1], actionIndices[2], null);
                        var frameData = this.avatar.DrawFrame(bone);
                        gifLayer.AddFrame(new GifFrame(frameData.Bitmap, frameData.Origin, delay));
                    }
                }
                else
                {
                    // more than 2 animating action parts, for simplicity, we use fixed frame delay.
                    actFrames = actFrames.Concat(effectActFrames).ToArray();
                    int aniLength = actFrames.Max(layer => layer == null ? 0 : layer.Sum(f => f.actionFrame.AbsoluteDelay));
                    int aniDelay = config.MinDelay;

                    // pipeline functions
                    IEnumerable<int> RenderDelay()
                    {
                        int t = 0;
                        while (t < aniLength)
                        {
                            int frameDelay = Math.Min(aniLength - t, aniDelay);
                            t += frameDelay;
                            yield return frameDelay;
                        }
                    }

                    IEnumerable<Tuple<int[], int>> GetFrameActionIndices(IEnumerable<int> delayEnumerator)
                    {
                        int[] time = new int[actFrames.Length];
                        int[] actionState = new int[actFrames.Length];
                        for (int i = 0; i < actionState.Length; i++)
                        {
                            actionState[i] = actFrames[i] != null ? (actFrames[i].Length < 1 ? -1 : 0) : -1;
                        }

                        foreach (int delay in delayEnumerator)
                        {
                            // return state
                            int[] actIndices = new int[actionState.Length];
                            for (int i = 0; i < actionState.Length; i++)
                            {
                                actIndices[i] = actionState[i] > -1 ? actFrames[i][actionState[i]].index : -1;
                            }
                            yield return Tuple.Create(actIndices, delay);

                            // update state
                            for (int i = 0; i < actionState.Length; i++)
                            {
                                if (i >= 3 ? effectPlaying : actPlaying[i])
                                {
                                    var act = actFrames[i];
                                    time[i] += delay;
                                    int frameIndex = actionState[i];
                                    if (act == null || act.Length < 1)
                                    {
                                        continue;
                                    }
                                    while (time[i] >= act[frameIndex].actionFrame.AbsoluteDelay)
                                    {
                                        time[i] -= act[frameIndex].actionFrame.AbsoluteDelay;
                                        frameIndex = (frameIndex + 1) % act.Length;
                                    }
                                    actionState[i] = frameIndex;
                                }
                            }
                        }
                    }

                    IEnumerable<Tuple<int[], int>> MergeFrames(IEnumerable<Tuple<int[], int>> frames)
                    {
                        int[] prevFrame = null;
                        int prevDelay = 0;

                        foreach (var frame in frames)
                        {
                            int[] currentFrame = frame.Item1;
                            int currentDelay = frame.Item2;

                            if (prevFrame == null)
                            {
                                prevFrame = currentFrame;
                                prevDelay = currentDelay;
                            }
                            else if (prevFrame.SequenceEqual(currentFrame))
                            {
                                prevDelay += currentDelay;
                            }
                            else
                            {
                                yield return Tuple.Create(prevFrame, prevDelay);
                                prevFrame = currentFrame;
                                prevDelay = currentDelay;
                            }
                        }

                        if (prevFrame != null)
                        {
                            yield return Tuple.Create(prevFrame, prevDelay);
                        }
                    }

                    GifFrame ApplyFrame(int[] actionIndices, int delay)
                    {
                        var bone = this.avatar.CreateFrame(actionIndices[0], actionIndices[1], actionIndices[2], actionIndices.Skip(3).ToArray());
                        var frameData = this.avatar.DrawFrame(bone);
                        return new GifFrame(frameData.Bitmap, frameData.Origin, delay);
                    }

                    // build pipeline
                    var step1 = RenderDelay();
                    var step2 = GetFrameActionIndices(step1);
                    var step3 = cap.IsFixedFrameRate ? step2 : MergeFrames(step2);
                    var step4 = step3.Select(tp => ApplyFrame(tp.Item1, tp.Item2));

                    // run pipeline
                    foreach(var gifFrame in step4)
                    {
                        gifLayer.AddFrame(gifFrame);
                    }
                }

                if (gifLayer.Frames.Count <= 0)
                {
                    MessageBoxEx.Show(this, "计算动画数据失败。", "Error");
                    return;
                }

                Rectangle clientRect = gifLayer.Frames
                    .Select(f => new Rectangle(-f.Origin.X, -f.Origin.Y, f.Bitmap.Width, f.Bitmap.Height))
                    .Aggregate((rect1, rect2) =>
                    {
                        int left = Math.Min(rect1.X, rect2.X);
                        int top = Math.Min(rect1.Y, rect2.Y);
                        int right = Math.Max(rect1.Right, rect2.Right);
                        int bottom = Math.Max(rect1.Bottom, rect2.Bottom);
                        return new Rectangle(left, top, right - left, bottom - top);
                    });

                Brush CreateBackgroundBrush()
                {
                    switch (config.BackgroundType.Value)
                    {
                        default:
                        case ImageBackgroundType.Transparent:
                            return null;
                        case ImageBackgroundType.Color:
                            return new SolidBrush(config.BackgroundColor.Value);
                        case ImageBackgroundType.Mosaic:
                            int blockSize = Math.Max(1, config.MosaicInfo.BlockSize);
                            var texture = new Bitmap(blockSize * 2, blockSize * 2);
                            using (var g = Graphics.FromImage(texture))
                            using (var brush0 = new SolidBrush(config.MosaicInfo.Color0))
                            using (var brush1 = new SolidBrush(config.MosaicInfo.Color1))
                            {
                                g.FillRectangle(brush0, 0, 0, blockSize, blockSize);
                                g.FillRectangle(brush0, blockSize, blockSize, blockSize, blockSize);
                                g.FillRectangle(brush1, 0, blockSize, blockSize, blockSize);
                                g.FillRectangle(brush1, blockSize, 0, blockSize, blockSize);
                            }
                            return new TextureBrush(texture);
                    }
                }

                using var bgBrush = CreateBackgroundBrush();
                encoder.Init(outputFileName, clientRect.Width, clientRect.Height);
                int currentFrame = 1;
                foreach (IGifFrame gifFrame in gifLayer.Frames)
                {
                    using (var bmp = new Bitmap(clientRect.Width, clientRect.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (var g = Graphics.FromImage(bmp))
                        {
                            // draw background
                            if (bgBrush != null)
                            {
                                g.FillRectangle(bgBrush, 0, 0, bmp.Width, bmp.Height);
                            }
                            gifFrame.Draw(g, clientRect);
                        }
                        if (config.SavePngFramesEnabled)
                        {
                            bmp.Save(Path.Combine(framesDirName, currentFrame.ToString().PadLeft(3, '0') + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                            currentFrame++;
                        }
                        encoder.AppendFrame(bmp, Math.Max(cap.MinFrameDelay, gifFrame.Delay));
                    }
                }
            }
        }

        private void LoadCode(string code, int loadType)
        {
            this.avatar.ClearCustomOrigin();
            //解析
            var matches = Regex.Matches(code,
                @"(?:"
                    + @"s?(?<id>\d+)"
                    + @"(?<mix>\+(?<mixColor>[0-8])\*(?<mixRate>\d{1,2}))?"
                    + @"(?<prism>(?:\+\d+h\d+s\d+v\d+(?:PB)?){0,2})"
                    + @"|"
                    + @"(?<co>co(?<coID>\d+)x(?<coX>-?\d+)y(?<coY>-?\d+))"
                + @")(?=[,\s]|$)"
            );
            if (matches.Count <= 0)
            {
                ToastNotification.Show(this, $"아이템 코드에 해당되는 아이템이 없습니다.", null, 3000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }

            if (PluginManager.FindWz(Wz_Type.Base) == null)
            {
                ToastNotification.Show(this, $"Base.wz 파일을 열 수 없습니다.", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }

            var characWz = PluginManager.FindWz(Wz_Type.Character);
            var skillWz = PluginManager.FindWz(Wz_Type.Skill);
            var itemWz = PluginManager.FindWz(Wz_Type.Item);

            //试图初始化
            if (!this.inited && !this.AvatarInit())
            {
                ToastNotification.Show(this, $"아바타 플러그인을 초기화할 수 없습니다.", null, 2000, eToastGlowColor.Red, eToastPosition.TopCenter);
                return;
            }
            var sl = this.PluginEntry.Context.DefaultStringLinker;
            if (!sl.HasValues) //生成默认stringLinker
            {
                sl.Load(PluginManager.FindWz(Wz_Type.String).GetValueEx<Wz_File>(null),
                    PluginManager.FindWz(Wz_Type.Item).GetValueEx<Wz_File>(null),
                    PluginManager.FindWz(Wz_Type.Etc).GetValueEx<Wz_File>(null),
                    PluginManager.FindWz(Wz_Type.Quest).GetValueEx<Wz_File>(null),
                    PluginManager.FindWz(Wz_Type.Reactor).GetValueEx<Wz_File>(null));
            }

            if (loadType == 0) //先清空。。
            {
                Array.Clear(this.avatar.Parts, 0, this.avatar.Parts.Length);
            }

            List<int> failList = new List<int>();

            foreach (Match m in matches)
            {
                int gearID;
                if (m.Groups["id"].Success && Int32.TryParse(m.Groups["id"].Value, out gearID))
                {
                    Wz_Node imgNode = FindNodeByGearID(characWz, gearID);
                    if (imgNode != null)
                    {
                        var part = this.avatar.AddPart(imgNode);
                        if (m.Groups["mixColor"].Success && m.Groups["mixRate"].Success && Int32.TryParse(m.Groups["mixColor"].Value, out int mixColor) && Int32.TryParse(m.Groups["mixRate"].Value, out int mixOpacity))
                        {
                            part.MixColor = mixColor;
                            part.MixOpacity = mixOpacity;
                        }
                        if (m.Groups["prism"].Success)
                        {
                            LoadCode_ApplyPrism(part, m.Groups["prism"].Value);
                        }
                        OnNewPartAdded(part);
                        continue;
                    }
                    if (m.ToString().StartsWith("s"))
                    {
                        imgNode = FindNodeBySkillID(skillWz, gearID);
                        if (imgNode != null)
                        {
                            int tamingMobID = imgNode.Nodes["vehicleID"].GetValueEx<int>(0);
                            if (tamingMobID == 0)
                            {
                                tamingMobID = PluginBase.PluginManager.FindWz(string.Format(@"Skill\RidingSkillInfo.img\{0:D7}\vehicleID", gearID)).GetValueEx<int>(0);
                            }
                            if (tamingMobID != 0)
                            {
                                var tamingMobNode = PluginBase.PluginManager.FindWz(string.Format(@"Character\TamingMob\{0:D8}.img", tamingMobID));
                                if (tamingMobNode != null)
                                {
                                    var part = this.avatar.AddTamingPart(tamingMobNode, BitmapOrigin.CreateFromNode(imgNode.Nodes["icon"], PluginBase.PluginManager.FindWz), gearID, true);
                                    if (m.Groups["prism"].Success)
                                    {
                                        LoadCode_ApplyPrism(part, m.Groups["prism"].Value);
                                    }
                                    OnNewPartAdded(part);
                                }
                            }
                            continue;
                        }
                    }
                    imgNode = FindNodeByItemID(itemWz, gearID);
                    if (imgNode != null) // should sync with OnSelectedNode2Changed()
                    {
                        bool removeTamingPart = true;
                        Wz_Vector brm = null;

                        int tamingMobID = imgNode.FindNodeByPath("info\\tamingMob").GetValueEx<int>(0);
                        if (tamingMobID == 0)
                        {
                            tamingMobID = imgNode.FindNodeByPath("info\\customChair\\self\\tamingMob").GetValueEx<int>(0);
                        }
                        if (tamingMobID != 0)
                        {
                            brm = imgNode.FindNodeByPath("info\\group\\sit\\0\\bodyRelMove").GetValueEx<Wz_Vector>(null);
                            var tamingMobNode = PluginBase.PluginManager.FindWz(string.Format(@"Character\TamingMob\{0:D8}.img", tamingMobID));
                            if (tamingMobNode != null)
                            {
                                removeTamingPart = false;

                                RemoveChairPart();
                                var part = this.avatar.AddTamingPart(tamingMobNode, BitmapOrigin.CreateFromNode(tamingMobNode.FindNodeByPath("info\\icon"), PluginBase.PluginManager.FindWz), tamingMobID, false, brm);
                                if (m.Groups["prism"].Success)
                                {
                                    LoadCode_ApplyPrism(part, m.Groups["prism"].Value);
                                }
                                OnNewPartAdded(part);
                            }
                        }

                        brm = imgNode.FindNodeByPath("info\\bodyRelMove").GetValueEx<Wz_Vector>(null);
                        bool isSitActionExists = imgNode.FindNodeByPath("info\\sitAction").GetValueEx<string>(null) != null;
                        if (gearID / 10000 == 301 || gearID / 1000 == 5204 || brm != null || isSitActionExists) // 의자 아이템, 아이템 코드나 bodyRelMove과 sitAction 속성 유무로 결정
                        {
                            bool fb = false;
                            if (brm == null)
                            {
                                fb = false;
                            }
                            else if (isSitActionExists)
                            {
                                fb = true;
                            }

                            if (removeTamingPart) RemoveTamingPart();
                            var part = this.avatar.AddChairPart(imgNode, BitmapOrigin.CreateFromNode(imgNode.FindNodeByPath("info\\icon"), PluginBase.PluginManager.FindWz), gearID, brm, fb);
                            if (m.Groups["priprismsmAll"].Success)
                            {
                                LoadCode_ApplyPrism(part, m.Groups["prism"].Value);
                            }
                            OnNewPartAdded(part);
                        }

                        if (gearID / 10000 == 501) // effect items
                        {
                            var part = this.avatar.AddEffectPart(imgNode);
                            if (m.Groups["prism"].Success)
                            {
                                LoadCode_ApplyPrism(part, m.Groups["prism"].Value);
                            }
                            OnNewPartAdded(part);
                        }
                        continue;
                    }
                    // else
                    {
                        failList.Add(gearID);
                    }
                }

                // customOrigin 세팅
                if (m.Groups["co"].Success)
                {
                    string id = m.Groups["coID"].Value;
                    int x = int.Parse(m.Groups["coX"].Value);
                    int y = int.Parse(m.Groups["coY"].Value);
                    this.avatar.CustomOrigin[id] = new Point(x, y);
                }
            }

            if (this.avatar.Longcoat != null)
            {
                if (this.avatar.Pants != null)
                {
                    this.avatar.Pants.Visible = false;
                }
                if (this.avatar.Coat != null)
                {
                    this.avatar.Coat.Visible = false;
                }
                this.avatar.Longcoat.Visible = true;
            }

            //刷新
            this.FillAvatarParts();
            this.UpdateDisplay();

            //其他提示
            if (failList.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("해당 아이템 코드를 찾을 수 없습니다");
                foreach (var gearID in failList)
                {
                    sb.Append("  ").AppendLine(gearID.ToString("D8"));
                }
                ToastNotification.Show(this, sb.ToString(), null, 4000, eToastGlowColor.Red, eToastPosition.TopCenter);
            }

        }

        private void LoadCode_ApplyPrism(AvatarPart part, string prismStr)
        {
            var prismMatches = Regex.Matches(prismStr, @"\+(\d+)h(\d+)s(\d+)v(\d+)(PB)?");
            if (prismMatches.Count >= 2)
            {
                GearType partType = Gear.GetGearType(part.ID.Value);
                if (Gear.IsWeapon(partType) || Gear.IsCashWeapon(partType))
                {
                    var prismMatch = prismMatches[1];
                    if (Int32.TryParse(prismMatch.Groups[1].Value, out int type)
                        && Int32.TryParse(prismMatch.Groups[2].Value, out int hue)
                        && Int32.TryParse(prismMatch.Groups[3].Value, out int saturation)
                        && Int32.TryParse(prismMatch.Groups[4].Value, out int brightness))
                    {
                        part.PrismData.Set(PrismDataCollection.PrismDataType.WeaponEffect, type, hue, saturation, brightness, prismMatch.Groups[5].Success);
                    }
                }
            }
            if (prismMatches.Count >= 1)
            {
                var prismMatch = prismMatches[0];
                if (Int32.TryParse(prismMatch.Groups[1].Value, out int type)
                    && Int32.TryParse(prismMatch.Groups[2].Value, out int hue)
                    && Int32.TryParse(prismMatch.Groups[3].Value, out int saturation)
                    && Int32.TryParse(prismMatch.Groups[4].Value, out int brightness))
                {
                    part.PrismData.Set(PrismDataCollection.PrismDataType.Default, type, hue, saturation, brightness, prismMatch.Groups[5].Success);
                }
            }
        }

        private Wz_Node FindNodeByGearID(Wz_Node characWz, int id)
        {
            string imgName = id.ToString("D8") + ".img";
            Wz_Node imgNode = null;

            foreach (var node1 in characWz.Nodes)
            {
                if (node1.Text.Contains("_Canvas"))
                {
                    continue;
                }

                if (node1.Text == imgName)
                {
                    imgNode = node1;
                    break;
                }
                else if (node1.Nodes.Count > 0)
                {
                    foreach (var node2 in node1.Nodes)
                    {
                        if (node2.Text == imgName)
                        {
                            imgNode = node2;
                            break;
                        }
                    }
                    if (imgNode != null)
                    {
                        break;
                    }
                }
            }

            if (imgNode != null)
            {
                Wz_Image img = imgNode.GetValue<Wz_Image>();
                if (img != null && img.TryExtract())
                {
                    return img.Node;
                }
            }

            return null;
        }

        private Wz_Node FindNodeBySkillID(Wz_Node skillWz, int id)
        {
            string idName = id.ToString();

            foreach (var node1 in skillWz.Nodes)
            {
                if (idName.StartsWith(node1.Text.Replace(".img", "")))
                {
                    Wz_Image img = node1.GetValue<Wz_Image>();
                    if (img != null && img.TryExtract())
                    {
                        if (img.Node.Nodes["skill"].Nodes.Count > 0)
                        {
                            foreach (var skillNode in img.Node.Nodes["skill"].Nodes)
                            {
                                if (skillNode.Text == idName)
                                {
                                    return skillNode;
                                }
                            }
                        }
                    }
                }
            }

            return null;
        }


        private Wz_Node FindNodeByItemID(Wz_Node itemWz, int id)
        {
            string idName = id.ToString("D8");
            Wz_Node imgNode = null;

            foreach (var node1 in itemWz.Nodes)
            {
                if (node1.Nodes.Count > 0)
                {
                    foreach (var node2 in node1.Nodes)
                    {
                        if (idName.StartsWith(node2.Text.Replace(".img", "")))
                        {
                            imgNode = node2;
                            break;
                        }
                    }
                    if (imgNode != null)
                    {
                        break;
                    }
                }
            }

            if (imgNode != null)
            {
                Wz_Image img = imgNode.GetValue<Wz_Image>();
                if (img != null && img.TryExtract())
                {
                    if (img.Node.Nodes.Count > 0)
                    {
                        foreach (var itemNode in img.Node.Nodes)
                        {
                            if (itemNode.Text == idName)
                            {
                                return itemNode;
                            }
                        }
                    }
                }
            }

            return null;
        }

        private string FindIDFromString(string name, int gender = 2)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }

            var sl = this.PluginEntry.Context.DefaultStringLinker;
            if (!sl.HasValues) //生成默认stringLinker
            {
                sl.Load(PluginManager.FindWz(Wz_Type.String).GetValueEx<Wz_File>(null),
                    PluginManager.FindWz(Wz_Type.Item).GetValueEx<Wz_File>(null),
                    PluginManager.FindWz(Wz_Type.Etc).GetValueEx<Wz_File>(null),
                    PluginManager.FindWz(Wz_Type.Quest).GetValueEx<Wz_File>(null),
                    PluginManager.FindWz(Wz_Type.Reactor).GetValueEx<Wz_File>(null));
            }

            foreach (var kv in sl.StringEqp)
            {
                if (kv.Value.Name == name)
                {
                    if (gender == 2 || ((gender + 1) & Gear.GetCosmeticGender(kv.Key)) > 0)
                    {
                        return kv.Key.ToString();
                    }
                }
            }
            return "";
        }

        private class Animator
        {
            public Animator()
            {
                this.delays = new int[3] { -1, -1, -1 };
                this.effectDelays = Enumerable.Repeat(-1, AvatarCanvas.LayerSlotLength).ToArray();
                this.suspend = false;
            }

            private int[] delays;
            private int[] effectDelays;
            private bool suspend;

            public int NextFrameDelay { get; private set; }

            public int BodyDelay
            {
                get { return this.delays[0]; }
                set
                {
                    this.delays[0] = value;
                    Update();
                }
            }

            public int EmotionDelay
            {
                get { return this.delays[1]; }
                set
                {
                    this.delays[1] = value;
                    Update();
                }
            }

            public int TamingDelay
            {
                get { return this.delays[2]; }
                set
                {
                    this.delays[2] = value;
                    Update();
                }
            }

            public int[] EffectDelay
            {
                get { return this.effectDelays; }
                set
                {
                    this.effectDelays = value;
                    Update();
                }
            }

            public void Elapse(int millisecond)
            {
                for (int i = 0; i < delays.Length; i++)
                {
                    if (delays[i] >= 0)
                    {
                        delays[i] = delays[i] > millisecond ? (delays[i] - millisecond) : 0;
                    }
                }
                for (int i = 0; i < effectDelays.Length; i++)
                {
                    if (effectDelays[i] >= 0)
                    {
                        effectDelays[i] = effectDelays[i] > millisecond ? (effectDelays[i] - millisecond) : 0;
                    }
                }
            }

            private void Update()
            {
                if (this.suspend) return;

                int nextFrame = 0;
                foreach (int delay in this.delays)
                {
                    if (delay > 0)
                    {
                        nextFrame = nextFrame <= 0 ? delay : Math.Min(nextFrame, delay);
                    }
                }
                foreach (int delay in this.effectDelays)
                {
                    if (delay > 0)
                    {
                        nextFrame = nextFrame <= 0 ? delay : Math.Min(nextFrame, delay);
                    }
                }
                this.NextFrameDelay = nextFrame;
            }

            public void SuspendUpdate()
            {
                this.suspend = true;
            }

            public void TrigUpdate()
            {
                this.suspend = false;
                Update();
            }
        }

        private void btnExportHair_Click(object sender, EventArgs e)
        {
            ExportAvatarColors(true);
        }

        private void btnExportFace_Click(object sender, EventArgs e)
        {
            ExportAvatarColors(false);
        }

        private void ExportAvatarColors(bool hair)
        {
            var originalPart = hair ? this.avatar.Hair : this.avatar.Face;
            if (this.avatar.Body == null || this.avatar.Head == null || originalPart?.ID == null)
            {
                MessageBoxEx.Show(hair ? "캐릭터 또는 헤어가 없습니다." : "캐릭터 또는 성형이 없습니다.");
                return;
            }

            bool mix = this.btnExportMix.Checked;
            using var dialog = new SaveFileDialog
            {
                Title = hair ? "헤어 내보내기" : "성형 내보내기",
                Filter = "PNG (*.png)|*.png",
                FileName = $"{(hair ? "헤어" : "성형")}_{originalPart.ID.Value}{(mix ? "_mix" : "")}.png"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            this.GetSelectedBodyFrame(out int bodyFrame, out _);
            this.GetSelectedEmotionFrame(out int emotionFrame, out _);
            this.GetSelectedTamingFrame(out int tamingFrame, out _);
            this.GetSelectedEffectFrames(out int[] effectFrames, out _);
            int partIndex = Array.IndexOf(this.avatar.Parts, originalPart);
            int multiplier = hair ? 1 : 100;
            int baseID = originalPart.ID.Value - originalPart.ID.Value / multiplier % 10 * multiplier;
            var originalCache = this.avatar.SkinCache;
            var frames = new List<BitmapOrigin>();
            var colors = new List<int>();
            this.avatar.SkinCache = new Dictionary<string, BitmapOrigin>();
            try
            {
                if (mix)
                {
                    ExportAvatarMixColors(hair, originalPart, partIndex, baseID, multiplier, bodyFrame, emotionFrame, tamingFrame, effectFrames, dialog.FileName);
                    return;
                }
                for (int color = 0; color < (hair ? 8 : 9); color++)
                {
                    int id = baseID + color * multiplier;
                    var node = PluginManager.FindWz($@"Character\{(hair ? "Hair" : "Face")}\{id:D8}.img");
                    if (node == null)
                    {
                        continue;
                    }

                    this.avatar.Parts[partIndex] = new AvatarPart(node)
                    {
                        Visible = originalPart.Visible,
                        EffectVisible = originalPart.EffectVisible,
                        PrismData = originalPart.PrismData
                    };
                    this.avatar.ClearSkinCache();
                    var frame = this.avatar.DrawFrame(this.avatar.CreateFrame(bodyFrame, emotionFrame, tamingFrame, effectFrames));
                    if (frame.Bitmap == null)
                    {
                        continue;
                    }
                    frames.Add(frame);
                    colors.Add(color);
                }

                if (frames.Count == 0)
                {
                    MessageBoxEx.Show("내보낼 수 있는 색상이 없습니다.");
                    return;
                }

                const int cellSize = 120;
                using var image = new Bitmap(frames.Count * cellSize, cellSize + cellSize / 2, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var graphics = Graphics.FromImage(image))
                {
                    DrawAvatarExportBackground(graphics, image.Size);
                    for (int i = 0; i < frames.Count; i++)
                    {
                        var cell = new Rectangle(i * cellSize, 0, cellSize, cellSize);
                        var frame = frames[i];
                        var state = graphics.Save();
                        try
                        {
                            graphics.SetClip(cell);
                            graphics.DrawImageUnscaled(frame.Bitmap, cell.X + cellSize / 2 - frame.Origin.X, cell.Bottom - cellSize / 5 - frame.Origin.Y);
                        }
                        finally
                        {
                            graphics.Restore(state);
                        }
                        cell = new Rectangle(i * cellSize, cellSize, cellSize, cellSize / 2);
                        var icon = (Bitmap)Properties.Resources.ResourceManager.GetObject($"UtilDlgEx_Mix{(hair ? "Hair" : "Lens")}_KR_BtColor_button_BtColor{colors[i]}_normal_0");
                        if (icon != null)
                        {
                            graphics.DrawImageUnscaled(icon, cell.X + (cell.Width - icon.Width) / 2, cell.Top + (cell.Height - icon.Height) / 2);
                        }
                    }
                }
                image.Save(dialog.FileName, System.Drawing.Imaging.ImageFormat.Png);
            }
            catch (Exception ex)
            {
                MessageBoxEx.Show("색상 내보내기에 실패했습니다.\r\n" + ex.Message);
            }
            finally
            {
                this.avatar.Parts[partIndex] = originalPart;
                this.avatar.ClearSkinCache();
                this.avatar.SkinCache = originalCache;
                foreach (var frame in frames)
                {
                    frame.Bitmap.Dispose();
                }
            }
        }

        private void ExportAvatarMixColors(bool hair, AvatarPart originalPart, int partIndex, int baseID, int multiplier, int bodyFrame, int emotionFrame, int tamingFrame, int[] effectFrames, string fileName)
        {
            const int cellSize = 120;
            var colors = new List<int>();
            var nodes = new Wz_Node[9];
            for (int color = 0; color < (hair ? 8 : 9); color++)
            {
                nodes[color] = PluginManager.FindWz($@"Character\{(hair ? "Hair" : "Face")}\{baseID + color * multiplier:D8}.img");
                if (nodes[color] != null)
                {
                    colors.Add(color);
                }
            }
            if (colors.Count == 0)
            {
                MessageBoxEx.Show("내보낼 수 있는 색상이 없습니다.");
                return;
            }

            int size = (colors.Count + 1) * cellSize;
            using var image = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(image))
            {
                DrawAvatarExportBackground(graphics, image.Size);
                for (int i = 0; i < colors.Count; i++)
                {
                    var icon = (Bitmap)Properties.Resources.ResourceManager.GetObject($"UtilDlgEx_Mix{(hair ? "Hair" : "Lens")}_KR_BtColor_button_BtColor{colors[i]}_normal_0");
                    if (icon != null)
                    {
                        int center = (i + 1) * cellSize + cellSize / 2;
                        graphics.DrawImageUnscaled(icon, center - icon.Width / 2, cellSize / 2 - icon.Height / 2);
                        graphics.DrawImageUnscaled(icon, cellSize / 2 - icon.Width / 2, center - icon.Height / 2);
                    }
                }

                for (int row = 0; row < colors.Count; row++)
                {
                    for (int column = row; column < colors.Count; column++)
                    {
                        this.avatar.Parts[partIndex] = new AvatarPart(nodes[colors[row]])
                        {
                            Visible = originalPart.Visible,
                            EffectVisible = originalPart.EffectVisible,
                            PrismData = originalPart.PrismData,
                            MixNodes = nodes,
                            MixColor = colors[column],
                            MixOpacity = row == column ? 0 : 50
                        };
                        this.avatar.ClearSkinCache();
                        var frame = this.avatar.DrawFrame(this.avatar.CreateFrame(bodyFrame, emotionFrame, tamingFrame, effectFrames));
                        if (frame.Bitmap == null)
                        {
                            continue;
                        }
                        using (frame.Bitmap)
                        {
                            var cell = new Rectangle((column + 1) * cellSize, (row + 1) * cellSize, cellSize, cellSize);
                            var state = graphics.Save();
                            try
                            {
                                graphics.SetClip(cell);
                                graphics.DrawImageUnscaled(frame.Bitmap, cell.X + cellSize / 2 - frame.Origin.X, cell.Bottom - (cellSize / 5) - frame.Origin.Y);
                            }
                            finally
                            {
                                graphics.Restore(state);
                            }
                        }
                    }
                }
            }
            image.Save(fileName, System.Drawing.Imaging.ImageFormat.Png);
        }

        private static void DrawAvatarExportBackground(Graphics graphics, Size size)
        {
            var config = ImageHandlerConfig.Default;
            graphics.Clear(Color.Transparent);
            if (config.BackgroundType.Value == ImageBackgroundType.Color)
            {
                graphics.Clear(config.BackgroundColor.Value);
            }
            else if (config.BackgroundType.Value == ImageBackgroundType.Mosaic)
            {
                int blockSize = Math.Max(1, config.MosaicInfo.BlockSize);
                using var texture = new Bitmap(blockSize * 2, blockSize * 2);
                using (var background = Graphics.FromImage(texture))
                using (var brush0 = new SolidBrush(config.MosaicInfo.Color0))
                using (var brush1 = new SolidBrush(config.MosaicInfo.Color1))
                {
                    background.FillRectangle(brush0, 0, 0, blockSize, blockSize);
                    background.FillRectangle(brush0, blockSize, blockSize, blockSize, blockSize);
                    background.FillRectangle(brush1, 0, blockSize, blockSize, blockSize);
                    background.FillRectangle(brush1, blockSize, 0, blockSize, blockSize);
                }
                using var brush = new TextureBrush(texture);
                graphics.FillRectangle(brush, 0, 0, size.Width, size.Height);
            }
        }

        private void btnExport_Click(object sender, EventArgs e)
        {
            ExportAvatar2(sender, e);
        }

        private void ExportAvatar2(object sender, EventArgs e)
        {
            if (this.avatar.Body == null || this.avatar.Head == null)
            {
                MessageBoxEx.Show("캐릭터가 없습니다.");
                return;
            }

            var totalCount = avatar.Actions.Count;
            IEnumerable<AvatarCommon.Action> actionEnumerator = avatar.Actions;
            if (MessageBoxEx.Show("주요 동작만 내보내겠습니까?", "확인", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                totalCount = avatar.Actions.Count(action => action.Level == 0);
                actionEnumerator = avatar.Actions.Where(action => action.Level == 0);
            }

            FolderBrowserDialog dlg = new FolderBrowserDialog();
            dlg.Description = $"내보내고자 하는 폴더를 선택하세요.\r\n - 주의 : 이 작업은 {totalCount}개의 이미지를 생성합니다.";

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                var actionIdx = cmbActionBody.SelectedIndex;
                var playingState1 = chkBodyPlay.Checked;
                var playingState2 = chkEmotionPlay.Checked;
                var playingState3 = chkTamingPlay.Checked;

                cmbActionBody.SelectedIndex = cmbActionBody.Items.Count > 0 ? 0 : -1;
                chkBodyPlay.Checked = false;
                chkEmotionPlay.Checked = false;
                chkTamingPlay.Checked = false;

                var basePath = dlg.SelectedPath;

                async Task ExportGif(string actionName)
                {
                    var beforeIdx = cmbActionBody.SelectedIndex;
                    for (int i = 0; i < cmbActionBody.Items.Count; i++)
                    {
                        ComboItem item = cmbActionBody.Items[(beforeIdx + i) % cmbActionBody.Items.Count] as ComboItem;
                        if (item != null && item.Text == actionName)
                        {
                            cmbActionBody.SelectedIndex = (beforeIdx + i) % cmbActionBody.Items.Count;
                        }
                    }
                    //SelectBodyAction(actionName);

                    string fileName = System.IO.Path.Combine(basePath, actionName.Replace('\\', '.'));

                    var tasks = new List<Task>();

                    tasks.Add(Task.Run(() =>
                    {
                        SaveGif(sender, e, true, true, true, fileName);
                    }));

                    await Task.WhenAll(tasks);
                }

                async Task ExportJob(IProgressDialogContext context, CancellationToken cancellationToken)
                {
                    //IEnumerable<AvatarCommon.Action> actionEnumerator = avatar.Actions;
                    var step1 = actionEnumerator.TakeWhile(_ => !cancellationToken.IsCancellationRequested);

                    var step2 = step1.Select(item => ExportGif(item.Name));

                    // run pipeline
                    try
                    {
                        this.Enabled = false;
                        context.ProgressMin = 0;
                        context.ProgressMax = totalCount;
                        foreach (var task in step2)
                        {
                            await task;
                            context.Progress++;
                        }
                    }
                    catch (Exception ex)
                    {
                        context.Message = $"오류: {ex.Message}";
                        throw;
                    }
                    finally
                    {
                        this.Enabled = true;
                        cmbActionBody.SelectedIndex = actionIdx;
                        chkBodyPlay.Checked = playingState1;
                        chkEmotionPlay.Checked = playingState2;
                        chkTamingPlay.Checked = playingState3;
                    }
                }

                ProgressDialog.Show(this.FindForm(), "내보내는 중...", totalCount + "개 동작 내보내는 중...", true, false, ExportJob);
            }
        }

        private void ExportAvatar(object sender, EventArgs e)
        {
            ComboItem selectedItem;
            //同步角色动作
            selectedItem = this.cmbActionBody.SelectedItem as ComboItem;
            this.avatar.ActionName = selectedItem != null ? selectedItem.Text : null;
            //同步表情
            selectedItem = this.cmbEmotion.SelectedItem as ComboItem;
            this.avatar.EmotionName = selectedItem != null ? selectedItem.Text : null;
            //同步骑宠动作
            this.avatar.TamingActionName = null;

            //获取动作帧
            this.GetSelectedBodyFrame(out int bodyFrame, out _);
            this.GetSelectedEmotionFrame(out int emoFrame, out _);
            this.GetSelectedTamingFrame(out int tamingFrame, out _);

            //获取武器状态
            selectedItem = this.cmbWeaponType.SelectedItem as ComboItem;
            this.avatar.WeaponType = selectedItem != null ? Convert.ToInt32(selectedItem.Text) : 0;

            selectedItem = this.cmbWeaponIdx.SelectedItem as ComboItem;
            this.avatar.WeaponIndex = selectedItem != null ? Convert.ToInt32(selectedItem.Text) : 0;

            if (this.avatar.ActionName == null)
            {
                MessageBoxEx.Show("캐릭터가 없습니다.");
                return;
            }

            var config = ImageHandlerConfig.Default;
            using var encoder = AnimateEncoderFactory.CreateEncoder(config);
            var cap = encoder.Compatibility;

            FolderBrowserDialog dlg = new FolderBrowserDialog();
            dlg.Description = "내보내고자 하는 폴더를 선택하세요.";

            async Task ExportGif(string actionName)
            {
                var actionFrames = avatar.GetActionFrames(actionName);
                var faceFrames = avatar.GetFaceFrames(avatar.EmotionName);
                var tamingFrames = avatar.GetTamingFrames(avatar.TamingActionName);
                var effectActions = new ActionFrame[AvatarCanvas.LayerSlotLength];
                if (emoFrame <= -1 || emoFrame >= faceFrames.Length)
                {
                    return;
                }

                Gif gif = new Gif();

                foreach (var frame in string.IsNullOrEmpty(avatar.TamingActionName) ? actionFrames : tamingFrames)
                {
                    if (frame.Delay != 0)
                    {
                        var bone = string.IsNullOrEmpty(avatar.TamingActionName) ? avatar.CreateFrame(frame, faceFrames[emoFrame], null, effectActions) : avatar.CreateFrame(actionFrames[0], faceFrames[emoFrame], frame, effectActions);
                        var bmp = avatar.DrawFrame(bone);

                        Point pos = bmp.OpOrigin;
                        pos.Offset(frame.Flip ? new Point(-frame.Move.X, frame.Move.Y) : frame.Move);
                        GifFrame f = new GifFrame(bmp.Bitmap, new Point(-pos.X, -pos.Y), Math.Abs(frame.Delay));
                        gif.Frames.Add(f);
                    }
                }

                string fileName = System.IO.Path.Combine(dlg.SelectedPath, actionName.Replace('\\', '.') + cap.DefaultExtension);

                var tasks = new List<Task>();

                tasks.Add(Task.Run(() =>
                {
                    using var encoder = AnimateEncoderFactory.CreateEncoder(config);
                    encoder.Init(fileName, gif.GetRect().Width, gif.GetRect().Height);
                    gif.SaveGif(encoder, fileName, Color.Transparent);
                }));

                await Task.WhenAll(tasks);
            }

            async Task ExportJob(IProgressDialogContext context, CancellationToken cancellationToken)
            {
                IEnumerable<AvatarCommon.Action> actionEnumerator = avatar.Actions;
                var step1 = actionEnumerator.TakeWhile(_ => !cancellationToken.IsCancellationRequested);

                var step2 = step1.Select(item => ExportGif(item.Name));

                // run pipeline
                try
                {
                    this.Enabled = false;
                    context.ProgressMin = 0;
                    context.ProgressMax = avatar.Actions.Count;
                    foreach (var task in step2)
                    {
                        await task;
                        context.Progress++;
                    }
                }
                catch (Exception ex)
                {
                    context.Message = $"오류: {ex.Message}";
                    throw;
                }
                finally
                {
                    this.Enabled = true;
                }
            }

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                ProgressDialog.Show(this.FindForm(), "내보내는 중...", avatar.Actions.Count + " 동작 내보내는 중...", true, false, ExportJob);
            }
        }
    }
}
