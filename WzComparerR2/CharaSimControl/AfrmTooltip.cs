using System;
using System.Drawing;
using System.Windows.Forms;
using WzComparerR2.Common;
using WzComparerR2.CharaSim;
using WzComparerR2.Config;
using WzComparerR2.Controls;

namespace WzComparerR2.CharaSimControl
{
    public class AfrmTooltip : AlphaForm
    {
        public AfrmTooltip()
        {
            this.menu = new ContextMenuStrip();
            this.menu.Items.Add(new ToolStripMenuItem("复制(&C)", null, tsmiCopy_Click));
            this.menu.Items.Add(new ToolStripMenuItem("保存(&S)", null, tsmiSave_Click));
            var enhancementSeparator = new ToolStripSeparator();
            var enhancementItem = new ToolStripMenuItem("强化设置…", null, EditGearEnhancement);
            var resetEnhancementItem = new ToolStripMenuItem("恢复原始预览", null, ResetGearEnhancement);
            this.menu.Items.AddRange(new ToolStripItem[] { enhancementSeparator, enhancementItem, resetEnhancementItem });
            this.menu.Opening += (_, _) =>
            {
                bool canEditGear = this.ShowMenu && this.item is Gear;
                enhancementSeparator.Visible = canEditGear;
                enhancementItem.Visible = canEditGear;
                resetEnhancementItem.Visible = canEditGear && this.previewGear != null;
            };
            this.ContextMenuStrip = this.menu;

            this.Size = new Size(1, 1);
            this.HideOnHover = true;
            this.FamiliarRender = new FamiliarTooltipRender();
            this.SkillRender = new SkillTooltipRender2();
            this.RecipeRender = new RecipeTooltipRender();
            this.MobRender = new MobTooltipRenderer();
            this.NpcRender = new NpcTooltipRenderer();
            this.SizeChanged += AfrmTooltip_SizeChanged;

            this.MouseClick += AfrmTooltip_MouseClick;
        }

        private object item;
        private Gear previewGear;

        private readonly ContextMenuStrip menu;
        private bool showMenu;
        private bool showID;
        private readonly GearTooltipRender2 classicGearRender = new GearTooltipRender2();
        private readonly ItemTooltipRender2 classicItemRender = new ItemTooltipRender2();
        private GearTooltipRender22 modernGearRender;
        private ItemTooltipRender22 modernItemRender;

        public Object TargetItem
        {
            get { return item; }
            set
            {
                if (!ReferenceEquals(item, value))
                {
                    this.previewGear = null;
                }
                item = value;
            }
        }

        public StringLinker StringLinker { get; set; }
        public Character Character { get; set; }

        
        public FamiliarTooltipRender FamiliarRender { get; private set; }
        internal QuickViewStyle PreviewStyle { get; set; }

        public GearTooltipRender2 GearRender => this.PreviewStyle == QuickViewStyle.Modern
            ? this.modernGearRender ??= new GearTooltipRender22 { ShowObjectID = this.showID }
            : this.classicGearRender;

        public ItemTooltipRender2 ItemRender => this.PreviewStyle == QuickViewStyle.Modern
            ? this.modernItemRender ??= new ItemTooltipRender22 { ShowObjectID = this.showID }
            : this.classicItemRender;
        public SkillTooltipRender2 SkillRender { get; private set; }
        public RecipeTooltipRender RecipeRender { get; private set; }
        public MobTooltipRenderer MobRender { get; private set; }
        public NpcTooltipRenderer NpcRender { get; private set; }

        internal bool SetPreviewOptions(QuickViewStyle style, bool showLimitBreak)
        {
            bool changed = this.PreviewStyle != style || this.GearRender.ShowLimitBreak != showLimitBreak;
            this.PreviewStyle = style;
            this.GearRender.ShowLimitBreak = showLimitBreak;
            this.ItemRender.ShowLinkedGearLimitBreak = showLimitBreak;
            return changed;
        }

        public string ImageFileName { get; set; }

        public bool ShowID
        {
            get { return this.showID; }
            set
            {
                this.showID = value;
                this.FamiliarRender.ShowObjectID = value;
                this.classicGearRender.ShowObjectID = value;
                this.classicItemRender.ShowObjectID = value;
                if (this.modernGearRender != null)
                    this.modernGearRender.ShowObjectID = value;
                if (this.modernItemRender != null)
                    this.modernItemRender.ShowObjectID = value;
                this.SkillRender.ShowObjectID = value;
                this.RecipeRender.ShowObjectID = value;
            }
        }

        public bool ShowMenu
        {
            get { return showMenu; }
            set { showMenu = value; }
        }

        public override void Refresh()
        {
            this.PreRender();
            if (this.Bitmap != null)
            {
                this.SetBitmap(Bitmap);
                this.CaptionRectangle = new Rectangle(0, 0, Bitmap.Width, Bitmap.Height);
                base.Refresh();
            }
        }

        public void PreRender()
        {
            if (this.item == null)
                return;

            TooltipRender renderer;
            if (item is Item itemTarget)
            {
                var itemRenderer = this.ItemRender;
                itemRenderer.Item = itemTarget;
                renderer = itemRenderer;
            }
            else if (item is Familiar)
            {
                renderer = FamiliarRender;
                FamiliarRender.Familiar = this.item as Familiar;
                // FamiliarRender.UseAssembleUI = EnableAssembleTooltip;
            }
            else if (item is Gear gear)
            {
                var gearRenderer = this.GearRender;
                gearRenderer.Gear = this.previewGear ?? gear;
                renderer = gearRenderer;
            }
            else if (item is Skill)
            {
                renderer = SkillRender;
                SkillRender.Skill = this.item as Skill;
            }
            else if (item is Recipe)
            {
                renderer = RecipeRender;
                RecipeRender.Recipe = this.item as Recipe;
            }
            else if (item is Mob)
            {
                renderer = MobRender;
                MobRender.MobInfo = this.item as Mob;
            }
            else if (item is Npc)
            {
                renderer = NpcRender;
                NpcRender.NpcInfo = this.item as Npc;
            }
            else
            {
                this.Bitmap = null;
                renderer = null;
                return;
            }
            renderer.StringLinker = StringLinker;
            this.Bitmap = renderer.Render();
        }

        private void EditGearEnhancement(object sender, EventArgs e)
        {
            if (this.item is not Gear gear)
            {
                return;
            }

            int destinyPhase = Gear.IsWeapon(gear.type)
                ? CharaSimLoader.GetDestinyWeaponPhase(gear.ItemID, gear.SourceWzFile)
                : 0;
            var rules = new GearEnhancementRules(gear, destinyPhase);
            StringResult text = null;
            this.StringLinker?.StringEqp.TryGetValue(gear.ItemID, out text);
            string gearName = text?.Name ?? QuickViewText.Get("GearUnknownName");
            using var dialog = new FrmGearEnhancement(gear, this.previewGear ?? gear, rules, gearName);
            if (dialog.ShowDialog(this) == DialogResult.OK && ReferenceEquals(this.item, gear))
            {
                this.previewGear = dialog.PreviewGear;
                this.Refresh();
            }
        }

        private void ResetGearEnhancement(object sender, EventArgs e)
        {
            this.previewGear = null;
            this.Refresh();
        }

        void AfrmTooltip_MouseClick(object sender, System.Windows.Forms.MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && this.showMenu)
            {
                this.menu.Show(this, e.Location);
            }
        }

        void tsmiCopy_Click(object sender, EventArgs e)
        {
            if (this.Bitmap != null)
            {
                var dataObj = new ImageDataObject(this.Bitmap, this.ImageFileName);
                Clipboard.SetDataObject(dataObj, false);
            }
        }

        void tsmiSave_Click(object sender, EventArgs e)
        {
            if (this.Bitmap != null && this.item != null)
            {
                using (SaveFileDialog dlg = new SaveFileDialog())
                {
                    dlg.Filter = "*.png|*.png|*.*|*.*";
                    dlg.FileName = this.ImageFileName;

                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        this.Bitmap.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
            }
        }

        void AfrmTooltip_SizeChanged(object sender, EventArgs e)
        {
            if (this.Bitmap != null)
                this.SetClientSizeCore(this.Bitmap.Width, this.Bitmap.Height);
        }
    }
}
