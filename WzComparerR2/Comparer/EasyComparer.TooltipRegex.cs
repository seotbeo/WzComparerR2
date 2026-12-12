using System;
using System.Text.RegularExpressions;

namespace WzComparerR2.Comparer
{
    public partial class EasyComparer
    {
        private static readonly Regex ActionDelayRegex = new Regex(@"^Character\\00002000\.img\\([^\\]+)\\\d+\\delay", RegexOptions.Compiled);
        private static readonly Regex SkillAttackInfoRegex = new Regex(@"^Skill\d*\\\d+\.img\\skill\\(\d+)\\common\\attackInfo\\(\d+)\\(.+)", RegexOptions.Compiled);
        private static readonly Regex SkillCommonRegex = new Regex(@"^Skill\d*\\\d+\.img\\skill\\(\d+)\\(common|masterLevel|combatOrders|action|isPetAutoBuff|isSequenceOn|BGM|blockInBossFieldset).*", RegexOptions.Compiled);
        private static readonly Regex SkillEntryRegex = new Regex(@"^Skill\d*\\\d+\.img\\skill\\(\d+)$", RegexOptions.Compiled);
        private static readonly Regex SkillIconRegex = new Regex(@"^Skill\\_Canvas\\\d+\.img\\skill\\(\d+)\\(icon)$", RegexOptions.Compiled);
        private static readonly Regex SkillLevelRegex = new Regex(@"^Skill\d*\\\d+\.img\\skill\\(\d+)\\level\\\d+\\.*", RegexOptions.Compiled);

        private static readonly Regex ItemEntryRegex = new Regex(@"^Item\\(?:Cash|Consume|Etc|Install)\\\d+\.img\\(\d+)$", RegexOptions.Compiled);
        private static readonly Regex ItemIconRegex = new Regex(@"^Item\\(?:Cash|Consume|Etc|Install)\\_Canvas\\\d+\.img\\(\d+)\\info\\(icon)$", RegexOptions.Compiled);
        private static readonly Regex PetEntryRegex = new Regex(@"^Item\\(?:Pet)\\(\d+)\.img$", RegexOptions.Compiled);
        private static readonly Regex PetIconRegex = new Regex(@"^Item\\(?:Pet)\\_Canvas\\(\d+)\.img\\info\\(icon)$", RegexOptions.Compiled);

        private static readonly Regex GearEntryRegex = new Regex(@"^Character\\.+?\\(\d+)\.img$", RegexOptions.Compiled);
        private static readonly Regex GearInfoRegex = new Regex(@"^Character\\.+?\\(\d+)\.img\\info\\(tradeBlock|tradeAvailable|tuc[^\\]*|inc[^\\]*|Etuc|CuttableCount)$", RegexOptions.Compiled);
        private static readonly Regex GearIconRegex = new Regex(@"^Character\\.+?\\_Canvas\\(\d+)\.img\\info\\(icon)$", RegexOptions.Compiled);

        private static readonly Regex MapEntryRegex = new Regex(@"^Map\\Map\\Map\d\\(\d+)\.img$", RegexOptions.Compiled);
        private static readonly Regex MapIconRegex = new Regex(@"^Map\\Map\\Map\d\\_Canvas\\(\d+)\.img\\miniMap\\(canvas)$", RegexOptions.Compiled);
        private static readonly Regex MapInfoRegex = new Regex(@"^Map\\Map\\Map\d\\(\d+)\.img\\info\\(barrier|barrierArc|barrierAut).*", RegexOptions.Compiled);
        private static readonly Regex MapLocationRegex = new Regex(@"^Etc\\MapObjectInfo\.img\\(\d+)\\.*", RegexOptions.Compiled);

        private static readonly Regex MobEntryRegex = new Regex(@"^Mob\\(\d+)\.img$", RegexOptions.Compiled);
        private static readonly Regex MobInfoRegex = new Regex(@"^Mob\\(\d+)\.img\\info\\([^\\]+)$", RegexOptions.Compiled);
        private static readonly Regex MobLocationRegex = new Regex(@"^Etc\\MobLocation\.img\\(\d+)\\.*", RegexOptions.Compiled);
        private static readonly Regex MobWorldArchiveRegex = new Regex(@"^Etc\\worldArchive\.img\\collectionInfo\\\d+\\\d+\\mob\\\d+\\desc$", RegexOptions.Compiled);

        private static readonly Regex NpcEntryRegex = new Regex(@"^Npc\\(\d+)\.img$", RegexOptions.Compiled);
        private static readonly Regex NpcLocationRegex = new Regex(@"^Etc\\NpcLocation\.img\\(\d+)\\.*[^\\]$", RegexOptions.Compiled);
        private static readonly Regex NpcWorldArchiveRegex = new Regex(@"^Etc\\worldArchive\.img\\collectionInfo\\\d+\\\d+\\npc\\\d+\\desc$", RegexOptions.Compiled);

        private static readonly Regex QuestDataEntryRegex = new Regex(@"^Quest\\QuestData\\(\d+)\.img$", RegexOptions.Compiled);
        private static readonly Regex QuestInfoEntryRegex = new Regex(@"^Quest\\QuestInfo\.img\\(\d+)$", RegexOptions.Compiled);

        private static readonly Regex AchievementEntryRegex = new Regex(@"^Etc\\Achievement\\AchievementData\\(\d+)\.img$", RegexOptions.Compiled);
        private static readonly Regex AchievementInfoRegex = new Regex(@"^Etc\\Achievement\\AchievementData\\(\d+)\.img\\info\\(name|desc|difficulty|score|mainCategory).*$", RegexOptions.Compiled);
        private static readonly Regex AchievementMissionRegex = new Regex(@"^Etc\\Achievement\\AchievementData\\(\d+)\.img\\mission\\\d+\\(name).*$", RegexOptions.Compiled);
        private static readonly Regex AchievementRewardRegex = new Regex(@"^Etc\\Achievement\\AchievementData\\(\d+)\.img\\reward\\0\\(desc).*$", RegexOptions.Compiled);

        private static readonly TooltipStringRegexes WzTooltipStringRegexes = new TooltipStringRegexes(false, null);
        private readonly TooltipStringRegexes[] unityTooltipStringRegexes = new TooltipStringRegexes[2];
        private readonly string[] unityTooltipRegexLanguages = new string[2];

        private void InitializeUnityTooltipRegexes(int sourceIndex, string language)
        {
            this.unityTooltipRegexLanguages[sourceIndex] = language;
            this.unityTooltipStringRegexes[sourceIndex] = new TooltipStringRegexes(true, language);
        }

        private TooltipStringRegexes GetTooltipStringRegexes(bool isUnityClient, int sourceIndex = 0)
        {
            if (!isUnityClient)
            {
                return WzTooltipStringRegexes;
            }
            return this.unityTooltipStringRegexes[sourceIndex] ??=
                new TooltipStringRegexes(true, this.unityTooltipRegexLanguages[sourceIndex]);
        }

        private sealed class TooltipStringRegexes
        {
            public TooltipStringRegexes(bool isUnityClient, string language)
            {
                string prefix = @"^String\\";
                if (isUnityClient && !string.IsNullOrWhiteSpace(language) && language != "기본")
                {
                    prefix += "(?i:" + Regex.Escape(language) + @")\\";
                }
                this.Skill = new Regex(prefix + @"Skill\.img\\(\d+).*", RegexOptions.Compiled);
                this.Item = new Regex(prefix + (isUnityClient ? @"(?:(?<unityItem>Item)|Cash|Consume|Etc|Ins|Pet)\.img\\(?:.+?\\)?(\d+).*" : @"(?:Cash|Consume|Etc|Ins|Pet)\.img\\(?:.+?\\)?(\d+).*"), RegexOptions.Compiled);
                this.Gear = new Regex(prefix + (isUnityClient ? @"(?:(?<unityItem>Item)\.img\\|Eqp\.img\\Eqp\\(?:.+?\\)?)(\d+).*" : @"Eqp\.img\\Eqp\\(?:.+?\\)?(\d+).*"), RegexOptions.Compiled);
                this.Map = new Regex(prefix + (isUnityClient ? @"Map\.img\\(\d+)\\(streetName|mapName).*" : @"Map\.img\\.+?\\(\d+)\\(streetName|mapName).*"), RegexOptions.Compiled);
                this.Mob = new Regex(prefix + @"Mob\.img\\(\d+)\\(name).*", RegexOptions.Compiled);
                this.Npc = new Regex(prefix + @"Npc\.img\\(\d+)\\(name).*", RegexOptions.Compiled);
            }

            public Regex Skill { get; }
            public Regex Item { get; }
            public Regex Gear { get; }
            public Regex Map { get; }
            public Regex Mob { get; }
            public Regex Npc { get; }
        }
    }
}
