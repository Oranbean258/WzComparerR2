using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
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

        private const TextFormatFlags TextFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        private static readonly Color Subdued = Color.FromArgb(183, 191, 197);
        private static readonly Color DarkGray = Color.FromArgb(133, 145, 159);
        private static readonly Color RestrictionColor = Color.FromArgb(255, 102, 51);
        private static readonly Color Emphasis = Color.FromArgb(255, 204, 0);
        private static readonly Dictionary<string, Color> TextColors = new Dictionary<string, Color>
        {
            { "c", Emphasis },
            { "$e", GearGraphics.ScrollEnhancementColor },
            { "$y", GearGraphics.gearCyanColor },
            { "$g", Subdued },
        };

        public override Bitmap Render()
        {
            if (Gear == null)
            {
                return null;
            }

            StringResult text = null;
            StringLinker?.StringEqp.TryGetValue(Gear.ItemID, out text);
            int destinyPhase = Gear.IsWeapon(Gear.type)
                ? CharaSimLoader.GetDestinyWeaponPhase(Gear.ItemID, Gear.SourceWzFile)
                : 0;
            int maxStar = GetModernMaxStar(destinyPhase);
            var separators = new List<int>();
            using var content = new Bitmap(Width, DefaultPicHeight);
            int y = 10;
            using (var g = Graphics.FromImage(content))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                DrawHeader(g, text, maxStar, ref y);
                separators.Add(y);
                y -= 5;
                DrawIconAndCategory(g, ref y);
                DrawRequirements(g, ref y);
                y -= 1;
                DrawProperties(g, separators, text, destinyPhase, ref y);
                DrawLimitBreak(g, separators, ref y);
                DrawDescription(g, separators, text, ref y);
                DrawEnhancements(g, separators, destinyPhase, maxStar, ref y);
                DrawRestrictions(g, ref y);
            }

            int mainHeight = Math.Min(content.Height, y + 9);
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
            int bottomY = height - bottom.Height;
            int filledY = Math.Min(top.Height, separators[0]);
            g.DrawImage(top, 0, 0, Width, filledY);
            using var texture = new TextureBrush(mid, WrapMode.Tile);
            foreach (int separator in separators)
            {
                if (separator < filledY || separator + line.Height > bottomY)
                {
                    continue;
                }
                if (separator > filledY)
                {
                    g.FillRectangle(texture, 0, filledY, Width, separator - filledY);
                }
                g.DrawImageUnscaled(line, 0, separator);
                filledY = separator + line.Height;
            }

            if (bottomY > filledY)
            {
                g.FillRectangle(texture, 0, filledY, Width, bottomY - filledY);
            }
            g.DrawImageUnscaled(bottom, 0, bottomY);
        }

        private int GetModernMaxStar(int destinyPhase)
        {
            if (Gear.GetBooleanValue(GearPropType.blockUpgradeStarforce))
            {
                return 0;
            }
            if (destinyPhase > 0 || Gear.IsGenesisWeapon)
            {
                return Math.Max(Gear.Star, destinyPhase == 2 ? 25 : 22);
            }
            if (Gear.GetMaxStar() == 0)
            {
                return Gear.Star;
            }

            Gear.Props.TryGetValue(GearPropType.reqLevel, out int level);
            bool superior = Gear.GetBooleanValue(GearPropType.superiorEqp);
            int cap = level switch
            {
                >= 138 => superior ? 15 : 30,
                >= 128 => superior ? 12 : 20,
                >= 118 => superior ? 10 : 15,
                >= 108 => superior ? 8 : 10,
                >= 95 => superior ? 5 : 8,
                _ => superior ? 3 : 5,
            };
            return Math.Max(Gear.Star, cap);
        }

        private void DrawHeader(Graphics g, StringResult text, int maxStar, ref int y)
        {
            DrawStars(g, maxStar, ref y);
            string name = text?.Name ?? QuickViewText.Get("GearUnknownName");
            int gender = Gear.GetGender(Gear.ItemID);
            if (gender == 0 || gender == 1)
            {
                name = QuickViewText.Format("GearGenderedName", name, QuickViewText.Get(gender == 0 ? "GearGenderMale" : "GearGenderFemale"));
            }
            DrawCentered(g, name, ModernTooltipTypography.TitleFont, Color.White, ref y, 20);

            string grade = null;
            Color gradeColor = Color.White;
            if (Gear.GetBooleanValue(GearPropType.specialGrade))
            {
                grade = QuickViewText.Get("GearSpecialGrade");
            }
            else if (Gear.Props.TryGetValue(GearPropType.royalSpecial, out int royal) && royal > 0)
            {
                grade = QuickViewText.Get(royal == 2 ? "GearRoyalRed" : royal == 3 ? "GearRoyalBlack" : "GearRoyalSpecial");
                gradeColor = royal == 1 ? Subdued : Emphasis;
            }
            else if (Gear.GetBooleanValue(GearPropType.masterSpecial))
            {
                grade = QuickViewText.Get("GearMasterSpecial");
                gradeColor = Color.FromArgb(102, 201, 250);
            }
            else if (Gear.GetBooleanValue(GearPropType.BTSLabel))
            {
                grade = QuickViewText.Format("GearBrandLabel", "BTS");
                gradeColor = Color.FromArgb(182, 110, 238);
            }
            else if (Gear.GetBooleanValue(GearPropType.BLACKPINKLabel))
            {
                grade = QuickViewText.Format("GearBrandLabel", "BLACKPINK");
                gradeColor = Color.FromArgb(242, 140, 160);
            }
            if (grade != null)
            {
                DrawCentered(g, grade, ModernTooltipTypography.DetailFont, gradeColor, ref y, LineHeight);
            }

            var trade = new List<string>();
            foreach (var property in new[] { GearPropType.tradeBlock, GearPropType.equipTradeBlock })
            {
                string label = property == GearPropType.equipTradeBlock && Gear.State != GearState.itemList &&
                    Gear.GetBooleanValue(property)
                    ? ItemStringHelper.GetGearPropString(GearPropType.tradeBlock, 1)
                    : GetPropertyText(property);
                if (!string.IsNullOrEmpty(label) && !trade.Contains(label))
                {
                    trade.Add(label);
                }
            }
            string cuts = GetPropertyText(GearPropType.CuttableCount);
            if (cuts != null)
            {
                trade.Add(cuts);
            }
            if (trade.Count > 0)
            {
                DrawCentered(g, string.Join(" ", trade), ModernTooltipTypography.DetailFont, RestrictionColor, ref y, LineHeight);
            }
            string accountSharing = Gear.GetBooleanValue(GearPropType.accountSharable) && Gear.GetBooleanValue(GearPropType.sharableOnce)
                ? QuickViewText.Get("GearShareOnce")
                : GetPropertyText(GearPropType.accountSharable);
            if (!string.IsNullOrEmpty(accountSharing))
            {
                DrawCentered(g, accountSharing, ModernTooltipTypography.DetailFont, RestrictionColor, ref y, LineHeight);
            }
            if (Gear.TimeLimited)
            {
                string expiration = QuickViewText.Format("GearExpires", DateTime.Now.AddDays(7));
                string extension = GetPropertyText(GearPropType.notExtend);
                DrawCentered(g, extension == null ? expiration : expiration + " " + extension,
                    ModernTooltipTypography.DetailFont, RestrictionColor, ref y, LineHeight);
            }

            y -= 1;
        }

        private void DrawStars(Graphics g, int maxStar, ref int y)
        {
            for (int index = 0; index < maxStar; index += 15)
            {
                int count = Math.Min(15, maxStar - index);
                int x = 161 - (count * 11 + ((count - 1) / 5) * 10) / 2;
                for (int star = 0; star < count; star++)
                {
                    var icon = index + star < Gear.Star
                        ? ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_starForce_star
                        : ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_starForce_empty;
                    g.DrawImageUnscaled(icon, x + star * 11 + star / 5 * 10, y);
                }

                y += 18;
            }
            if (maxStar > 0)
            {
                y += 2;
            }
        }

        private void DrawIconAndCategory(Graphics g, ref int y)
        {
            var icon = Gear.IconRaw.Bitmap != null ? Gear.IconRaw : Gear.Icon;
            var background = icon.Bitmap == null
                ? ModernTooltipResources.UIToolTipNew_img_Item_Common_ItemIcon_base
                : ModernTooltipResources.UIToolTipNew_img_Item_Common_ItemIcon_base_custom;
            g.DrawImageUnscaled(background, Left, y + 10);
            if (icon.Bitmap != null)
            {
                using var enlarged = GearGraphics.EnlargeBitmap(icon.Bitmap);
                g.DrawImageUnscaled(enlarged, Left + 6 + (1 - icon.Origin.X) * 2, y + 16 + (33 - icon.Origin.Y) * 2);
            }
            if (Gear.Cash)
            {
                using var badge = GearGraphics.EnlargeBitmap(Resource.CashItem_0);
                g.DrawImageUnscaled(badge, Left + 49, y + 63);
            }

            var font = ModernTooltipTypography.DetailFont;
            string combatPower = QuickViewText.Get("GearCombatPower");
            TextRenderer.DrawText(g, combatPower, font, new Point(Right - Measure(g, combatPower, font), y + 12), DarkGray, TextFlags);
            g.DrawImageUnscaled(ModernTooltipResources.UIToolTipNew_img_Item_Equip_imgFont_atkPow_plus_0, 293, y + 38);
            y += 78;
            int categoryTop = y;
            DrawCategories(g, ref y);
            y = Math.Max(y, categoryTop + 18);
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
            var font = ModernTooltipTypography.DetailFont;
            int x = Right;
            for (int index = labels.Count - 1; index >= 0; index--)
            {
                int labelWidth = Measure(g, labels[index], font);
                int chipWidth = start.Width + labelWidth + end.Width;
                if (x - chipWidth < Left && x != Right)
                {
                    y += middle.Height + 3;
                    x = Right;
                }

                g.DrawImageUnscaled(start, x - chipWidth, y);
                g.FillRectangle(texture, x - end.Width - labelWidth, y, labelWidth, middle.Height);
                TextRenderer.DrawText(g, labels[index], font, new Point(x - end.Width - labelWidth, y), Subdued, TextFlags);
                g.DrawImageUnscaled(end, x - end.Width, y);
                x -= chipWidth + 3;
            }
            y += middle.Height + 4;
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
            DrawRow(g, QuickViewText.Get("GearRequiredJob"), jobs.Replace("可穿戴装备", "").Replace("可使用", ""), ref y);

            Gear.Props.TryGetValue(GearPropType.reqLevel, out int level);
            Gear.Props.TryGetValue(GearPropType.reduceReq, out int reduction);
            int requiredLevel = Math.Max(0, level - reduction);
            int gender = Gear.GetGender(Gear.ItemID);
            string genderLabel = QuickViewText.Get("GearRequiredGender");
            string genderValue = gender == 0 || gender == 1
                ? QuickViewText.Get(gender == 0 ? "GearGenderMale" : "GearGenderFemale")
                : null;
            if (level > 0)
            {
                string number = reduction > 0
                    ? QuickViewText.Format("GearReducedLevel", requiredLevel, level, reduction)
                    : QuickViewText.Format("GearLevelValue", requiredLevel);
                const int genderLabelX = 232;
                const int genderValueX = 300;
                var font = ModernTooltipTypography.DetailFont;
                if (genderValue != null && Measure(g, number, font) <= genderLabelX - ValueX - 4 &&
                    Measure(g, genderLabel, font) <= genderValueX - genderLabelX - 4 &&
                    Measure(g, genderValue, font) <= Width - genderValueX - 8)
                {
                    TextRenderer.DrawText(g, genderLabel, font, new Point(genderLabelX, y), Subdued, TextFlags);
                    TextRenderer.DrawText(g, genderValue, font, new Point(genderValueX, y), Color.White, TextFlags);
                    genderValue = null;
                }
                DrawRow(g, QuickViewText.Get("GearRequiredLevel"), number, ref y,
                    CharacterStatus != null && CharacterStatus.Level < requiredLevel ? Color.Salmon : Color.White);
            }
            DrawRow(g, genderLabel, genderValue, ref y);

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

        private void DrawProperties(Graphics g, List<int> separators, StringResult text, int destinyPhase, ref int y)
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
                string label = QuickViewText.Get("GearSet");
                var font = ModernTooltipTypography.DetailFont;
                var lockIcon = ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_set_guide_lock;
                g.DrawImageUnscaled(lockIcon, Left + Measure(g, label, font) + 4, y);
                DrawRow(g, label, string.Join("，", setNames), ref y, Subdued);
            }

            var skillNames = new List<string>();
            int[] skillIds = destinyPhase switch
            {
                2 => new[] { 80004115, 80004116, 80004118 },
                1 => new[] { 80003873, 80003874 },
                _ when Gear.IsGenesisWeapon => new[] { 80002632, 80002633 },
                _ => Array.Empty<int>(),
            };
            foreach (int skillId in skillIds)
            {
                StringResult skill = null;
                StringLinker?.StringSkill.TryGetValue(skillId, out skill);
                skillNames.Add(skill?.Name ?? skillId.ToString(CultureInfo.InvariantCulture));
            }
            if (Gear.FixLevel && Gear.Props.TryGetValue(GearPropType.level, out int level))
            {
                var info = Gear.Levels?.FirstOrDefault(info => info.Level == level);
                if (info != null && info.Prob == info.ProbTotal && !string.IsNullOrEmpty(info.HS) &&
                    text?[info.HS] is string description && description.Length > 0)
                {
                    skillNames.Add(description.Replace("#c", string.Empty).Replace("#", string.Empty));
                }
            }
            if (skillNames.Count > 0)
            {
                DrawRow(g, QuickViewText.Get("GearUsableSkills"), WrapSkillNames(g, skillNames), ref y, Subdued);
            }

            if (!Gear.FixLevel && Gear.Props.TryGetValue(GearPropType.level, out int growthLevel))
            {
                var value = Gear.Levels?.Count > 0 && growthLevel >= Gear.Levels.Count
                    ? QuickViewText.Get("GearGrowthMax")
                    : QuickViewText.Format("GearGrowthValue", growthLevel);
                DrawRow(g, QuickViewText.Get("GearGrowthLevel"), value, ref y, Subdued);
            }
            if (Gear.Props.TryGetValue(GearPropType.@sealed, out int seal))
            {
                var value = Gear.Seals?.Count > 0 && seal >= Gear.Seals.Count
                    ? QuickViewText.Get("GearGrowthMax")
                    : QuickViewText.Format("GearGrowthValue", seal);
                DrawRow(g, QuickViewText.Get("GearSealLevel"), value, ref y, Subdued);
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
                DrawRow(g, QuickViewText.Get("GearAttackSpeed"), value, ref y, Subdued);
            }

            if (Gear.Props.TryGetValue(GearPropType.grade, out int grade) && grade > 0)
            {
                DrawRow(g, QuickViewText.Get("GearRank"), grade.ToString(), ref y);
            }
            if (Gear.Props.ContainsKey(GearPropType.durability))
            {
                DrawRow(g, QuickViewText.Get("GearDurability"), "100%", ref y, Color.FromArgb(204, 255, 0));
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
                DrawStat(g, stat.Key, stat.Value, standardValue, ref y);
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

        private static void DrawStat(Graphics g, GearPropType prop, int value, int standardValue, ref int y)
        {
            string original = ItemStringHelper.GetGearPropString(prop, value);
            if (string.IsNullOrEmpty(original))
            {
                return;
            }

            string label = prop switch
            {
                GearPropType.incMAD or GearPropType.incMADr => QuickViewText.Get("GearMagicAttack"),
                GearPropType.bdR or GearPropType.incBDR => QuickViewText.Get("GearBossDamage"),
                GearPropType.imdR or GearPropType.incIMDR => QuickViewText.Get("GearIgnoreDefense"),
                GearPropType.nbdR => QuickViewText.Get("GearNormalMonsterDamage"),
                _ => null,
            };
            bool enhanced = value > standardValue;
            string formatted = enhanced ? ItemStringHelper.GetGearPropDiffString(prop, value, standardValue) : original;
            string amount;
            int split = original.IndexOfAny(new[] { ':', '：' });
            if (prop is GearPropType.bdR or GearPropType.incBDR or GearPropType.nbdR)
            {
                amount = value.ToString("+0;-0;0", CultureInfo.CurrentCulture) + "%";
            }
            else if (split >= 0)
            {
                label ??= original.Substring(0, split).TrimEnd();
                amount = original.Substring(split + 1).TrimStart();
            }
            else
            {
                DrawText(g, formatted, ref y);
                return;
            }

            var font = ModernTooltipTypography.DetailFont;
            int amountX = Left + Measure(g, label, font) + 12;
            if (amountX + Measure(g, amount, font) > Right)
            {
                DrawText(g, formatted.Replace(original, label + "  " + amount), ref y);
                return;
            }

            TextRenderer.DrawText(g, label, font, new Point(Left, y), enhanced ? GearGraphics.gearCyanColor : Color.White, TextFlags);
            DrawText(g, formatted.Replace(original, amount), ref y, x: amountX);
        }

        private void DrawLimitBreak(Graphics g, List<int> separators, ref int y)
        {
            if (ShowLimitBreak && Gear.Props.TryGetValue(GearPropType.limitBreak, out int value) && value > 0)
            {
                if (separators.Count == 1)
                {
                    separators.Add(y);
                    y += 7;
                }
                var color = Color.FromArgb(204, 255, 0);
                DrawRow(g, QuickViewText.Get("GearLimitBreak"), FormatDamageCap(value), ref y, color, labelColor: color);
            }
        }

        private static string FormatDamageCap(int value)
        {
            var parts = new List<string>(3);
            int hundredMillions = value / 100_000_000;
            int tenThousands = value / 10_000 % 10_000;
            int remainder = value % 10_000;
            if (hundredMillions > 0)
                parts.Add(QuickViewText.Format("GearDamageCapHundredMillions", hundredMillions));
            if (tenThousands > 0)
                parts.Add(QuickViewText.Format("GearDamageCapTenThousands", tenThousands));
            if (remainder > 0 || parts.Count == 0)
                parts.Add(remainder.ToString(CultureInfo.CurrentCulture));
            return string.Join(" ", parts);
        }

        private void DrawEnhancements(Graphics g, List<int> separators, int destinyPhase, int maxStar, ref int y)
        {
            bool enhanceable = !Gear.Cash && (Gear.type is not (GearType.body or GearType.head or
                GearType.face or GearType.face2 or GearType.hair or GearType.hair2 or GearType.hair3 or GearType.hair4 or
                GearType.face_n or GearType.hair_n or GearType.head_n or GearType.hair2_n or
                GearType.medal or GearType.android or GearType.shovel or GearType.pickaxe or GearType.petEquip));
            Gear.Props.TryGetValue(GearPropType.tuc, out int upgrades);
            if (enhanceable)
            {
                if (separators.Count == 1)
                {
                    y += 4;
                }
                var unavailable = new List<string>();
                if (maxStar == 0)
                {
                    unavailable.Add(QuickViewText.Get("GearEnhanceStarForce"));
                }
                bool canScroll = Gear.ScrollUp > 0 || Gear.HasTuc && !Gear.GetBooleanValue(GearPropType.exceptUpgrade);
                if (!canScroll)
                {
                    unavailable.Add(QuickViewText.Get("GearEnhanceScroll"));
                }
                var type = Gear.type;
                bool allowsBonusStats = Gear.IsWeapon(type) || type is GearType.faceAccessory or GearType.eyeAccessory or
                    GearType.earrings or GearType.pendant or GearType.belt or GearType.cap or GearType.cape or GearType.coat or
                    GearType.glove or GearType.longcoat or GearType.pocket or GearType.pants or GearType.shoes or GearType.totem;
                if (!allowsBonusStats || Gear.GetBooleanValue(GearPropType.blockUpgradeExtraOption))
                {
                    unavailable.Add(QuickViewText.Get("GearEnhanceBonusStats"));
                }
                if (unavailable.Count > 0)
                {
                    DrawText(g, QuickViewText.Format("GearEnhancementUnavailable", string.Join("、", unavailable)), ref y);
                }
                if (canScroll)
                {
                    DrawScrollEnhancement(g, upgrades, ref y);
                }
                if (Gear.GetBooleanValue(GearPropType.superiorEqp))
                {
                    DrawText(g, GetPropertyText(GearPropType.superiorEqp), ref y);
                }
                DrawText(g, GetPropertyText(GearPropType.nActivatedSocket), ref y);
                DrawText(g, QuickViewText.Get("GearEnhancementHelp"), ref y, DarkGray);

                separators.Add(y - 1);
                y += 6;
                if (destinyPhase > 0)
                {
                    string inheritance = destinyPhase == 2 ? "GearDestinyInheritance" : "GearGenesisInheritance";
                    DrawPotential(g, "GearPotential", GearGrade.C, Array.Empty<Potential>(), false, ref y, inheritance);
                    DrawPotential(g, "GearAdditionalPotential", GearGrade.C, Array.Empty<Potential>(), false, ref y, inheritance);
                }
                else if (Gear.IsGenesisWeapon)
                {
                    DrawPotential(g, "GearPotential", GearGrade.S, Gear.Options, false, ref y);
                    DrawPotential(g, "GearAdditionalPotential", GearGrade.A, Gear.AdditionalOptions, false, ref y);
                }
                else
                {
                    bool blocked = Gear.GetBooleanValue(GearPropType.noPotential);
                    bool fixedPotential = Gear.GetBooleanValue(GearPropType.fixedPotential);
                    bool hasPotential = Gear.Grade != GearGrade.C || Gear.Options.Any(option => option != null);
                    bool hasAdditional = Gear.AdditionGrade != GearGrade.C || Gear.AdditionalOptions.Any(option => option != null);
                    DrawPotential(g, "GearPotential", Gear.Grade, Gear.Options, blocked || !Gear.CanPotential && !hasPotential,
                        ref y, fixedPotential: fixedPotential);
                    DrawPotential(g, "GearAdditionalPotential", Gear.AdditionGrade, Gear.AdditionalOptions,
                        blocked || fixedPotential || !Gear.CanPotential && !hasAdditional, ref y);
                }
                y += 4;
            }
            else if (Gear.type == GearType.petEquip)
            {
                DrawScrollEnhancement(g, upgrades, ref y, DarkGray);
                y += 4;
            }

            DrawText(g, GetPropertyText(GearPropType.Etuc), ref y);

            if (!Gear.Cash && Gear.IsWeapon(Gear.type))
            {
                g.DrawImageUnscaled(ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_soulWeapon_normal, Left, y - 2);
                GearGraphics.DrawPlainText(g, QuickViewText.Get("GearSoulWeaponRequired"), ModernTooltipTypography.DetailFont,
                    Color.White, Left + 14, Right, ref y, LineHeight);
                y += 4;
            }
        }

        private void DrawScrollEnhancement(Graphics g, int upgrades, ref int y, Color? color = null)
        {
            string text = Gear.ScrollUp == 0
                ? QuickViewText.Format("GearScrollEnhancementNone", upgrades)
                : QuickViewText.Format("GearScrollEnhancement", Gear.ScrollUp, upgrades);
            DrawText(g, text, ref y, color ?? (Gear.ScrollUp == 0 ? DarkGray : Color.White));
        }

        private static void DrawPotential(Graphics g, string label, GearGrade grade, Potential[] options,
            bool blocked, ref int y, string state = null, bool fixedPotential = false)
        {
            if (blocked)
            {
                grade = GearGrade.C;
            }
            var color = grade switch
            {
                GearGrade.B => Color.FromArgb(102, 255, 255),
                GearGrade.A => Color.FromArgb(187, 129, 255),
                GearGrade.S => Emphasis,
                GearGrade.SS => Color.FromArgb(204, 255, 0),
                _ => DarkGray,
            };
            var gradeLabel = state ?? (blocked ? "GearPotentialBlocked" : grade switch
            {
                GearGrade.B => "GearPotentialRare",
                GearGrade.A => "GearPotentialEpic",
                GearGrade.S => "GearPotentialUnique",
                GearGrade.SS => "GearPotentialLegendary",
                _ => "GearPotentialNone",
            });
            var icon = grade switch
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
            string headline = QuickViewText.Format("GearPotentialHeader", QuickViewText.Get(label), QuickViewText.Get(gradeLabel));
            if (fixedPotential)
            {
                headline = QuickViewText.Format("GearFixedPotential", headline);
            }
            GearGraphics.DrawPlainText(g, headline, ModernTooltipTypography.DetailFont, color, Left + 15, Right, ref y, LineHeight);
            foreach (var option in options)
            {
                if (option != null)
                {
                    if (detailIcon != null)
                    {
                        g.DrawImageUnscaled(detailIcon, Left, y);
                    }
                    GearGraphics.DrawPlainText(g, option.ConvertSummary(), ModernTooltipTypography.DetailFont, Color.White,
                        Left + 15, Right, ref y, LineHeight);
                }
            }
        }

        private void DrawDescription(Graphics g, List<int> separators, StringResult text, ref int y)
        {
            int sectionStart = y;
            bool addDivider = separators.Count == 1;
            if (addDivider)
            {
                y += 7;
            }
            int contentStart = y;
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
            DrawText(g, GetPropertyText(GearPropType.colorvar), ref y, Emphasis);
            if (Gear.State == GearState.itemList && Gear.Cash)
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

            if (y == contentStart)
            {
                y = sectionStart;
            }
            else
            {
                if (addDivider)
                {
                    separators.Add(sectionStart);
                }
                y += 4;
            }
        }

        private void DrawRestrictions(Graphics g, ref int y)
        {
            DrawText(g, GetPropertyText(GearPropType.tradeAvailable)?.TrimStart().Replace("#c", "#$g"), ref y);
            DrawText(g, GetPropertyText(GearPropType.accountShareTag)?.TrimStart().Replace("#c", "#$g"), ref y);
            if (Gear.GetBooleanValue(GearPropType.noLookChange))
            {
                DrawText(g, QuickViewText.Get("GearAppearanceChangeBlocked"), ref y, RestrictionColor);
            }

            var restrictions = new List<string>();
            if (Gear.GetBooleanValue(GearPropType.only))
            {
                restrictions.Add(QuickViewText.Get("GearDuplicateOwnershipBlocked"));
            }
            if (Gear.GetBooleanValue(GearPropType.onlyEquip))
            {
                restrictions.Add(QuickViewText.Get("GearDuplicateEquipmentBlocked"));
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
                restrictions.Add(description);
                break;
            }
            if (restrictions.Count > 0)
            {
                DrawText(g, string.Join("，", restrictions), ref y, RestrictionColor);
            }
            DrawText(g, GetPropertyText(GearPropType.blockGoldHammer), ref y, RestrictionColor);
            DrawText(g, GetPropertyText(GearPropType.mintable), ref y, RestrictionColor);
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

        private static void DrawRow(Graphics g, string label, string value, ref int y, Color? color = null, Color? labelColor = null)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            int labelY = y;
            var font = ModernTooltipTypography.DetailFont;
            DrawPlain(g, label, font, labelColor ?? Subdued, Left, ValueX - 4, ref labelY, LineHeight);
            DrawPlain(g, value, font, color ?? Color.White, ValueX, Right, ref y, LineHeight);
            y = Math.Max(y, labelY);
        }

        private static int Measure(Graphics g, string text, Font font)
        {
            return TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue), TextFlags).Width;
        }

        private static string WrapSkillNames(Graphics g, List<string> names)
        {
            var lines = new List<string>();
            string line = names[0];
            var font = ModernTooltipTypography.DetailFont;
            for (int i = 1; i < names.Count; i++)
            {
                string joined = line + "，" + names[i];
                if (Measure(g, joined, font) <= Right - ValueX)
                {
                    line = joined;
                }
                else
                {
                    lines.Add(line);
                    line = names[i];
                }
            }
            lines.Add(line);
            return string.Join("\n", lines);
        }

        private static void DrawCentered(Graphics g, string text, Font font, Color color, ref int y, int lineHeight)
        {
            int width = Measure(g, text, font);
            if (width <= Right - Left)
            {
                TextRenderer.DrawText(g, text, font, new Point((Width - width) / 2, y), color, TextFlags);
                y += lineHeight;
            }
            else
            {
                GearGraphics.DrawPlainText(g, text, font, color, Left, Right, ref y, lineHeight, TextAlignment.Center);
            }
        }

        private static void DrawPlain(Graphics g, string text, Font font, Color color, int x, int end, ref int y, int lineHeight)
        {
            if (text.IndexOfAny(new[] { '\r', '\n' }) < 0 && Measure(g, text, font) <= end - x)
            {
                TextRenderer.DrawText(g, text, font, new Point(x, y), color, TextFlags);
                y += lineHeight;
            }
            else
            {
                GearGraphics.DrawPlainText(g, text, font, color, x, end, ref y, lineHeight);
            }
        }

        private static void DrawText(Graphics g, string value, ref int y, Color? color = null, int x = Left)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (value.IndexOf('#') >= 0)
            {
                GearGraphics.DrawString(g, value, ModernTooltipTypography.DetailFont, TextColors, x, Right, ref y, LineHeight);
            }
            else
            {
                DrawPlain(g, value, ModernTooltipTypography.DetailFont, color ?? Color.White, x, Right, ref y, LineHeight);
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
                y += 4;
            }
        }
    }
}
