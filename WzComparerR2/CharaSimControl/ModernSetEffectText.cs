using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WzComparerR2.CharaSim;
using WzComparerR2.Common;

namespace WzComparerR2.CharaSimControl
{
    internal static class ModernSetEffectText
    {
        internal enum LineStyle
        {
            Normal,
            Potential,
            TimeHeading,
        }

        internal static IEnumerable<(string Text, LineStyle Style)> GetSummaries(SetItemEffect effect,
            StringLinker stringLinker, bool combineProperties)
        {
            var source = effect.PropsV5.ToDictionary(prop => prop.Key, prop => prop.Value);
            var properties = combineProperties ? Gear.CombineProperties(source) : source;
            bool hasHp = source.TryGetValue(GearPropType.incMHP, out object hp);
            bool hasMp = source.TryGetValue(GearPropType.incMMP, out object mp);
            bool combineHealth = combineProperties && source.ContainsKey(GearPropType.incAllStat) && hasHp
                && (!hasMp || (Equals(hp, mp) && !source.ContainsKey(GearPropType.incMHP_incMMP)));
            GearPropType healthProp = hasMp ? GearPropType.incMHP_incMMP : GearPropType.incMHP;

            foreach (var prop in properties.OrderBy(prop => GetPropertyOrder(prop.Key)))
            {
                switch (prop.Key)
                {
                    case GearPropType.Option:
                        foreach (var potential in (List<Potential>)prop.Value)
                            yield return (potential.ConvertSummary(), LineStyle.Potential);
                        break;
                    case GearPropType.OptionToMob:
                        foreach (var option in (List<SetItemOptionToMob>)prop.Value)
                            yield return (option.ConvertSummary(), LineStyle.Normal);
                        break;
                    case GearPropType.activeSkill:
                        foreach (var skill in (List<SetItemActiveSkill>)prop.Value)
                        {
                            string name = stringLinker != null && stringLinker.StringSkill.TryGetValue(skill.SkillID, out var result)
                                ? result.Name : null;
                            name = (name ?? skill.SkillID.ToString()).Replace("\r", string.Empty).Replace("\n", string.Empty);
                            yield return (QuickViewText.Format("SetSkillEffect", name), LineStyle.Normal);
                        }
                        break;
                    case GearPropType.bonusByTime:
                        foreach (var bonus in (List<SetItemBonusByTime>)prop.Value)
                        {
                            yield return (QuickViewText.Format("SetTimeEffect", bonus.TermStart), LineStyle.TimeHeading);
                            foreach (var bonusProp in bonus.Props)
                                yield return (FormatStat(bonusProp.Key, Convert.ToInt64(bonusProp.Value)), LineStyle.Normal);
                        }
                        break;
                    default:
                        if (combineHealth && prop.Key == healthProp)
                            break;

                        string text = FormatStat(prop.Key, Convert.ToInt64(prop.Value));
                        if (combineHealth && prop.Key == GearPropType.incAllStat)
                            text = QuickViewText.Format("SetEffectCombinedStats", text, FormatStat(healthProp, Convert.ToInt64(hp)));
                        yield return (text, LineStyle.Normal);
                        break;
                }
            }
        }

        private static int GetPropertyOrder(GearPropType property) => property switch
        {
            GearPropType.incARC => -2,
            GearPropType.incAUT => -1,
            GearPropType.damR => (int)GearPropType.bdR * 2 - 1,
            GearPropType.incPQEXPr => (int)GearPropType.incCRT * 2 - 2,
            GearPropType.incEXPr => (int)GearPropType.incCRT * 2 - 1,
            _ => (int)property * 2,
        };

        private static string FormatStat(GearPropType property, long value)
        {
            var (label, percent) = property switch
            {
                GearPropType.incSTR => ("SetEffectStrength", false),
                GearPropType.incSTRr => ("SetEffectStrength", true),
                GearPropType.incDEX => ("SetEffectDexterity", false),
                GearPropType.incDEXr => ("SetEffectDexterity", true),
                GearPropType.incINT => ("SetEffectIntelligence", false),
                GearPropType.incINTr => ("SetEffectIntelligence", true),
                GearPropType.incLUK => ("SetEffectLuck", false),
                GearPropType.incLUKr => ("SetEffectLuck", true),
                GearPropType.incAllStat => ("SetEffectAllStat", false),
                GearPropType.incMHP_incMMP => ("SetEffectHpMp", false),
                GearPropType.incMHPr_incMMPr => ("SetEffectHpMp", true),
                GearPropType.incMHP => ("SetEffectHp", false),
                GearPropType.incMHPr => ("SetEffectHp", true),
                GearPropType.incMMP => ("SetEffectMp", false),
                GearPropType.incMMPr => ("SetEffectMp", true),
                GearPropType.incMDF => ("SetEffectDf", false),
                GearPropType.incARC => ("SetEffectArcaneForce", false),
                GearPropType.incAUT => ("SetEffectSacredForce", false),
                GearPropType.incPAD_incMAD => ("SetEffectAttackMagic", false),
                GearPropType.incPAD or GearPropType.incWAT => ("SetEffectAttack", false),
                GearPropType.incPADr => ("SetEffectAttack", true),
                GearPropType.incMAD => ("SetEffectMagic", false),
                GearPropType.incMADr => ("SetEffectMagic", true),
                GearPropType.incPDD or GearPropType.incPDD_incMDD => ("SetEffectDefense", false),
                GearPropType.incPDDr => ("SetEffectDefense", true),
                GearPropType.incMDD => ("SetEffectMagicDefense", false),
                GearPropType.incMDDr => ("SetEffectMagicDefense", true),
                GearPropType.incACC_incEVA => ("SetEffectAccuracyAvoidability", false),
                GearPropType.incACC => ("SetEffectAccuracy", false),
                GearPropType.incACCr => ("SetEffectAccuracy", true),
                GearPropType.incEVA => ("SetEffectAvoidability", false),
                GearPropType.incEVAr => ("SetEffectAvoidability", true),
                GearPropType.incSpeed => ("SetEffectSpeed", false),
                GearPropType.incJump => ("SetEffectJump", false),
                GearPropType.incCraft => ("SetEffectCraft", false),
                GearPropType.incPVPDamage => ("SetEffectPvpAttack", false),
                GearPropType.damR or GearPropType.incDAMr => ("SetEffectDamage", true),
                GearPropType.bdR or GearPropType.incBDR => ("SetEffectBossDamage", true),
                GearPropType.imdR or GearPropType.incIMDR => ("SetEffectIgnoreDefense", true),
                GearPropType.nbdR => ("SetEffectNormalDamage", true),
                GearPropType.incPQEXPr => ("SetEffectPartyExp", true),
                GearPropType.incEXPr => ("SetEffectExp", true),
                GearPropType.incCr or GearPropType.incCRT => ("SetEffectCriticalChance", true),
                GearPropType.incCDr or GearPropType.incCRD => ("SetEffectCriticalDamage", true),
                _ => (null, false),
            };

            if (label == null)
                return ItemStringHelper.GetGearPropString(property, value);

            string signedValue = value.ToString("+0;-0;0", CultureInfo.CurrentCulture);
            return QuickViewText.Format(percent ? "SetEffectPercentValue" : "SetEffectStatValue", QuickViewText.Get(label), signedValue);
        }
    }
}
