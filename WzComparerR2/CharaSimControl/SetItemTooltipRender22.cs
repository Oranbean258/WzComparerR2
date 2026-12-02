using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using WzComparerR2.CharaSim;
using WzComparerR2.PluginBase;
using WzComparerR2.WzLib;
using Resource = CharaSimResource.Resource;

namespace WzComparerR2.CharaSimControl
{
    // The frame and two-column layout follow seotbeo's renderer from issue #403.
    public class SetItemTooltipRender22 : SetItemTooltipRender
    {
        private const int Width = 298;
        private const int Inset = 14;
        private const int Right = 283;
        private const int TypeColumnWidth = 76;
        private const int LineHeight = 17;
        private const int EffectLineHeight = 15;
        private const TextFormatFlags TextFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        private static readonly Color DisabledText = Color.FromArgb(133, 145, 159);
        private static readonly Color MutedText = Color.FromArgb(183, 191, 197);
        private static readonly Dictionary<string, Color> CountColors = new Dictionary<string, Color> { { "$g", MutedText } };

        public override Bitmap Render()
        {
            if (SetItem == null)
                return null;

            using var main = RenderMain(out int mainHeight, out int divider);
            var result = new Bitmap(Width, mainHeight);
            using var graphics = Graphics.FromImage(result);
            DrawPanel(graphics, main, mainHeight, divider);
            return result;
        }

        private Bitmap RenderMain(out int height, out int divider)
        {
            var content = new Bitmap(Width, DefaultPicHeight);
            using var graphics = Graphics.FromImage(content);
            int y = 21;
            var badge = ModernTooltipResources.UIToolTipNew_img_Item_Equip_textIcon_set_normal;
            int badgeTop = y - 1;
            graphics.DrawImageUnscaled(badge, Inset, badgeTop);

            int maxCount = SetItem.Parts ? SetItem.ItemIDs.Parts.Count
                : SetItem.Effects.Keys.DefaultIfEmpty(SetItem.CompleteCount).Max();
            int partCount = SetItem.SetItemID < 0 ? SetItem.currentCount : SetItem.ItemIDs.Parts.Count(part => part.Value.Enabled);
            int countLabelLeft = DrawCount(graphics, partCount, maxCount, y - 2);
            const int nameLeft = 46;
            int nameWidth = countLabelLeft - nameLeft - 4;
            if (nameWidth > 0 && !string.IsNullOrEmpty(SetItem.SetItemName))
            {
                const TextFormatFlags nameFlags = TextFlags | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                var font = ModernTooltipTypography.DetailFont;
                int nameHeight = TextRenderer.MeasureText(graphics, SetItem.SetItemName, font, new Size(nameWidth, int.MaxValue), nameFlags).Height;
                int nameTop = badgeTop + (int)Math.Floor((badge.Height - nameHeight) / 2.0);
                TextRenderer.DrawText(graphics, SetItem.SetItemName, font, new Rectangle(nameLeft, nameTop, nameWidth, nameHeight),
                    Color.White, nameFlags);
            }
            y += 29;

            if (SetItem.SetItemID < 0 && SetItem.ItemIDs.Parts.Count == 0)
            {
                for (int i = 0; i < SetItem.CompleteCount; i++)
                {
                    DrawLabel(graphics, QuickViewText.Get("SetUnknownPart"), MutedText, Inset, y, TypeColumnWidth);
                    DrawLabel(graphics, QuickViewText.Get("SetUnequipped"), MutedText, Inset + TypeColumnWidth, y,
                        Right - Inset - TypeColumnWidth, TextFormatFlags.Right);
                    y += LineHeight;
                }
            }
            else if (SetItem.ItemIDs.Parts.Count > 0)
            {
                var characterRoot = PluginManager.FindWz(Wz_Type.Character);
                var displayedParts = new HashSet<(string Name, string Type)>();
                foreach (var part in SetItem.ItemIDs.Parts)
                    DrawPart(graphics, part.Value, characterRoot, displayedParts, ref y);
            }

            divider = y + 5;
            y = divider + 12;
            DrawEffects(graphics, ref y);
            height = y + 11;
            return content;
        }

        private void DrawPart(Graphics graphics, SetItemIDPart part, Wz_Node characterRoot,
            HashSet<(string Name, string Type)> displayedParts, ref int y)
        {
            int id = part.ItemIDs.Keys.FirstOrDefault();
            string name = part.RepresentName;
            string type = part.TypeName;
            if (id != 0 && StringLinker != null)
            {
                if (StringLinker.StringEqp.TryGetValue(id, out var gearName))
                {
                    if (string.IsNullOrEmpty(name))
                    {
                        name = Gear.GetGender(id) switch
                        {
                            0 => QuickViewText.Format("SetMale", gearName.Name),
                            1 => QuickViewText.Format("SetFemale", gearName.Name),
                            _ => gearName.Name,
                        };
                    }
                    if (string.IsNullOrEmpty(type))
                        type = ItemStringHelper.GetSetItemGearTypeString(Gear.GetGearType(id));
                }
                else if (StringLinker.StringItem.TryGetValue(id, out var itemName) && string.IsNullOrEmpty(name))
                {
                    name = itemName.Name;
                }
            }
            if (string.IsNullOrEmpty(name))
                name = id != 0 ? id.ToString() : QuickViewText.Get("SetUnknownPart");
            if (string.IsNullOrEmpty(type))
                type = QuickViewText.Get(id / 10000 == 500 ? "SetPet" : "SetGenericGear");
            if (!displayedParts.Add((name, type)))
                return;

            Color color = part.Enabled ? Color.White : DisabledText;
            ItemBase cashItem = FindCashPart(id, characterRoot);
            if (cashItem == null)
            {
                DrawLabel(graphics, type, color, Inset, y, TypeColumnWidth - 3);
                DrawLabel(graphics, name, color, Inset + TypeColumnWidth, y, Right - Inset - TypeColumnWidth);
                y += LineHeight;
                return;
            }

            var canvas = ModernTooltipResources.UIToolTip_img_Item_ItemIcon_canvas_Backgrnd;
            graphics.DrawImageUnscaled(canvas, 13, y - 2);
            graphics.DrawImageUnscaled(Resource.Item_shadow, 20, y + 27);
            var icon = cashItem.IconRaw;
            if (icon.Bitmap != null)
                graphics.DrawImageUnscaled(icon.Bitmap, 17 - icon.Origin.X, y + 33 - icon.Origin.Y);
            Bitmap cashBadge = null;
            if (cashItem is Item item && item.Props.TryGetValue(ItemPropType.wonderGrade, out long grade) && grade > 0)
                cashBadge = Resource.ResourceManager.GetObject($"CashShop_img_CashItem_label_{grade + 3}") as Bitmap;
            graphics.DrawImageUnscaled(cashBadge ?? Resource.CashItem_0, 37, y + 21);
            color = part.Enabled ? Color.White : MutedText;
            int typeWidth = MeasureText(graphics, type, ModernTooltipTypography.DetailFont);
            DrawLabel(graphics, name, color, 60, y, Right - 60 - typeWidth - 10);
            DrawLabel(graphics, type, MutedText, Right - typeWidth, y, typeWidth, TextFormatFlags.Right);
            y += 50;
        }

        private static ItemBase FindCashPart(int id, Wz_Node characterRoot)
        {
            if (id <= 0)
                return null;
            if (id / 1000000 == 5)
            {
                var pet = Item.CreateFromNode(PluginManager.FindWz($@"Item\Pet\{id:D7}.img"), PluginManager.FindWz);
                return pet?.Cash == true ? pet : null;
            }
            if (id / 1000000 <= 1 && characterRoot != null)
            {
                foreach (var category in characterRoot.Nodes)
                {
                    var node = category.FindNodeByPath($"{id:D8}.img", true);
                    if (node != null)
                    {
                        var gear = Gear.CreateFromNode(node, PluginManager.FindWz);
                        return gear?.Cash == true ? gear : null;
                    }
                }
            }
            return null;
        }

        private void DrawEffects(Graphics graphics, ref int y)
        {
            foreach (var effect in SetItem.Effects)
            {
                Color color = effect.Value.Enabled ? Color.White : DisabledText;
                bool worldEffect = SetItem.SetItemID < 0;
                int labelWidth = worldEffect ? Right - Inset : TypeColumnWidth;
                string label = worldEffect
                    ? QuickViewText.Format("SetWorldEffectHeading", effect.Key, SetItem.CompleteCount)
                    : QuickViewText.Format("SetModernEffectHeading", effect.Key);
                DrawLabel(graphics, label, color, Inset, y, labelWidth - 3);
                int labelLine = y;
                int textLeft = worldEffect ? Inset : Inset + labelWidth;
                if (worldEffect)
                    y += LineHeight;
                int effectTextTop = y;
                foreach (var (summary, style) in ModernSetEffectText.GetSummaries(effect.Value, StringLinker, IsCombineProperties))
                {
                    if (style == ModernSetEffectText.LineStyle.Potential)
                    {
                        var colors = new Dictionary<string, Color> { { string.Empty, color } };
                        GearGraphics.DrawString(graphics, summary, ModernTooltipTypography.DetailFont, colors, textLeft, Right, ref y, EffectLineHeight);
                    }
                    else
                    {
                        int left = style == ModernSetEffectText.LineStyle.TimeHeading ? 10 : textLeft;
                        GearGraphics.DrawPlainText(graphics, summary, ModernTooltipTypography.DetailFont, color, left, Right, ref y, EffectLineHeight);
                    }
                }
                // Keep the spacing after the last row of each effect group.
                if (y > effectTextTop)
                    y += LineHeight - EffectLineHeight;
                y = Math.Max(y, labelLine + LineHeight) + 7;
            }
        }

        private static int DrawCount(Graphics graphics, int count, int maxCount, int y)
        {
            var left = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_w;
            var middle = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_c;
            var right = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_e;
            var font = ModernTooltipTypography.SetCountFont;
            int textWidth = MeasureText(graphics, $"{count} / {maxCount}", font);
            int x = Right - left.Width - textWidth - right.Width;
            graphics.DrawImageUnscaled(left, x, y);
            using var texture = new TextureBrush(middle, WrapMode.Tile);
            texture.TranslateTransform(x + left.Width, y);
            graphics.FillRectangle(texture, x + left.Width, y, textWidth, middle.Height);
            int textY = y + 2;
            GearGraphics.DrawString(graphics, $"{count} #$g/ {maxCount}#", font, CountColors,
                x + left.Width, Right, ref textY, LineHeight);
            graphics.DrawImageUnscaled(right, x + left.Width + textWidth, y);
            return x;
        }

        private static int MeasureText(Graphics graphics, string text, Font font)
            => TextRenderer.MeasureText(graphics, text, font, new Size(int.MaxValue, int.MaxValue), TextFlags).Width;

        private static void DrawLabel(Graphics graphics, string text, Color color, int x, int y, int width,
            TextFormatFlags alignment = TextFormatFlags.Left)
        {
            if (width <= 0)
                return;
            TextRenderer.DrawText(graphics, text, ModernTooltipTypography.DetailFont, new Rectangle(x, y, width, LineHeight), color,
                TextFlags | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | alignment);
        }

        private static void DrawPanel(Graphics graphics, Bitmap content, int height, int divider)
        {
            var top = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_top;
            var middle = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_mid;
            var line = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_line;
            var bottom = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_btm;
            int end = height - bottom.Height;
            int topHeight = Math.Min(top.Height, divider);
            graphics.DrawImage(top, new Rectangle(0, 0, Width, topHeight), 0, 0, top.Width, topHeight, GraphicsUnit.Pixel);
            using var brush = new TextureBrush(middle, WrapMode.Tile);
            if (divider > topHeight)
            {
                brush.TranslateTransform(0, topHeight);
                graphics.FillRectangle(brush, 0, topHeight, Width, divider - topHeight);
                brush.ResetTransform();
            }
            graphics.DrawImageUnscaled(line, 0, divider);
            int midStart = divider + line.Height;
            if (end > midStart)
            {
                brush.TranslateTransform(0, midStart);
                graphics.FillRectangle(brush, 0, midStart, Width, end - midStart);
            }
            graphics.DrawImageUnscaled(bottom, 0, end);
            graphics.DrawImage(content, new Rectangle(0, 0, Width, height), 0, 0, Width, height, GraphicsUnit.Pixel);
        }
    }
}
