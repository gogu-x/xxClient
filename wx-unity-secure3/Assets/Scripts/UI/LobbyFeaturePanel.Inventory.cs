using XiuXian.Config;
using System.Linq;
using UnityEngine;
using XiuXian.Network;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    // 背包页：页签顺序对应 ItemCfg.type，0=普通资源(1)，1=装备(2)，2=魂玉(3)。
    public sealed partial class LobbyFeaturePanel
    {
        private const int InventoryTabNormal = 0, InventoryTabEquipment = 1, InventoryTabSoulJade = 2;
        private const int ItemTypeNormal = 1;
        private bool inventorySoulJadeQueried, inventoryQuerying;
        private AssetService inventoryAssets;
        private SoulJadeService inventoryJadeService;

        private void Inventory(Transform d)
        {
            Tabs(d, TabNames(Feature.Inventory), 32);
            switch (category)
            {
                case InventoryTabNormal: InventoryAssets(d); break;
                case InventoryTabEquipment:
                    DestinationRow(CenteredPageContent(d, 152), "EquipmentStorage", Q.Labels.EquipStorage, Q.Labels.EquipHint,
                        "task_furnace", 0, Q.Labels.View, OpenEquipment);
                    break;
                case InventoryTabSoulJade: InventorySoulJades(d); break;
            }
        }

        // 列出余额大于 0 的普通资源，余额来自 AssetService 保存的服务端推送。
        private void InventoryAssets(Transform d)
        {
            var assets = AssetService.Instance;
            var items = GameConfig.ItemCfg.Rows.Where(row => row.Type == ItemTypeNormal && assets.Get(row.CfgID) > 0)
                .OrderBy(row => row.CfgID).ToArray();
            if (items.Length == 0)
            {
                InventoryEmpty(d, GameConfig.FeatureMenuCfg.Get((int)Feature.Inventory).EmptyText);
                return;
            }
            var entries = Q.Scroll(d, "InventoryAssets", 0, 142, 941, 860, Mathf.Max(860, items.Length * 210));
            for (int i = 0; i < items.Length; i++)
            {
                var row = items[i];
                DestinationRow(entries, "Asset" + row.CfgID, row.Name, row.Description, row.IconKey, i * 210,
                    "×" + assets.Get(row.CfgID), null);
            }
        }

        // 列出已拥有的魂玉，每次打开背包后首次进入该页签时向服务端同步一次。
        private void InventorySoulJades(Transform d)
        {
            var service = SoulJadeService.Instance;
            if (!inventorySoulJadeQueried && !service.IsBusy)
            {
                // Reload 会同步触发 Changed，此时页面正在构建，不能重入 Rebuild；后续状态在本次构建中直接读取。
                inventorySoulJadeQueried = true;
                inventoryQuerying = true;
                service.Reload();
                inventoryQuerying = false;
            }
            var data = service.Data;
            if (!service.IsSynchronized || data == null || data.Items.Count == 0)
            {
                InventoryEmpty(d, service.IsSynchronized ? GameConfig.FeatureMenuCfg.Get((int)Feature.Inventory).EmptyText : service.Status);
                return;
            }
            var jades = data.Items.OrderBy(item => item.ConfigId).ThenByDescending(item => item.Level).ToArray();
            var entries = Q.Scroll(d, "InventorySoulJades", 0, 142, 941, 860, Mathf.Max(860, jades.Length * 210));
            for (int i = 0; i < jades.Length; i++)
            {
                var jade = jades[i];
                string title = string.IsNullOrEmpty(jade.Rarity) ? jade.Name : jade.Name + "  ·  " + jade.Rarity;
                DestinationRow(entries, "SoulJade" + jade.InstanceId, title, "Lv." + jade.Level + "/" + jade.MaxLevel,
                    jade.IconKey, i * 210, Q.Labels.View, OpenSoulJade);
            }
        }

        private static void InventoryEmpty(Transform d, string text) =>
            Q.Text(d, "EmptyState", text, 55, 220, 831, 90, 30, Q.Muted);

        // 打开背包时订阅资源和魂玉变化，数据更新后重建当前页签。
        private void SubscribeInventory()
        {
            inventorySoulJadeQueried = false;
            if (inventoryAssets != null) return;
            inventoryAssets = AssetService.Instance;
            inventoryJadeService = SoulJadeService.Instance;
            inventoryAssets.Changed += InventoryChanged;
            inventoryJadeService.Changed += InventoryChanged;
        }

        // 只解除已保存的订阅对象，避免退出时通过 Instance 重新创建服务。
        private void UnsubscribeInventory()
        {
            if (inventoryAssets != null) inventoryAssets.Changed -= InventoryChanged;
            if (inventoryJadeService != null) inventoryJadeService.Changed -= InventoryChanged;
            inventoryAssets = null;
            inventoryJadeService = null;
        }

        private void InventoryChanged()
        {
            if (inventoryQuerying || page == null || !page.activeInHierarchy || current != Feature.Inventory) return;
            if (category == InventoryTabNormal || category == InventoryTabSoulJade) Rebuild();
        }

        private void OpenSoulJade()
        {
            Close(); if (UIManager.Instance == null) return; UIManager.Instance.Show(UIScreen.Character);
            FindObjectOfType<CharacterPanel>(true)?.OpenSoulJade();
        }
    }
}
