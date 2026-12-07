#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using XiuXian.Core;

namespace XiuXian.EditorTools
{
    public static partial class BattlePresentationValidation
    {
        /// <summary>同步推进独立视图；不暂停现有战斗、不注册网络、不发请求。</summary>
        public static string RunStunIsolationValidation()
        {
            Check(Application.isPlaying, "Enter Play Mode before validating stun isolation.");
            using var probe = new StunIsolationProbe();
            const ulong status = 81001;
            probe.Receive(new BattleEvent { Type = BattleEventType.StatusApplied,
                ActorId = probe.Enemies[0], TargetId = StunIsolationProbe.Player,
                StatusType = StatusType.Stun, StatusInstanceId = status, StatusVersion = 1 });
            probe.PlayUntil(0f);
            probe.RequireStunned();

            long hp = 1200;
            for (int wave = 0; wave < 3; wave++)
            {
                long tick = (wave + 1) * 1000;
                if (wave == 1)
                {
                    probe.Receive(new BattleEvent { Type = BattleEventType.StatusApplied,
                        ElapsedMs = tick, ActorId = probe.Enemies[0], TargetId = StunIsolationProbe.Player,
                        StatusType = StatusType.Stun, StatusInstanceId = status, StatusVersion = 2 });
                    probe.Receive(new BattleEvent { Type = BattleEventType.StatusRemoved,
                        ElapsedMs = tick, TargetId = StunIsolationProbe.Player,
                        StatusInstanceId = status, StatusVersion = 1 });
                }
                ulong skippedAction = (ulong)(82000 + wave);
                probe.Receive(new BattleEvent { Type = BattleEventType.ActionStarted,
                    ElapsedMs = tick, Action = skippedAction, ActorId = StunIsolationProbe.Player,
                    HpBefore = hp, HpAfter = hp });
                probe.Receive(new BattleEvent { Type = BattleEventType.ActionSkipped,
                    ElapsedMs = tick, Action = skippedAction, ActorId = StunIsolationProbe.Player,
                    Reason = BattleEventReason.Stunned });
                probe.Receive(new BattleEvent { Type = BattleEventType.ActionEnded,
                    ElapsedMs = tick, Action = skippedAction, ActorId = StunIsolationProbe.Player });
                var actions = probe.QueueEnemyWave(tick, (ulong)(83000 + wave * 10), ref hp);
                probe.PlayUntil(tick * .001f);
                probe.RequireStunned();
                probe.RequireHp(hp, "Stun/ActionSkipped must not block enemy damage dispatch.");
                Check(probe.Events.Count == 0, "A skipped stunned action must not block later actors' events.");
                probe.RunEnemyMotions(tick * .001f, actions);
            }

            // 即便给已眩晕的玩家完整 SkillUsed，再发送 Stunned 取消，也不能阻塞敌方轨道。
            const long cancelTick = 4000;
            const ulong cancelledAction = 84000;
            probe.ReserveMotion(StunIsolationProbe.Player);
            probe.Receive(StunIsolationProbe.Skill(StunIsolationProbe.Player, probe.Enemies[0], cancelledAction, cancelTick));
            probe.Receive(new BattleEvent { Type = BattleEventType.ActionCancelled, ElapsedMs = cancelTick,
                Action = cancelledAction, ActorId = StunIsolationProbe.Player, Reason = BattleEventReason.Stunned });
            probe.Receive(new BattleEvent { Type = BattleEventType.ActionEnded, ElapsedMs = cancelTick,
                Action = cancelledAction, ActorId = StunIsolationProbe.Player });
            var afterCancellation = probe.QueueEnemyWave(cancelTick, 84100, ref hp);
            probe.PlayUntil(cancelTick * .001f);
            using (var cancelled = probe.Motion(StunIsolationProbe.Player))
                Check(!cancelled.Step(), "The cancelled stunned actor's motion must finish without waiting.");
            probe.RequireHp(hp, "Cancelling the stunned player's action must not suppress enemy HP loss.");
            probe.RunEnemyMotions(cancelTick * .001f, afterCancellation);

            VerifyStunHeadOfLineConditions(probe, ref hp);
            probe.Receive(new BattleEvent { Type = BattleEventType.StatusRemoved, ElapsedMs = 7000,
                TargetId = StunIsolationProbe.Player, StatusInstanceId = status, StatusVersion = 2 });
            probe.PlayUntil(7f);
            Check(!Read<bool>(Unit(probe.View, StunIsolationProbe.Player), "IsStunned"),
                "Removing the current stun version must release the player after enemy attacks.");
            return "PASS: player stayed stunned across 12 enemy attacks, all 3 enemy clips advanced, " +
                "HP fell 1200 -> 840; stale stun removal and cancelled player action did not block. " +
                "Malformed SkillUsed action=0 reproduced HOL; normal Stunned ActionSkipped did not. " +
                "Missing positive-tick timing was rejected before queue insertion.";
        }

        private static void VerifyStunHeadOfLineConditions(StunIsolationProbe probe, ref long hp)
        {
            // PlayEvents 只对 SkillUsed 等窗口。action=0 被 planner 忽略，却能进入事件队首。
            // 这不是正常眩晕事件：ActionSkipped 没有 SkillUsed，因此不要求 motion window。
            var invalid = StunIsolationProbe.Skill(StunIsolationProbe.Player, probe.Enemies[0], 0, 5000);
            probe.Receive(invalid);
            probe.Receive(new BattleEvent { Type = BattleEventType.ActionSkipped, ElapsedMs = 5000,
                ActorId = StunIsolationProbe.Player, Reason = BattleEventReason.Stunned });
            long before = hp;
            var actions = probe.QueueEnemyWave(5000, 85000, ref hp);
            int queued = probe.Events.Count;
            for (int step = 0; step < 20; step++) probe.PlayUntil(5f + step * .05f);
            probe.RequireStunned();
            probe.RequireHp(before, "The deliberately malformed queue head must reproduce blocked enemy damage.");
            Check(probe.Events.Count == queued && ReferenceEquals(probe.Events[0], invalid),
                "An unsealed SkillUsed without a motion window must remain the queue head.");
            Check(!Read<BattleTimelinePlanner>(probe.View, "_timelinePlanner").IsSealed,
                "HOL reproduction must happen during a live, unsealed timeline.");
            probe.Events.RemoveAt(0); // 移除诊断注入的坏消息，验证后面的敌方消息可立即消费。
            probe.PlayUntil(6f);
            probe.RequireHp(hp, "Removing only the malformed queue head must release enemy damage.");
            probe.RunEnemyMotions(6f, actions);

            // 旧消息缺少三个 timing 字段时，proto 默认 0 并非“缺窗口后等待”。
            // 有正常 ActionStarted 的正 tick 会在 SeedMotionWindow 一致性检查中抛错，尚未入队。
            const ulong missingTiming = 86000;
            probe.Receive(new BattleEvent { Type = BattleEventType.ActionStarted, Action = missingTiming,
                ElapsedMs = 6500, ActorId = StunIsolationProbe.Player, HpBefore = hp, HpAfter = hp });
            int beforeInvalid = probe.Events.Count;
            bool rejected = false;
            try
            {
                probe.Receive(new BattleEvent { Type = BattleEventType.SkillUsed, Action = missingTiming,
                    ElapsedMs = 6500, ActorId = StunIsolationProbe.Player, TargetId = probe.Enemies[0], BasicAttack = true });
            }
            catch (InvalidOperationException exception)
            {
                rejected = exception.ToString().Contains("conflicting start ticks");
                if (!rejected) throw;
            }
            Check(rejected && probe.Events.Count == beforeInvalid &&
                !probe.Events.Any(e => e.Action == missingTiming && e.Type == BattleEventType.SkillUsed),
                "Missing positive-tick timing must throw before OnBattleAction inserts SkillUsed into playback.");
            probe.PlayUntil(6.5f);
        }

        private sealed class StunIsolationProbe : IDisposable
        {
            public const string Player = "stun-isolation-player";
            public readonly string[] Enemies = { "monster-stun-isolation-1", "monster-stun-isolation-2", "monster-stun-isolation-3" };
            private readonly BattleView _previous;
            private readonly GameObject _root;
            private StunIterator _playback;
            private ulong _sequence;
            public BattleView View { get; private set; }
            public List<BattleEvent> Events => Read<List<BattleEvent>>(View, "_events");
            private UnitMotionQueue<BattleEvent> Queue => Read<UnitMotionQueue<BattleEvent>>(View, "_motionQueue");

            public StunIsolationProbe()
            {
                _previous = (BattleView)InstanceField.GetValue(null);
                _root = new GameObject("StunIsolationValidation", typeof(RectTransform), typeof(Canvas));
                _root.hideFlags = HideFlags.HideAndDontSave;
                _root.GetComponent<Canvas>().enabled = false;
                _root.GetComponent<RectTransform>().sizeDelta = new Vector2(Screen.width, Screen.height);
                try
                {
                    var page = new GameObject("IsolatedStunBattleView", typeof(RectTransform));
                    page.SetActive(false);
                    page.transform.SetParent(_root.transform, false);
                    var rect = page.GetComponent<RectTransform>();
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    View = page.AddComponent<BattleView>();
                    View.enabled = false;
                    // 激活 GameObject 只运行 Awake；禁用组件确保 OnEnable 不注册/覆盖真实网络委托。
                    try { page.SetActive(true); }
                    finally { InstanceField.SetValue(null, _previous); }
                    Check(!Read<bool>(View, "_registered"), "The isolated view must never register network handlers.");
                    var world = Read<GameObject>(View, "_worldRoot");
                    world.hideFlags = HideFlags.HideAndDontSave;
                    foreach (var camera in world.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                    foreach (var light in world.GetComponentsInChildren<Light>(true)) light.enabled = false;
                    foreach (var listener in world.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    // 只抑制瞬时音效/粒子；保留世界与骨骼，核心事件、控制和动作逻辑照常执行。
                    Write(View, "_isBattleMinimized", true);
                    Write(View, "_startAckAccepted", true);
                    Write(View, "_presentationTime", 0f);
                    Write(View, "_timelineEpoch", Time.unscaledTimeAsDouble);
                    Write(View, "_playRoutine", View.StartCoroutine(Park()));
                    Invoke(View, "UpdateBattleDesignLayout");
                    Seed(View, Player, false, 1200, 1200);
                    foreach (string enemy in Enemies) Seed(View, enemy, true, 1000, 1000);
                    var player = Unit(View, Player);
                    var origin = Read<Transform>(player, "Sphere").position;
                    var cameraRight = Read<Camera>(View, "_battleCamera").transform.right;
                    var cameraUp = Read<Camera>(View, "_battleCamera").transform.up;
                    for (int i = 0; i < Enemies.Length; i++)
                    {
                        var enemy = Unit(View, Enemies[i]);
                        float reach = (float)typeof(BattleView).GetMethod("MeleeReach", BindingFlags.Static | BindingFlags.NonPublic)
                            .Invoke(null, new[] { enemy, player });
                        Read<Transform>(enemy, "Sphere").position = origin + cameraRight * reach * .8f + cameraUp * reach * ((i - 1) * .1f);
                    }
                    _playback = new StunIterator((IEnumerator)Invoke(View, "PlayEvents"));
                    Check(_playback.Step(), "Playback must begin with its initial frame boundary.");
                }
                catch { Dispose(); throw; }
            }

            private static IEnumerator Park() { while (true) yield return null; }

            public void Receive(BattleEvent battleEvent)
            {
                battleEvent.Sequence = ++_sequence;
                Invoke(View, "OnBattleAction", new BattleActionNtf { BattleId = "stun-isolation-only", Event = battleEvent });
            }

            public void PlayUntil(float time)
            {
                Write(View, "_timelineEpoch", Time.unscaledTimeAsDouble - time);
                Write(View, "_presentationTime", time);
                Check(_playback.Step(), "Unsealed playback must keep waiting for incoming events.");
            }

            public void ReserveMotion(string actor)
            {
                // 认领正常队列的 owner，让 EnqueueMotionAction 不向 Unity 启动异步 worker。
                // 随后仍由真实 PlayMotionTrack/AnimateAction 消费队列，测试仅接管逐帧调度。
                Check(Queue.Enqueue(actor, null) && Queue.TryTake(actor, out var held) && held == null,
                    "Each isolated actor must have exactly one deterministic motion owner.");
            }

            public StunIterator Motion(string actor) => new((IEnumerator)Invoke(View, "PlayMotionTrack", actor));

            public static BattleEvent Skill(string actor, string target, ulong action, long tick) => new()
            {
                Type = BattleEventType.SkillUsed, ActorId = actor, TargetId = target, Action = action,
                SkillId = "stun-isolation-basic", BasicAttack = true, ElapsedMs = tick,
                StartMs = tick, ImpactMs = tick, EndMs = tick,
            };

            public ulong[] QueueEnemyWave(long tick, ulong firstAction, ref long hp)
            {
                var actions = new ulong[Enemies.Length];
                for (int i = 0; i < Enemies.Length; i++)
                {
                    string actor = Enemies[i];
                    ulong action = actions[i] = firstAction + (ulong)i;
                    ReserveMotion(actor);
                    Receive(new BattleEvent { Type = BattleEventType.ActionStarted, ElapsedMs = tick,
                        Action = action, ActorId = actor, HpBefore = 1000, HpAfter = 1000 });
                    Receive(Skill(actor, Player, action, tick));
                    Receive(new BattleEvent { Type = BattleEventType.Damage, ElapsedMs = tick,
                        Action = action, ActorId = actor, TargetId = Player, SkillId = "stun-isolation-basic",
                        HpBefore = hp, HpAfter = hp - 30, EffectType = EffectType.Damage });
                    hp -= 30;
                    Receive(new BattleEvent { Type = BattleEventType.ActionEnded, ElapsedMs = tick,
                        Action = action, ActorId = actor });
                }
                return actions;
            }

            public void RunEnemyMotions(float start, ulong[] actions)
            {
                var workers = Enemies.Select(Motion).ToArray();
                var beganAt = new double[workers.Length];
                var advanced = new bool[workers.Length];
                try
                {
                    Write(View, "_presentationTime", start);
                    for (int i = 0; i < workers.Length; i++)
                    {
                        Check(workers[i].Step(), "Every enemy must start an attack against the stunned player.");
                        Check(Read<bool>(Unit(View, Enemies[i]), "AttackPlaying"), "Enemy attack state must start while the player is stunned.");
                    }
                    Invoke(View, "UpdateCharacterAnimations");
                    for (int i = 0; i < workers.Length; i++)
                        beganAt[i] = Read<AnimationClipPlayable>(Unit(View, Enemies[i]), "AttackClip").GetTime();
                    for (int frame = 1; frame <= 30; frame++)
                    {
                        Write(View, "_presentationTime", start + frame * .02f);
                        foreach (var worker in workers) worker.Step();
                        Invoke(View, "UpdateUnitControlVisuals");
                        Invoke(View, "UpdateCharacterAnimations");
                        RequireStunned();
                        for (int i = 0; i < workers.Length; i++)
                        {
                            var enemy = Unit(View, Enemies[i]);
                            Check(!Read<bool>(enemy, "IsStunned"), "Player control state must not leak to an enemy.");
                            advanced[i] |= Read<AnimationClipPlayable>(enemy, "AttackClip").GetTime() > beganAt[i] + .01;
                        }
                    }
                    for (int i = 0; i < workers.Length; i++)
                    {
                        var enemy = Unit(View, Enemies[i]);
                        Check(advanced[i] && !Read<bool>(enemy, "AttackPlaying") &&
                            Read<ulong>(enemy, "LastBladeContact") == actions[i] &&
                            !Read<IDictionary>(enemy, "LatchedHits").Contains(actions[i]),
                            "Every enemy clip must advance, make contact and flush its damage while the player stays stunned.");
                    }
                    Check(Queue.ActiveOwnerCount == 0, "All isolated motion owners must finish after their attacks.");
                }
                finally { foreach (var worker in workers) worker.Dispose(); }
            }

            public void RequireStunned() => Check(Read<bool>(Unit(View, Player), "IsStunned") &&
                (bool)Invoke(View, "HasActiveStun", Player), "The player's instance/version stun must stay active throughout enemy actions.");

            public void RequireHp(long expected, string message) =>
                Check(Read<Dictionary<string, long>>(View, "_unitHp")[Player] == expected, message);

            public void Dispose()
            {
                _playback?.Dispose();
                _playback = null;
                try
                {
                    if (View != null)
                    {
                        View.StopAllCoroutines();
                        Write(View, "_playRoutine", null);
                        Invoke(View, "ClearUnitVisuals");
                        var world = Read<GameObject>(View, "_worldRoot");
                        if (world != null) UnityEngine.Object.DestroyImmediate(world);
                        Write(View, "_worldRoot", null);
                    }
                }
                finally
                {
                    if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
                    InstanceField.SetValue(null, _previous);
                }
            }
        }

        private sealed class StunIterator : IDisposable
        {
            private readonly Stack<IEnumerator> _pending = new();
            public StunIterator(IEnumerator iterator) => _pending.Push(iterator);

            public bool Step()
            {
                while (_pending.Count > 0)
                {
                    var current = _pending.Peek();
                    if (!current.MoveNext())
                    {
                        _pending.Pop();
                        (current as IDisposable)?.Dispose();
                    }
                    else if (current.Current is IEnumerator nested) _pending.Push(nested);
                    else return true;
                }
                return false;
            }

            public void Dispose()
            {
                while (_pending.Count > 0) (_pending.Pop() as IDisposable)?.Dispose();
            }
        }
    }
}
#endif
