using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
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
        private const int TypeColumnWidth = 76;
        private const int LineHeight = 16;
        private static readonly Color DisabledText = Color.FromArgb(153, 153, 153);

        public override Bitmap Render()
        {
            if (SetItem == null)
                return null;

            using var main = RenderMain(out int mainHeight, out int divider);
            using var effects = SetItem.ExpandToolTip && SetItem.Effects.Count > 0 ? RenderExpandedEffects() : null;
            var result = new Bitmap(effects == null ? Width : Width * 2,
                effects == null ? mainHeight : Math.Max(mainHeight, effects.Height));
            using var graphics = Graphics.FromImage(result);
            DrawPanel(graphics, 0, main, mainHeight, divider);
            if (effects != null)
                graphics.DrawImageUnscaled(effects, Width, 0);
            return result;
        }

        private Bitmap RenderMain(out int height, out int divider)
        {
            var content = new Bitmap(Width, DefaultPicHeight);
            using var graphics = Graphics.FromImage(content);
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int y = 18;
            string badge = QuickViewText.Get("SetBadge");
            int badgeWidth = (int)Math.Ceiling(graphics.MeasureString(badge, GearGraphics.ItemDetailFont2).Width) + 8;
            using var badgeBrush = new SolidBrush(Color.FromArgb(89, 108, 144));
            graphics.FillRectangle(badgeBrush, Inset, y, badgeWidth, 17);
            DrawLabel(graphics, badge, Color.White, Inset + 4, y + 1, badgeWidth - 5);

            int maxCount = SetItem.Parts ? SetItem.ItemIDs.Parts.Count
                : SetItem.Effects.Keys.DefaultIfEmpty(SetItem.CompleteCount).Max();
            int partCount = SetItem.SetItemID < 0 ? SetItem.currentCount : SetItem.ItemIDs.Parts.Count(part => part.Value.Enabled);
            int countLabelLeft = DrawCount(graphics, $"{partCount} / {maxCount}", y - 1);
            int nameLeft = Inset + badgeWidth + 6;
            if (!string.IsNullOrEmpty(SetItem.SetItemName))
                DrawLabel(graphics, SetItem.SetItemName, Color.White, nameLeft, y, countLabelLeft - nameLeft - 4);
            y += 31;

            if (SetItem.SetItemID < 0 && SetItem.ItemIDs.Parts.Count == 0)
            {
                for (int i = 0; i < SetItem.CompleteCount; i++)
                {
                    DrawLabel(graphics, QuickViewText.Get("SetUnknownPart"), DisabledText, Inset, y, TypeColumnWidth);
                    DrawLabel(graphics, QuickViewText.Get("SetUnequipped"), DisabledText, Inset + TypeColumnWidth, y, Width - 2 * Inset - TypeColumnWidth);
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

            divider = -1;
            if (!SetItem.ExpandToolTip && SetItem.Effects.Count > 0)
            {
                divider = y + 4;
                y = divider + 10;
                DrawEffects(graphics, ref y);
            }

            height = y + ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_btm.Height;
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
                DrawLabel(graphics, name, color, Inset + TypeColumnWidth, y, Width - 2 * Inset - TypeColumnWidth);
                y += LineHeight;
                return;
            }

            var canvas = ModernTooltipResources.UIToolTip_img_Item_ItemIcon_canvas_Backgrnd;
            graphics.DrawImageUnscaled(canvas, Inset, y);
            graphics.DrawImageUnscaled(Resource.Item_shadow, Inset + 5, y + 28);
            var icon = cashItem.IconRaw;
            if (icon.Bitmap != null)
                graphics.DrawImageUnscaled(icon.Bitmap, Inset + 3 - icon.Origin.X, y + 33 - icon.Origin.Y);
            Bitmap cashBadge = null;
            if (cashItem is Item item && item.Props.TryGetValue(ItemPropType.wonderGrade, out long grade) && grade > 0)
                cashBadge = Resource.ResourceManager.GetObject($"CashShop_img_CashItem_label_{grade + 3}") as Bitmap;
            graphics.DrawImageUnscaled(cashBadge ?? Resource.CashItem_0, Inset + 23, y + 23);
            DrawLabel(graphics, name, color, Inset + canvas.Width + 5, y, Width - 2 * Inset - canvas.Width - 90);
            DrawLabel(graphics, type, color, Width - Inset - 80, y, 80, StringAlignment.Far);
            y += canvas.Height + 5;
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

        private Bitmap RenderExpandedEffects()
        {
            using var content = new Bitmap(Width, DefaultPicHeight);
            using var contentGraphics = Graphics.FromImage(content);
            contentGraphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int height = 17;
            DrawEffects(contentGraphics, ref height);
            height += ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_btm.Height;
            var panel = new Bitmap(Width, height);
            using var graphics = Graphics.FromImage(panel);
            DrawPanel(graphics, 0, content, height, -1);
            return panel;
        }

        private void DrawEffects(Graphics graphics, ref int y)
        {
            foreach (var effect in SetItem.Effects)
            {
                Color color = effect.Value.Enabled ? Color.White : DisabledText;
                bool worldEffect = SetItem.SetItemID < 0;
                int labelWidth = worldEffect ? Width - 2 * Inset : TypeColumnWidth;
                string label = worldEffect
                    ? QuickViewText.Format("SetWorldEffectHeading", effect.Key, SetItem.CompleteCount)
                    : QuickViewText.Format("SetEffectHeading", effect.Key);
                DrawLabel(graphics, label, color, Inset, y, labelWidth - 3);
                int labelLine = y;
                int textLeft = worldEffect ? Inset : Inset + labelWidth;
                if (worldEffect)
                    y += LineHeight;
                foreach (string summary in GetEffectSummaries(effect.Value))
                    GearGraphics.DrawPlainText(graphics, summary, GearGraphics.ItemDetailFont2, color, textLeft, Width - Inset, ref y, LineHeight);
                y = Math.Max(y, labelLine + LineHeight) + 7;
            }
        }

        private static int DrawCount(Graphics graphics, string text, int y)
        {
            var left = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_w;
            var middle = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_c;
            var right = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_common_category_e;
            int textWidth = (int)Math.Ceiling(graphics.MeasureString(text, GearGraphics.ItemDetailFont2).Width) + 4;
            int x = Width - Inset - left.Width - textWidth - right.Width;
            graphics.DrawImageUnscaled(left, x, y);
            using var texture = new TextureBrush(middle, WrapMode.Tile);
            texture.TranslateTransform(x + left.Width, y);
            graphics.FillRectangle(texture, x + left.Width, y, textWidth, middle.Height);
            DrawLabel(graphics, text, Color.White, x + left.Width + 2, y + 1, textWidth);
            graphics.DrawImageUnscaled(right, x + left.Width + textWidth, y);
            return x;
        }

        private static void DrawLabel(Graphics graphics, string text, Color color, int x, int y, int width,
            StringAlignment alignment = StringAlignment.Near)
        {
            if (width <= 0)
                return;
            using var brush = new SolidBrush(color);
            using var format = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = alignment,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap,
            };
            graphics.DrawString(text, GearGraphics.ItemDetailFont2, brush, new RectangleF(x, y, width, LineHeight), format);
        }

        private static void DrawPanel(Graphics graphics, int x, Bitmap content, int height, int divider)
        {
            var top = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_top;
            var middle = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_mid;
            var line = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_line;
            var bottom = ModernTooltipResources.UIToolTipNew_img_Item_Equip_frame_set_btm;
            int end = height - bottom.Height;
            int topHeight = Math.Min(top.Height, divider >= 0 ? divider : end);
            graphics.DrawImage(top, new Rectangle(x, 0, Width, topHeight), 0, 0, top.Width, topHeight, GraphicsUnit.Pixel);
            using var brush = new TextureBrush(middle, WrapMode.Tile);
            brush.TranslateTransform(x, topHeight);
            if (end > topHeight)
                graphics.FillRectangle(brush, x, topHeight, Width, end - topHeight);
            if (divider >= 0)
                graphics.DrawImageUnscaled(line, x, divider);
            graphics.DrawImageUnscaled(bottom, x, end);
            graphics.DrawImage(content, new Rectangle(x, 0, Width, height), 0, 0, Width, height, GraphicsUnit.Pixel);
        }
    }
}
