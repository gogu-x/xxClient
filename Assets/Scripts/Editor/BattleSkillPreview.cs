#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Playables;
using XiuXian.Core;
using XiuXian.Network;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        private static SavedView _previewSaved;
        private static GameObject _previewRoot;
        private static BattleView _previewView;
        private static readonly List<Canvas> _previewHiddenCanvases = new();

        // 只构造隔离演示，不登录、不发送战斗请求、不修改玩家数据。使用后必须 StopSkillPreview。
        public static string StartSkillPreview()
        {
            Check(Application.isPlaying, "Enter Play Mode before previewing.");
            StopSkillPreview();
            var previous = (BattleView)InstanceField.GetValue(null);
            RequireIdle(previous);
            var network = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Check(network != null, "Initialized Bootstrap scene required.");
            _previewSaved = new SavedView(previous, network);
            try
            {
                UIManager.BeforeScreenChange += EndSkillPreview;
                AssemblyReloadEvents.beforeAssemblyReload += EndSkillPreview;
                EditorApplication.playModeStateChanged += OnPreviewPlayModeChanged;
                _previewSaved.Suspend();
                foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (canvas.enabled) { _previewHiddenCanvases.Add(canvas); canvas.enabled = false; }
                _previewRoot = new GameObject("SkillReadabilityPreview", typeof(RectTransform), typeof(Canvas));
                _previewRoot.hideFlags = HideFlags.HideAndDontSave;
                var overlay = _previewRoot.GetComponent<Canvas>();
                overlay.renderMode = RenderMode.ScreenSpaceOverlay; overlay.sortingOrder = 1000;
                Canvas.ForceUpdateCanvases();
                var page = new GameObject("IsolatedBattlePreview", typeof(RectTransform));
                page.transform.SetParent(_previewRoot.transform, false);
                var rect = page.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
                _previewView = page.AddComponent<BattleView>();
                _previewView.enabled = false; // 冻结演出时钟，便于检查同一帧的屏幕可读性。
                Invoke(_previewView, "UnregisterNetworkHandlers");
                Read<GameObject>(_previewView, "_worldRoot").SetActive(true);
                for (int i = 1; i <= 3; i++)
                {
                    Seed(_previewView, "preview-ally-" + i, false, 700, 1000);
                    Seed(_previewView, "monster-preview-" + i, true, 850, 1000);
                }
                Invoke(_previewView, "UpdateBattleDesignLayout");
                Canvas.ForceUpdateCanvases();
                Invoke(_previewView, "LayoutReferenceFormation");
                Write(_previewView, "_presentationTime", 0f);
                PreviewAction("preview-ally-1", "6", 9001, "monster-preview-1");
                PreviewAction("preview-ally-2", "7", 9002, "monster-preview-2");
                PreviewAction("preview-ally-3", "4", 9003, "preview-ally-2");
                PreviewAction("monster-preview-2", "2", 9004, "preview-ally-1", "preview-ally-2", "preview-ally-3");
                Write(_previewView, "_presentationTime", .35f);
                Invoke(_previewView, "UpdateCharacterAnimations");
                Invoke(_previewView, "UpdateSkillCues");
                Invoke(_previewView, "RefreshReferenceHealth");
                Canvas.ForceUpdateCanvases();
                return "Isolated 3v3 preview: gold stun, purple silence, green healing and blue area damage. Call StopSkillPreview when finished.";
            }
            catch { StopSkillPreview(); throw; }
        }

        private static void PreviewAction(string actor, string skill, ulong id, params string[] targets)
        {
            var action = new BattleEvent { Type = BattleEventType.SkillUsed, ActorId = actor,
                SkillId = skill, Action = id, TargetId = targets[0] };
            action.TargetIds.Add(targets);
            var unit = Unit(_previewView, actor);
            var targetUnits = Invoke(_previewView, "CollectActionTargets", action);
            Write(unit, "IsBasicAttack", false);
            Write(unit, "MotionStyle", Invoke(_previewView, "ClassifyAttackStyle", unit, action, targetUnits));
            typeof(BattleView).GetMethod("AimCharacterAttack", System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic).Invoke(null, new[] { unit, targetUnits });
            Invoke(_previewView, "PlayCharacterAttack", unit, .6f, 1.2f);
            Invoke(_previewView, "BeginSkillCue", unit, action, targetUnits, .85f, 1.2f);
            Invoke(_previewView, "RecordReferenceEvent", action);
        }

        public static string StartCommandPreview()
        {
            StartSkillPreview();
            try
            {
                Invoke(_previewView, "ClearUnitVisuals");
                for (int i = 1; i <= 2; i++)
                {
                    Seed(_previewView, "preview-ally-" + i, false, i == 1 ? 720 : 920, 1000);
                    Seed(_previewView, "monster-preview-" + i, true, i == 1 ? 640 : 850, 1000);
                }
                var control = new BattleControl { UnitId = "preview-ally-1", BasicSkill = "1", ActionIntervalMs = 2000 };
                control.ActiveSkills.Add(new[] { "2", "3", "4", "6", "7", "8", "9" });
                control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 1, SkillId = "7" });
                control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 4, SkillId = "8" });
                control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 2, SkillId = "9" });
                control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 5 });
                Read<Dictionary<string, long>>(_previewView, "_skillReadyOnAction")["8"] = 3;
                control.AvailableGrants.Add(new BattleGrant { GrantId = "preview-equipment", EquipConfigId = 4 });
                control.AvailableGrants.Add(new BattleGrant { GrantId = "preview-status", StatusConfigId = 1 });
                Write(_previewView, "_control", control);
                Invoke(_previewView, "UpdateBattleDesignLayout");
                Invoke(_previewView, "RebuildInputButtons");
                Invoke(_previewView, "LayoutReferenceFormation");
                Invoke(_previewView, "RefreshReferenceHealth");
                Invoke(_previewView, "AppendReferenceLog", "点击敌方头像切换目标");
                Invoke(_previewView, "AppendReferenceLog", "手动出招 · 技能按目标规则生效");
                Canvas.ForceUpdateCanvases();
                return "Isolated 2v2 command preview with skill targeting and two grants. Call StopSkillPreview when finished.";
            }
            catch { StopSkillPreview(); throw; }
        }

        public static string StartPortraitDuelPreview()
        {
            StartCommandPreview();
            try
            {
                const string caster = "preview-ally-1", enemy = "monster-preview-1";
                var view = _previewView;
                var portrait = Read<SpriteRenderer>(Unit(view, enemy), "Illustration");
                Check(portrait.sharedMaterial.shader.isSupported && portrait.sharedMaterial.GetTexture("_Portrait") != null,
                    "The enemy must render a textured portrait.");
                VerifyLowHealth(view, enemy);
                foreach (long hp in new long[] { 0, 1208, 604 })
                {
                    Invoke(view, "ApplyUnitSnapshot", new BattleUnitResult { InstanceId = enemy,
                        Team = BattleTeam.Defender, Hp = hp, MaxHp = 1208 });
                    Check(Mathf.Approximately(portrait.sharedMaterial.GetFloat("_Health"), hp / 1208f),
                        "Snapshot HP must reach the portrait rim, including defeat and revival.");
                }
                Invoke(view, "RefreshReferenceHealth");
                var huds = Read<System.Collections.IDictionary>(view, "_referenceUnitHuds");
                Read<RectTransform>(huds[enemy], "PortraitHitArea").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Invoke(view, "RefreshReferenceHealth");
                Check(Read<string>(view, "_target") == enemy && portrait.sharedMaterial.GetFloat("_Selected") == 1f,
                    "Tapping a living portrait must select and highlight its rim.");
                var hero = Read<Transform>(Unit(view, caster), "Sphere");
                var start = hero.position;
                for (int i = 0; i < 30; i++) Invoke(view, "UpdateMeleeMovement", 1f / 60f);
                Check(Vector3.Distance(start, hero.position) > .01f, "Portraits must advance into casting range.");
                Write(view, "_presentationTime", .1f);
                Write(view, "_timelineEpoch", Time.unscaledTimeAsDouble - .1d);
                var skill = new BattleEvent { Type = BattleEventType.SkillUsed, ActorId = caster,
                    TargetId = enemy, SkillId = "6", Action = 9201, ElapsedMs = 100,
                    StartMs = 100, ImpactMs = 350, EndMs = 500 };
                Invoke(view, "RecordTimelineMarker", skill);
                Invoke(view, "DispatchEvent", skill);
                Write(view, "_presentationTime", .22f);
                Invoke(view, "UpdateSkillCues");
                Invoke(view, "RefreshReferenceHealth");
                Check(GameObject.Find("SpiritOrb-9201-" + enemy) != null, "The battle event must launch a projectile.");
                return "Portrait targeting, movement, projectile launch, defeat, recovery and ring HP verified.";
            }
            catch { StopSkillPreview(); throw; }
        }

        public static string StartArtifactPreview()
        {
            StartValleyTrailPreview();
            try
            {
                var view = _previewView;
                var markers = Read<RectTransform[]>(view, "_trailMarkers");
                int slot = Array.FindIndex(markers, marker => marker.GetChild(0).name == "石阵蛮王");
                Check((bool)Invoke(view, "SelectMapEncounter", slot), "The guardian must be selectable.");
                const string hero = "preview-hero";
                Seed(view, hero, false, 720, 1000);
                Seed(view, "monster-preview-guardian", true, 540, 1000);
                var control = new BattleControl { UnitId = hero, BasicSkill = "1", ActionIntervalMs = 2000 };
                control.ActiveSkills.Add(new[] { "2", "3", "4", "7", "8", "9" });
                control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 4, Name = "灵镜", IconKey = "mirror", SkillId = "7" });
                control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 2, Name = "葫芦", IconKey = "gourd", SkillId = "8" });
                control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 1, Name = "青锋剑", IconKey = "sword", SkillId = "9" });
                control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 5, Name = "温玉佩", IconKey = "jade_pendant" });
                control.AvailableGrants.Add(new BattleGrant { GrantId = "preview-blessing", EquipConfigId = 4 });
                Write(view, "_control", control);
                Write(view, "_hasBattleSession", true);
                Read<Dictionary<string, long>>(view, "_skillReadyOnAction")["8"] = 3;
                Invoke(view, "RebuildInputButtons");
                Invoke(view, "LayoutReferenceFormation");
                for (int frame = 0; frame < 360; frame++) Invoke(view, "UpdateDuelCamera");
                Invoke(view, "RefreshReferenceHealth");
                Canvas.ForceUpdateCanvases();
                return "Stone guardian, four carried items, three equipment actions and three skills.";
            }
            catch { StopSkillPreview(); throw; }
        }

        public static string StartValleyTrailPreview()
        {
            StartSkillPreview();
            Invoke(_previewView, "OpenValleyTrail");
            Canvas.ForceUpdateCanvases();
            Invoke(_previewView, "LayoutEncounterMap");
            return "Full-screen exploration with directly selectable encounters.";
        }

        public static string VerifyValleyTrail()
        {
            StartValleyTrailPreview();
            try
            {
                var view = _previewView;
                var layout = XiuXian.RealmMap.RealmMapArt.LoadLayout();
                var regions = new HashSet<Rect>();
                var enabled = new HashSet<string>();
                foreach (var row in XiuXian.Config.GameConfig.RealmEntranceCfg.Rows)
                    if (row.Enabled != 0) enabled.Add(row.Node);
                foreach (var node in layout.nodes)
                {
                    Check(enabled.Contains(node.id), "Missing entrance: " + node.id);
                    Write(view, "_realmNode", node);
                    Invoke(view, "OpenValleyTrail");
                    Canvas.ForceUpdateCanvases();
                    Invoke(view, "LayoutEncounterMap");
                    var scroll = Read<UnityEngine.UI.ScrollRect>(view, "_trailScroll");
                    var terrain = scroll.content.GetComponent<UnityEngine.UI.RawImage>();
                    Check(terrain.texture != null && regions.Add(terrain.uvRect), "Missing or repeated terrain area: " + node.id);
                    Check(scroll.content.rect.width > scroll.viewport.rect.width * 1.8f &&
                        scroll.content.rect.height > scroll.viewport.rect.height * 1.8f, "Insufficient exploration area.");
                    var markers = Read<RectTransform[]>(view, "_trailMarkers");
                    if (regions.Count == 1) VerifyEncounterMapZoom(scroll, markers[12]);
                    foreach (var marker in markers)
                        Check(marker.GetComponent<UnityEngine.UI.Button>() != null &&
                            marker.GetChild(0).Find("Monster").GetComponent<UnityEngine.UI.Image>().sprite != null,
                            "Each encounter needs a clickable monster illustration.");
                    scroll.normalizedPosition = new Vector2(.22f, .76f);
                    var position = scroll.content.anchoredPosition;
                    float mapWidth = scroll.content.rect.width;
                    const int slot = 3;
                    Check((bool)Invoke(view, "SelectMapEncounter", slot) &&
                        !(bool)Invoke(view, "SelectMapEncounter", slot), "Repeated taps must select one encounter.");
                    Invoke(view, "ApplyFinished", new BattleFinishedNtf { Outcome = BattleOutcome.DefenderWin });
                    Invoke(view, "ContinueValleyTrail");
                    Check(markers[slot].gameObject.activeSelf && (bool)Invoke(view, "SelectMapEncounter", slot),
                        "A defeated player can retry the same encounter.");
                    Invoke(view, "ApplyFinished", new BattleFinishedNtf { Outcome = BattleOutcome.AttackerWin });
                    Invoke(view, "ContinueValleyTrail");
                    Check(!markers[slot].gameObject.activeSelf && !(bool)Invoke(view, "SelectMapEncounter", slot) &&
                        Vector2.Distance(position, scroll.content.anchoredPosition) < 1f &&
                        Mathf.Approximately(mapWidth, scroll.content.rect.width),
                        "Victory must hide the defeated monster and retain the explored position.");
                }
                return "PASS: " + regions.Count + " realm interiors, zoom gestures, clickable monsters, retries and victory return.";
            }
            finally { StopSkillPreview(); }
        }

        private static void VerifyEncounterMapZoom(UnityEngine.UI.ScrollRect map, RectTransform monster)
        {
            float initial = map.content.rect.width;
            var center = map.viewport.rect.center;
            Vector2 ScreenPoint(Vector2 offset) =>
                RectTransformUtility.WorldToScreenPoint(null, map.viewport.TransformPoint(center + offset));
            var left = new PointerEventData(EventSystem.current) { pointerId = 1, eligibleForClick = true };
            var right = new PointerEventData(EventSystem.current) { pointerId = 2, eligibleForClick = true };
            var focus = new Vector2(90, 50);
            left.position = ScreenPoint(focus);
            Vector2 anchor = (focus - map.content.anchoredPosition) / initial;
            left.scrollDelta = Vector2.up;
            ExecuteEvents.ExecuteHierarchy(monster.gameObject, left, ExecuteEvents.scrollHandler);
            float afterWheel = map.content.rect.width;
            Check(afterWheel > initial && Vector2.Distance(anchor,
                (focus - map.content.anchoredPosition) / afterWheel) < .0001f, "Wheel must zoom around the cursor.");

            left.position = ScreenPoint(Vector2.left * 80);
            right.position = ScreenPoint(Vector2.right * 80);
            ExecuteEvents.Execute(monster.gameObject, left, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(map.content.gameObject, right, ExecuteEvents.pointerDownHandler);
            var hitSize = monster.rect.size;
            ExecuteEvents.ExecuteHierarchy(monster.gameObject, left, ExecuteEvents.beginDragHandler);
            left.dragging = true;
            ExecuteEvents.Execute(monster.gameObject, left, ExecuteEvents.pointerUpHandler);
            left.position = ScreenPoint(Vector2.left * 120);
            ExecuteEvents.ExecuteHierarchy(monster.gameObject, left, ExecuteEvents.dragHandler);
            Check(Mathf.Approximately(map.content.rect.width, afterWheel * 1.25f) && monster.rect.size == hitSize,
                "Spreading fingers must enlarge the map while preserving the monster tap area.");
            left.position = ScreenPoint(Vector2.left * 48);
            ExecuteEvents.ExecuteHierarchy(monster.gameObject, left, ExecuteEvents.dragHandler);
            Check(Mathf.Approximately(map.content.rect.width, afterWheel * .8f), "Pinching inward must zoom out.");
            ExecuteEvents.ExecuteHierarchy(monster.gameObject, left, ExecuteEvents.endDragHandler);
            ExecuteEvents.Execute(map.content.gameObject, right, ExecuteEvents.pointerUpHandler);
            Check(!left.eligibleForClick && !right.eligibleForClick, "Neither pinch finger may trigger an encounter.");

            left.position = ScreenPoint(Vector2.zero);
            left.scrollDelta = Vector2.down * 80;
            map.OnScroll(left);
            Check(Mathf.Approximately(map.content.rect.width, Mathf.Max(map.viewport.rect.width, map.viewport.rect.height)),
                "Minimum zoom must cover the viewport.");
            left.scrollDelta = Vector2.up * 80;
            map.OnScroll(left);
            Check(Mathf.Approximately(map.content.rect.width, initial * 2f), "Maximum zoom must be bounded.");
        }

        public static string StartImportedAnimationPreview()
        {
            StartSkillPreview();
            Invoke(_previewView, "ClearSkillCues");
            Write(_previewView, "_presentationTime", 0f);
            foreach (var unit in Read<System.Collections.IDictionary>(_previewView, "_unitVisuals").Values)
                Invoke(_previewView, "StopCharacterAttack", unit);
            for (int i = 1; i <= 2; i++)
            {
                string actor = "preview-ally-" + i;
                var unit = Unit(_previewView, actor);
                var action = new BattleEvent { Type = BattleEventType.SkillUsed, ActorId = actor,
                    TargetId = "monster-preview-" + i, SkillId = i.ToString(), BasicAttack = i == 1, Action = (ulong)(9500 + i) };
                var targets = Invoke(_previewView, "CollectActionTargets", action);
                Write(unit, "IsBasicAttack", i == 1);
                Write(unit, "MotionStyle", Invoke(_previewView, "ClassifyAttackStyle", unit, action, targets));
                Invoke(_previewView, "PlayCharacterAttack", unit, i == 1 ? .76f : .91f, i == 1 ? 1.733333f : 1.816667f);
                Invoke(_previewView, "RecordReferenceEvent", action);
            }
            Invoke(_previewView, "UpdateHealth", "preview-ally-3", 0L, 1000L);
            return SampleImportedAnimationPreview(.75f);
        }

        public static string SampleImportedAnimationPreview(float time)
        {
            Check(_previewView != null, "Start the isolated preview first.");
            Write(_previewView, "_presentationTime", time);
            Invoke(_previewView, "UpdateCharacterAnimations");
            Invoke(_previewView, "RefreshReferenceHealth");
            Canvas.ForceUpdateCanvases();
            return "Imported animations at " + time + "s: axe sweep, offensive skill and forward death.";
        }

        public static string VerifyPreviewPageExit()
        {
            var manager = UIManager.Instance;
            Check(Application.isPlaying && manager != null && UnityEngine.Object.FindFirstObjectByType<HomePanel>() != null
                && !BattleView.HasResumableBattle, "Run this navigation check from the idle login page.");
            try
            {
                StartArtifactPreview();
                var canvas = _previewRoot.GetComponent<Canvas>();
                Check(_previewView.GetComponentsInChildren<UnityEngine.UI.Button>().Length > 0 &&
                      !BattleView.HasResumableBattle, "Preview controls must not own the gameplay session.");
                manager.Show(UIScreen.Main);
                var lobby = UnityEngine.Object.FindFirstObjectByType<MainPanel>();
                Check(canvas == null && _previewRoot == null && lobby != null &&
                    lobby.GetComponentInParent<Canvas>().isActiveAndEnabled, "Preview leaked over the lobby.");
                StartArtifactPreview();
                var host = lobby.transform;
                canvas = _previewRoot.GetComponent<Canvas>();
                BattleView.Show(host);
                var actual = (BattleView)InstanceField.GetValue(null);
                Check(canvas == null && actual != null && actual.name == "BattleView" &&
                    actual.transform.parent == host.GetComponentInParent<Canvas>().transform,
                    "Opening gameplay must never adopt an isolated preview.");
                return "PASS: lobby restored, preview controls removed, gameplay battle opened independently.";
            }
            finally
            {
                StopSkillPreview();
                manager.Show(UIScreen.Home);
            }
        }

        private static void EndSkillPreview() => StopSkillPreview();

        private static void OnPreviewPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) EndSkillPreview();
        }

        public static string StopSkillPreview()
        {
            UIManager.BeforeScreenChange -= EndSkillPreview;
            AssemblyReloadEvents.beforeAssemblyReload -= EndSkillPreview;
            EditorApplication.playModeStateChanged -= OnPreviewPlayModeChanged;
            try
            {
                if (_previewView != null)
                {
                    _previewView.StopAllCoroutines();
                    Invoke(_previewView, "UnregisterNetworkHandlers");
                    Invoke(_previewView, "ClearUnitVisuals");
                    Invoke(_previewView, "RemoveTrailActors");
                    var world = Read<GameObject>(_previewView, "_worldRoot");
                    if (world != null) UnityEngine.Object.DestroyImmediate(world);
                    Write(_previewView, "_worldRoot", null);
                }
                if (_previewRoot != null) UnityEngine.Object.DestroyImmediate(_previewRoot);
            }
            finally
            {
                _previewRoot = null; _previewView = null;
                foreach (var canvas in _previewHiddenCanvases) if (canvas != null) canvas.enabled = true;
                _previewHiddenCanvases.Clear();
                _previewSaved?.Restore(); _previewSaved = null;
            }
            return "Preview removed; original views and network handlers restored.";
        }
    }
}
#endif
