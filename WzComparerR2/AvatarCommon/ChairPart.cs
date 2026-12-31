using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using WzComparerR2.WzLib;

namespace WzComparerR2.AvatarCommon
{
    public class ChairPart : AvatarPart
    {
        public ChairPart(Wz_Node node, BitmapOrigin forceIcon, int forceID, bool isSkill) : base(node, forceIcon, forceID, isSkill)
        {
            this.ForceAction = false;
            this.GroupCount = 0;
            this.GroupTamingID = new List<int>();
            this.GroupBodyRelMove = new List<Wz_Vector>();
            this.CustomChairAvatarScale = 100;
        }

        public Wz_Node GroupActionNode { get; set; }
        public int GroupCount { get; set; }
        public List<int> GroupTamingID { get; set; }
        public List<Wz_Vector> GroupBodyRelMove { get; set; }

        public Wz_Node CustomChairInfoNode { get; set; }
        public CustomChairType CustomChairType { get; set; }

        public int CustomChairAvatarScale { get; set; }

        public Point MirrorAvatarPosition { get; set; }

        public Wz_Node RandomChairInfoNode { get; private set; }
        public IEnumerable<Wz_Node> RandomChairNodes
        {
            get
            {
                return (this.RandomChairInfoNode?.Nodes ?? Enumerable.Empty<Wz_Node>()).Where(node => int.TryParse(node.Text, out _)).OrderBy(node => int.Parse(node.Text));
            }
        }
        public string RandomChair { get; set; }
        public bool IsRandomEffectChair
        {
            get
            {
                return this.CustomChairType == CustomChairType.RandomEffectChair || this.CustomChairType == CustomChairType.RandomEffectBGMChair;
            }
        }
        public IEnumerable<string> RandomChairKeys
        {
            get
            {
                if (this.IsRandomEffectChair)
                {
                    return this.Node.Nodes.Where(node => node.Text.StartsWith("randEffect") && int.TryParse(node.Text.Substring(10), out _))
                        .Select(node => node.Text.Substring(10))
                        .Concat(new[] { "0" })
                        .Distinct()
                        .OrderBy(key => int.Parse(key));
                }
                return this.RandomChairNodes.Select(node => node.Text);
            }
        }
        public Wz_Node ChairEffectNode
        {
            get
            {
                if (this.IsRandomEffectChair)
                {
                    if (this.RandomChair == "0")
                    {
                        return this.Node;
                    }
                    return this.Node.FindNodeByPath("randEffect" + this.RandomChair).ResolveUol();
                }
                return this.Node;
            }
        }
        public Wz_Node RandomChairNode
        {
            get
            {
                if (this.CustomChairType == CustomChairType.RandomChair)
                {
                    return this.RandomChairInfoNode?.FindNodeByPath(this.RandomChair ?? string.Empty).ResolveUol();
                }
                return null;
            }
        }
        public string RandomChairFace
        {
            get
            {
                if (this.IsRandomEffectChair)
                {
                    return this.Node.FindNodeByPath("info\\randEffect\\" + this.RandomChair + "\\face").GetValueEx<string>(null);
                }
                return null;
            }
        }

        public bool ForceAction { get; set; }
        public bool SitRight { get; private set; }

        protected override void LoadInfo()
        {
            base.LoadInfo();

            Wz_Node infoNode = this.Node.FindNodeByPath("info").ResolveUol();
            if (infoNode == null)
            {
                return;
            }

            foreach (var node in infoNode.Nodes)
            {
                switch (node.Text)
                {
                    case "sitRight":
                        this.SitRight = node.GetValueEx<int>(0) != 0;
                        break;
                }
            }
        }

        public void LoadGroupChairInfo()
        {
            this.GroupActionNode = this.GetGroupNode();
            this.GroupCount = this.CheckGroupChairCount(this.GroupActionNode);
            this.LoadGroupTaming();
        }

        /// <summary>
        /// 의자 아이템이 다인 의자인지 확인합니다.
        /// </summary>
        /// <returns>다인 의자의 정보가 담긴 Wz_Node. (sit 또는 mainUser)</returns>
        private Wz_Node GetGroupNode()
        {
            foreach (var child in this.Node.FindNodeByPath("info").Nodes ?? Enumerable.Empty<Wz_Node>())
            {
                if (Regex.Match(child.Text, "group", RegexOptions.IgnoreCase).Success)
                {
                    foreach (var groupNode in child.Nodes ?? Enumerable.Empty<Wz_Node>())
                    {
                        foreach (var dir in new[] { "sit", "mainUser" })
                        {
                            if (groupNode.Text.Contains(dir))
                            {
                                return groupNode;
                            }
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// 다인 의자의 최대 인원 수를 찾습니다.
        /// </summary>
        private int CheckGroupChairCount(Wz_Node groupNode)
        {
            return groupNode?.Nodes?.Count ?? 0;
        }

        public void LoadCustomChairInfo()
        {
            this.CustomChairInfoNode = this.GetCustomChairInfoNode();
            if (this.CustomChairInfoNode != null)
            {
                string typeName = this.CustomChairInfoNode?.FindNodeByPath("type").GetValueEx<string>(string.Empty);
                if (!string.IsNullOrEmpty(typeName) && char.IsDigit(typeName[0]))
                {
                    typeName = "_" + typeName;
                }
                if (Enum.TryParse<CustomChairType>(typeName, true, out var type))
                {
                    this.CustomChairType = type;
                }

                switch (this.CustomChairType)
                {
                    case CustomChairType.ScaleAvatarChair:
                        this.CustomChairAvatarScale = this.CustomChairInfoNode.FindNodeByPath("scaleAvatar\\scale").GetValueEx<int>(100);
                        break;

                    case CustomChairType.MirrorChair:
                        int x = this.CustomChairInfoNode.FindNodeByPath("mirrorChairInfo\\avatarPosX").GetValueEx<int>(0);
                        int y = this.CustomChairInfoNode.FindNodeByPath("mirrorChairInfo\\avatarPosY").GetValueEx<int>(0);
                        this.MirrorAvatarPosition = new Point(x, y);
                        break;

                    case CustomChairType.RandomEffectChair:
                    case CustomChairType.RandomEffectBGMChair:
                        this.RandomChair = this.RandomChairKeys.FirstOrDefault();
                        break;

                    case CustomChairType.RandomTamingMobChair:
                        this.RandomChairInfoNode = this.Node.FindNodeByPath("info\\tamingMob").ResolveUol();
                        this.RandomChair = this.RandomChairKeys.FirstOrDefault();
                        break;

                    case CustomChairType.RandomChair:
                        this.RandomChairInfoNode = this.CustomChairInfoNode.FindNodeByPath("randomChairInfo").ResolveUol();
                        this.RandomChair = this.RandomChairNodes.FirstOrDefault()?.Text;
                        break;
                }
            }
        }

        private Wz_Node GetCustomChairInfoNode()
        {
            foreach (var child in this.Node.FindNodeByPath("info").Nodes ?? Enumerable.Empty<Wz_Node>())
            {
                if (string.Equals(child.Text, "customChair", StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
        }

        public void LoadGroupTaming()
        {
            if (this.GroupActionNode != null)
            {
                this.GroupTamingID.Clear();
                this.GroupBodyRelMove.Clear();
                for (int i = 0; i <= Convert.ToInt32(this.GroupCount); i++)
                {
                    var groupNode = this.GroupActionNode.FindNodeByPath(i.ToString());
                    if (groupNode != null)
                    {
                        int tamingMobID = groupNode.FindNodeByPath("tamingMobM")?.GetValueEx<int>(0)
                        ?? groupNode.FindNodeByPath("tamingMobF")?.GetValueEx<int>(0)
                        ?? groupNode.FindNodeByPath("tamingMob")?.GetValueEx<int>(0) ?? 0;
                        var brm = groupNode.FindNodeByPath("bodyRelMove").GetValueEx<Wz_Vector>(null);

                        this.GroupTamingID.Add(tamingMobID);
                        this.GroupBodyRelMove.Add(brm);
                    }
                }
            }
        }

        public void LoadChairEffectNode()
        {
            this.EffectNode = (this.ID / 10000 == 301) ? PluginBase.PluginManager.FindWz("Effect/ItemEff.img/" + this.ID) : this.EffectNode;
        }

        public Wz_Vector GetBodyRelMove(int groupIndex)
        {
            if (this.IsRandomEffectChair)
            {
                Wz_Node randomEffectNode = this.Node.FindNodeByPath("info\\randEffect\\" + this.RandomChair).ResolveUol();
                Wz_Vector randomBrm = randomEffectNode?.FindNodeByPath("bodyRelMove").GetValueEx<Wz_Vector>(null);
                if (randomBrm != null)
                {
                    return randomBrm.Clone();
                }
            }
            if (groupIndex >= 0 && groupIndex < this.GroupBodyRelMove.Count)
            {
                Wz_Vector src = this.GroupBodyRelMove[groupIndex];
                if (src != null)
                {
                    return src.Clone();
                }
            }
            return null;
        }
    }

    public enum CustomChairType
    {
        Unsupported = 0,
        _2019RollingHouseChair,
        AndroidChair,
        BgmSelectionChair,
        CelebChair,
        CharLvChair,
        ClipChair,
        CollectionCardChair,
        DummyAvatarChair,
        EventPointChair,
        EventPointCloneChair,
        EventPointGenderlyChair,
        FieldObjectChair,
        FlipXYChair,
        GroupCustomChair,
        HashTagChair,
        IdentityChair,
        IdolChair,
        MannequinChair,
        MirrorChair,
        OutfitVoteChair,
        PetChair,
        PopButtonChair,
        PopChair,
        RandomChair,
        RandomBGMChair,
        RandomEffectChair,
        RandomEffectBGMChair,
        RandomTamingMobChair,
        RollingHouseChair,
        RotatedSleepingBagChair,
        ScaleAvatarChair,
        ScoreChair,
        ShowcaseChair,
        StageChair,
        StarForceChair,
        TimeChair,
        TimeExpGiftEventChair,
        TrickOrTreatChair,
        WasteChair,
        WsrChair,
        YetiChair,
    }
}
