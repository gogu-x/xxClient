#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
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
            return "Imported animations at " + time + "s: ally 1 sword/shield, ally 2 great sword, ally 3 forward death. StopSkillPreview restores the original view.";
        }

        public static string StopSkillPreview()
        {
            try
            {
                if (_previewView != null)
                {
                    _previewView.StopAllCoroutines();
                    Invoke(_previewView, "UnregisterNetworkHandlers");
                    Invoke(_previewView, "ClearUnitVisuals");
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
