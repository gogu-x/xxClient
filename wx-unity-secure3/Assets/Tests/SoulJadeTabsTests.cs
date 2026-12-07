using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using XiuXian.Core;
using XiuXian.Network;

namespace XiuXian.Tests
{
    public class SoulJadeTabsTests
    {
        [UnityTest]
        public IEnumerator TabsWorkAfterReloadWithAndWithoutASelectedJade()
        {
            var root = new GameObject("TestCanvas", typeof(Canvas), typeof(GraphicRaycaster));
            var events = new GameObject("TestEvents", typeof(EventSystem));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var panel = root.AddComponent<RoleSoulJadePanel>();
            var raycaster = root.GetComponent<GraphicRaycaster>();
            var pointer = new PointerEventData(events.GetComponent<EventSystem>());
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;

            void Tap(string name)
            {
                Canvas.ForceUpdateCanvases();
                var button = root.GetComponentsInChildren<Button>().Last(b => b.name == name);
                var rect = (RectTransform)button.transform;
                pointer.position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
                var hits = new List<RaycastResult>();
                raycaster.Raycast(pointer, hits);
                Assert.IsNotEmpty(hits, name);
                var receiver = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                Assert.AreEqual(button.gameObject, receiver, name + " hit " + string.Join(", ", hits.Select(h => h.gameObject.name)));
                ExecuteEvents.Execute(receiver, pointer, ExecuteEvents.pointerClickHandler);
            }

            bool Visible(string name) => root.GetComponentsInChildren<Transform>().Any(t => t.name == name);
            try
            {
                // Reproduce a retained page with lost managed state after a script reload.
                var type = typeof(RoleSoulJadePanel);
                type.GetField("pageBound", fields).SetValue(panel, false);
                panel.Open();
                yield return null;
                Assert.IsFalse(Visible("InventoryTitle") || Visible("SocketTab"));
                Tap("RefineTab");
                Assert.IsTrue(Visible("SoulJadeRefinePage") && Visible("SelectionHint"));
                Assert.IsFalse(Visible("ConfirmSoulJadeOperation"));
                yield return null;
                Tap("UpgradeTab");
                Assert.IsTrue(Visible("SoulJadeUpgradePage") && Visible("SelectionHint"));
                yield return null;
                Tap("WarehouseTab");
                Assert.IsTrue(Visible("SoulJadeWarehousePage") && Visible("WarehouseEmpty"));
                yield return null;
                Tap("Back");
                Assert.IsFalse(Visible("SoulJadeWarehousePage"));

                var snapshot = new RoleSoulJadeData();
                var jade = new SoulJadeItem { InstanceId = "test-jade", ConfigId = 1, Level = 9 };
                jade.Affixes.Add(new SoulJadeAffix { Attribute = 2, Permille = 28 });
                jade.Affixes.Add(new SoulJadeAffix { Attribute = 1001, Permille = 0 });
                jade.RefineAttributes.Add(new[] { 1, 2, 3, 4, 1001 });
                snapshot.Items.Add(jade);
                snapshot.Items.Add(new SoulJadeItem { InstanceId = "material", ConfigId = 2, Level = 1 });
                snapshot.Slots.Add(new SoulJadeSlot { Slot = 1 });
                typeof(SoulJadeService).GetProperty("Data").SetValue(SoulJadeService.Instance, snapshot);
                type.GetMethod("ApplyServerState", fields).Invoke(panel, null);
                yield return null;
                Assert.IsTrue(Visible("OwnedJade_0"));
                Tap("JadeSocket_0");
                Assert.IsFalse(Visible("JadePopup"));
                Tap("OwnedJade_0");
                yield return null;
                Assert.IsTrue(Visible("JadePopup"));
                Assert.IsTrue(Visible("OwnedJade_0"));
                Assert.IsTrue(Visible("ReplaceJade"));
                Tap("CloseJadePopup");
                Assert.IsFalse(Visible("JadePopup"));
                Tap("UpgradeTab");
                Assert.IsTrue(Visible("OperationSummary") && Visible("ConfirmSoulJadeOperation"));
                string Cell(int index, string column)
                {
                    var row = root.GetComponentsInChildren<Transform>().Single(t => t.name == "AffixChange" + index);
                    var label = row.Find(column).GetComponent("TextMeshProUGUI");
                    return (string)label.GetType().GetProperty("text").GetValue(label);
                }
                Assert.AreEqual("+2.8%", Cell(0, "Before"));
                Assert.AreEqual("+3%", Cell(0, "After"));
                Assert.AreEqual("保持", Cell(1, "After"));
                Assert.AreEqual("未解锁", Cell(2, "Before"));
                Assert.AreEqual("生命", Cell(2, "Attribute"));
                yield return null;
                Tap("RefineTab");
                Assert.IsTrue(Visible("ReforgeAffix0") && Visible("ReforgeAffix1"));
                yield return null;
                Tap("ReforgeAffix0");
                yield return null;
                Tap("ChooseMaterial");
                Assert.IsTrue(Visible("MaterialDialog") && Visible("Material0"));
                Assert.IsFalse(Visible("Material1"), "The target jade must be excluded");
                yield return null;
                Tap("Material0");
                Assert.IsFalse(Visible("MaterialDialog"));
                Assert.IsTrue(Visible("ManualReforge") && Visible("AutoReforge"));
                yield return null;
                snapshot.Slots[0].InstanceId = "test-jade";
                type.GetMethod("ApplyServerState", fields).Invoke(panel, null);
                yield return null;
                Tap("WarehouseTab");
                yield return null;
                Assert.IsTrue(Visible("WarehouseJade_0") && Visible("WarehouseJade_1") && Visible("Mounted"));
                type.GetMethod("ApplyServerState", fields).Invoke(panel, null);
                yield return null;
                Tap("WarehouseJade_1");
                Tap("UpgradeTab");
                Assert.AreEqual(1, type.GetField("itemSelected", fields).GetValue(panel));
                Assert.IsFalse(Visible("OperationTabs") || Visible("HeaderPaper"));
                yield return null;
                Tap("Back");
                yield return null;
                Tap("Back");
                Assert.IsFalse(Visible("SoulJadeArtDirectionPage"));
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(events);
                Object.Destroy(SoulJadeService.Instance.gameObject);
                Object.Destroy(NetworkManager.Instance.gameObject);
            }
        }
    }
}
