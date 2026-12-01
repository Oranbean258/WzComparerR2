using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Drawing;
using WzComparerR2.WzLib;
using WzComparerR2.PluginBase;

namespace WzComparerR2.CharaSim
{
    public static class CharaSimLoader
    {
        private const string SetItemPath = "Etc/SetItemInfo.img";
        private const string ItemOptionPath = "Item/ItemOption.img";
        private const string WeaponQuestPath = "UI/UIWeaponQuest.img";
        private static readonly ConditionalWeakTable<Wz_Node, Dictionary<int, int>> destinyWeaponPhases = new();
        private static Wz_Node loadedSetItemTable;
        private static Wz_Node loadedItemOptionTable;

        static CharaSimLoader()
        {
            LoadedSetItems = new Dictionary<int, SetItem>();
            LoadedExclusiveEquips = new Dictionary<int, ExclusiveEquip>();
        }

        public static Dictionary<int, SetItem> LoadedSetItems { get; private set; }
        public static Dictionary<int, ExclusiveEquip> LoadedExclusiveEquips { get; private set; }

        public static void LoadSetItemsIfEmpty()
        {
            if (LoadedSetItems.Count == 0)
            {
                LoadSetItemsIfEmpty(null, null);
            }
        }

        internal static void LoadSetItemsIfEmpty(Wz_File sourceWzFile, int? setItemID)
        {
            LoadSetItems(sourceWzFile, setItemID, forceReload: false);
        }

        public static void LoadSetItems()
        {
            LoadSetItems(null, null, forceReload: true);
        }

        private static void LoadSetItems(Wz_File sourceWzFile, int? setItemID, bool forceReload)
        {
            var setItemNode = FindSetItemTable(sourceWzFile, setItemID);
            bool useSource = sourceWzFile != null && setItemNode != null;
            if (sourceWzFile != null && setItemNode == null)
            {
                // Character.wz and Etc.wz may have been opened separately.
                setItemNode = FindSetItemTable(null, setItemID);
            }
            if (setItemNode == null)
            {
                ClearSetItems();
                return;
            }

            var optionFile = useSource ? sourceWzFile : setItemNode.GetNodeWzFile();
            var optionNode = PluginManager.FindWz(ItemOptionPath, optionFile);
            if (!useSource && optionFile != null && optionNode == null)
            {
                optionNode = PluginManager.FindWz(ItemOptionPath);
            }

            if (!forceReload && LoadedSetItems.Count > 0 &&
                ReferenceEquals(setItemNode, loadedSetItemTable) && ReferenceEquals(optionNode, loadedItemOptionTable))
            {
                return;
            }

            var sets = new Dictionary<int, SetItem>();
            foreach (Wz_Node node in setItemNode.Nodes)
            {
                int setItemIndex;
                if (Int32.TryParse(node.Text, out setItemIndex))
                {
                    SetItem setItem = SetItem.CreateFromNode(node, optionNode);
                    if (setItem != null)
                        sets[setItemIndex] = setItem;
                }
            }

            LoadedSetItems.Clear();
            foreach (var set in sets)
            {
                LoadedSetItems.Add(set.Key, set.Value);
            }
            loadedSetItemTable = setItemNode;
            loadedItemOptionTable = optionNode;
        }

        private static Wz_Node FindSetItemTable(Wz_File sourceWzFile, int? setItemID)
        {
            var table = PluginManager.FindWz(SetItemPath, sourceWzFile);
            if (setItemID is int id && table?.Nodes[id.ToString(CultureInfo.InvariantCulture)] == null)
            {
                // Search the complete path so another split file can supply the requested set.
                var set = PluginManager.FindWz(FormattableString.Invariant($"{SetItemPath}/{id}"), sourceWzFile);
                return set?.ParentNode ?? table;
            }
            return table;
        }

        internal static void ClearSetItems()
        {
            LoadedSetItems.Clear();
            loadedSetItemTable = null;
            loadedItemOptionTable = null;
        }

        internal static int GetDestinyWeaponPhase(int itemID, Wz_File sourceWzFile = null)
        {
            var quest = PluginManager.FindWz(WeaponQuestPath, sourceWzFile);
            if (quest == null && sourceWzFile != null)
            {
                quest = PluginManager.FindWz(WeaponQuestPath);
            }
            if (quest == null)
            {
                return 0;
            }

            var phases = destinyWeaponPhases.GetValue(quest, ReadDestinyWeaponPhases);
            return phases.TryGetValue(itemID, out int phase) ? phase : 0;
        }

        private static Dictionary<int, int> ReadDestinyWeaponPhases(Wz_Node quest)
        {
            var phases = new Dictionary<int, int>
            {
                [1562011] = 1, [1572011] = 1,
                [1562012] = 2, [1572012] = 2,
            };
            AddDestinyWeapons(quest.FindNodeByPath(@"DestinyWeaponQuest\rewardList\3"), 1, phases);
            AddDestinyWeapons(quest.FindNodeByPath(@"DestinySecondWeaponQuest\rewardList\3"), 2, phases);
            return phases;
        }

        private static void AddDestinyWeapons(Wz_Node rewards, int phase, Dictionary<int, int> phases)
        {
            if (rewards == null)
                return;

            foreach (var job in rewards.Nodes)
            {
                foreach (var reward in job.Nodes)
                {
                    int itemID = reward.GetValueEx(0);
                    if (itemID > 0)
                        phases[itemID] = phase;
                }
            }
        }

        public static void LoadExclusiveEquipsIfEmpty()
        {
            if (LoadedExclusiveEquips.Count == 0)
            {
                LoadExclusiveEquips();
            }
        }

        public static void LoadExclusiveEquips()
        {
            Wz_Node exclusiveNode = PluginManager.FindWz("Etc/ExclusiveEquip.img");
            if (exclusiveNode == null)
                return;

            LoadedExclusiveEquips.Clear();
            foreach (Wz_Node node in exclusiveNode.Nodes)
            {
                int exclusiveEquipIndex;
                if (Int32.TryParse(node.Text, out exclusiveEquipIndex))
                {
                    ExclusiveEquip exclusiveEquip = ExclusiveEquip.CreateFromNode(node);
                    if (exclusiveEquip != null)
                        LoadedExclusiveEquips[exclusiveEquipIndex] = exclusiveEquip;
                }
            }
        }

        public static void ClearAll()
        {
            ClearSetItems();
            LoadedExclusiveEquips.Clear();
        }

        public static int GetActionDelay(string actionName)
        {
            if (string.IsNullOrEmpty(actionName))
            {
                return 0;
            }
            Wz_Node actionNode = PluginManager.FindWz("Character/00002000.img/" + actionName);
            if (actionNode == null)
            {
                return 0;
            }

            int delay = 0;
            foreach (Wz_Node frameNode in actionNode.Nodes)
            {
                Wz_Node delayNode = frameNode.Nodes["delay"];
                if (delayNode != null)
                {
                    delay += Math.Abs(delayNode.GetValue<int>());
                }
            }

            return delay;
        }
    }
}
