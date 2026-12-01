using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using WzComparerR2.CharaSim;
using WzComparerR2.Common;
using WzComparerR2.PluginBase;
using WzComparerR2.Text;
using WzComparerR2.WzLib;
using Resource = CharaSimResource.Resource;

namespace WzComparerR2.CharaSimControl
{
    public class ItemTooltipRender22 : ItemTooltipRender2
    {
        private const int DefaultWidth = 300;
        private const int LineHeight = 18;
        private const int IconLeft = 15;
        private const int TextLeft = 105;
        private const int TextRightMargin = 26;

        private static readonly Dictionary<string, Color> TextColors = new Dictionary<string, Color>
        {
            { "c", Color.FromArgb(255, 204, 0) },
            { "$r", Color.FromArgb(255, 138, 24) },
            { "$g", Color.FromArgb(204, 255, 0) },
        };

        private static readonly (ItemPropType Property, string TextKey)[] TopAttributes =
        {
            (ItemPropType.quest, "ItemQuest"),
            (ItemPropType.pquest, "ItemPartyQuest"),
            (ItemPropType.tradeBlock, "ItemTradeBlocked"),
            (ItemPropType.accountSharable, "ItemAccountSharable"),
            (ItemPropType.accountSharableAfterExchange, "ItemAccountSharableAfterExchange"),
            (ItemPropType.mintable, "ItemMintable"),
        };

        protected override bool ShowFamiliarAlongsideItem => true;

        protected override TooltipRender CreateLinkedRecipeRenderer() => new RecipeTooltipRender { UseModernStyle = true };

        protected override TooltipRender CreateLinkedGearRenderer() => new GearTooltipRender22();

        protected override TooltipRender CreateLinkedItemRenderer() => new ItemTooltipRender22();

        protected override TooltipRender CreateLinkedSetRenderer() => new SetItemTooltipRender22();

        protected override Bitmap RenderItem(out int height, out IReadOnlyList<int> separators)
        {
            var splitters = new List<int>();
            separators = splitters;
            if (StringLinker == null || !StringLinker.StringItem.TryGetValue(Item.ItemID, out var strings))
            {
                strings = new StringResult();
            }

            string title = strings.Name ?? QuickViewText.Get("ItemMissingName");
            title = title.Replace("\r", string.Empty).Replace("\n", string.Empty);
            int width = DefaultWidth;
            if (int.TryParse(strings["fixWidth"], out int fixedWidth) && fixedWidth > 0)
            {
                width = Math.Max(fixedWidth, TextLeft + TextRightMargin + 1);
            }

            using var titleFormat = new StringFormat(StringFormat.GenericDefault)
            {
                Alignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap,
            };
            using (var measureBitmap = new Bitmap(1, 1))
            using (var measuring = Graphics.FromImage(measureBitmap))
            {
                float titleWidth = measuring.MeasureString(title, GearGraphics.ItemNameFont2, short.MaxValue, titleFormat).Width;
                width = Math.Max(width, (int)Math.Ceiling(titleWidth + 13));
            }

            var bitmap = new Bitmap(width, DefaultPicHeight);
            using var g = Graphics.FromImage(bitmap);
            height = 10;
            g.DrawString(title, GearGraphics.ItemNameFont2, Brushes.White, width / 2f, height, titleFormat);
            height += 20;

            Item.Props.TryGetValue(ItemPropType.wonderGrade, out long wonderGrade);
            var (gradeKey, gradeColor) = wonderGrade switch
            {
                1 => ("ItemWonderBlack", Color.FromArgb(255, 204, 0)),
                4 => ("ItemLunaSweet", Color.FromArgb(255, 102, 204)),
                5 => ("ItemLunaDream", Color.FromArgb(0, 204, 255)),
                6 => ("ItemLunaPetite", Color.FromArgb(187, 119, 255)),
                _ => (null, Color.Empty),
            };
            if (gradeKey != null)
            {
                GearGraphics.DrawPlainText(g, QuickViewText.Get(gradeKey), GearGraphics.ItemDetailFont2,
                    gradeColor, 0, width, ref height, 15, TextAlignment.Center);
            }

            foreach (var (property, textKey) in TopAttributes)
            {
                if (Item.GetBooleanValue(property))
                {
                    DrawText(g, $"#$r{QuickViewText.Get(textKey)}#", 0, width, ref height, TextAlignment.Center);
                }
            }

            bool isPet = Item.ItemID / 10000 == 500;
            DrawText(g, GetExpiration(isPet), 0, width, ref height, TextAlignment.Center);
            splitters.Add(height - 1);
            height += 7;

            int iconY = height;
            DrawIcon(g, iconY, wonderGrade);
            int textRight = width - TextRightMargin;
            height += 3;

            if (Item.Recipes.Count > 0)
            {
                long skillId = Item.Specs.TryGetValue(ItemSpecType.reqSkill, out long id) ? id : Item.Recipes[0] / 10000 * 10000;
                long skillLevel = Item.Specs.TryGetValue(ItemSpecType.reqSkillLevel, out long requiredSkillLevel) ? requiredSkillLevel : 1;
                string skillName = StringLinker != null && StringLinker.StringSkill.TryGetValue((int)skillId, out var skill)
                    ? skill.Name : null;
                DrawText(g, QuickViewText.Format("ItemRequiredSkillLevel", skillName ?? QuickViewText.Get("ItemMissingName"), skillLevel),
                    TextLeft, textRight, ref height);
                height += 3;
            }
            else if (Item.Props.TryGetValue(ItemPropType.reqLevel, out long level) && level > 0)
            {
                DrawText(g, QuickViewText.Format("ItemRequiredLevel", level), TextLeft, textRight, ref height);
                height += 3;
            }

            if (isPet)
            {
                DrawText(g, $"#$g{QuickViewText.Format("ItemPetStats", 1, 100, 0)}#", TextLeft, textRight, ref height);
                height += 3;
            }

            string description = Item.Level > 0 ? QuickViewText.Format("ItemLevelDescription", Item.Level, strings.Desc) : strings.Desc;
            DrawText(g, ExpandItemReferences(description), TextLeft, textRight, ref height);
            DrawText(g, ExpandItemReferences(strings.AutoDesc), TextLeft, textRight, ref height);

            if (Item.Specs.TryGetValue(ItemSpecType.recipeUseCount, out long count) && count > 0)
            {
                DrawText(g, QuickViewText.Format("ItemRecipeUses", count), TextLeft, textRight, ref height);
            }
            else if (Item.Specs.TryGetValue(ItemSpecType.recipeValidDay, out long days) && days > 0)
            {
                DrawText(g, QuickViewText.Format("ItemRecipeDays", days), TextLeft, textRight, ref height);
            }

            DrawSample(g, strings, width, iconY, ref height);

            var bottomAttributes = new List<string>();
            if (!string.IsNullOrEmpty(strings["desc_leftalign"]))
            {
                bottomAttributes.Add(ExpandItemReferences(strings["desc_leftalign"]));
            }
            if (Item.GetBooleanValue(ItemPropType.only))
            {
                bottomAttributes.Add($"#$r{QuickViewText.Get("ItemUnique")}#");
            }
            if (Item.Props.TryGetValue(ItemPropType.tradeAvailable, out long trade))
            {
                switch (trade)
                {
                    case 1:
                        bottomAttributes.Add($"#$r{QuickViewText.Get("ItemTradeScissors")}#");
                        break;
                    case 2:
                        bottomAttributes.Add($"#$r{QuickViewText.Get("ItemTradePlatinumScissors")}#");
                        break;
                }
            }

            if (bottomAttributes.Count > 0)
            {
                height = Math.Max(height, iconY + 88);
                splitters.Add(height - 1);
                height += 10;
                foreach (string attribute in bottomAttributes)
                {
                    DrawText(g, attribute, IconLeft, textRight, ref height);
                }
            }

            height = Math.Max(iconY + 92, height + 2);
            return bitmap;
        }

        protected override void DrawItemPanel(Graphics g, Bitmap itemBitmap, int height, IReadOnlyList<int> separators)
        {
            GearGraphics.DrawModernTooltipBack(g, 0, 0, itemBitmap.Width, height);
            Bitmap separator = ModernTooltipResources.UIToolTipNew_img_Skill_Frame_dotline_c;
            g.CompositingMode = CompositingMode.SourceCopy;
            foreach (int y in separators)
            {
                using var brush = new TextureBrush(separator);
                brush.TranslateTransform(6, y);
                g.FillRectangle(brush, 6, y, itemBitmap.Width - 12, separator.Height);
            }
            g.CompositingMode = CompositingMode.SourceOver;
            g.DrawImage(itemBitmap, 0, 0, new Rectangle(0, 0, itemBitmap.Width, height), GraphicsUnit.Pixel);
        }

        private string GetExpiration(bool isPet)
        {
            DateTime now = DateTime.Now;
            if (Item.TimeLimited)
            {
                return QuickViewText.Format(Item.Cash ? "ItemExpirationHour" : "ItemExpirationMinute", now.AddDays(7));
            }
            bool hasLife = Item.Props.TryGetValue(ItemPropType.life, out long life);
            if (Item.GetBooleanValue(ItemPropType.permanent) || (isPet && hasLife && life == 0))
            {
                return QuickViewText.Get("ItemPermanent");
            }
            if (hasLife && life > 0 && life < (DateTime.MaxValue - now).TotalDays)
            {
                return QuickViewText.Format("ItemMagicExpiration", now.AddDays(life));
            }
            return null;
        }

        private void DrawIcon(Graphics g, int y, long wonderGrade)
        {
            g.DrawImage(ModernTooltipResources.UIToolTipNew_img_Item_Common_ItemIcon_base, IconLeft, y);
            if (Item.Icon.Bitmap != null)
            {
                using var icon = GearGraphics.EnlargeBitmap(Item.Icon.Bitmap);
                g.DrawImage(icon, IconLeft + 6 + (1 - Item.Icon.Origin.X) * 2, y + 6 + (33 - Item.Icon.Origin.Y) * 2);
            }

            if (Item.Cash)
            {
                Bitmap badge = null;
                if (wonderGrade > 0)
                {
                    badge = Resource.ResourceManager.GetObject($"CashShop_img_CashItem_label_{wonderGrade + 3}") as Bitmap;
                }
                using var icon = GearGraphics.EnlargeBitmap(badge ?? Resource.CashItem_0);
                g.DrawImage(icon, IconLeft + 48, y + 48);
            }
        }

        private void DrawSample(Graphics g, StringResult strings, int width, int iconY, ref int y)
        {
            using Bitmap damageSkinSample = Item.Sample.Bitmap == null && ShowDamageSkin && Item.DamageSkinID is int damageSkinId
                ? FindDamageSkinSample(damageSkinId) : null;
            Bitmap sample = Item.Sample.Bitmap ?? damageSkinSample;
            if (sample != null)
            {
                y = Math.Max(y + 7, iconY + 87);
                int sampleWidth = Math.Min(sample.Width, width - 2 * IconLeft);
                int sampleHeight = Math.Max(1, (int)Math.Round((double)sample.Height * sampleWidth / sample.Width));
                g.DrawImage(sample, new Rectangle((width - sampleWidth) / 2, y, sampleWidth, sampleHeight),
                    0, 0, sample.Width, sample.Height, GraphicsUnit.Pixel);
                y += sampleHeight + 2;
            }

            if (ShowNickTag && Item.Props.TryGetValue(ItemPropType.nickTag, out long tagId) && TryGetNickResource(tagId, out Wz_Node tag))
            {
                y = Math.Max(y + 7, iconY + 87);
                string tagName = strings["nickWithQR"] is string nickWithQr
                    ? Regex.Replace(nickWithQr, "#qr.*?#", _ => strings["qrDefault"] ?? string.Empty)
                    : strings.Name ?? QuickViewText.Get("ItemMissingName");
                GearGraphics.DrawNameTag(g, tag, tagName, width, ref y);
                y += 6;
            }
        }

        private static Bitmap FindDamageSkinSample(int damageSkinId)
        {
            foreach (string root in new[] { "Etc", "Effect" })
            {
                var sample = PluginManager.FindWz($@"{root}\DamageSkin.img\{damageSkinId}\sample")?.ResolveUol();
                var png = sample?.GetLinkedSourceNode(PluginManager.FindWz)?.ResolveUol()?.GetValue<Wz_Png>();
                if (png != null)
                {
                    return png.ExtractPng();
                }
            }
            return null;
        }

        private string ExpandItemReferences(string description)
        {
            if (string.IsNullOrEmpty(description))
            {
                return description;
            }
            return Regex.Replace(description, @"#t\s*([0-9]+)[^#]*#", match =>
            {
                string id = match.Groups[1].Value;
                if (StringLinker != null && int.TryParse(id, out int itemId)
                    && (StringLinker.StringItem.TryGetValue(itemId, out var result)
                        || StringLinker.StringEqp.TryGetValue(itemId, out result)))
                {
                    return result.Name ?? id;
                }
                return id;
            });
        }

        private static void DrawText(Graphics g, string text, int left, int right, ref int y, TextAlignment alignment = TextAlignment.Left)
        {
            if (!string.IsNullOrEmpty(text))
            {
                GearGraphics.DrawString(g, text, GearGraphics.ItemDetailFont2, TextColors, left, right, ref y, LineHeight, alignment);
            }
        }
    }
}
