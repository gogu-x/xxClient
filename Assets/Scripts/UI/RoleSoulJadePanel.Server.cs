using XiuXian.Config;
using XiuXian.Config.Rows;
using UnityEngine;
using XiuXian.Network;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class RoleSoulJadePanel
    {
        private void BindService()
        {
            if (serviceBound) return;
            soulService = SoulJadeService.Instance;
            soulService.Changed += ApplyServerState;
            soulService.OperationCompleted += OnOperationCompleted;
            serviceBound = true;
        }

        private void UnbindService()
        {
            if (serviceBound && soulService != null)
            {
                soulService.Changed -= ApplyServerState;
                soulService.OperationCompleted -= OnOperationCompleted;
            }
            serviceBound = false;
        }

        private void ApplyServerState()
        {
            bool rebuildOperation = operationView != null && operationView.activeSelf;
            string selectedId = itemSelected >= 0 && itemSelected != equipped[slotSelected] ? GetSelectedOwned()?.InstanceId : null;
            ownedJades.Clear();
            for (int i = 0; i < equipped.Length; i++) { equipped[i] = -1; visibleSlotIds[i] = -1; }
            var data = soulService != null ? soulService.Data : null;
            if (data != null)
            {
                int maxLevel = System.Linq.Enumerable.Max(GameConfig.SoulJadeLevelCfg.Rows, row => row.CfgID);
                foreach (var serverItem in data.Items)
                {
                    if (string.IsNullOrEmpty(serverItem.InstanceId)) continue;
                    var definition = GameConfig.SoulJadeCfg.Get(serverItem.ConfigId);
                    var level = GameConfig.SoulJadeLevelCfg.Get(serverItem.Level);
                    var item = new OwnedJade
                    {
                        InstanceId = serverItem.InstanceId,
                        ConfigId = serverItem.ConfigId,
                        Name = GameConfig.ItemCfg.Get(serverItem.ConfigId).Name,
                        Rarity = definition.Rarity,
                        IconKey = GameConfig.ItemCfg.Get(serverItem.ConfigId).IconKey,
                        Level = serverItem.Level,
                        MaxLevel = maxLevel,
                        UpgradeCost = level.UpgradeCost,
                        RefineAttributes = new System.Collections.Generic.List<int>(serverItem.RefineAttributes)
                    };
                    foreach (var affix in serverItem.Affixes)
                    {
                        item.Affixes.Add(new JadeAffix { Key = affix.Attribute, Value = affix.Permille / 10f });
                    }
                    ownedJades.Add(item);
                }
                var slots = new System.Collections.Generic.List<global::SoulJadeSlot>(data.Slots);
                slots.Sort((left, right) => left.Slot.CompareTo(right.Slot));
                for (int i = 0; i < slots.Count && i < equipped.Length; i++)
                {
                    visibleSlotIds[i] = slots[i].Slot;
                    equipped[i] = ownedJades.FindIndex(j => j.InstanceId == slots[i].InstanceId);
                }
            }
            if (visibleSlotIds[slotSelected] < 0) slotSelected = 0;
            itemSelected = string.IsNullOrEmpty(selectedId) ? -1 : ownedJades.FindIndex(j => j.InstanceId == selectedId);
            if (itemSelected < 0) itemSelected = equipped[slotSelected];
            if (page == null) return;
            RefreshSlots();
            RefreshInventory();
            RefreshDetail();
            if (soulService == null || !soulService.IsSynchronized) CancelReforge();
            if (rebuildOperation)
            {
                if (activeJadePage == JadePage.Warehouse) BuildWarehouse(warehouseScroll.verticalNormalizedPosition);
                else BuildQuietInkOperation(operationIsUpgrade);
            }
        }

        private void OnOperationCompleted(bool success, string message)
        {
            if (FinishReforge(success, message)) return;
            if (success) CloseJadePopup();
            if (page != null && page.activeInHierarchy) Toast(message);
        }

        private void ConfirmSoulJadeOperation()
        {
            var selected = GetSelectedOwned();
            if (selected == null) return;
            BindService();
            bool sent = soulService.Upgrade(selected.InstanceId);
            if (!sent) Toast(soulService.Status);
        }

        private static Sprite OwnedIcon(OwnedJade item)
        {
            if (!string.IsNullOrEmpty(item.IconKey))
            {
                var icon = Q.Sprite(item.IconKey);
                if (icon != null) return icon;
                if (SoulJadeIcons.TryGetValue(item.IconKey, out var cached) && cached != null) return cached;
                foreach (var sprite in Resources.LoadAll<Sprite>(SoulJadeIconAtlas)) SoulJadeIcons[sprite.name] = sprite;
                if (SoulJadeIcons.TryGetValue(item.IconKey, out cached) && cached != null) return cached;
            }
            return Q.Sprite("jade_comma");
        }
    }
}
