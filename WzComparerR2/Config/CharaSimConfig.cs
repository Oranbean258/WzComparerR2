using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Configuration;

namespace WzComparerR2.Config
{
    public enum QuickViewStyle
    {
        Classic,
        Modern,
    }

    [SectionName("WcR2.CharaSim")]
    public sealed class CharaSimConfig : ConfigSectionBase<CharaSimConfig>
    {
        [ConfigurationProperty("selectedFontIndex")]
        public ConfigItem<int> SelectedFontIndex
        {
            get { return (ConfigItem<int>)this["selectedFontIndex"]; }
            set { this["selectedFontIndex"] = value; }
        }

        [ConfigurationProperty("autoQuickView")]
        public ConfigItem<bool> AutoQuickView
        {
            get { return (ConfigItem<bool>)this["autoQuickView"]; }
            set { this["autoQuickView"] = value; }
        }

        [ConfigurationProperty("quickViewStyle", DefaultValue = QuickViewStyle.Classic)]
        public QuickViewStyle QuickViewStyle
        {
            get { return (QuickViewStyle)this["quickViewStyle"]; }
            set { this["quickViewStyle"] = value; }
        }

        [ConfigurationProperty("skill")]
        public CharaSimSkillConfig Skill
        {
            get { return (CharaSimSkillConfig)this["skill"]; }
        }

        [ConfigurationProperty("damageSkin")]
        public CharaSimDamageSkinConfig DamageSkin
        {
            get { return (CharaSimDamageSkinConfig)this["damageSkin"]; }
        }

        [ConfigurationProperty("gear")]
        public CharaSimGearConfig Gear
        {
            get { return (CharaSimGearConfig)this["gear"]; }
        }

        [ConfigurationProperty("item")]
        public CharaSimItemConfig Item
        {
            get { return (CharaSimItemConfig)this["item"]; }
        }

        [ConfigurationProperty("recipe")]
        public CharaSimRecipeConfig Recipe
        {
            get { return (CharaSimRecipeConfig)this["recipe"]; }
        }

        [ConfigurationProperty("mob")]
        public CharaSimMobConfig Mob
        {
            get { return (CharaSimMobConfig)this["mob"]; }
        }

        [ConfigurationProperty("npc")]
        public CharaSimNpcConfig Npc
        {
            get { return (CharaSimNpcConfig)this["npc"]; }
        }
    }
}
