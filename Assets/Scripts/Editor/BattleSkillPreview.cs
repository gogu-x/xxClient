#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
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
                control.CarriedItems.Add(new BattleCarriedItem { Name = "青锋剑", IconKey = "sword", SkillId = "7" });
                control.CarriedItems.Add(new BattleCarriedItem { Name = "缚灵护腕", IconKey = "bracers", SkillId = "8" });
                control.CarriedItems.Add(new BattleCarriedItem { Name = "灵镜", IconKey = "jade_disk", SkillId = "9" });
                control.CarriedItems.Add(new BattleCarriedItem { Name = "温玉佩", IconKey = "jade_pendant" });
                Read<Dictionary<string, long>>(_previewView, "_skillReadyOnAction")["8"] = 3;
                control.AvailableGrants.Add(new BattleGrant { GrantId = "preview-equipment", EquipConfigId = 4 });
                control.AvailableGrants.Add(new BattleGrant { GrantId = "preview-status", StatusConfigId = 1 });
                Write(_previewView, "_control", control);
                Invoke(_previewView, "UpdateBattleDesignLayout");
                Invoke(_previewView, "RebuildInputButtons");
                Invoke(_previewView, "LayoutReferenceFormation");
                Invoke(_previewView, "RefreshReferenceHealth");
                Invoke(_previewView, "AppendReferenceLog", "点击敌方血条切换目标");
                Invoke(_previewView, "AppendReferenceLog", "手动出招 · 技能按目标规则生效");
                Canvas.ForceUpdateCanvases();
                return "Isolated 2v2 command preview with skill targeting and two grants. Call StopSkillPreview when finished.";
            }
            catch { StopSkillPreview(); throw; }
        }

        public static string StartArtifactPreview()
        {
            StartValleyTrailPreview();
            try
            {
                var view = _previewView;
                Invoke(view, "WalkTrailTo", 14);
                int site = -1;
                for (int i = 0; i < 2400 && site < 0; i++)
                    site = (int)Invoke(view, "AdvanceTrail", 1f / 60f);
                Check(site == 2, "The HUD preview must reach the stone guardian.");
                Write(view, "_trailSite", site);
                const string hero = "preview-hero";
                Seed(view, hero, false, 720, 1000);
                Seed(view, "monster-preview-guardian", true, 540, 1000);
                var control = new BattleControl { UnitId = hero, BasicSkill = "1", ActionIntervalMs = 2000 };
                control.ActiveSkills.Add(new[] { "2", "3", "4", "7", "8", "9" });
                control.CarriedItems.Add(new BattleCarriedItem { Name = "灵镜", IconKey = "mirror", SkillId = "7" });
                control.CarriedItems.Add(new BattleCarriedItem { Name = "葫芦", IconKey = "gourd", SkillId = "8" });
                control.CarriedItems.Add(new BattleCarriedItem { Name = "青锋剑", IconKey = "sword", SkillId = "9" });
                control.CarriedItems.Add(new BattleCarriedItem { Name = "温玉佩", IconKey = "jade_pendant" });
                control.AvailableGrants.Add(new BattleGrant { GrantId = "preview-blessing", EquipConfigId = 4 });
                Write(view, "_control", control);
                Write(view, "_hasBattleSession", true);
                Read<Dictionary<string, long>>(view, "_skillReadyOnAction")["8"] = 3;
                Invoke(view, "RebuildInputButtons");
                Invoke(view, "LayoutReferenceFormation");
                Invoke(view, "PositionTrailActors");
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
            Invoke(_previewView, "PositionTrailActors");
            return "Valley trail with three proximity encounters.";
        }

        public static string VerifyValleyTrail()
        {
            StartValleyTrailPreview();
            try
            {
                var view = _previewView;
                var nodes = new[] { 6, 10, 14 };
                var camera = Read<Camera>(view, "_battleCamera");
                var cleared = Read<bool[]>(view, "_trailCleared");
                Vector3 Position(int n) => (Vector3)Invoke(view, "TrailNodeWorld", n);
                var labels = Read<RectTransform[]>(view, "_trailLabels");
                foreach (var label in labels) Check(label != null && label.gameObject.activeSelf, "Each boss needs a visible map label.");
                int WalkTo(int node)
                {
                    Invoke(view, "SetTrailDestination", (Vector2)camera.WorldToScreenPoint(Position(node)));
                    for (int frame = 0; frame < 2400; frame++)
                    {
                        int reached = (int)Invoke(view, "AdvanceTrail", 1f / 60f);
                        if (reached >= 0) return reached;
                    }
                    return -1;
                }
                var entrance = (Vector3)Invoke(view, "TrailPlayerWorld");
                var actors = Read<System.Array>(view, "_trailActors");
                var bossModels = new[] { "StoneKing", "Parasite", "Brute" };
                for (int i = 0; i < bossModels.Length; i++) VerifyMonsterModel(actors.GetValue(i), bossModels[i]);
                var bossChest = Read<Transform>(actors.GetValue(0), "Chest");
                var bossRoot = Read<Transform>(actors.GetValue(0), "Sphere");
                var idleRotation = bossChest.localRotation;
                var idlePosition = bossRoot.position;
                Write(view, "_presentationTime", Read<float>(view, "_presentationTime") + .8f);
                Invoke(view, "PositionTrailActors");
                Check(Quaternion.Angle(idleRotation, bossChest.localRotation) > .1f &&
                    Vector3.Distance(idlePosition, bossRoot.position) < .001f, "The boss idle must animate without moving its map position.");
                Invoke(view, "WalkTrailTo", nodes[0]);
                Check((int)Invoke(view, "AdvanceTrail", .016f) == -1 &&
                    Vector3.Distance(entrance, (Vector3)Invoke(view, "TrailPlayerWorld")) < .05f,
                    "Tapping a distant boss must start walking first.");
                Invoke(view, "PositionTrailActors");
                var walker = actors.GetValue(3);
                var walk = Read<UnityEngine.Animations.AnimationClipPlayable>(walker, "Locomotion").GetAnimationClip();
                Check(walk != null && walk.name == "HeroWalk" && walk.isLooping,
                    "The explorer needs the retargeted full-body walk cycle.");
                var knee = Read<Transform>(walker, "LeftToe").parent.parent;
                var kneeAtContact = knee.localRotation;
                for (int step = 0; step < 4; step++) Invoke(view, "AdvanceTrail", .05f);
                Invoke(view, "PositionTrailActors");
                Check(Quaternion.Angle(kneeAtContact, knee.localRotation) > 3f,
                    "Covering ground must flex the knee during the walking cycle.");
                Invoke(view, "WalkTrailTo", 0);
                var beforeTurn = (Vector3)Invoke(view, "TrailPlayerWorld");
                Invoke(view, "AdvanceTrail", 1f / 60f);
                Invoke(view, "PositionTrailActors");
                var walkMixer = Read<UnityEngine.Animations.AnimationMixerPlayable>(walker, "AttackMixer");
                Check(Vector3.Distance(beforeTurn, (Vector3)Invoke(view, "TrailPlayerWorld")) < .001f &&
                    walkMixer.GetInputWeight(1) == 0f && walkMixer.GetInputWeight(2) == 0f &&
                    Read<Transform>(walker, "WeaponGrip").parent == Read<Transform>(walker, "Chest"),
                    "On reversal the explorer must pivot before advancing and keep the axe stowed.");
                Check(WalkTo(0) == -1 && Vector3.Distance(entrance, (Vector3)Invoke(view, "TrailPlayerWorld")) < .01f,
                    "The player must be able to turn around before entering combat.");
                for (int i = 0; i < nodes.Length; i++)
                {
                    Check(WalkTo(nodes[i]) == i, "Wrong proximity encounter for site " + i);
                    var foot = (Vector3)Invoke(view, "TrailPlayerWorld");
                    Check(Vector3.Distance(foot, Position(nodes[i])) <= .39f, "Encounter must start in range.");
                    Write(view, "_trailSite", i);
                    Write(view, "_stageIndex", i);
                    Invoke(view, "SelectBattleEnvironment");
                    Invoke(view, "RemoveTrailActors");
                    var enemy = Seed(view, "monster-1-1", true, 500, 500);
                    VerifyMonsterModel(enemy, bossModels[i]);
                    if (i == 0) VerifyHammerContactFrames(view, enemy);
                    var hero = Seed(view, "trail-player", false, 500, 500);
                    var enemyPosition = Read<Transform>(enemy, "Sphere").position;
                    var heroPosition = Read<Transform>(hero, "Sphere").position;
                    Check(Vector3.Distance(enemyPosition, Read<Vector3>(enemy, "Home")) < .01f &&
                        Vector3.Distance(heroPosition, Read<Vector3>(hero, "Home")) < .01f &&
                        Vector3.Distance(enemyPosition, heroPosition) > .1f,
                        "Both fighters must spawn at their own arena formation positions.");
                    if (i == 0)
                    {
                        Invoke(view, "ApplyFinished", new BattleFinishedNtf { Outcome = BattleOutcome.DefenderWin });
                        Invoke(view, "ContinueValleyTrail");
                        Check(!cleared[0] && WalkTo(nodes[0]) == 0, "Defeat must leave the boss available.");
                        Write(view, "_trailSite", 0);
                    }
                    Invoke(view, "ApplyFinished", new BattleFinishedNtf { Outcome = BattleOutcome.AttackerWin });
                    Check(cleared[i], "Only confirmed victory clears the encounter.");
                    var exit = Read<RectTransform>(view, "_exitControl");
                    Check(!exit.gameObject.activeSelf && Read<GameObject>(view, "_resultPage")
                        .GetComponentsInChildren<UnityEngine.UI.Button>().Length == 2,
                        "Settlement must show only the result return and continue actions.");
                    Invoke(view, "ContinueValleyTrail");
                    Check(exit.gameObject.activeInHierarchy, "Resuming exploration must restore the battle return button.");
                    if (i < nodes.Length - 1)
                        Check((labels[i] == null || !labels[i].gameObject.activeSelf) && WalkTo(nodes[i]) == -1,
                            "Cleared bosses must stay cleared.");
                }
                Check(Array.TrueForAll(cleared, c => !c) && Read<int>(view, "_startBattleRequestCount") == 0,
                    "A new run must restore the map without creating a real battle from this fixture.");
                return "PASS: three road routes, mid-path reversal, proximity, arena lineup, defeat retry, victory and map reset.";
            }
            finally { StopSkillPreview(); }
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
