namespace WzComparerR2.CharaSim
{
    internal sealed class GearEnhancementRules
    {
        internal GearEnhancementRules(Gear gear, int destinyPhase)
        {
            bool standardEnhancement = SupportsStandardEnhancement(gear);

            if (gear.GetBooleanValue(GearPropType.blockUpgradeStarforce))
            {
                StarRestriction = "此装备禁止星之力强化。";
            }
            else if (standardEnhancement)
            {
                MaxStars = GetModernStarCap(gear, destinyPhase);
            }
            if (MaxStars == 0)
            {
                StarRestriction ??= "此装备没有可强化的星之力槽位。";
            }

            ScrollRestriction = GetScrollRestriction(gear, standardEnhancement || gear.type == GearType.petEquip);
            if (ScrollRestriction == null && gear.Props.TryGetValue(GearPropType.onlyUpgrade, out int scrollId) && scrollId > 0)
            {
                ScrollHint = $"此装备仅使用指定卷轴（道具 ID {scrollId}）。";
            }

            string potentialRestriction = GetPotentialRestriction(gear, destinyPhase, standardEnhancement);
            bool fixedPotential = gear.GetBooleanValue(GearPropType.fixedPotential);
            MainPotentialRestriction = potentialRestriction ?? (fixedPotential ? "此装备的主潜能已固定。" : null);
            AdditionalPotentialRestriction = potentialRestriction ?? (fixedPotential ? "此装备的主潜能已固定，无法设置附加潜能。" : null);
        }

        internal int MaxStars { get; }
        internal string StarRestriction { get; }
        internal string ScrollRestriction { get; }
        internal string ScrollHint { get; }
        internal string MainPotentialRestriction { get; }
        internal string AdditionalPotentialRestriction { get; }

        internal static bool SupportsStandardEnhancement(Gear gear)
        {
            return !gear.Cash && gear.type is not (GearType.body or GearType.head or
                GearType.face or GearType.face2 or GearType.hair or GearType.hair2 or GearType.hair3 or GearType.hair4 or
                GearType.face_n or GearType.hair_n or GearType.head_n or GearType.hair2_n or
                GearType.medal or GearType.android or GearType.shovel or GearType.pickaxe or GearType.petEquip);
        }

        internal static int GetModernStarCap(Gear gear, int destinyPhase)
        {
            if (destinyPhase > 0 || gear.IsGenesisWeapon)
            {
                return destinyPhase == 2 ? 25 : 22;
            }
            if (gear.GetMaxStar() == 0)
            {
                return 0;
            }

            gear.Props.TryGetValue(GearPropType.reqLevel, out int level);
            bool superior = gear.GetBooleanValue(GearPropType.superiorEqp);
            return level switch
            {
                >= 138 => superior ? 15 : 30,
                >= 128 => superior ? 12 : 20,
                >= 118 => superior ? 10 : 15,
                >= 108 => superior ? 8 : 10,
                >= 95 => superior ? 5 : 8,
                _ => superior ? 3 : 5,
            };
        }

        private static string GetScrollRestriction(Gear gear, bool supportsScrolls)
        {
            if (gear.GetBooleanValue(GearPropType.exceptUpgrade))
            {
                return "此装备禁止卷轴强化。";
            }
            if (!supportsScrolls || !gear.HasTuc)
            {
                return "此装备没有卷轴强化槽位。";
            }
            if (!gear.Props.TryGetValue(GearPropType.tuc, out int remaining) || remaining <= 0)
            {
                return "此装备没有剩余的卷轴强化次数。";
            }
            return null;
        }

        private static string GetPotentialRestriction(Gear gear, int destinyPhase, bool standardEnhancement)
        {
            if (destinyPhase > 0)
            {
                return "此武器的潜能由前一阶段武器继承。";
            }
            if (gear.IsGenesisWeapon)
            {
                return "创世武器的潜能等级固定。";
            }
            if (!standardEnhancement || !gear.CanPotential || gear.GetBooleanValue(GearPropType.noPotential))
            {
                return "此装备无法设置潜能。";
            }
            return null;
        }
    }
}
