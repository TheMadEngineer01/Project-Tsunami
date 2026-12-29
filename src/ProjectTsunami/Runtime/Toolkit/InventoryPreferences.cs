// SPDX-License-Identifier: MPL-2.0
// Copyright (c) 2026 The Mad Engineer
using System.Collections.Generic;
namespace ProjectTsunami.Runtime
{
    internal sealed partial class NativeToolkit
    {
        private const string InventoryModule = "org.jecs.projecttsunami";
        private const string InventoryGroup = "salvage";
        private static readonly string[] LootSwitches = { "invCollect", "invPreview", "invConfirm", "invCrisis",
            "invFilm", "invLeave", "invMoney", "invEquipment", "invSupplies", "invCyphers", "invSummary" };

        internal static IEnumerable<PanelSetting> InventoryProfileOptions()
        {
            foreach (string key in LootSwitches)
                yield return new PanelSetting(InventoryModule, InventoryGroup, key,
                    key != "invCollect" && key != "invCyphers");
            yield return new PanelSetting(InventoryModule, InventoryGroup, "invRange", 0, 0, 100, 1);
            yield return new PanelSetting(InventoryModule, InventoryGroup, "invMinimum", 0, 0, 10000, 1);
            yield return new PanelSetting(InventoryModule, InventoryGroup, "invMinRank", 0, 0, 10, 1);
            yield return new PanelSetting(InventoryModule, InventoryGroup, "invDelay", 0, 0, 60, 1);
            yield return new PanelSetting(InventoryModule, InventoryGroup, "invClean", false);
            yield return new PanelSetting(InventoryModule, InventoryGroup, "invKeep", true);
        }

        internal static void InventorySeedProfile(Dictionary<string,string> result)
        {
            foreach (PanelSetting setting in InventoryProfileOptions())
                if (result.ContainsKey(setting.Key)) return;
            foreach (PanelSetting setting in InventoryProfileOptions()) result.Add(setting.Key,setting.Current);
        }
    }
}
