using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using WzComparerR2.CharaSim;
using WzComparerR2.Common;
using WzComparerR2.PluginBase;
using WzComparerR2.Text;
using Resource = CharaSimResource.Resource;

namespace WzComparerR2.CharaSimControl
{
    public class GearTooltipRender22 : GearTooltipRender2
    {
        private const int Width = 324;
        private const int Left = 15;
        private const int Right = Width - Left;
        private const int ValueX = 100;
        private const int LineHeight = 16;

        private static readonly Color Subdued = Color.FromArgb(167, 167, 170);
        private static readonly Color Emphasis = Color.FromArgb(255, 208, 65);
        private static readonly Dictionary<string, Color> TextColors = new Dictionary<string, Color>
        {
            { "c", Emphasis },
            { "$e", GearGraphics.ScrollEnhancementColor },
            { "$y", GearGraphics.gearCyanColor },
        };

        public override Bitmap Render()
        {
            if (Gear == null)
            {
                return null;
            }

            StringResult text = null;
            StringLinker?.StringEqp.TryGetValue(Gear.ItemID, out text);
            var separators = new List<int>();
            using var content = new Bitmap(Width, DefaultPicHeight);
            int y = 10;
            using (var g = Graphics.FromImage(content))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                DrawHeader(g, text, ref y);
                DrawIconAndCategory(g, ref y);
                DrawRequirements(g, ref y);
                DrawProperties(g, separators, text, ref y);
                DrawDescription(g, separators, text, ref y);
                DrawEnhancements(g, separators, ref y);
            }

            int mainHeight = Math.Min(content.Height, y + 13);
            using var set = RenderSet();
            int growthHeight = 0;
            using var growth = ShowLevelOrSealed ? RenderLevelOrSealed(out growthHeight) : null;
            if (growth != null)
            {
                growthHeight = Math.Min(growthHeight, growth.Height);
            }

            var result = new Bitmap(Width + (set?.Width ?? 0) + (growth?.Width ?? 0),
                Math.Max(mainHeight, Math.Max(set?.Height ?? 0, growthHeight)));
            using var output = Graphics.FromImage(result);
            DrawFrame(output, mainHeight, separators);
            var mainBounds = new Rectangle(0, 0, Width, mainHeight);
            output.DrawImage(content, mainBounds, mainBounds, GraphicsUnit.Pixel);
            if (ShowObjectID)
            {
                GearGraphics.DrawGearDetailNumber(output, 3, 3, Gear.ItemID.ToString("d8"), true);
            }

            int nextX = Width;
            if (set != null)
            {
                output.DrawImageUnscaled(set, nextX, 0);
                nextX += set.Width;
            }

            if (growth != null && growthHeight > 0)
            {
                GearGraphics.DrawModernTooltipBack(output, nextX, 0, growth.Width, growthHeight);
                output.DrawImage(growth, nextX, 0, new Rectangle(0, 0, growth.Width, growthHeight), GraphicsUnit.Pixel);
            }

            return result;
        }

        private static void DrawFrame(Graphics g, int height, List<int> separators)
        {
            var top = ModernTooltipResources.UIToolTipNew_img_Item_Common_frame_fixed_top;
            var mid = ModernTooltipResources.UIToolTipNew_img_Item_Common_frame_fixed_mid;
            var bottom = ModernTooltipResources.UIToolTipNew_img_Item_Common_frame_fixed_btm;
            var line = ModernTooltipResources.UIToolTipNew_img_Item_Common_frame_fixed_line;
            g.DrawImageUnscaled(top, 0, 0);
            int bottomY = height - bottom.Height;
            if (bottomY > top.Height)
            {
                using var texture = new TextureBrush(mid, WrapMode.Tile);
                texture.TranslateTransform(0, top.Height);
                g.FillRectangle(texture, 0, top.Height, Width, bottomY - top.Height);
            }

            foreach (int separator in separators)
            {
                if (separator + line.Height <= bottomY)
                {
                    g.DrawImageUnscaled(line, 0, separator);
                }
            }

            g.DrawImageUnscaled(bottom, 0, bottomY);
        }

        private void DrawHeader(Graphics g, StringResult text, ref int y)
        {
            int maxStar = Gear.GetBooleanValue(GearPropType.blockUpgradeStarforce) ? 0 : Math.Max(Gear.GetMaxStar(), Gear.Star);
            DrawStars(g, maxStar, ref y);
            string name = text?.Name ?? QuickViewText.Get("GearUnknownName");
            if (Gear.ScrollUp > 0)
            {
                name = QuickViewText.Format("GearScrollName", name, Gear.ScrollUp);
            }
            GearGraphics.DrawPlainText(g, name, GearGraphics.ItemNameFont2, Color.White, Left, Right, ref y, 20, TextAlignment.Center);

            var tags = new List<string>();
            if (Gear.GetBooleanValue(GearPropType.specialGrade))
            {
                tags.Add(QuickViewText.Get("GearSpecialGrade"));
            }
            else if (Gear.GetBooleanValue(GearPropType.royalSpecial))
            {
                tags.Add(QuickViewText.Get("GearRoyalSpecial"));
            }
            else if (Gear.GetBooleanValue(GearPropType.masterSpecial))
            {
                tags.Add(QuickViewText.Get("GearMasterSpecial"));
            }
            else if (Gear.GetBooleanValue(GearPropType.BTSLabel))
            {
                tags.Add("BTS");
            }
            else if (Gear.GetBooleanValue(GearPropType.BLACKPINKLabel))
            {
                tags.Add("BLACKPINK");
            }

            foreach (var property in new[] { GearPropType.tradeBlock, GearPropType.equipTradeBlock, GearPropType.accountSharable })
            {
                string label = property == GearPropType.equipTradeBlock && Gear.State != GearState.itemList &&
                    Gear.GetBooleanValue(property)
                    ? ItemStringHelper.GetGearPropString(GearPropType.tradeBlock, 1)
                    : GetPropertyText(property);
                if (!string.IsNullOrEmpty(label) && !tags.Contains(label))
                {
                    tags.Add(label);
                }
            }
            if (tags.Count > 0)
            {
                GearGraphics.DrawPlainText(g, string.Join(" · ", tags), GearGraphics.ItemDetailFont2, Emphasis,
                    Left, Right, ref y, LineHeight, TextAlignment.Center);
            }

            if (Gear.TimeLimited)
            {
                GearGraphics.DrawPlainText(g, QuickViewText.Format("GearExpires", DateTime.Now.AddDays(7)),
                    GearGraphics.ItemDetailFont2, Color.Salmon, Left, Right, ref y, LineHeight, TextAlignment.Center);
            }

            y += 3;
        }

        private void DrawStars(Graphics g, int maxStar, ref int y)
        {
            for (int index = 0; index < maxStar; index += 15)
            {
                int count = Math.Min(15, maxStar - index);
                int x = (Width - (count * 11 + ((count - 1) / 5) * 10)) / 2;
                for (int star = 0; star < count; star++)
                {
                    var icon = index + star < Gear.Star
                        ? ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_starForce_star
                        : ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_starForce_empty;
                    g.DrawImageUnscaled(icon, x + star * 11 + star / 5 * 10, y);
                }

                y += 18;
            }
        }

        private void DrawIconAndCategory(Graphics g, ref int y)
        {
            var icon = Gear.IconRaw.Bitmap != null ? Gear.IconRaw : Gear.Icon;
            var background = icon.Bitmap == null
                ? ModernTooltipResources.UIToolTipNew_img_Item_Common_ItemIcon_base
                : ModernTooltipResources.UIToolTipNew_img_Item_Common_ItemIcon_base_custom;
            g.DrawImageUnscaled(background, Left, y);
            if (icon.Bitmap != null)
            {
                g.DrawImageUnscaled(ModernTooltipResources.UIToolTipNew_img_Item_Common_ItemIcon_shade, Left + 12, y + 51);
                using var enlarged = GearGraphics.EnlargeBitmap(icon.Bitmap);
                g.DrawImageUnscaled(enlarged, Left + 6 + (1 - icon.Origin.X) * 2, y + 6 + (33 - icon.Origin.Y) * 2);
            }
            if (Gear.Cash)
            {
                using var badge = GearGraphics.EnlargeBitmap(Resource.CashItem_0);
                g.DrawImageUnscaled(badge, Left + 49, y + 53);
            }

            using var rightAligned = new StringFormat { Alignment = StringAlignment.Far };
            using var subdued = new SolidBrush(Subdued);
            g.DrawString(QuickViewText.Get("GearCombatPower"), GearGraphics.ItemDetailFont2, subdued, Right, y + 4, rightAligned);
            g.DrawString("0", GearGraphics.ItemNameFont2, Brushes.White, Right, y + 22, rightAligned);
            y += Math.Max(background.Height, 68);
            DrawCategories(g, ref y);
        }

        private void DrawCategories(Graphics g, ref int y)
        {
            var labels = new List<string>();
            var type = Gear.type;
            if (Gear.IsWeapon(type) || type == GearType.cashWeapon)
            {
                labels.Add(QuickViewText.Get("GearCategoryWeapon"));
                if (!Gear.Cash)
                {
                    labels.Add(QuickViewText.Get(Gear.IsLeftWeapon(type) ? "GearCategoryOneHand" : "GearCategoryTwoHand"));
                }
            }
            else if (Gear.IsSubWeapon(type) || type == GearType.shield)
            {
                labels.Add(QuickViewText.Get("GearCategorySecondaryWeapon"));
                if (type == GearType.katara && !Gear.Cash)
                {
                    labels.Add(QuickViewText.Get("GearCategoryOneHand"));
                }
            }
            else if (type == GearType.emblem || type == GearType.powerSource)
            {
                labels.Add(QuickViewText.Get("GearCategoryEmblem"));
            }
            else if (Gear.IsMechanicGear(type))
            {
                labels.Add(QuickViewText.Get("GearCategoryMechanic"));
            }
            else if (Gear.IsDragonGear(type))
            {
                labels.Add(QuickViewText.Get("GearCategoryDragon"));
            }
            else if (type == GearType.cap || type == GearType.coat || type == GearType.longcoat ||
                type == GearType.pants || type == GearType.shoes || type == GearType.glove || type == GearType.cape)
            {
                labels.Add(QuickViewText.Get("GearCategoryArmor"));
            }
            else if (type == GearType.faceAccessory || type == GearType.eyeAccessory || type == GearType.earrings ||
                type == GearType.ring || type == GearType.pendant || type == GearType.belt || type == GearType.shoulderPad)
            {
                labels.Add(QuickViewText.Get("GearCategoryAccessory"));
            }

            var category = ItemStringHelper.GetGearTypeString(type);
            if (!string.IsNullOrWhiteSpace(category) && !labels.Contains(category))
            {
                labels.Add(category);
            }
            if (labels.Count == 0)
            {
                return;
            }

            var start = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_w;
            var middle = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_c;
            var end = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_e;
            using var texture = new TextureBrush(middle, WrapMode.Tile);
            using var categoryBrush = new SolidBrush(Subdued);
            int x = Right;
            for (int index = labels.Count - 1; index >= 0; index--)
            {
                var font = GearGraphics.ItemDetailFont2;
                int labelWidth = (int)Math.Ceiling(g.MeasureString(labels[index], font, PointF.Empty, StringFormat.GenericTypographic).Width);
                int chipWidth = start.Width + labelWidth + end.Width;
                if (x - chipWidth < Left && x != Right)
                {
                    y += middle.Height + 3;
                    x = Right;
                }

                g.DrawImageUnscaled(start, x - chipWidth, y);
                g.FillRectangle(texture, x - end.Width - labelWidth, y, labelWidth, middle.Height);
                g.DrawString(labels[index], font, categoryBrush, x - end.Width - labelWidth, y + 2, StringFormat.GenericTypographic);
                g.DrawImageUnscaled(end, x - end.Width, y);
                x -= chipWidth + 3;
            }
            y += middle.Height + 3;
        }

        private void DrawRequirements(Graphics g, ref int y)
        {
            string jobs = ItemStringHelper.GetExtraJobReqString(Gear.type);
            if (jobs == null && Gear.Props.TryGetValue(GearPropType.reqSpecJob, out int specificJob))
            {
                jobs = ItemStringHelper.GetExtraJobReqString(specificJob);
            }
            if (jobs == null && Gear.ReqSpecJobs.Count > 0)
            {
                var cmsJobOrder = new[] { 2, 22, 12, 32, 172 };
                IEnumerable<int> jobIds = new HashSet<int>(cmsJobOrder).SetEquals(Gear.ReqSpecJobs) ? cmsJobOrder : Gear.ReqSpecJobs;
                jobs = ItemStringHelper.GetExtraJobReqString(jobIds);
            }
            if (jobs == null)
            {
                Gear.Props.TryGetValue(GearPropType.reqJob, out int jobMask);
                var names = new[] { "GearJobWarrior", "GearJobMagician", "GearJobArcher", "GearJobThief", "GearJobPirate" };
                jobs = jobMask switch
                {
                    -1 => QuickViewText.Get("GearJobBeginner"),
                    0 => QuickViewText.Get("GearJobAll"),
                    _ => string.Join("、", names.Where((_, index) => (jobMask & (1 << index)) != 0).Select(QuickViewText.Get)),
                };
            }
            DrawRow(g, QuickViewText.Get("GearRequiredJob"), jobs, ref y);

            Gear.Props.TryGetValue(GearPropType.reqLevel, out int level);
            Gear.Props.TryGetValue(GearPropType.reduceReq, out int reduction);
            int requiredLevel = Math.Max(0, level - reduction);
            if (level > 0)
            {
                string number = reduction > 0
                    ? QuickViewText.Format("GearReducedLevel", requiredLevel, level, reduction)
                    : requiredLevel.ToString();
                DrawRow(g, QuickViewText.Get("GearRequiredLevel"), number, ref y,
                    CharacterStatus != null && CharacterStatus.Level < requiredLevel ? Color.Salmon : Color.White);
            }
            int gender = Gear.GetGender(Gear.ItemID);
            if (gender == 0 || gender == 1)
            {
                DrawRow(g, QuickViewText.Get("GearRequiredGender"), QuickViewText.Get(gender == 0 ? "GearGenderMale" : "GearGenderFemale"), ref y);
            }

            var stats = new[]
            {
                (GearPropType.reqSTR, "GearRequiredStrength", CharacterStatus?.Strength.GetSum()),
                (GearPropType.reqDEX, "GearRequiredDexterity", CharacterStatus?.Dexterity.GetSum()),
                (GearPropType.reqINT, "GearRequiredIntelligence", CharacterStatus?.Intelligence.GetSum()),
                (GearPropType.reqLUK, "GearRequiredLuck", CharacterStatus?.Luck.GetSum()),
                (GearPropType.reqPOP, "GearRequiredFame", CharacterStatus?.Pop),
            };
            foreach (var (prop, label, available) in stats)
            {
                if (Gear.Props.TryGetValue(prop, out int value) && value > 0)
                {
                    DrawRow(g, QuickViewText.Get(label), value.ToString(), ref y, available < value ? Color.Salmon : Color.White);
                }
            }
        }

        private void DrawProperties(Graphics g, List<int> separators, StringResult text, ref int y)
        {
            int sectionStart = y;
            y += 7;
            var setNames = new List<string>();
            if (Gear.Props.TryGetValue(GearPropType.setItemID, out int setId) &&
                CharaSimLoader.LoadedSetItems.TryGetValue(setId, out var set) && !string.IsNullOrEmpty(set.SetItemName))
            {
                setNames.Add(set.SetItemName);
            }
            if (Gear.GetBooleanValue(GearPropType.jokerToSetItem))
            {
                setNames.Add(QuickViewText.Get("GearLuckyItem"));
            }
            if (setNames.Count > 0)
            {
                DrawRow(g, QuickViewText.Get("GearSet"), string.Join("、", setNames), ref y, Emphasis);
            }

            var skillNames = new List<string>();
            if (Gear.IsGenesisWeapon)
            {
                foreach (int skillId in new[] { 80002632, 80002633 })
                {
                    StringResult skill = null;
                    StringLinker?.StringSkill.TryGetValue(skillId, out skill);
                    skillNames.Add(skill?.Name ?? skillId.ToString());
                }
            }
            if (Gear.FixLevel && Gear.Props.TryGetValue(GearPropType.level, out int level))
            {
                var info = Gear.Levels?.FirstOrDefault(info => info.Level == level);
                if (info != null && info.Prob == info.ProbTotal && !string.IsNullOrEmpty(info.HS) &&
                    text?[info.HS] is string description && description.Length > 0)
                {
                    skillNames.Add(description);
                }
            }
            if (skillNames.Count > 0)
            {
                DrawRow(g, QuickViewText.Get("GearUsableSkills"), string.Join("、", skillNames), ref y);
            }

            if (!Gear.FixLevel && Gear.Props.TryGetValue(GearPropType.level, out int growthLevel))
            {
                var value = Gear.Levels?.Count > 0 && growthLevel >= Gear.Levels.Count
                    ? QuickViewText.Get("GearGrowthMax")
                    : QuickViewText.Format("GearGrowthValue", growthLevel);
                DrawRow(g, QuickViewText.Get("GearGrowthLevel"), value, ref y);
            }
            if (Gear.Props.TryGetValue(GearPropType.@sealed, out int seal))
            {
                var value = Gear.Seals?.Count > 0 && seal >= Gear.Seals.Count
                    ? QuickViewText.Get("GearGrowthMax")
                    : QuickViewText.Format("GearGrowthValue", seal);
                DrawRow(g, QuickViewText.Get("GearSealLevel"), value, ref y);
            }

            if (!Gear.Props.TryGetValue(GearPropType.attackSpeed, out int speed) &&
                (Gear.IsWeapon(Gear.type) || Gear.type == GearType.katara))
            {
                speed = 6;
            }
            if (!Gear.Cash && speed > 0)
            {
                string value = speed >= 2 && speed <= 9
                    ? QuickViewText.Format("GearAttackSpeedStage", 10 - speed)
                    : ItemStringHelper.GetAttackSpeedString(speed);
                if (ShowSpeed)
                {
                    value = QuickViewText.Format("GearAttackSpeedValue", value, speed);
                }
                DrawRow(g, QuickViewText.Get("GearAttackSpeed"), value, ref y);
            }

            if (Gear.Props.TryGetValue(GearPropType.grade, out int grade) && grade > 0)
            {
                DrawRow(g, QuickViewText.Get("GearRank"), grade.ToString(), ref y);
            }
            if (Gear.Props.ContainsKey(GearPropType.durability))
            {
                DrawRow(g, QuickViewText.Get("GearDurability"), "100%", ref y);
            }

            if (Gear.type == GearType.shovel || Gear.type == GearType.pickaxe)
            {
                var skillName = QuickViewText.Get(Gear.type == GearType.shovel ? "GearGatherHerb" : "GearGatherMining");
                var gatherStats = new[]
                {
                    (GearPropType.gatherTool_incSkillLevel, "GearGatherLevel"),
                    (GearPropType.gatherTool_incSpeed, "GearGatherSpeed"),
                    (GearPropType.gatherTool_incNum, "GearGatherYield"),
                    (GearPropType.gatherTool_reqSkillLevel, "GearGatherRequirement"),
                };
                foreach (var (property, label) in gatherStats)
                {
                    if (Gear.Props.TryGetValue(property, out int value) && value > 0)
                    {
                        DrawText(g, QuickViewText.Format(label, skillName, value), ref y);
                    }
                }
            }
            if (Gear.GetBooleanValue(GearPropType.abilityTimeLimited))
            {
                int days = Gear.GetBooleanValue(GearPropType.masterSpecial) ? 190 : 7;
                DrawRow(g, QuickViewText.Get("GearTimedStats"), QuickViewText.Format("GearExpires", DateTime.Now.AddDays(days)), ref y, Emphasis);
            }
            foreach (var stat in Gear.PropsV5.Where(kv => (int)kv.Key < 100 && kv.Value != 0).OrderBy(kv => kv.Key))
            {
                int standardValue = Gear.StandardProps != null && Gear.StandardProps.TryGetValue(stat.Key, out int original)
                    ? original
                    : stat.Value;
                var description = ItemStringHelper.GetGearPropString(stat.Key, stat.Value);
                if (!string.IsNullOrEmpty(description))
                {
                    DrawText(g, ItemStringHelper.GetGearPropDiffString(stat.Key, stat.Value, standardValue), ref y);
                }
            }
            if (Gear.VariableStat.Count > 0)
            {
                Gear.Props.TryGetValue(GearPropType.reqLevel, out int requiredLevel);
                Gear.Props.TryGetValue(GearPropType.reduceReq, out int reducedLevel);
                int difference = Math.Min(CharacterStatus?.Level ?? requiredLevel, requiredLevel) - requiredLevel + reducedLevel;
                DrawText(g, QuickViewText.Format("GearVariableStats", requiredLevel), ref y, Emphasis);
                foreach (var stat in Gear.VariableStat)
                {
                    int added = (int)Math.Floor(new decimal(stat.Value) * difference);
                    var description = ItemStringHelper.GetGearPropString(stat.Key, added, 1);
                    if (!string.IsNullOrEmpty(description))
                    {
                        DrawText(g, QuickViewText.Format("GearVariableStatValue", description, stat.Value, difference), ref y);
                    }
                }
            }
            if (!Gear.AdditionHideDesc)
            {
                foreach (var addition in Gear.Additions)
                {
                    DrawText(g, addition.GetConString(), ref y, Emphasis);
                    DrawText(g, addition.GetPropString(), ref y);
                }
            }

            if (Gear.Props.TryGetValue(GearPropType.ringOptionSkill, out int option) &&
                Gear.Props.TryGetValue(GearPropType.ringOptionSkillLv, out int optionLevel))
            {
                var potential = Potential.LoadFromWz(option, optionLevel, PluginManager.FindWz);
                DrawText(g, potential?.ConvertSummary(), ref y);
            }

            FinishSection(separators, sectionStart, ref y);
        }

        private void DrawEnhancements(Graphics g, List<int> separators, ref int y)
        {
            int sectionStart = y;
            y += 7;
            if (Gear.GetBooleanValue(GearPropType.exceptUpgrade))
            {
                DrawText(g, QuickViewText.Get("GearUpgradeUnavailable"), ref y, Color.Salmon);
            }
            else if (Gear.HasTuc && Gear.Props.TryGetValue(GearPropType.tuc, out int upgrades))
            {
                DrawText(g, QuickViewText.Format("GearScrollEnhancement", Gear.ScrollUp, upgrades), ref y);
                if (Gear.Hammer >= 0)
                {
                    var hammer = QuickViewText.Format(Gear.Hammer == 2 ? "GearHammerMax" : "GearHammer", Gear.Hammer);
                    DrawText(g, hammer, ref y, Emphasis);
                }
                if (Gear.PlatinumHammer >= 0)
                {
                    DrawText(g, QuickViewText.Format("GearPlatinumHammer", Gear.PlatinumHammer), ref y);
                }
            }
            if (Gear.GetBooleanValue(GearPropType.blockUpgradeStarforce))
            {
                DrawText(g, QuickViewText.Get("GearStarForceUnavailable"), ref y, Color.Salmon);
            }
            if (Gear.GetBooleanValue(GearPropType.blockUpgradeExtraOption))
            {
                DrawText(g, QuickViewText.Get("GearBonusStatUnavailable"), ref y, Color.Salmon);
            }
            if (Gear.GetBooleanValue(GearPropType.superiorEqp))
            {
                DrawText(g, GetPropertyText(GearPropType.superiorEqp), ref y, Emphasis);
            }
            DrawText(g, GetPropertyText(GearPropType.Etuc), ref y);
            DrawText(g, GetPropertyText(GearPropType.CuttableCount), ref y);
            DrawText(g, GetPropertyText(GearPropType.limitBreak), ref y, Emphasis);
            DrawText(g, GetPropertyText(GearPropType.nActivatedSocket), ref y);
            FinishSection(separators, sectionStart, ref y);

            sectionStart = y;
            y += 7;
            bool hasPotential = Gear.Options.Any(option => option != null);
            bool hasAdditional = Gear.AdditionalOptions.Any(option => option != null);
            bool potentialBlocked = Gear.GetBooleanValue(GearPropType.noPotential);
            bool fixedPotential = Gear.GetBooleanValue(GearPropType.fixedPotential);
            if (!Gear.Cash && (Gear.CanPotential || hasPotential || Gear.Grade != GearGrade.C || potentialBlocked || fixedPotential))
            {
                DrawPotential(g, "GearPotential", Gear.Grade, Gear.Options, potentialBlocked, ref y);
                if (fixedPotential)
                {
                    DrawText(g, GetPropertyText(GearPropType.fixedPotential), ref y, Subdued);
                }
            }
            if (!Gear.Cash && (Gear.CanPotential || hasAdditional || Gear.AdditionGrade != GearGrade.C || potentialBlocked))
            {
                DrawPotential(g, "GearAdditionalPotential", Gear.AdditionGrade, Gear.AdditionalOptions, potentialBlocked, ref y);
            }
            FinishSection(separators, sectionStart, ref y);

            if (!Gear.Cash && Gear.IsWeapon(Gear.type))
            {
                separators.Add(y);
                y += 7;
                g.DrawImageUnscaled(ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_soulWeapon_normal, Left, y);
                GearGraphics.DrawPlainText(g, QuickViewText.Get("GearSoulWeaponRequired"), GearGraphics.ItemDetailFont2,
                    Color.White, Left + 16, Right, ref y, LineHeight);
                y += 3;
            }
        }

        private static void DrawPotential(Graphics g, string label, GearGrade grade, Potential[] options, bool blocked, ref int y)
        {
            var color = grade switch
            {
                GearGrade.B => Color.FromArgb(106, 201, 250),
                GearGrade.A => Color.FromArgb(191, 123, 230),
                GearGrade.S => Emphasis,
                GearGrade.SS => Color.FromArgb(142, 226, 123),
                _ => Subdued,
            };
            var gradeLabel = blocked ? "GearPotentialBlocked" : grade switch
            {
                GearGrade.B => "GearPotentialRare",
                GearGrade.A => "GearPotentialEpic",
                GearGrade.S => "GearPotentialUnique",
                GearGrade.SS => "GearPotentialLegendary",
                _ => "GearPotentialNone",
            };
            var icon = (blocked ? GearGrade.C : grade) switch
            {
                GearGrade.B => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_title_rare,
                GearGrade.A => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_title_epic,
                GearGrade.S => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_title_unique,
                GearGrade.SS => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_title_legendary,
                _ => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_title_normal,
            };
            var detailIcon = grade switch
            {
                GearGrade.B => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_detail_rare,
                GearGrade.A => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_detail_epic,
                GearGrade.S => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_detail_unique,
                GearGrade.SS => ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_potential_detail_legendary,
                _ => null,
            };
            g.DrawImageUnscaled(icon, Left, y);
            var headline = QuickViewText.Format("GearPotentialHeader", QuickViewText.Get(label), QuickViewText.Get(gradeLabel));
            GearGraphics.DrawPlainText(g, headline, GearGraphics.ItemDetailFont2, color, Left + 16, Right, ref y, LineHeight);
            foreach (var option in options)
            {
                if (option != null)
                {
                    if (detailIcon != null)
                    {
                        g.DrawImageUnscaled(detailIcon, Left, y);
                    }
                    GearGraphics.DrawPlainText(g, option.ConvertSummary(), GearGraphics.ItemDetailFont2, Color.White,
                        Left + 16, Right, ref y, LineHeight);
                }
            }
        }

        private void DrawDescription(Graphics g, List<int> separators, StringResult text, ref int y)
        {
            int sectionStart = y;
            y += 7;
            var sample = Gear.Sample.Bitmap;
            if (sample != null)
            {
                float scale = Math.Min(1f, (float)(Right - Left) / sample.Width);
                int sampleWidth = Math.Max(1, (int)(sample.Width * scale));
                int sampleHeight = Math.Max(1, (int)(sample.Height * scale));
                g.DrawImage(sample, (Width - sampleWidth) / 2, y, sampleWidth, sampleHeight);
                y += sampleHeight + 4;
            }
            else if (ShowMedalTag && Gear.Props.TryGetValue(GearPropType.medalTag, out int medalTag) && !string.IsNullOrEmpty(text?.Name))
            {
                var resource = PluginManager.FindWz("UI/NameTag.img/medal/" + medalTag);
                if (resource != null)
                {
                    GearGraphics.DrawNameTag(g, resource, text.Name, Width, ref y);
                    y += 4;
                }
            }

            DrawText(g, text?.Desc, ref y);
            DrawText(g, text?[Gear.EpicHs], ref y, Emphasis);
            if (Gear.GetBooleanValue(GearPropType.noPetEquipStatMoveItem))
            {
                DrawText(g, QuickViewText.Get("GearPetStatTransferBlocked"), ref y, Emphasis);
            }
            if (Gear.GetBooleanValue(GearPropType.noLookChange))
            {
                DrawText(g, QuickViewText.Get("GearAppearanceChangeBlocked"), ref y, Emphasis);
            }
            foreach (var prop in new[]
            {
                GearPropType.only, GearPropType.onlyEquip, GearPropType.tradeAvailable,
                GearPropType.accountShareTag, GearPropType.mintable, GearPropType.colorvar,
                GearPropType.jokerToSetItem, GearPropType.blockGoldHammer, GearPropType.notExtend,
            })
            {
                DrawText(g, GetPropertyText(prop), ref y, Emphasis);
            }
            if (Gear.State == GearState.itemList)
            {
                var traits = new[]
                {
                    (GearPropType.charismaEXP, "GearTraitCharisma"), (GearPropType.senseEXP, "GearTraitSense"),
                    (GearPropType.insightEXP, "GearTraitInsight"), (GearPropType.willEXP, "GearTraitWill"),
                    (GearPropType.craftEXP, "GearTraitCraft"), (GearPropType.charmEXP, "GearTraitCharm"),
                };
                var gains = new List<string>();
                foreach (var (prop, label) in traits)
                {
                    if (Gear.Props.TryGetValue(prop, out int value) && value > 0)
                    {
                        gains.Add(QuickViewText.Format("GearTraitGain", QuickViewText.Get(label), value));
                    }
                }
                if (gains.Count > 0)
                {
                    DrawText(g, QuickViewText.Format("GearTraitSummary", string.Join("、", gains)), ref y, Emphasis);
                }
            }

            foreach (var exclusive in CharaSimLoader.LoadedExclusiveEquips.Values)
            {
                if (!exclusive.Items.Contains(Gear.ItemID))
                {
                    continue;
                }
                string description = !string.IsNullOrEmpty(exclusive.Info)
                    ? QuickViewText.Format("GearExclusiveGroup", exclusive.Info)
                    : QuickViewText.Format("GearExclusiveItems", string.Join("、", exclusive.Items.Select(GetGearName)));
                DrawText(g, description, ref y, Emphasis);
                break;
            }
            FinishSection(separators, sectionStart, ref y);
        }

        private string GetGearName(int itemId)
        {
            return StringLinker != null && StringLinker.StringEqp.TryGetValue(itemId, out var text) && !string.IsNullOrEmpty(text.Name)
                ? text.Name
                : itemId.ToString();
        }

        private Bitmap RenderSet()
        {
            if (!Gear.Props.TryGetValue(GearPropType.setItemID, out int id) ||
                !CharaSimLoader.LoadedSetItems.TryGetValue(id, out var set))
            {
                return null;
            }

            var renderer = SetItemRender ?? new SetItemTooltipRender22 { StringLinker = StringLinker };
            renderer.TargetItem = set;
            return renderer.Render();
        }

        private string GetPropertyText(GearPropType prop)
        {
            return Gear.Props.TryGetValue(prop, out int value) && value != 0
                ? ItemStringHelper.GetGearPropString(prop, value)
                : null;
        }

        private static void DrawRow(Graphics g, string label, string value, ref int y, Color? color = null)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            int labelY = y;
            var font = GearGraphics.ItemDetailFont2;
            GearGraphics.DrawPlainText(g, label, font, Subdued, Left, ValueX - 4, ref labelY, LineHeight);
            GearGraphics.DrawPlainText(g, value, font, color ?? Color.White, ValueX, Right, ref y, LineHeight);
            y = Math.Max(y, labelY);
        }

        private static void DrawText(Graphics g, string value, ref int y, Color? color = null)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (color == null || value.IndexOf('#') >= 0)
            {
                GearGraphics.DrawString(g, value, GearGraphics.ItemDetailFont2, TextColors, Left, Right, ref y, LineHeight);
            }
            else
            {
                GearGraphics.DrawPlainText(g, value, GearGraphics.ItemDetailFont2, color.Value, Left, Right, ref y, LineHeight);
            }
        }

        private static void FinishSection(List<int> separators, int start, ref int y)
        {
            if (y == start + 7)
            {
                y = start;
            }
            else
            {
                separators.Add(start);
                y += 3;
            }
        }
    }
}
