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
                Assert.AreEqual(button.gameObject, receiver, name);
                ExecuteEvents.Execute(receiver, pointer, ExecuteEvents.pointerClickHandler);
            }

            bool Visible(string name) => root.GetComponentsInChildren<Transform>().Any(t => t.name == name);
            try
            {
                // Reproduce a retained page with lost managed state after a script reload.
                var type = typeof(RoleSoulJadePanel);
                type.GetField("pageBound", fields).SetValue(panel, false);
                ((Image[])type.GetField("slotIcons", fields).GetValue(panel))[0] = null;
                panel.Open();
                yield return null;
                Tap("RefineTab");
                Assert.IsTrue(Visible("SoulJadeRefinePage") && Visible("SelectionHint"));
                Assert.IsFalse(Visible("ConfirmSoulJadeOperation"));
                yield return null;
                Tap("UpgradeTab");
                Assert.IsTrue(Visible("SoulJadeUpgradePage") && Visible("SelectionHint"));
                yield return null;
                Tap("SocketTab");
                Assert.IsFalse(Visible("SoulJadeUpgradePage"));

                var snapshot = new RoleSoulJadeData();
                snapshot.Items.Add(new SoulJadeItem { InstanceId = "test-jade", Name = "测试魂玉", Level = 1, MaxLevel = 5 });
                snapshot.Slots.Add(new SoulJadeSlot { Slot = 1 });
                typeof(SoulJadeService).GetProperty("Data").SetValue(SoulJadeService.Instance, snapshot);
                type.GetMethod("ApplyServerState", fields).Invoke(panel, null);
                yield return null;
                Tap("OwnedJade_0");
                Tap("UpgradeTab");
                Assert.IsTrue(Visible("OperationSummary") && Visible("ConfirmSoulJadeOperation"));
                yield return null;
                Tap("RefineTab");
                Assert.IsTrue(Visible("SoulJadeRefinePage") && Visible("OperationSummary"));
                yield return null;
                Tap("SocketTab");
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
