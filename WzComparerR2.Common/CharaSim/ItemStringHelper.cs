using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WzComparerR2.CharaSim
{
    public static class ItemStringHelper
    {
        /// <summary>
        /// 获取怪物category属性对应的类型说明。
        /// </summary>
        /// <param Name="category">怪物的category属性的值。</param>
        /// <returns></returns>
        public static string GetMobCategoryName(int category)
        {
            switch (category)
            {
                case 0: return "无形态";
                case 1: return "동물형";
                case 2: return "식물형";
                case 3: return "어류형";
                case 4: return "파충류형";
                case 5: return "정령형";
                case 6: return "악마형";
                case 7: return "불사형";
                case 8: return "무형";
                default: return null;
            }
        }

        public static string GetGearPropString(GearPropType propType, long value)
        {
            return GetGearPropString(propType, value, 0);
        }

        /// <summary>
        /// 获取GearPropType所对应的文字说明。
        /// </summary>
        /// <param Name="propType">表示装备属性枚举GearPropType。</param>
        /// <param Name="Value">表示propType属性所对应的值。</param>
        /// <returns></returns>
        public static string GetGearPropString(GearPropType propType, long value, int signFlag)
        {

            string sign;
            switch (signFlag)
            {
                default:
                case 0: //默认处理符号
                    sign = value > 0 ? "+" : null;
                    break;

                case 1: //固定加号
                    sign = "+";
                    break;

                case 2: //无特别符号
                    sign = "";
                    break;
            }
            switch (propType)
            {
                case GearPropType.incSTR: return "STR : " + sign + value;
                case GearPropType.incSTRr: return "STR : " + sign + value + "%";
                case GearPropType.incDEX: return "DEX : " + sign + value;
                case GearPropType.incDEXr: return "DEX : " + sign + value + "%";
                case GearPropType.incINT: return "INT : " + sign + value;
                case GearPropType.incINTr: return "INT : " + sign + value + "%";
                case GearPropType.incLUK: return "LUK : " + sign + value;
                case GearPropType.incLUKr: return "LUK : " + sign + value + "%";
                case GearPropType.incAllStat: return "올스탯 : " + sign + value;
                case GearPropType.statR: return "올스탯 : " + sign + value + "%";
                case GearPropType.incMHP: return "최대 HP : " + sign + value;
                case GearPropType.incMHPr: return "최대 HP : " + sign + value + "%";
                case GearPropType.incMMP: return "최대 MP : " + sign + value;
                case GearPropType.incMMPr: return "최대 MP : " + sign + value + "%";
                case GearPropType.incMDF: return "MaxDF : " + sign + value;
                case GearPropType.incPAD: return "공격력 : " + sign + value;
                case GearPropType.incWAT: return "공격력 : " + sign + value;
                case GearPropType.incPADr: return "공격력 : " + sign + value + "%";
                case GearPropType.incMAD: return "마력 : " + sign + value;
                case GearPropType.incMADr: return "마력 : " + sign + value + "%";
                case GearPropType.incPDD: return "방어력 : " + sign + value;
                case GearPropType.incPDDr: return "방어력 : " + sign + value + "%";
                //case GearPropType.incMDD: return "마법방어력 : " + sign + value;
                //case GearPropType.incMDDr: return "마법방어력 : " + sign + value + "%";
                //case GearPropType.incACC: return "명중치 : " + sign + value;
                //case GearPropType.incACCr: return "명중치 : " + sign + value + "%";
                //case GearPropType.incEVA: return "회피치 : " + sign + value;
                //case GearPropType.incEVAr: return "회피치 : " + sign + value + "%";
                case GearPropType.incSpeed: return "이동속도 : " + sign + value;
                case GearPropType.incJump: return "점프력 : " + sign + value;
                case GearPropType.incCraft: return "손재주 : " + sign + value;
                case GearPropType.damR:
                case GearPropType.incDAMr: return "데미지 : " + sign + value + "%";
                case GearPropType.incCr:
                case GearPropType.incCRT: return "크리티컬 확률 : " + sign + value + "%";
                case GearPropType.incCDr:
                case GearPropType.incCRD: return "크리티컬 데미지 : " + sign + value + "%";
                case GearPropType.knockback: return "직접 타격시 " + value + "%의 확률로 넉백";
                case GearPropType.incPVPDamage: return "대난투 시 추가 공격력 " + sign + " " + value;
                case GearPropType.incPQEXPr: return "파티퀘스트 경험치 " + value + "% 증가";
                case GearPropType.incEXPr: return "추가 경험치 : " + sign + value + "%";
                case GearPropType.incBDR:
                case GearPropType.bdR: return "보스 몬스터 공격 시 데미지 +" + value + "%";
                case GearPropType.incIMDR:
                case GearPropType.imdR: return "몬스터 방어율 무시 : +" + value + "%";
                //case GearPropType.limitBreak:return "伤害上限突破至" + ToCJKNumberExpr(value) + "。";
                case GearPropType.reduceReq: return "착용 레벨 감소 : - " + value;
                case GearPropType.nbdR: return "일반 몬스터 공격 시 데미지 : +" + value + "%";

                case GearPropType.only: return value == 0 ? null : "중복 소지 불가";
                case GearPropType.tradeBlock: return value == 0 ? null : "교환 불가";
                case GearPropType.equipTradeBlock: return value == 0 ? null : "장착 시 교환 불가";
                case GearPropType.accountSharable: return value == 0 ? null : "월드 내 나의 캐릭터 간 이동만 가능";
                case GearPropType.sharableOnce: return value == 0 ? null : "월드 내 나의 캐릭터 간 1회 이동 가능\n(이동 후 교환불가)";
                case GearPropType.onlyEquip: return value == 0 ? null : "중복 장착 불가";
                case GearPropType.notExtend: return value == 0 ? null : "유효기간 연장 불가";
                case GearPropType.accountSharableAfterExchange: return value == 0 ? null : "1회 교환 가능\n(거래 후 월드 내 나의 캐릭터 간 이동만 가능)";
                case GearPropType.noPrism: return value == 0 ? null : "염색하기 불가";
                case GearPropType.mintable: return value == 0 ? null : "민팅 가능";
                case GearPropType.tradeAvailable:
                    switch (value)
                    {
                        case 1: return "#c카르마의 가위 또는 실버 카르마의 가위를 사용하면 1회 교환이 가능하게 할 수 있습니다.#";
                        case 2: return "#c플래티넘 카르마의 가위를 사용하면 1회 교환이 가능하게 할 수 있습니다.#";
                        default: return null;
                    }
                case GearPropType.accountShareTag:
                    switch (value)
                    {
                        case 1: return "#c쉐어 네임 텍을 사용하면 월드 내 나의 캐릭터 간 1회 이동할 수 있습니다.#";
                        default: return null;
                    }
                case GearPropType.noPotential: return value == 0 ? null : "잠재능력 설정 불가";
                case GearPropType.fixedPotential: return value == 0 ? null : "잠재능력 재설정 불가";
                case GearPropType.superiorEqp: return value == 0 ? null : "아이템 강화 성공시 더욱 높은 효과를 받을 수 있습니다.";
                case GearPropType.nActivatedSocket: return value == 0 ? null : "#c可以镶嵌星岩#";
                case GearPropType.jokerToSetItem: return value == 0 ? null : "#c3개 이상 착용하고 있는 모든 세트 아이템에 포함되는 럭키 아이템! (단, 2개 이상의 럭키 아이템 착용 시 1개만 효과 적용.)#";
                case GearPropType.abilityTimeLimited: return value == 0 ? null : "기간 한정 능력치";
                case GearPropType.blockGoldHammer: return value == 0 ? null : "황금망치 사용 불가";
                case GearPropType.colorvar: return value == 0 ? null : "#c该装备可通过染色颜料来变更颜色.#";
                case GearPropType.cantRepair: return value == 0 ? null : "수리 불가";
                case GearPropType.noLookChange: return value == 0 ? null : "훈장 신비의 모루 사용 불가";
                case GearPropType.reissueBan: return value == 0 ? null : "재발급 불가";

                case GearPropType.incAllStat_incMHP25: return "올스탯: " + sign + value + ", 최대 HP : " + sign + (value * 25);
                case GearPropType.incAllStat_incMHP50_incMMP50: return "올스탯: " + sign + value + ", 최대 HP / 최대 MP : " + sign + (value * 50);
                case GearPropType.incMHP_incMMP: return "최대 HP / 최대 MP : " + sign + value;
                case GearPropType.incMHPr_incMMPr: return "최대 HP / 최대 MP : " + sign + value + "%";
                case GearPropType.incPAD_incMAD:
                case GearPropType.incAD: return "공격력 / 마력 : " + sign + value;
                case GearPropType.incPDD_incMDD: return "방어력 : " + sign + value;
                //case GearPropType.incACC_incEVA: return "명중치 / 회피치：" + sign + value;

                case GearPropType.incARC: return "ARC : " + sign + value;
                case GearPropType.incAUT: return "AUT : " + sign + value;

                case GearPropType.Etuc: return "익셉셔널 강화가 가능합니다. (최대 : " + value + "회)";
                case GearPropType.CuttableCount: return "가위 사용 가능 횟수：" + value + "회";
                default: return null;
            }
        }

        public static string[] GetGearPropString22(GearPropType propType, long value)
        {
            return GetGearPropString22(propType, value, 0);
        }

        public static string[] GetGearPropString22(GearPropType propType, long value, int signFlag)
        {
            string[] res = new string[2];
            string sign;
            switch (signFlag)
            {
                default:
                case 0: //默认处理符号
                    sign = value > 0 ? "+" : null;
                    break;

                case 1: //固定加号
                    sign = "+";
                    break;

                case 2: //无特别符号
                    sign = "";
                    break;
            }
            switch (propType)
            {
                case GearPropType.incSTR:
                    res[0] = "STR";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incSTRr:
                    res[0] = "STR";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incDEX:
                    res[0] = "DEX";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incDEXr:
                    res[0] = "DEX";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incINT:
                    res[0] = "INT";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incINTr:
                    res[0] = "INT";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incLUK:
                    res[0] = "LUK";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incLUKr:
                    res[0] = "LUK";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incAllStat:
                    res[0] = "올스탯";
                    res[1] = sign + value;
                    return res;
                case GearPropType.statR:
                    res[0] = "올스탯";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incMHP:
                    res[0] = "최대 HP";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incMHPr:
                    res[0] = "최대 HP";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incMMP:
                    res[0] = "최대 MP";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incMMPr:
                    res[0] = "최대 MP";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incMDF:
                    res[0] = "최대 DF";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incPAD:
                    res[0] = "공격력";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incWAT:
                    res[0] = "공격력";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incPADr:
                    res[0] = "공격력";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incMAD:
                    res[0] = "마력";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incMADr:
                    res[0] = "마력";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incPDD:
                    res[0] = "방어력";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incPDDr:
                    res[0] = "방어력";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incSpeed:
                    res[0] = "이동속도";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incJump:
                    res[0] = "점프력";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incCraft:
                    res[0] = "손재주";
                    res[1] = sign + value;
                    return res;
                case GearPropType.damR:
                case GearPropType.incDAMr:
                    res[0] = "데미지";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incCr:
                case GearPropType.incCRT:
                    res[0] = "크리티컬 확률";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incCDr:
                case GearPropType.incCRD:
                    res[0] = "크리티컬 데미지";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.incEXPr:
                    res[0] = "추가 경험치";
                    res[1] = sign + value + "%";
                    return res;
                case GearPropType.knockback:
                    res[0] = "직접 타격시 " + value + "%의 확률로 넉백";
                    return res;
                case GearPropType.incPQEXPr:
                    res[0] = $"파티퀘스트 경험치 {value}% 추가";
                    return res;
                case GearPropType.incBDR:
                case GearPropType.bdR:
                    res[0] = "보스 몬스터 데미지";
                    res[1] = "+" + value + "%";
                    return res;
                case GearPropType.incIMDR:
                case GearPropType.imdR:
                    res[0] = "몬스터 방어율 무시";
                    res[1] = "+" + value + "%";
                    return res;
                    /*
                case GearPropType.attackSpeed:
                    if (2 <= value && value <= 9)
                    {
                        res[0] = "공격 속도";
                        res[1] = $"{10 - value}단계";
                    }
                    return res;
                    */
                case GearPropType.nbdR:
                    res[0] = "일반 몬스터 데미지";
                    res[1] = "+" + value + "%";
                    return res;
                case GearPropType.incARC:
                    res[0] = "ARC";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incAUT:
                    res[0] = "AUT";
                    res[1] = sign + value;
                    return res;
                case GearPropType.incCHUC:
                    res[0] = "스타포스";
                    res[1] = sign + value;
                    return res;

                case GearPropType.tradeBlock:
                    res[0] = value == 0 ? null : "#$r교환 불가#";
                    return res;
                case GearPropType.accountSharable:
                    res[0] = value == 0 ? null : "#$r월드 내 나의 캐릭터 간 이동만 가능#";
                    return res;
                case GearPropType.sharableOnce:
                    res[0] = value == 0 ? null : "#$r월드 내 나의 캐릭터 간 1회 이동 가능 (이동 후 교환불가)#";
                    return res;
                case GearPropType.only:
                    res[0] = value == 0 ? null : "#$r중복 소지 불가#";
                    return res;
                case GearPropType.onlyEquip:
                    res[0] = value == 0 ? null : "#$r중복 장착 불가#";
                    return res;
                case GearPropType.equipTradeBlock:
                    res[0] = value == 0 ? null : "#$r장착 시 교환 불가#";
                    return res;
                case GearPropType.notExtend:
                    res[0] = value == 0 ? null : " (연장 불가)";
                    return res;
                case GearPropType.accountSharableAfterExchange:
                    res[0] = value == 0 ? null : "#$r1회 교환 가능 (거래 후 월드 내 나의 캐릭터 간 이동만 가능)#";
                    return res;
                case GearPropType.timeLimited:
                    res[0] = value == 0 ? null : "유효 기간";
                    return res;
                case GearPropType.abilityTimeLimited:
                    res[0] = value == 0 ? null : "능력치 유효 기간";
                    return res;
                case GearPropType.noLookChange:
                    res[0] = value == 0 ? null : "#$r훈장 신비의 모루 사용 불가#";
                    return res;
                case GearPropType.reissueBan:
                    res[0] = value == 0 ? null : "#$r재발급 불가#";
                    return res;
                case GearPropType.noPrism:
                    res[0] = value == 0 ? null : "#$r염색하기 불가#";
                    return res;
                case GearPropType.mintable:
                    res[0] = value == 0 ? null : "#$r민팅 가능#";
                    return res;
                case GearPropType.tradeAvailable:
                    switch (value)
                    {
                        case 1:
                            res[0] = "#$g카르마의 가위 또는 실버 카르마의 가위 사용 시 1회 교환 가능#";
                            return res;
                        case 2:
                            res[0] = "#$g플래티넘 카르마의 가위 사용 시 1회 교환 가능#";
                            return res;
                        default: return res;
                    }
                case GearPropType.accountShareTag:
                    switch (value)
                    {
                        case 1:
                            res[0] = "#$g쉐어 네임 텍을 사용하면 월드 내 나의 캐릭터 간 1회 이동할 수 있습니다.#";
                            return res;
                        default: return res;
                    }
                //case GearPropType.noPotential: return value == 0 ? null : "잠재능력 설정 불가";
                //case GearPropType.fixedPotential: return value == 0 ? null : "잠재능력 재설정 불가";
                case GearPropType.superiorEqp:
                    res[0] = value == 0 ? null : "아이템 강화 성공시 더욱 높은 효과를 받을 수 있습니다.";
                    return res;
                //case GearPropType.jokerToSetItem: return value == 0 ? null : "#c3개 이상 착용하고 있는 모든 세트 아이템에 포함되는 럭키 아이템! (단, 2개 이상의 럭키 아이템 착용 시 1개만 효과 적용.)#";
                //case GearPropType.cantRepair: return value == 0 ? null : "수리 불가";

                case GearPropType.incAllStat_incMHP25:
                    res[0] = "올스탯  " + sign + value + ", 최대 HP  " + sign + (value * 25);
                    return res;
                case GearPropType.incAllStat_incMHP50_incMMP50:
                    res[0] = "올스탯  " + sign + value + ", 최대 HP / 최대 MP  " + sign + (value * 50);
                    return res;
                case GearPropType.incMHP_incMMP:
                    res[0] = "최대 HP / 최대 MP  " + sign + value;
                    return res;
                case GearPropType.incMHPr_incMMPr:
                    res[0] = "최대 HP / 최대 MP  " + sign + value + "%";
                    return res;
                case GearPropType.incPAD_incMAD:
                case GearPropType.incAD:
                    res[0] = "공격력 / 마력  " + sign + " " + value;
                    return res;
                case GearPropType.incPDD_incMDD:
                    res[0] = "방어력  " + sign + value;
                    return res;

                case GearPropType.Etuc:
                    res[0] = $"#$d익셉셔널 : 없음 (최대 {value}회)#";
                    return res;
                case GearPropType.CuttableCount:
                    res[0] = $" #$r(가위 사용 잔여 횟수：{value} / {value})#";
                    return res;

                default: return res;
            }
        }

        public static string GetGearPropDiffString(GearPropType propType, int value, int standardValue)
        {
            var propStr = GetGearPropString(propType, value);
            if (value > standardValue)
            {
                string suffix = null;
                switch (propType)
                {
                    case GearPropType.incSTR:
                    case GearPropType.incDEX:
                    case GearPropType.incINT:
                    case GearPropType.incLUK:
                    case GearPropType.incMHP:
                    case GearPropType.incMMP:
                    case GearPropType.incMDF:
                    case GearPropType.incARC:
                    case GearPropType.incAUT:
                    case GearPropType.incPAD:
                    case GearPropType.incMAD:
                    case GearPropType.incPDD:
                    case GearPropType.incMDD:
                    case GearPropType.incSpeed:
                    case GearPropType.incJump:
                        suffix = $"({standardValue} #$e+{value - standardValue}#)"; break;
                    case GearPropType.bdR:
                    case GearPropType.incBDR:
                    case GearPropType.imdR:
                    case GearPropType.incIMDR:
                    case GearPropType.damR:
                    case GearPropType.incDAMr:
                    case GearPropType.incEXPr:
                    case GearPropType.statR:
                        suffix = $"({standardValue}% #$y+{value - standardValue}%#)"; break;
                }
                propStr = "#$y" + propStr + "# " + suffix;
            }
            return propStr;
        }

        public static string[] GetGearPropDiffString22(GearPropType propType, int value, int standardValue)
        {
            string[] res = new string[3];

            var propStr = GetGearPropString22(propType, value, 0);
            res[0] = propStr[0];
            res[1] = propStr[1];

            if (value > standardValue)
            {
                string suffix = null;
                switch (propType)
                {
                    case GearPropType.incSTR:
                    case GearPropType.incDEX:
                    case GearPropType.incINT:
                    case GearPropType.incLUK:
                    case GearPropType.incMHP:
                    case GearPropType.incMMP:
                    case GearPropType.incMDF:
                    case GearPropType.incARC:
                    case GearPropType.incAUT:
                    case GearPropType.incPAD:
                    case GearPropType.incMAD:
                    case GearPropType.incPDD:
                    case GearPropType.incMDD:
                    case GearPropType.incSpeed:
                    case GearPropType.incJump:
                        suffix = $"({standardValue} #$e+{value - standardValue}#)"; break;
                    case GearPropType.bdR:
                    case GearPropType.incBDR:
                    case GearPropType.imdR:
                    case GearPropType.incIMDR:
                    case GearPropType.damR:
                    case GearPropType.incDAMr:
                    case GearPropType.statR:
                    case GearPropType.incEXPr:
                        suffix = $"({standardValue}% #$e+{value - standardValue}%#)"; break;
                }
                res[2] = suffix;
            }
            return res;
        }

        /// <summary>
        /// 获取gearGrade所对应的字符串。
        /// </summary>
        /// <param Name="rank">表示装备的潜能等级GearGrade。</param>
        /// <returns></returns>
        public static string GetGearGradeString(GearGrade rank)
        {
            switch (rank)
            {
                //case GearGrade.C: return "C级(一般物品)";
                case GearGrade.B: return "(레어 아이템)";
                case GearGrade.A: return "(에픽 아이템)";
                case GearGrade.S: return "(유니크 아이템)";
                case GearGrade.SS: return "(레전드리 아이템)";
                case GearGrade.Special: return "(스페셜 아이템)";
                default: return null;
            }
        }

        /// <summary>
        /// 获取gearType所对应的字符串。
        /// </summary>
        /// <param Name="Type">表示装备类型GearType。</param>
        /// <returns></returns>
        public static string GetGearTypeString(GearType type)
        {
            switch (type)
            {
                //case GearType.body: return "纸娃娃(身体)";
                case GearType.head:
                case GearType.head_n: return "피부";
                case GearType.face:
                case GearType.face2:
                case GearType.face3:
                case GearType.face_n: return "성형";
                case GearType.hair:
                case GearType.hair2:
                case GearType.hair3:
                case GearType.hair4:
                case GearType.hair_n:
                case GearType.hair2_n: return "헤어";
                case GearType.faceAccessory: return "얼굴장식";
                case GearType.eyeAccessory: return "눈장식";
                case GearType.earrings: return "귀고리";
                case GearType.pendant: return "펜던트";
                case GearType.belt: return "벨트";
                case GearType.medal: return "훈장";
                case GearType.shoulderPad: return "어깨장식";
                case GearType.cap: return "모자";
                case GearType.cape: return "망토";
                case GearType.coat: return "상의";
                case GearType.dragonMask: return "드래곤 모자";
                case GearType.dragonPendant: return "드래곤 펜던트";
                case GearType.dragonWings: return "날개장식";
                case GearType.dragonTail: return "꼬리장식";
                case GearType.glove: return "장갑";
                case GearType.longcoat: return "한벌옷";
                case GearType.machineEngine: return "엔진";
                case GearType.machineArms: return "암";
                case GearType.machineLegs: return "레그";
                case GearType.machineBody: return "프레임";
                case GearType.machineTransistors: return "트랜지스터";
                case GearType.pants: return "하의";
                case GearType.ring: return "반지";
                case GearType.shield: return "방패";
                case GearType.shoes: return "신발";
                case GearType.shiningRod: return "샤이닝 로드";
                case GearType.soulShooter: return "소울 슈터";
                case GearType.ohSword: return "한손검";
                case GearType.ohAxe: return "한손도끼";
                case GearType.ohBlunt: return "한손둔기";
                case GearType.dagger: return "단검";
                case GearType.katara: return "블레이드";
                case GearType.magicArrow: return "마법화살";
                case GearType.card: return "카드";
                case GearType.box: return "보석함";
                case GearType.orb: return "오브";
                case GearType.novaMarrow: return "용의 정수";
                case GearType.soulBangle: return "소울링";
                case GearType.mailin: return "매그넘";
                case GearType.cane: return "케인";
                case GearType.wand: return "완드";
                case GearType.staff: return "스태프";
                case GearType.thSword: return "두손검";
                case GearType.thAxe: return "두손도끼";
                case GearType.thBlunt: return "두손둔기";
                case GearType.spear: return "창";
                case GearType.polearm: return "폴암";
                case GearType.bow: return "활";
                case GearType.crossbow: return "석궁";
                case GearType.throwingGlove: return "아대";
                case GearType.knuckle: return "너클";
                case GearType.gun: return "건";
                case GearType.android: return "안드로이드";
                case GearType.machineHeart: return "기계 심장";
                case GearType.pickaxe: return "채광 도구";
                case GearType.shovel: return "약초채집 도구";
                case GearType.pocket: return "포켓 아이템";
                case GearType.dualBow: return "듀얼 보우건";
                case GearType.handCannon: return "핸드캐논";
                case GearType.badge: return "뱃지";
                case GearType.emblem: return "엠블렘";
                case GearType.soulShield: return "소울실드";
                case GearType.demonShield: return "포스실드";
                case GearType.totem: return "토템";
                case GearType.petEquip: return "펫장비";
                case GearType.equipBag: return "장비 가방";
                case GearType.taming:
                case GearType.taming2:
                case GearType.taming3: 
                case GearType.tamingChair: return "길들인 몬스터";
                case GearType.saddle: return "안장";
                case GearType.katana: return "카타나";
                case GearType.fan: return "부채";
                case GearType.swordZB: return "대검";
                case GearType.swordZL: return "태도";
                case GearType.weapon: return "무기";
                case GearType.subWeapon: return "보조무기";
                case GearType.heroMedal: return "메달";
                case GearType.rosario: return "로자리오";
                case GearType.chain: return "쇠사슬";
                case GearType.book1:
                case GearType.book2:
                case GearType.book3: return "마도서";
                case GearType.bowMasterFeather: return "화살깃";
                case GearType.crossBowThimble: return "활골무";
                case GearType.shadowerSheath: return "단검용 검집";
                case GearType.nightLordPoutch: return "부적";
                case GearType.viperWristband: return "리스트밴드";
                case GearType.captainSight: return "조준기";
                case GearType.connonGunPowder: 
                case GearType.connonGunPowder2: return "화약통";
                case GearType.aranPendulum: return "무게추";
                case GearType.evanPaper: return "문서";
                case GearType.battlemageBall: return "마법구슬";
                case GearType.wildHunterArrowHead: return "화살촉";
                case GearType.cygnusGem: return "보석";
                case GearType.controller: return "컨트롤러";
                case GearType.foxPearl: return "여우 구슬";
                case GearType.chess: return "체스피스";
                case GearType.powerSource: return "파워소스";

                case GearType.energySword: return "에너지소드";
                case GearType.desperado: return "데스페라도";
                case GearType.memorialStaff: return "메모리얼 스태프";
                case GearType.magicStick: return "셉터";
                case GearType.whistle:
                case GearType.whistle2: return "리프";
                case GearType.boxingClaw: return "피스트";
                case GearType.kodachi:
                case GearType.kodachi2:  return "와키자시";
                case GearType.espLimiter: return "ESP 리미터";

                case GearType.GauntletBuster: return "건틀렛 리볼버";
                case GearType.ExplosivePill: return "장약";

                case GearType.chain2: return "체인";
                case GearType.magicGauntlet: return "매직 건틀렛";
                case GearType.transmitter: return "무기 전송장치";
                case GearType.magicWing: return "매직윙";
                case GearType.pathOfAbyss: return "패스 오브 어비스";

                case GearType.relic: return "렐릭";
                case GearType.ancientBow: return "에인션트 보우";

                case GearType.handFan: return "부채";
                case GearType.fanTassel: return "선추";

                case GearType.tuner: return "튜너";
                case GearType.bracelet: return "브레이슬릿";

                case GearType.boxingCannon: return "무권";
                case GearType.boxingSky: return "권환";

                case GearType.breathShooter: return "브레스 슈터";
                case GearType.weaponBelt: return "웨폰 벨트";

                case GearType.ornament: return "노리개";

                case GearType.chakram: return "차크람";
                case GearType.hexSeeker: return "헥스시커";

                case GearType.longSword: return "장검";
                case GearType.sacredJewel: return "여의보주";

                case GearType.celestialLight: return "셀레스티얼 라이트";
                case GearType.compass: return "컴파스";

                case GearType.onmyouSen: return "음양선";
                case GearType.kannaReifu: return "영부";

                case GearType.gram: return "그람";
                case GearType.keir: return "케이르";

                case GearType.carta: return "카르타";
                case GearType.magicQuill: return "마법깃펜";

                case GearType.jewel: return "쥬얼";
                case GearType.hourGlass: return "모래시계";

                case GearType.arcaneSymbol: return "아케인심볼";
                case GearType.authenticSymbol: return "어센틱심볼";
                case GearType.grandAuthenticSymbol: return "그랜드 어센틱심볼";
                case GearType.primeAuthenticSymbol: return "프라임 어센틱심볼";
                default: return null;
            }
        }

        /// <summary>
        /// 获取武器攻击速度所对应的字符串。
        /// </summary>
        /// <param Name="attackSpeed">表示武器的攻击速度，通常为2~9的数字。</param>
        /// <returns></returns>
        public static string GetAttackSpeedString(int attackSpeed)
        {
            switch (attackSpeed)
            {
                case 2:
                case 3: return "매우빠름";
                case 4:
                case 5: return "빠름";
                case 6: return "보통";
                case 7:
                case 8: return "느림";
                case 9: return "매우느림";
                default:
                    return attackSpeed.ToString();
            }
        }

        /// <summary>
        /// 获取套装装备类型的字符串。
        /// </summary>
        /// <param Name="Type">表示套装装备类型的GearType。</param>
        /// <returns></returns>
        public static string GetSetItemGearTypeString(GearType type)
        {
            return GetGearTypeString(type);
        }

        /// <summary>
        /// 获取装备额外职业要求说明的字符串。
        /// </summary>
        /// <param Name="Type">表示装备类型的GearType。</param>
        /// <returns></returns>
        public static string GetExtraJobReqString(GearType type, bool hasReqSpecJobs = false, Dictionary<int, AstraSubWeaponInfo> loadedAstraSubWeapons = null, int id = 0)
        {
            string str = null;
            switch (type)
            {
                //0xxx
                case GearType.heroMedal: return "히어로 직업군 착용 가능";
                case GearType.rosario: return "팔라딘 직업군 착용 가능";
                case GearType.chain: return "다크나이트 직업군 착용 가능";
                case GearType.book1: return "불,독 계열 마법사 착용 가능";
                case GearType.book2: return "얼음,번개 계열 마법사 착용 가능";
                case GearType.book3: return "비숍 계열 마법사 착용 가능";
                case GearType.bowMasterFeather: return "보우마스터 직업군 착용 가능";
                case GearType.crossBowThimble: return "신궁 직업군 착용 가능";
                case GearType.shadowerSheath: return "섀도어 직업군 착용 가능";
                case GearType.nightLordPoutch: return "나이트로드 직업군 착용 가능";
                case GearType.katara: return "듀얼블레이드 직업군 착용 가능";
                case GearType.viperWristband: return "바이퍼 직업군 착용 가능";
                case GearType.captainSight: return "캡틴 직업군 착용 가능";
                case GearType.connonGunPowder: 
                case GearType.connonGunPowder2: return "캐논 슈터 직업군 착용 가능";
                case GearType.box:
                case GearType.boxingClaw: return "용의 전인 착용 가능";
                case GearType.relic: return "패스파인더 직업군 착용 가능";
                case GearType.shield:
                    if (!hasReqSpecJobs && GetAstraExtraJobReqString(loadedAstraSubWeapons, id, out str))
                    {
                        return str;
                    }
                    return null;

                //1xxx
                case GearType.cygnusGem:
                    if (!hasReqSpecJobs && GetAstraExtraJobReqString(loadedAstraSubWeapons, id, out str))
                    {
                        return str;
                    }    
                    return "시그너스 기사단 착용 가능";

                //2xxx
                case GearType.aranPendulum: return GetExtraJobReqString(21);
                case GearType.dragonMask:
                case GearType.dragonPendant:
                case GearType.dragonWings:
                case GearType.dragonTail:
                case GearType.evanPaper: return GetExtraJobReqString(22);
                case GearType.magicArrow: return GetExtraJobReqString(23);
                case GearType.card: return GetExtraJobReqString(24);
                case GearType.foxPearl: return GetExtraJobReqString(25);
                case GearType.orb:
                case GearType.shiningRod: return GetExtraJobReqString(27);

                //3xxx
                case GearType.demonShield: return GetExtraJobReqString(31);
                case GearType.desperado: return "데몬 어벤져 착용 가능";
                case GearType.battlemageBall: return "배틀메이지 착용 가능";
                case GearType.wildHunterArrowHead: return "와일드헌터 착용 가능";
                case GearType.machineEngine:
                case GearType.machineArms:
                case GearType.machineLegs:
                case GearType.machineBody:
                case GearType.machineTransistors:
                case GearType.mailin: return "메카닉 착용 가능";
                case GearType.controller:
                case GearType.powerSource:
                case GearType.energySword: return GetExtraJobReqString(36);
                case GearType.GauntletBuster:
                case GearType.ExplosivePill: return GetExtraJobReqString(37);

                //4xxx
                case GearType.katana:
                case GearType.kodachi:
                case GearType.kodachi2: return "하야토 착용 가능";
                case GearType.onmyouSen:
                case GearType.kannaReifu:
                case GearType.fan: return "칸나 착용 가능";

                //5xxx
                case GearType.soulShield: return "미하일 착용 가능";

                //6xxx
                case GearType.novaMarrow: return GetExtraJobReqString(61);
                case GearType.weaponBelt:
                case GearType.breathShooter: return GetExtraJobReqString(63);
                case GearType.chain2:
                case GearType.transmitter: return GetExtraJobReqString(64);
                case GearType.soulBangle:
                case GearType.soulShooter: return GetExtraJobReqString(65);

                //10xxx
                case GearType.swordZB:
                case GearType.swordZL:
                case GearType.hourGlass: return GetExtraJobReqString(101);

                case GearType.whistle:
                case GearType.whistle2:
                case GearType.memorialStaff: return GetExtraJobReqString(172);

                case GearType.magicStick: return GetExtraJobReqString(112);

                case GearType.espLimiter:
                case GearType.chess: return GetExtraJobReqString(142);

                case GearType.magicGauntlet: 
                case GearType.magicWing: return GetExtraJobReqString(152);

                case GearType.pathOfAbyss: return GetExtraJobReqString(155);
                case GearType.handFan:
                case GearType.fanTassel: return GetExtraJobReqString(164);

                case GearType.tuner:
                case GearType.bracelet: return GetExtraJobReqString(151);

                case GearType.boxingCannon:
                case GearType.boxingSky: return GetExtraJobReqString(175);

                case GearType.ornament: return GetExtraJobReqString(162);

                case GearType.chakram:
                case GearType.hexSeeker: return GetExtraJobReqString(154);

                case GearType.longSword:
                case GearType.sacredJewel: return GetExtraJobReqString(161);
                //18xxx
                case GearType.gram:
                case GearType.keir: return GetExtraJobReqString(181);

                case GearType.celestialLight:
                case GearType.compass: return GetExtraJobReqString(182);

                case GearType.carta:
                case GearType.magicQuill: return GetExtraJobReqString(192);
                default: return null;
            }
        }

        /// <summary>
        /// 获取装备额外职业要求说明的字符串。
        /// </summary>
        /// <param Name="specJob">表示装备属性的reqSpecJob的值。</param>
        /// <returns></returns>
        public static string GetExtraJobReqString(int specJob)
        {
            switch (specJob)
            {
                case 21: return "아란 착용 가능";
                case 22: return "에반 착용 가능";
                case 23: return "메르세데스 착용가능";
                case 24: return "팬텀 착용 가능";
                case 25: return "은월 착용 가능";
                case 27: return "루미너스 착용 가능";
                case 31: return "데몬 직업군 착용 가능";
                case 36: return "제논 착용 가능";
                case 37: return "블래스터 착용 가능";
                case 41: return "하야토 착용 가능";
                case 42: return "칸나 착용 가능";
                case 51: return "미하일 착용 가능";
                case 61: return "카이저 착용 가능";
                case 63: return "카인 착용 가능";
                case 64: return "카데나 착용 가능";
                case 65: return "엔젤릭버스터 착용 가능";
                case 101: return "제로 착용 가능";
                case 112: return "비스트테이머 착용 가능";
                case 142: return "키네시스 착용 가능";
                case 151: return "아델 착용 가능";
                case 152: return "일리움 착용 가능";
                case 154: return "칼리 착용 가능";
                case 155: return "아크 착용 가능";
                case 161: return "렌 착용 가능";
                case 162: return "라라 착용 가능";
                case 164: return "호영 착용 가능";
                case 172: return "린 착용 가능";
                case 175: return "묵현 착용 가능";
                case 181: return "에릴 라이트 착용 가능";
                case 182: return "시아 아스텔 착용 가능";
                case 192: return "레테 착용 가능";
                default: return null;
            }
        }

        public static string GetExtraJobReqString(IEnumerable<int> specJobs, bool isMsnMode = false)
        {
            return string.Join(", ", GetExtraJobReqStringList(specJobs, isMsnMode)) + " 착용 가능";
        }

        public static List<string> GetExtraJobReqStringList(IEnumerable<int> specJobs, bool isMsnMode = false)
        {
            List<string> extraJobNames = new List<string>();
            if (isMsnMode)
            {
                if (string.Join(",", specJobs) == "11,12,13,14,15,51")
                {
                    extraJobNames.Add("시그너스 기사단 직업군");
                }
                else
                {
                    int classBranch = 0;
                    int count = 0;
                    foreach (int job in specJobs)
                    {
                        classBranch += job / 10;
                        count++;
                    }
                    classBranch = classBranch / count;
                    switch (classBranch)
                    {
                        case 0: extraJobNames.Add("모험가 직업군"); break;
                        case 1: extraJobNames.Add("시그너스 기사단 직업군"); break;
                        case 2: extraJobNames.Add("영웅 직업군"); break;
                        case 3: extraJobNames.Add("레지스탕스 직업군"); break;
                        case 4: extraJobNames.Add("새벽의 진 직업군"); break;
                        case 6: extraJobNames.Add("노바 직업군"); break;
                        //case 12: extraJobNames.Add("アニメコラボ職業"); break;
                        case 15: extraJobNames.Add("레프 직업군"); break;
                        case 16: extraJobNames.Add("아니마 직업군"); break;
                        case 17: extraJobNames.Add("강호 직업군"); break;
                        case 18: extraJobNames.Add("샤인 직업군"); break;
                        case 19: extraJobNames.Add("마족 직업군"); break;
                    }
                }
            }
            else
            {
                foreach (int specJob in specJobs)
                {
                    switch (specJob)
                    {
                        case 1: extraJobNames.AddRange(new[] { "히어로", "팔라딘" }); break;
                        case 2: extraJobNames.AddRange(new[] { "아크메이지(썬,콜)", "아크메이지(불,독)", "비숍" }); break;
                        case 4: extraJobNames.Add("섀도어"); break;
                        case 11: extraJobNames.Add("소울마스터"); break;
                        case 12: extraJobNames.Add("플레임위자드"); break;
                        case 22: extraJobNames.Add("에반"); break;
                        case 32: extraJobNames.Add("배틀메이지"); break;
                        case 172: extraJobNames.Add("린"); break;
                        default: extraJobNames.Add(specJob.ToString()); break;
                    }
                }
            }
            if (extraJobNames.Count == 0)
            {
                return null;
            }
            return extraJobNames;
        }

        public static bool GetAstraExtraJobReqString(Dictionary<int, AstraSubWeaponInfo> loadedAstraSubWeapons, int id, out string str)
        {
            str = null;
            if (loadedAstraSubWeapons != null && loadedAstraSubWeapons.TryGetValue(id, out AstraSubWeaponInfo value))
            {
                str = $"{Regex.Replace(ItemStringHelper.GetJobName(value.Job), @"\s*\(\d{1,2}차\)$", "")} 착용 가능";
                return true;
            }
            return false;
        }

        public static string GetItemPropString(ItemPropType propType, long value)
        {
            switch (propType)
            {
                case ItemPropType.tradeBlock:
                    return GetGearPropString(GearPropType.tradeBlock, value);
                case ItemPropType.useTradeBlock:
                    return value == 0 ? null : "사용시 교환 불가";
                case ItemPropType.tradeAvailable:
                    return GetGearPropString(GearPropType.tradeAvailable, value);
                case ItemPropType.only:
                    return GetGearPropString(GearPropType.only, value);
                case ItemPropType.accountSharable:
                    return GetGearPropString(GearPropType.accountSharable, value);
                case ItemPropType.sharableOnce:
                    return GetGearPropString(GearPropType.sharableOnce, value);
                case ItemPropType.exchangeableOnce:
                    return value == 0 ? null : "1회 교환가능 (사용 또는 거래 후 교환불가)";
                case ItemPropType.accountSharableAfterExchange:
                    return GetGearPropString(GearPropType.accountSharableAfterExchange, value);
                case ItemPropType.quest:
                    return value == 0 ? null : "퀘스트 아이템";
                case ItemPropType.pquest:
                    return value == 0 ? null : "파티 퀘스트 아이템";
                case ItemPropType.multiPet:
                    return value == 0 ? "일반펫 (다른 일반펫과 중복 사용불가)" : "멀티펫 (다른 펫과 최대 3개 중복 사용가능)";
                case ItemPropType.permanent:
                    return value == 0 ? null : "마법의 시간이 끝나지 않는 미라클 펫입니다.";
                case ItemPropType.mintable:
                    return GetGearPropString(GearPropType.mintable, value);
                default:
                    return null;
            }
        }

        public static string GetItemCoreSpecString(ItemCoreSpecType coreSpecType, int value, string desc)
        {
            bool hasCoda = false;
            if (desc?.Length > 0)
            {
                char lastCharacter = desc.Last();
                hasCoda = lastCharacter >= '가' && lastCharacter <= '힣' && (lastCharacter - '가') % 28 != 0;
            }
            switch (coreSpecType)
            {
                case ItemCoreSpecType.Ctrl_mobLv:
                    return value == 0 ? null : "몬스터 레벨 " + value + " 증가";
                case ItemCoreSpecType.Ctrl_mobHPRate:
                    return value == 0 ? null : "몬스터 HP " + value + "% 증가";
                case ItemCoreSpecType.Ctrl_mobRate:
                    return value == 0 ? null : "몬스터 개체 수 " + value + "% 증가";
                case ItemCoreSpecType.Ctrl_mobRateSpecial:
                    return value == 0 ? null : "몬스터 개체 수 " + value + "% 추가 증가";
                case ItemCoreSpecType.Ctrl_change_Mob:
                    return desc == null ? null : desc + (hasCoda ? "으" : "") + "로 몬스터 이미지 변경";
                case ItemCoreSpecType.Ctrl_change_BGM:
                    return desc == null ? null : desc + (hasCoda ? "으" : "") + "로 배경 음악 변경";
                case ItemCoreSpecType.Ctrl_change_BackGrnd:
                    return desc == null ? null : desc + (hasCoda ? "으" : "") + "로 배경 이미지 변경";
                case ItemCoreSpecType.Ctrl_partyExp:
                    return value == 0 ? null : "파티 경험치 " + value + "% 증가";
                case ItemCoreSpecType.Ctrl_partyExpSpecial:
                    return value == 0 ? null : "파티 경험치 " + value + "% 추가 증가";
                case ItemCoreSpecType.Ctrl_addMob:
                    return value == 0 || desc == null ? null : desc + ", 링크" + value + " 지역에 추가";
                case ItemCoreSpecType.Ctrl_dropRate:
                    return value == 0 ? null : "드롭률 " + value + "% 증가";
                case ItemCoreSpecType.Ctrl_dropRateSpecial:
                    return value == 0 ? null : "드롭률 " + value + "% 추가 증가";
                case ItemCoreSpecType.Ctrl_dropRate_Herb:
                    return value == 0 ? null : "약초 드롭률 " + value + "% 증가";
                case ItemCoreSpecType.Ctrl_dropRate_Mineral:
                    return value == 0 ? null : "광물 드롭률 " + value + "% 증가";
                case ItemCoreSpecType.Ctrl_dropRareEquip:
                    return value == 0 ? null : "장비 아이템이 미확인 상태로 드롭";
                case ItemCoreSpecType.Ctrl_reward:
                case ItemCoreSpecType.Ctrl_addMission:
                    return desc;
                default:
                    return null;
            }
        }

        public static string GetSkillReqAmount(int skillID, int reqAmount)
        {
            switch (skillID / 10000)
            {
                case 11200: return "[需要巨熊技能点: " + reqAmount + "]";
                case 11210: return "[需要雪豹技能点: " + reqAmount + "]";
                case 11211: return "[需要猛禽技能点: " + reqAmount + "]";
                case 11212: return "[需要猫咪技能点: " + reqAmount + "]";
                default: return "[需要？？技能点: " + reqAmount + "]";
            }
        }

        public static string GetJobName(int jobCode)
        {
            switch (jobCode)
            {
                case 0: return "초보자";
                case 100: return "검사";
                case 110: return "파이터";
                case 111: return "크루세이더";
                case 112: return "히어로";
                case 114: return "히어로(6차)";
                case 120: return "페이지";
                case 121: return "나이트";
                case 122: return "팔라딘";
                case 124: return "팔라딘(6차)";
                case 130: return "스피어맨";
                case 131: return "드래곤나이트";
                case 132: return "다크나이트";
                case 134: return "다크나이트(6차)";
                case 200: return "매지션";
                case 210: return "위자드(불,독)";
                case 211: return "메이지(불,독)";
                case 212: return "아크메이지(불,독)";
                case 214: return "아크메이지(불,독)(6차)";
                case 220: return "위자드(썬,콜)";
                case 221: return "메이지(썬,콜)";
                case 222: return "아크메이지(썬,콜)";
                case 224: return "아크메이지(썬,콜)(6차)";
                case 230: return "클레릭";
                case 231: return "프리스트";
                case 232: return "비숍";
                case 234: return "비숍(6차)";
                case 300: return "아처";
                case 301: return "아처";
                case 310: return "헌터";
                case 311: return "레인저";
                case 312: return "보우마스터";
                case 314: return "보우마스터(6차)";
                case 320: return "사수";
                case 321: return "저격수";
                case 322: return "신궁";
                case 324: return "신궁(6차)";
                case 330: return "에인션트 아처";
                case 331: return "체이서";
                case 332: return "패스파인더";
                case 334: return "패스파인더(6차)";
                case 400: return "로그";
                case 410: return "어쌔신";
                case 411: return "허밋";
                case 412: return "나이트로드";
                case 414: return "나이트로드(6차)";
                case 420: return "시프";
                case 421: return "시프마스터";
                case 422: return "섀도어";
                case 424: return "섀도어(6차)";
                case 430: return "세미듀어러";
                case 431: return "듀어러";
                case 432: return "듀얼마스터";
                case 433: return "슬래셔";
                case 434: return "듀얼블레이더";
                case 436: return "듀얼블레이더(6차)";
                case 500: return "해적";
                case 501: return "해적";
                case 510: return "인파이터";
                case 511: return "버커니어";
                case 512: return "바이퍼";
                case 514: return "바이퍼(6차)";
                case 520: return "건슬링거";
                case 521: return "발키리";
                case 522: return "캡틴";
                case 524: return "캡틴(6차)";
                case 530: return "캐논슈터";
                case 531: return "캐논블래스터";
                case 532: return "캐논마스터";
                case 534: return "캐논마스터(6차)";


                case 800:
                case 900: return "운영자";


                case 1000: return "노블레스";
                case 1100: return "소울마스터(1차)";
                case 1110: return "소울마스터(2차)";
                case 1111: return "소울마스터(3차)";
                case 1112: return "소울마스터(4차)";
                case 1114: return "소울마스터(6차)";
                case 1200: return "플레임위자드(1차)";
                case 1210: return "플레임위자드(2차)";
                case 1211: return "플레임위자드(3차)";
                case 1212: return "플레임위자드(4차)";
                case 1214: return "플레임위자드(6차)";
                case 1300: return "윈드브레이커(1차)";
                case 1310: return "윈드브레이커(2차)";
                case 1311: return "윈드브레이커(3차)";
                case 1312: return "윈드브레이커(4차)";
                case 1314: return "윈드브레이커(6차)";
                case 1400: return "나이트워커(1차)";
                case 1410: return "나이트워커(2차)";
                case 1411: return "나이트워커(3차)";
                case 1412: return "나이트워커(4차)";
                case 1414: return "나이트워커(6차)";
                case 1500: return "스트라이커(1차)";
                case 1510: return "스트라이커(2차)";
                case 1511: return "스트라이커(3차)";
                case 1512: return "스트라이커(4차)";
                case 1514: return "스트라이커(6차)";

                case 2000: return "레전드";
                case 2001: return "에반";
                case 2002: return "메르세데스";
                case 2003: return "팬텀";
                case 2004: return "루미너스";
                case 2005: return "은월";
                case 2100: return "아란(1차)";
                case 2110: return "아란(2차)";
                case 2111: return "아란(3차)";
                case 2112: return "아란(4차)";
                case 2114: return "아란(6차)";
                case 2200:
                case 2210: return "에반(1차)";
                case 2211:
                case 2212:
                case 2213: return "에반(2차)";
                case 2214:
                case 2215:
                case 2216: return "에반(3차)";
                case 2217:
                case 2218: return "에반(4차)";
                case 2220: return "에반(6차)";
                case 2300: return "메르세데스(1차)";
                case 2310: return "메르세데스(2차)";
                case 2311: return "메르세데스(3차)";
                case 2312: return "메르세데스(4차)";
                case 2314: return "메르세데스(6차)";
                case 2400: return "팬텀(1차)";
                case 2410: return "팬텀(2차)";
                case 2411: return "팬텀(3차)";
                case 2412: return "팬텀(4차)";
                case 2414: return "팬텀(6차)";
                case 2500: return "은월(1차)";
                case 2510: return "은월(2차)";
                case 2511: return "은월(3차)";
                case 2512: return "은월(4차)";
                case 2514: return "은월(6차)";
                case 2700: return "루미너스(1차)";
                case 2710: return "루미너스(2차)";
                case 2711: return "루미너스(3차)";
                case 2712: return "루미너스(4차)";
                case 2714: return "루미너스(6차)";


                case 3000: return "시티즌";
                case 3001: return "데몬";
                case 3100: return "데몬 슬레이어(1차)";
                case 3110: return "데몬 슬레이어(2차)";
                case 3111: return "데몬 슬레이어(3차)";
                case 3112: return "데몬 슬레이어(4차)";
                case 3114: return "데몬 슬레이어(6차)";
                case 3101: return "데몬 어벤져(1차)";
                case 3120: return "데몬 어벤져(2차)";
                case 3121: return "데몬 어벤져(3차)";
                case 3122: return "데몬 어벤져(4차)";
                case 3124: return "데몬 어벤져(6차)";
                case 3200: return "배틀메이지(1차)";
                case 3210: return "배틀메이지(2차)";
                case 3211: return "배틀메이지(3차)";
                case 3212: return "배틀메이지(4차)";
                case 3214: return "배틀메이지(6차)";
                case 3300: return "와일드헌터(1차)";
                case 3310: return "와일드헌터(2차)";
                case 3311: return "와일드헌터(3차)";
                case 3312: return "와일드헌터(4차)";
                case 3314: return "와일드헌터(6차)";
                case 3500: return "메카닉(1차)";
                case 3510: return "메카닉(2차)";
                case 3511: return "메카닉(3차)";
                case 3512: return "메카닉(4차)";
                case 3514: return "메카닉(6차)";
                case 3002: return "제논";
                case 3600: return "제논(1차)";
                case 3610: return "제논(2차)";
                case 3611: return "제논(3차)";
                case 3612: return "제논(4차)";
                case 3614: return "제논(6차)";
                case 3700: return "블래스터";
                case 3710: return "블래스터(2차)";
                case 3711: return "블래스터(3차)";
                case 3712: return "블래스터(4차)";
                case 3714: return "블래스터(6차)";

                case 4001: return "하야토";
                case 4002: return "칸나";
                case 4000:
                case 4003:
                case 4004: return "새벽의진";
                case 4100: return "하야토(1차)";
                case 4110: return "하야토(2차)";
                case 4111: return "하야토(3차)";
                case 4112: return "하야토(4차)";
                case 4114: return "하야토(6차)";
                case 4200: return "칸나(1차)";
                case 4210: return "칸나(2차)";
                case 4211: return "칸나(3차)";
                case 4212: return "칸나(4차)";
                case 4214: return "칸나(6차)";
                case 4300: return "새벽의진_궁수(1차)";
                case 4310: return "새벽의진_궁수(2차)";
                case 4311: return "새벽의진_궁수(3차)";
                case 4312: return "새벽의진_궁수(4차)";
                case 4314: return "새벽의진_궁수(6차)";
                case 4400: return "새벽의진_도적(1차)";
                case 4410: return "새벽의진_도적(2차)";
                case 4411: return "새벽의진_도적(3차)";
                case 4412: return "새벽의진_도적(4차)";
                case 4414: return "새벽의진_도적(6차)";
                case 4500: return "새벽의진_해적(1차)";
                case 4510: return "새벽의진_해적(2차)";
                case 4511: return "새벽의진_해적(3차)";
                case 4512: return "새벽의진_해적(4차)";
                case 4514: return "새벽의진_해적(6차)";


                case 5000: return "미하일";
                case 5100: return "미하일(1차)";
                case 5110: return "미하일(2차)";
                case 5111: return "미하일(3차)";
                case 5112: return "미하일(4차)";
                case 5114: return "미하일(6차)";


                case 6000: return "카이저";
                case 6001: return "엔젤릭버스터";
                case 6002: return "카데나";
                case 6003: return "카인";
                case 6004: return "노바";
                case 6100: return "카이저(1차)";
                case 6110: return "카이저(2차)";
                case 6111: return "카이저(3차)";
                case 6112: return "카이저(4차)";
                case 6114: return "카이저(6차)";
                case 6200: return "노바_마법사(1차)";
                case 6210: return "노바_마법사(2차)";
                case 6211: return "노바_마법사(3차)";
                case 6212: return "노바_마법사(4차)";
                case 6214: return "노바_마법사(6차)";
                case 6300: return "카인(1차)";
                case 6310: return "카인(2차)";
                case 6311: return "카인(3차)";
                case 6312: return "카인(4차)";
                case 6314: return "카인(6차)";
                case 6400: return "카데나(1차)";
                case 6410: return "카데나(2차)";
                case 6411: return "카데나(3차)";
                case 6412: return "카데나(4차)";
                case 6414: return "카데나(6차)";
                case 6500: return "엔젤릭버스터(1차)";
                case 6510: return "엔젤릭버스터(2차)";
                case 6511: return "엔젤릭버스터(3차)";
                case 6512: return "엔젤릭버스터(4차)";
                case 6514: return "엔젤릭버스터(6차)";


                case 7000: return "어빌리티";
                case 7100: return "유니온";
                case 7200: return "몬스터라이프";


                case 9100: return "길드";
                case 9200:
                case 9201:
                case 9202:
                case 9203:
                case 9204: return "전문기술";


                case 10000: return "제로";
                case 10100: return "제로(1차)";
                case 10110: return "제로(2차)";
                case 10111: return "제로(3차)";
                case 10112: return "제로(4차)";
                case 10114: return "제로(6차)";

                case 11000: return "비스트테이머";
                case 11200: return "비스트테이머(1차)";
                case 11210: return "비스트테이머(2차)";
                case 11211: return "비스트테이머(3차)";
                case 11212: return "비스트테이머(4차)";

                case 12005: return "카마도 탄지로";
                case 12100: return "카마도 탄지로";

                case 12006: return "사이타마";
                case 12200: return "사이타마";

                case 13000: return "핑크빈";
                case 13001: return "예티";
                case 13100: return "핑크빈";
                case 13500: return "예티";

                case 14000: return "키네시스";
                case 14200: return "키네시스(1차)";
                case 14210: return "키네시스(2차)";
                case 14211: return "키네시스(3차)";
                case 14212: return "키네시스(4차)";
                case 14214: return "키네시스(6차)";

                case 15000: return "일리움";
                case 15001: return "아크";
                case 15002: return "아델";
                case 15003: return "칼리";
                case 15004: return "레프";
                case 15100: return "아델(1차)";
                case 15110: return "아델(2차)";
                case 15111: return "아델(3차)";
                case 15112: return "아델(4차)";
                case 15114: return "아델(6차)";
                case 15200: return "일리움(1차)";
                case 15210: return "일리움(2차)";
                case 15211: return "일리움(3차)";
                case 15212: return "일리움(4차)";
                case 15214: return "일리움(6차)";
                case 15300: return "레프_궁수(1차)";
                case 15310: return "레프_궁수(2차)";
                case 15311: return "레프_궁수(3차)";
                case 15312: return "레프_궁수(4차)";
                case 15314: return "레프_궁수(6차)";
                case 15400: return "칼리(1차)";
                case 15410: return "칼리(2차)";
                case 15411: return "칼리(3차)";
                case 15412: return "칼리(4차)";
                case 15414: return "칼리(6차)";
                case 15500: return "아크(1차)";
                case 15510: return "아크(2차)";
                case 15511: return "아크(3차)";
                case 15512: return "아크(4차)";
                case 15514: return "아크(6차)";

                case 16000: return "호영";
                case 16001: return "라라";
                case 16002: return "렌";
                case 16003:
                case 16004: return "아니마";
                case 16100: return "렌(1차)";
                case 16110: return "렌(2차)";
                case 16111: return "렌(3차)";
                case 16112: return "렌(4차)";
                case 16114: return "렌(6차)";
                case 16200: return "라라(1차)";
                case 16210: return "라라(2차)";
                case 16211: return "라라(3차)";
                case 16212: return "라라(4차)";
                case 16214: return "라라(6차)";
                case 16300: return "아니마_궁수(1차)";
                case 16310: return "아니마_궁수(2차)";
                case 16311: return "아니마_궁수(3차)";
                case 16312: return "아니마_궁수(4차)";
                case 16314: return "아니마_궁수(6차)";
                case 16400: return "호영(1차)";
                case 16410: return "호영(2차)";
                case 16411: return "호영(3차)";
                case 16412: return "호영(4차)";
                case 16414: return "호영(6차)";
                case 16500: return "아니마_해적(1차)";
                case 16510: return "아니마_해적(2차)";
                case 16511: return "아니마_해적(3차)";
                case 16512: return "아니마_해적(4차)";
                case 16514: return "아니마_해적(6차)";

                case 17000: return "묵현";
                case 17001: return "린";
                case 17002:
                case 17003:
                case 17004: return "강호";
                case 17100: return "강호_전사(1차)";
                case 17110: return "강호_전사(2차)";
                case 17111: return "강호_전사(3차)";
                case 17112: return "강호_전사(4차)";
                case 17114: return "강호_전사(6차)";
                case 17200: return "린(1차)";
                case 17210: return "린(2차)";
                case 17211: return "린(3차)";
                case 17212: return "린(4차)";
                case 17214: return "린(6차)";
                case 17300: return "강호_궁수(1차)";
                case 17310: return "강호_궁수(2차)";
                case 17311: return "강호_궁수(3차)";
                case 17312: return "강호_궁수(4차)";
                case 17314: return "강호_궁수(6차)";
                case 17400: return "강호_도적(1차)";
                case 17410: return "강호_도적(2차)";
                case 17411: return "강호_도적(3차)";
                case 17412: return "강호_도적(4차)";
                case 17414: return "강호_도적(6차)";
                case 17500: return "묵현(1차)";
                case 17510: return "묵현(2차)";
                case 17511: return "묵현(3차)";
                case 17512: return "묵현(4차)";
                case 17514: return "묵현(6차)";

                case 18000: return "시아 아스텔";
                case 18001:
                case 18002:
                case 18003:
                case 18004: return "샤인";
                case 18100: return "에릴 라이트(1차)";
                case 18110: return "에릴 라이트(2차)";
                case 18111: return "에릴 라이트(3차)";
                case 18112: return "에릴 라이트(4차)";
                case 18114: return "에릴 라이트(6차)";
                case 18200: return "시아 아스텔(1차)";
                case 18210: return "시아 아스텔(2차)";
                case 18211: return "시아 아스텔(3차)";
                case 18212: return "시아 아스텔(4차)";
                case 18214: return "시아 아스텔(6차)";
                case 18300: return "아이엘(1차)";
                case 18310: return "아이엘(2차)";
                case 18311: return "아이엘(3차)";
                case 18312: return "아이엘(4차)";
                case 18314: return "아이엘(6차)";
                case 18400: return "샤인_도적(1차)";
                case 18410: return "샤인_도적(2차)";
                case 18411: return "샤인_도적(3차)";
                case 18412: return "샤인_도적(4차)";
                case 18414: return "샤인_도적(6차)";
                case 18500: return "샤인_해적(1차)";
                case 18510: return "샤인_해적(2차)";
                case 18511: return "샤인_해적(3차)";
                case 18512: return "샤인_해적(4차)";
                case 18514: return "샤인_해적(6차)";

                case 19000: return "레테";
                case 19001:
                case 19002:
                case 19003:
                case 19004: return "마족";
                case 19200: return "레테(1차)";
                case 19210: return "레테(2차)";
                case 19211: return "레테(3차)";
                case 19212: return "레테(4차)";
                case 19214: return "레테(6차)";


                case 40000: return "5차";
                case 40001: return "5차(전사)";
                case 40002: return "5차(마법사)";
                case 40003: return "5차(궁수)";
                case 40004: return "5차(도적)";
                case 40005: return "5차(해적)";


                case 50000: return "6차";
                case 50006: return "6차(강화코어)";
                case 50007: return "6차(헥사스탯)";
            }
            return null;
        }
        
        public static string GetFifthJobName(int skillCode, List<int> jobId)
        {
            string jobName = "";
            switch (jobId.Count)
            {
                case 0:
                    jobName = GetJobName(skillCode / 10000);
                    break;
                case 1:
                    if (jobId[0] == 0)
                    {
                        jobName = GetJobName(skillCode / 10000);
                    }
                    else
                    {
                        jobName = GetJobName(jobId[0]);
                        jobName = jobName.Contains("(4") ? jobName.Replace("(4", "(5") : jobName + "(5차)";
                    }
                    break;
                default:
                    bool isSameFaction = true;
                    int faction = jobId[0] / 1000;
                    if (faction == 5) faction = 1;
                    foreach (int id in jobId.Skip(1))
                    {
                        if (id == 0) continue;
                        isSameFaction = isSameFaction && (id / 1000 == faction);
                    }
                    if (isSameFaction)
                    {
                        switch (faction)
                        {
                            case 0: jobName = "5차(모험가)"; break; 
                            case 1: 
                            case 5: jobName = "5차(시그너스 기사단)"; break; 
                            case 2: jobName = "5차(영웅)"; break; 
                            case 3: jobName = "5차(레지스탕스)"; break; 
                            case 4: jobName = "5차(새벽의 진)"; break; 
                            case 6: jobName = "5차(노바)"; break; 
                            case 10: jobName = "5차(초월자)"; break; 
                            case 11: jobName = "5차(비스트테이머)"; break; 
                            // case 12: jobName = "5차(애니메이션 콜라보레이션)"; break; 
                            case 13: jobName = "5차(몬스터)"; break; 
                            case 14: jobName = "5차(프렌즈 월드)"; break; 
                            case 15: jobName = "5차(레프)"; break; 
                            case 16: jobName = "5차(아니마)"; break; 
                            case 17: jobName = "5차(강호)"; break; 
                            case 18: jobName = "5차(샤인)"; break;
                            case 19: jobName = "5차(마족)"; break;
                        }
                    }
                    else
                    {
                        jobName = GetJobName(skillCode / 10000);
                    }
                    break;
            }
            return jobName;
        }

        public static string ToCJKNumberExpr(long value, bool detailedExpr = false)
        {
            var sb = new StringBuilder(32);
            bool firstPart = true;
            if (value < 0)
            {
                sb.Append("-");
                value = -value; // just ignore the exception -2147483648
            }
            if (detailedExpr)
            {
                string[] smallUnits = { "", "십", "백", "천" }; // Korean: 십, 백, 천; Chinese+Japanese: 十, 百, 千
                string[] bigUnits = { "", "만", "억", "조", "경" }; // Korean: 만, 억, 조, 경; TradChinese: 萬, 億, 兆, 京; SimpChinese: 万, 亿, 兆, 京; Japanese: 万, 億, 兆, 京;

                string digits = value.ToString();
                int len = digits.Length;

                bool blockHasValue = false;
                int zeroCount = 0;

                for (int i = 0; i < len; i++)
                {
                    int posFromRight = len - i - 1;
                    int smallUnitIndex = posFromRight % 4;
                    int bigUnitIndex = posFromRight / 4;

                    char d = digits[i];

                    if (d == '0')
                    {
                        zeroCount++;
                    }
                    else
                    {
                        if (zeroCount > 0 && zeroCount <= 3)
                        {
                            sb.Append('0');
                        }

                        zeroCount = 0;

                        sb.Append(d);
                        if (smallUnitIndex > 0)
                            sb.Append(smallUnits[smallUnitIndex]);

                        blockHasValue = true;
                    }

                    if (smallUnitIndex == 0)
                    {
                        if (blockHasValue && bigUnitIndex > 0 && bigUnitIndex < bigUnits.Length)
                            sb.Append(bigUnits[bigUnitIndex]);

                        blockHasValue = false;
                        zeroCount = 0;
                    }
                }
            }
            else
            {
                if (value >= 1_0000_0000_0000_0000)
                {
                    long part = value / 1_0000_0000_0000_0000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}경", part); // Korean: 경, Chinese+Japanese: 京; English: Q
                    value -= part * 1_0000_0000_0000_0000;
                    firstPart = false;
                }
                if (value >= 1_0000_0000_0000)
                {
                    long part = value / 1_0000_0000_0000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}조", part); // Korean: 조, Chinese+Japanese: 兆; English: T
                    value -= part * 1_0000_0000_0000;
                    firstPart = false;
                }
                if (value >= 1_0000_0000)
                {
                    long part = value / 1_0000_0000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}억", part); // Korean: 억, TradChinese+Japanese: 億, SimpChinese: 亿
                    value -= part * 1_0000_0000;
                    firstPart = false;
                }
                if (value >= 1_0000)
                {
                    long part = value / 1_0000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}만", part); // Korean: 만, TradChinese: 萬, SimpChinese+Japanese: 万
                    value -= part * 1_0000;
                    firstPart = false;
                }
                if (value > 0)
                {
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}", value);
                }
            }

            return sb.Length > 0 ? sb.ToString() : "0";
        }

        public static string ToThousandsNumberExpr(long value, bool isMsea = false)
        {
            var sb = new StringBuilder(32);
            bool firstPart = true;
            if (isMsea)
            {
                if (value < 0)
                {
                    sb.Append("-");
                    value = -value; // just ignore the exception -2147483648
                }
                if (value >= 1_0000_0000_0000_0000)
                {
                    long part = value / 1_0000_0000_0000_0000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}Q", part);
                    value -= part * 1_0000_0000_0000_0000;
                    firstPart = false;
                }
                if (value >= 1_000_000_000_000)
                {
                    long part = value / 1_000_000_000_000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}T", part);
                    value -= part * 1_000_000_000_000;
                    firstPart = false;
                }
                if (value >= 1_000_000_000)
                {
                    long part = value / 1_000_000_000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}B", part);
                    value -= part * 1_000_000_000;
                    firstPart = false;
                }
                if (value >= 1_000_000)
                {
                    long part = value / 1_000_000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}M", part);
                    value -= part * 1_000_000;
                    firstPart = false;
                }
                if (value >= 1_000)
                {
                    long part = value / 1_000;
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}K", part);
                    value -= part * 1_000;
                    firstPart = false;
                }
                if (value > 0)
                {
                    sb.Append(firstPart ? null : " ");
                    sb.AppendFormat("{0}", value);
                }
            }
            else
            {
                if (value < 0)
                {
                    sb.Append("-");
                    value = -value; // just ignore the exception -2147483648
                }
                /* if (value >= 1_000_000_000_000) // For future proofing
                {
                    double part = Math.Round((double)value / 1_000_000_000_000, 1);
                    sb.AppendFormat("{0}T", part);
                } */
                if (value >= 1_000_000_000_000)
                {
                    double part = Math.Round((double)value / 1_000_000_000_000, 1);
                    sb.AppendFormat("{0}T", part);
                }
                else if (value >= 1_000_000_000)
                {
                    double part = Math.Round((double)value / 1_000_000_000, 1);
                    sb.AppendFormat("{0}B", part);
                }
                else if (value >= 1_000_000)
                {
                    double part = Math.Round((double)value / 1_000_000, 1);
                    sb.AppendFormat("{0}M", part);
                }
                else if (value >= 1_000)
                {
                    double part = Math.Round((double)value / 1_000, 1);
                    sb.AppendFormat("{0}K", part);
                }
                else if (value > 0)
                {
                    sb.AppendFormat("{0}", value);
                }
            }

            return sb.Length > 0 ? sb.ToString() : "0";
        }

        public static string GetMobSkillName(int id)
        {
            switch (id)
            {
                case 100: return "물리 공격력 증가";
                case 101: return "마법 공격력 증가";
                case 102: return "물리 방어력 증가";
                case 103: return "마법 방어력 증가";
                case 105: return "HP 흡수";

                case 110: return "주변 물리 공격력 증가";
                case 111: return "주변 마법 공격력 증가";
                case 112: return "주변 물리 방어력 증가";
                case 113: return "주변 마법 방어력 증가";
                case 114: return "HP 회복";
                case 115: return "이동속도 증가";

                case 120: return "봉인";
                case 121: return "빗나감";
                case 122: return "허약";
                case 123: return "기절";
                case 124: return "저주";
                case 125: return "중독";
                case 126: return "슬로우";
                case 127: return "버프 해제";
                case 128: return "유혹";
                case 129: return "추방";

                case 131: return "범위 지속 데미지";
                case 132: return "혼란";
                case 133: return "언데드";
                case 134: return "물약 봉인";
                case 135: return "멈추지 않는";
                case 136: return "암흑";
                case 137: return "프로즌";
                case 138: return "잠재능력 무효";

                case 140: return "물리 공격 무시";
                case 141: return "마법 공격 무시";
                case 142: return "하드 스킨";
                case 143: return "물리 공격 반사";
                case 144: return "마법 공격 반사";
                case 145: return "공격 반사";
                case 146: return "무적";

                case 150: return "물리 공격력 증가";
                case 151: return "마법 공격력 증가";
                case 152: return "물리 방어력 증가";
                case 153: return "마법 방어력 증가";
                case 154: return "명중률 증가";
                case 155: return "회피율 증가";
                case 156: return "이동속도 증가";

                case 170: return "텔레포트";
                case 171: return "폭발";
                case 172: return "변이";
                case 173: return "에어본";
                case 174: return "석화";

                case 200: return "소환";
                case 201: return "소환";

                default: return null;
            }
        }

        public static string GetItemCategoryName(ItemType type)
        {
            switch (type)
            {
                case ItemType.Consume: return "소비";
                case ItemType.Install: return "설치";
                case ItemType.Etc: return "기타";
                case ItemType.Cash: return "캐시";
                case ItemType.Pet: return "펫";
                default: return null;
            }
        }
    }
}
