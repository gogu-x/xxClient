using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;
using XiuXian.Network;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    /// <summary>
    /// 独立战斗页面。服务端仍是唯一战斗权威；本类只消费
    /// BattleCreated/Action/Finished 推送，并以独立手绘图层表现飞行战斗。
    /// </summary>
    public sealed partial class BattleView : MonoBehaviour
    {
        private static BattleView _instance;
        [SerializeField, HideInInspector] private bool _isGameplayPage;
        private const float CharacterNormalizedHeight = 1.105f;

        // ---- 擂台站位 ----
        // 擂台是背景图里画出来的斜俯视圆盘。背景被 FitBattleBackground 拉伸铺满视口，
        // 所以图片 UV(左下角为原点)能线性换算成世界坐标。
        // 横屏用 block.png、竖屏用 back1.png，两张图的台面位置不同，必须分开配。
        private const float LandscapeArenaCenterU = 0.50f;
        private const float LandscapeArenaCenterV = 0.30f;
        private const float LandscapeArenaRadiusU = 0.46f;
        private const float LandscapeArenaRadiusV = 0.245f;

        private const float PortraitArenaCenterU = 0.50f;
        private const float PortraitArenaCenterV = 0.28f;
        private const float PortraitArenaRadiusU = 0.45f;
        private const float PortraitArenaRadiusV = 0.12f;

        // 阵型占用的擂台内场比例，留出外围台沿，避免角色脚底压到边框。
        private const float ArenaStandRadiusScale = 0.82f;
        // 台面透视：越靠前(屏幕下方)的单位越大，越靠后越小，这样才像站在同一个平面上。
        // 两个值都设成 1 就等于关掉透视缩放。
        private const float ArenaNearScale = 1.035f;
        private const float ArenaFarScale = 0.94f;
        // 每队独立按人数缩放；少人一方保留焦点，多人编队平缓缩小以免挤成团。
        private const float ArenaSoloScale = 1.42f;
        private const float ArenaMinUnitScale = 0.72f;
        private const float ArenaMaxUnitScale = 1.48f;
        private const float ArenaLeaderScale = 1.06f;
        private const float ArenaSupportScale = 0.97f;
        private const float HealthBarWidth = 0.68f;
        private const float HealthBarHeight = 0.064f;
        private const float AttackerHealthBarVerticalOffset = 1.27f;
        private const float DefenderHealthBarVerticalOffset = 1.27f;
        // 填充条每秒滚动的比例：满条约 0.67 秒走完，掉 20% 约 0.13 秒。
        private const float HealthBarFillSpeed = 1.5f;
        // 掉血后拖尾先停留这么久，再开始消退（秒）。
        private const float HealthBarDrainHoldSeconds = 0.22f;
        // 拖尾消退速度（每秒比例），明显慢于填充，才能看清"掉了多少"。
        private const float HealthBarDrainSpeed = 0.55f;
        private const float DeathFallDuration = .28f;
        private const float AuthoredDeathFallDuration = .56f;
        private const float DeathHoldDuration = .06f;
        private const float DeathFadeDuration = .20f;
        private Camera _battleCamera;
        private SpriteRenderer _battleBackground;
        // 按世界高度缓存的圆角胶囊贴图（key = 高度 * 1000）。所有单位共用。
        private readonly Dictionary<int, Sprite> _roundedBarSprites = new();
        private readonly Dictionary<int, Sprite> _skillFxSprites = new();
        private Sprite _landscapeBackgroundSprite;
        private Sprite _portraitBackgroundSprite;
        private bool _backgroundIsPortrait;
        private int _backgroundScreenWidth = -1;
        private int _backgroundScreenHeight = -1;

        private sealed class UnitVisual
        {
            public string UnitId;
            public float SoloScale = 1f;
            public bool IsDefender;
            public bool UsesStoneHammer;
            public Transform Sphere;
            public Transform Body;
            public Renderer Renderer;
            public Renderer[] ModelRenderers;
            public MaterialPropertyBlock TintBlock;
            public Color BaseColor;
            public Vector3 Home;
            public int FormationOrder;
            public Vector3 BaseScale;
            public Vector3 BodyBaseLocalPosition;
            public Quaternion BodyBaseLocalRotation;
            public Vector3 BodyBaseLocalScale;
            public SpriteRenderer Illustration;
            public UnityEngine.Playables.PlayableGraph AttackGraph;
            public UnityEngine.Animations.AnimationClipPlayable AttackClip;
            public UnityEngine.Animations.AnimationClipPlayable IdleClip;
            public UnityEngine.Animations.AnimationClipPlayable BasicMotion, SkillMotion, SupportMotion, DeathMotion;
            public bool HasAuthoredAttacks;
            public bool HasAuthoredAction, HasAuthoredIdle;
            public bool UseAxeThrust;
            public readonly HashSet<string> AlternateGestures = new();
            public bool SpellGesture, LastContactWasSpell;
            public UnityEngine.Animations.AnimationMixerPlayable AttackMixer;
            public UnityEngine.Animations.AnimationPlayableOutput AttackOutput;
            public float AttackClipDuration;
            public float AttackClipReleaseNormalized;
            public UnitVisual MeleeTarget;
            public UnitVisual SwingTarget;
            public readonly Dictionary<ulong, List<global::BattleEvent>> LatchedHits = new();
            public ulong DeferredDeathAction;
            public Transform StrikeHand;
            public Transform Chest, StrikeArm, StrikeForearm, WeaponGrip;
            public Vector3 WeaponHandPosition, WeaponHandScale;
            public Quaternion WeaponHandRotation;
            public float EdgeRoll;
            public (Transform Bone, Quaternion Rotation)[] AxeGripFingers;
            public Transform HeadTop;
            public float CrownHeight;
            public Transform WeaponTip;
            public Renderer WeaponRenderer;
            public Material[] WeaponMaterials;
            public Vector2 RecoilDirection;
            public float RecoilCut;
            public bool HeavyRecoil;
            public uint RecoilRevision;
            public Vector3 RecoilTorsoAngles, RecoilHeadAngles;
            public Quaternion ChestBeforeRecoil, HeadBeforeRecoil;
            public bool RecoilBonesPosed;
            public bool SweepAttack;
            public ulong SwingAction;
            public ulong LastBladeContact;
            public float BladeContactUntil;
            public bool WeightOnWeapon;
            public UnitVisual ComboTarget;
            public int ComboBeat;
            public float ComboUntil;
            public UnityEngine.Animations.AnimationClipPlayable FollowUpMotion, GuardMotion, SweepMotion;
            public Transform Pelvis;
            public Transform LeftThigh, RightThigh;
            public Transform LeftToe, RightToe, FootShadow;
            public float RestSoleHeight;
            public UnityEngine.Animations.AnimationClipPlayable Locomotion;
            public float StrideWeight, StepPhase, StrideLength;
            public Vector3 NextMeleePosition;
            public Vector3 MoveVelocity;
            public AttackStyle MotionStyle;
            public SkillKind SkillKind;
            public SkillCue Cue;
            public readonly PooledTransient[] NumberRows = new PooledTransient[2];
            public int LatestNumberRow;
            public float AttackRecoveryClipTime;
            public float AttackRecoveryClipWeight;
            public bool IsBasicAttack;
            public Transform CastRoot;
            public Transform ModelFacing;
            public CastBonePose[] CastBones;
            public PoseTransition PoseBlend;
            public float FacingYaw;
            public float AttackTargetYaw;
            public float AttackStartYaw;
            public float AttackWindupYaw;
            public float AttackFollowThroughYaw;
            public float AttackTurnSign = 1f;
            public bool AttackRecovering;
            public float FacingRecoverAt;
            public float FacingRecoverFrom;
            public float AttackBlendStart;
            public float AttackReleaseAt;
            public float AttackBlendEnd;
            public bool AttackPlaying;
            public bool IsStunned;
            public float StunPoseWeight;
            public Transform ControlRoot;
            public SpriteRenderer[] StunStars;
            public Transform HealthBarRoot;
            public Transform HealthBarFill;
            public SpriteRenderer HealthBarFillRenderer;
            public Transform HealthBarGhost;
            public SpriteRenderer HealthBarGhostRenderer;
            public Transform HealthBarHighlight;
            public SpriteRenderer HealthBarHighlightRenderer;
            public SpriteRenderer CultivationSeal;
            public Vector3 CultivationSealBaseScale;
            // 血条动画状态：Fill 快速滚向目标值，Ghost 停留在掉血前的位置慢慢消退，
            // 两者的差值就是"这一段血正在流失"的白色拖尾。
            public float HealthBarTargetRatio = 1f;
            public float HealthBarFillRatio = 1f;
            public float HealthBarGhostRatio = 1f;
            public float HealthBarDrainHold;
            public bool DeathStarted;
            public Coroutine DeathRoutine;
            public Transform ReactionRoot;
            public float CastPoseUntil;
        }

        private readonly List<global::BattleEvent> _events = new();
        // 服务端判定作废的动作（攻击者出手前死亡 / 目标在出手前死亡）。
        // 这些动作的演出必须中止，否则会出现"已经死了还打一下"。
        private readonly HashSet<ulong> _cancelledActions = new();
        private readonly HashSet<(ulong Action, string Target)> _cancelledActionTargets = new();
        private BattleTimelinePlanner _timelinePlanner = new();
        private readonly UnitMotionQueue<global::BattleEvent> _motionQueue = new();
        private readonly Dictionary<string, Queue<UnitVisual>> _reactionQueues = new();
        private readonly HashSet<string> _reactionActive = new();
        private readonly Dictionary<string, UnitVisual> _unitVisuals = new();
        private readonly HashSet<GameObject> _transientEffects = new();
        private readonly List<UnitVisual> _attackers = new();
        private readonly List<UnitVisual> _defenders = new();
        private readonly Dictionary<string, long> _unitHp = new();
        private readonly Dictionary<string, long> _unitMaxHp = new();
        private GameObject _worldRoot;
        private TMP_FontAsset _uiFont;
        private Texture2D _skillFxAtlas;
        private Texture2D _beamTrailTexture;
        private Material _beamMaterial;
        private TMP_Text _battleStatusText;
        private GameObject _resultPage;
        private bool _canBeginBattle = true;
        private Coroutine _playRoutine;
        private Coroutine _battleCreateTimeout;
        private global::BattleFinishedNtf _pendingFinished;
        private string _battleId;
        private float _tickDurationSeconds = 0.001f;
        private float _timelineEpoch;
        private int _runningAnimations;
        private bool _registered;
        private Vector3 _cameraHomePosition;

        public static void Show(Transform canvasRoot) => Show(canvasRoot, "", false);

        public static void Show(Transform canvasRoot, string joinBattleId, bool allowJoin)
        {
#if UNITY_EDITOR
            UIManager.EndPreviewBeforeNavigation();
#endif
            if (ResumeExisting()) return;
            var canvas = canvasRoot != null ? canvasRoot.GetComponentInParent<Canvas>() : null;
            if (canvas == null)
            {
                Debug.LogError("[BattleView] 无法打开战斗页面：入口不在 Canvas 下。");
                return;
            }
            canvasRoot = canvas.transform;
            if (_instance == null)
            {
                // Only the gameplay page belongs to this canvas. Editor preview views have their own owner.
                _instance = canvasRoot.Find("BattleView")?.GetComponent<BattleView>();
            }
            if (_instance != null && (_instance.transform.Find("BattleDuelStage") == null ||
                                      _instance._referenceDesign == null || _instance._worldRoot == null))
            {
                var staleView = _instance.gameObject;
                _instance = null;
                staleView.SetActive(false);
                Destroy(staleView);
            }
            if (_instance == null)
            {
                var go = new GameObject("BattleView", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(canvasRoot, false);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                var background = go.GetComponent<Image>();
                background.color = Color.clear;
                background.raycastTarget = true;
                _instance = go.AddComponent<BattleView>();
            }
            else if (_instance.transform.parent != canvasRoot)
            {
                _instance.transform.SetParent(canvasRoot, false);
            }

            _instance._isGameplayPage = true;
            UIManager.Instance.RegisterScreen(UIScreen.Battle, _instance.gameObject);
            UIManager.Instance.Show(UIScreen.Battle);
            _instance.transform.SetAsLastSibling();
            _instance._joinBattleId = joinBattleId ?? "";
            _instance._allowJoin = allowJoin;
#if XIUXIAN_SPLIT_WEB && UNITY_WEBGL && !UNITY_EDITOR
            if (_instance._loadingMonsterPacks == null)
                _instance._loadingMonsterPacks = _instance.StartCoroutine(_instance.OpenWithMonsterPacks());
#else
            if (string.IsNullOrEmpty(joinBattleId)) _instance.OpenValleyTrail();
            else _instance.BeginBattle();
#endif
        }

private void Awake()
        {
            _uiFont = TMP_Settings.defaultFontAsset;
            WarmupControlFx();
            var versionMarker = new GameObject("BattleDuelStage");
            versionMarker.transform.SetParent(transform, false);
            BuildWorld();
            BuildBattlefieldTap();
            BuildUi();
        }

        private void BuildBattlefieldTap()
        {
            // A sibling behind the HUD receives only uncovered field taps, including touch on mobile.
            var area = new GameObject("BattlefieldTap", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)area.transform;
            rect.SetParent(transform, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = area.GetComponent<Image>();
            image.color = Color.clear;
            var button = area.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(OnBattlefieldTap);
            var clicks = area.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var click = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick };
            click.callback.AddListener(e => SetTrailDestination(((UnityEngine.EventSystems.PointerEventData)e).position));
            clicks.triggers.Add(click);
        }

        private void OnEnable()
        {
            RestoreHeroDamageOverlay();
            if (_isGameplayPage) _instance = this;
            if (_worldRoot != null)
            {
                _worldRoot.SetActive(!_isBattleMinimized);
                WarmupTransientPool();
            }
            RegisterNetworkHandlers();
        }

        private void OnDisable()
        {
#if XIUXIAN_SPLIT_WEB && UNITY_WEBGL && !UNITY_EDITOR
            _loadingMonsterPacks = null;
#endif
            if (_onTrail)
            {
                _onTrail = false;
                _trailSite = -1;
                ClearUnitVisuals();
            }
            ReleaseBattleListener();
            CloseBattleResponseGate();
            _hasBattleSession = false;
            _isBattleMinimized = false;
            _battleIsFinished = false;
            _pendingFinished = null;
            _battleId = string.Empty;
            _events.Clear();
            _canBeginBattle = true;
            UnregisterNetworkHandlers();
            StopAllCoroutines();
            _battleCreateTimeout = null;
            _runningAnimations = 0;
            _playRoutine = null;
            _reactionQueues.Clear();
            _reactionActive.Clear();
            _motionQueue.Clear();
            ClearTransientEffects();
            foreach (var visual in _unitVisuals.Values)
            {
                StopCharacterAttack(visual);
            }
            if (_battleCamera != null)
            {
                _battleCamera.transform.localPosition = _cameraHomePosition;
            }
            if (_worldRoot != null)
            {
                _worldRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            RemoveTrailActors();
            ReleaseModelMaterials();
            ReleaseControlFx();
            ReleaseBattleEnvironments();
            UnregisterNetworkHandlers();
            ClearTransientEffects();
            ReleaseTransientPool();
            if (_worldRoot != null)
            {
                Destroy(_worldRoot);
            }
            foreach (var sprite in _roundedBarSprites.Values)
            {
                if (sprite == null)
                {
                    continue;
                }
                if (sprite.texture != null)
                {
                    Destroy(sprite.texture);
                }
                Destroy(sprite);
            }
            _roundedBarSprites.Clear();
            foreach (var sprite in _skillFxSprites.Values)
            {
                if (sprite != null) Destroy(sprite);
            }
            _skillFxSprites.Clear();
            if (_beamMaterial != null) Destroy(_beamMaterial);
            if (_beamTrailTexture != null) Destroy(_beamTrailTexture);
            if (_bloodDrop != null)
            {
                Destroy(_bloodDrop.texture);
                Destroy(_bloodDrop);
            }
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void RegisterNetworkHandlers()
        {
            if (_registered)
            {
                return;
            }
            var net = NetworkManager.Instance;
            net.RegisterProtoHandler("StartBattleAck", global::StartBattleAck.Parser, OnStartBattleAck);
            net.RegisterProtoHandler("BattleCreatedNtf", global::BattleCreatedNtf.Parser, OnBattleCreated);
            net.RegisterProtoHandler("BattleActionNtf", global::BattleActionNtf.Parser, OnBattleAction);
            net.RegisterProtoHandler("BattleFinishedNtf", global::BattleFinishedNtf.Parser, OnBattleFinished);
            RegisterInputHandlers(net);
            SubscribeBattleConnection(net);
            _registered = true;
        }

        private void UnregisterNetworkHandlers()
        {
            ResetBattleInput();
            UnsubscribeBattleConnection();
            if (!_registered || NetworkManager.Instance == null)
            {
                return;
            }
            var net = NetworkManager.Instance;
            UnregisterInputHandlers(net);
            net.UnregisterHandler("StartBattleAck");
            net.UnregisterHandler("BattleCreatedNtf");
            net.UnregisterHandler("BattleActionNtf");
            net.UnregisterHandler("BattleFinishedNtf");
            _registered = false;
        }

        private string _joinBattleId = "";
        private bool _allowJoin;

        private void BeginBattle()
        {
            // 创建请求和当前战斗尚未结束时，不能清空本地播放状态再次开战。
            if (!_canBeginBattle) return;
            _canBeginBattle = false;
            ResetBattleInput();
            BeginBattleResponseGate();
            _hasBattleSession = true;
            _battleIsFinished = false;
            SetScreenVisible(true);
            ClearBattleRecoveryControl();
            DismissBattleResult();
            RegisterNetworkHandlers();
            StopAllCoroutines();
            _battleCreateTimeout = null;
            _playRoutine = null;
            _runningAnimations = 0;
            _events.Clear();
            _cancelledActions.Clear();
            _activeStuns.Clear();
            _cancelledActionTargets.Clear();
            _timelinePlanner = new BattleTimelinePlanner();
            _motionQueue.Clear();
            _reactionQueues.Clear();
            _reactionActive.Clear();
            _pendingFinished = null;
            _battleId = string.Empty;
            _tickDurationSeconds = 0.001f;
            _timelineEpoch = PresentationTime;
            ClearUnitVisuals();
            _stageIndex = _onTrail && _trailSite >= 0 ? _trailSite : _nextArenaStage;
            if (!_onTrail) _nextArenaStage = (_nextArenaStage + 1) % PortraitStages.Length;
            SelectBattleEnvironment();
            if (_onTrail) RemoveTrailActors();
            var net = NetworkManager.Instance;
            if (net == null || !net.IsConnected)
            {
                _canBeginBattle = true;
                AppendReferenceLog("服务器未连接，请返回登录后重试");
                ShowBattleRecoveryControl(returnToLogin: true);
                ClearFailedBattleCreation();
                return;
            }
            AppendReferenceLog("正在召唤战场…");

            _startBattleRequestCount++;
            net.SendProto(new global::StartBattleReq { JoinBattleId = _joinBattleId, AllowJoin = _allowJoin });
            _battleCreateTimeout = StartCoroutine(WaitForBattleCreated());
        }

        private IEnumerator WaitForBattleCreated()
        {
            yield return new WaitForSecondsRealtime(12f);
            _battleCreateTimeout = null;
            FailBattleResponse("等待战斗数据超时，请重试", "等待超时");
        }
        private void OnStartBattleAck(global::StartBattleAck ack)
        {
            if (!_awaitingStartAck) return;
            if ((int)ack.Code != global::ErrCode.Ok)
            {
                Debug.LogWarning($"[BattleView] 创建战斗失败: code={ack.Code}, battleId={ack.BattleId}");
                bool timedOut = (int)ack.Code == global::ErrCode.BattleTimeout;
                FailBattleResponse(LoadoutErrors.ToUserMessage((int)ack.Code),
                    timedOut ? "创建超时" : "创建失败");
                return;
            }
            if (!string.IsNullOrEmpty(ack.BattleId))
            {
                _battleId = ack.BattleId;
            }
            AcceptBattleResponse();
        }
        private void OnBattleCreated(global::BattleCreatedNtf message)
        {
            if (BufferUntilStartAck(() => OnBattleCreated(message))) return;
            if (!string.IsNullOrEmpty(_battleId) && _battleId != message.BattleId) return;
            if (string.IsNullOrEmpty(message.BattleId))
            {
                return;
            }
            if (message.SnapshotSequence < _eventCursor || _timelinePlanner.IsSealed) return;
            // 漏过行动时清理本地轮换游标，随后以快照恢复技能冷却。
            string snapshotUnit = message.Controls.Count > 0 ? message.Controls[0].UnitId : null;
            if (message.SnapshotSequence > _eventCursor || _control?.UnitId != snapshotUnit)
                ResetSkillRotation();
            _eventCursor = message.SnapshotSequence;
            bool entering = _battleCreateTimeout != null;
            CancelBattleCreateTimeout();
            _battleId = message.BattleId;
            _timelineEpoch = PresentationTime - message.CurrentMs * _tickDurationSeconds;
            RestoreInputSnapshot(message);
            if (entering)
                AppendReferenceLog(message.CurrentMs > 0 && !string.IsNullOrEmpty(_joinBattleId)
                    ? "已加入进行中的战斗" : _onTrail && _trailSite >= 0
                        ? TrailBossNames[_trailSite] + " · 战斗开始" : "天道演武 · 战斗开始");
            _canBeginBattle = false;
            ClearBattleRecoveryControl();

            // 参战名单随创建通知下发：进战斗页就把双方单位摆好，并预置真实血量上限。
            // 不能只靠事件懒创建 —— 那样要等某个单位先行动，对面会一直空着。
            foreach (var unit in message.Units)
            {
                ApplyUnitSnapshot(unit);
            }
            RestoreSnapshotStatuses(message);
            RebuildInputButtons();
        }

        private void CancelBattleCreateTimeout()
        {
            if (_battleCreateTimeout == null) return;
            StopCoroutine(_battleCreateTimeout);
            _battleCreateTimeout = null;
        }
        private void OnBattleAction(global::BattleActionNtf message)
        {
            if (BufferUntilStartAck(() => OnBattleAction(message))) return;
            if (message.Event == null || string.IsNullOrEmpty(message.BattleId))
            {
                return;
            }
            if (!string.IsNullOrEmpty(_battleId) && _battleId != message.BattleId)
            {
                return;
            }
            if (_timelinePlanner.IsSealed)
            {
                Debug.LogError($"[BattleView] BattleFinished 后收到迟到事件 seq={message.Event.Sequence}");
                return;
            }

            _battleId = message.BattleId;
            if (message.Event.Sequence <= _eventCursor) return;
            _eventCursor = message.Event.Sequence;
            ObserveSkillRotation(message.Event);
            // Input must follow the live server clock even while the animation queue is behind.
            ApplyControlUpdate(message.Event);
            EnsureEventUnits(message.Event);
            RecordTimelineMarker(message.Event);
            // 服务端通常按顺序下发；仅在乱序到达时二分插入，避免播放期间每帧排序整场战报。
            int insertAt = _events.Count;
            if (insertAt > 0 && CompareEvents(_events[insertAt - 1], message.Event) > 0)
            {
                insertAt = _events.BinarySearch(message.Event, Comparer<global::BattleEvent>.Create(CompareEvents));
                if (insertAt < 0) insertAt = ~insertAt;
            }
            _events.Insert(insertAt, message.Event);
            EnsurePlaybackStarted(message.Event.ElapsedMs);
        }

        private void OnBattleFinished(global::BattleFinishedNtf message)
        {
            if (BufferUntilStartAck(() => OnBattleFinished(message))) return;
            if (!string.IsNullOrEmpty(_battleId) && _battleId != message.BattleId)
            {
                return;
            }
            if (_timelinePlanner.IsSealed)
            {
                return;
            }

            _battleId = message.BattleId;
            foreach (var unit in message.Units)
            {
                bool isDefender = unit.Team == global::BattleTeam.Defender;
                EnsureUnitVisual(unit.InstanceId, isDefender);
            }
            ResetBattleInput();
            _pendingFinished = message;
            _joinBattleId = "";

            // Finished 只表示服务端不再发送 action。已完整的 action 在此之前已经
            // 流式播放；这里只校验是否残留不完整 timing，并等待队列自然排空。
            if (!_timelinePlanner.TrySeal(out var timingError))
            {
                Debug.LogError($"[BattleView] 战报结束时仍有无效 timing，相关 motion 将跳过: {timingError}");
            }
            if (_events.Count > 0)
            {
                EnsurePlaybackStarted(_events[0].ElapsedMs);
            }
            TryApplyFinished();
        }

        private static int CompareEvents(global::BattleEvent left, global::BattleEvent right)
        {
            int tickOrder = left.ElapsedMs.CompareTo(right.ElapsedMs);
            return tickOrder != 0 ? tickOrder : left.Sequence.CompareTo(right.Sequence);
        }

        private void RecordTimelineMarker(global::BattleEvent battleEvent)
        {
            var kind = battleEvent.Type switch
            {
                global::BattleEventType.ActionStarted => BattleTimelineMarkerKind.ActionStarted,
                global::BattleEventType.SkillUsed => BattleTimelineMarkerKind.SkillUsed,
                global::BattleEventType.ActionEnded => BattleTimelineMarkerKind.ActionEnded,
                global::BattleEventType.ActionCancelled => BattleTimelineMarkerKind.Impact,
                global::BattleEventType.Damage when battleEvent.StatusInstanceId == 0 && !string.IsNullOrEmpty(battleEvent.SkillId) =>
                    BattleTimelineMarkerKind.Impact,
                global::BattleEventType.Heal when battleEvent.StatusInstanceId == 0 && !string.IsNullOrEmpty(battleEvent.SkillId) =>
                    BattleTimelineMarkerKind.Impact,
                global::BattleEventType.StatusApplied when !string.IsNullOrEmpty(battleEvent.SkillId) =>
                    BattleTimelineMarkerKind.Impact,
                _ => BattleTimelineMarkerKind.Other,
            };
            _timelinePlanner.Add(battleEvent.Action, battleEvent.ElapsedMs, kind, battleEvent.ActorId);

            // 服务端已在 SKILL_USED 上带齐动作窗口，收到这一条就能落窗起播，
            // 不必等动作结束的 ActionEnded（流式下发时它会晚整整一个动作到达）。
            // 旧服务端不带这三个字段，此时回落到原有的等待路径。
            if (kind == BattleTimelineMarkerKind.SkillUsed)
            {
                _timelinePlanner.SeedMotionWindow(battleEvent.Action, battleEvent.ActorId,
                    battleEvent.StartMs, battleEvent.ImpactMs, battleEvent.EndMs);
            }
        }

        private void EnsurePlaybackStarted(long firstTick)
        {
            if (_playRoutine != null)
            {
                return;
            }
            // 将第一条已收到事件锚定到“现在”，后续事件继续按服务端 tick 间隔播放。
            _timelineEpoch = PresentationTime -
                System.Math.Max(0L, firstTick) * _tickDurationSeconds;
            _playRoutine = StartCoroutine(PlayEvents());
        }

        private IEnumerator PlayEvents()
        {
            yield return null;
            while (true)
            {
                if (_events.Count == 0)
                {
                    if (_timelinePlanner.IsSealed)
                    {
                        break;
                    }
                    yield return null;
                    continue;
                }

                var battleEvent = _events[0];
                if (battleEvent.Type == global::BattleEventType.SkillUsed &&
                    !_timelinePlanner.TryGetActionWindow(battleEvent.Action, out _))
                {
                    if (_timelinePlanner.IsSealed)
                    {
                        Debug.LogError($"[BattleView] action={battleEvent.Action} timing 未完整，跳过 motion");
                        _events.RemoveAt(0);
                        continue;
                    }
                    // ActionEnded 可能在后续网络帧到达；窗口完整后立刻继续。
                    yield return null;
                    continue;
                }

                float dueTime = _timelineEpoch + battleEvent.ElapsedMs * _tickDurationSeconds;
                if (PresentationTime < dueTime)
                {
                    // 后到事件在接收时插入有序队列。
                    yield return null;
                    continue;
                }
                _events.RemoveAt(0);
                DispatchEvent(battleEvent);
            }
            _playRoutine = null;
            TryApplyFinished();
        }

        private void DispatchEvent(global::BattleEvent battleEvent)
        {
            ApplyUnitSnapshot(battleEvent.JoinedUnit);
            ApplyUnitSnapshot(battleEvent.UpdatedUnit);
            RecordReferenceEvent(battleEvent);
            switch (battleEvent.Type)
            {
                case global::BattleEventType.ActionStarted:
                    UpdateHealth(battleEvent.ActorId, battleEvent.HpAfter, battleEvent.HpBefore);
                    break;
                case global::BattleEventType.SkillUsed:
                    if (!RequiresAttackMotion(battleEvent)) break;
                    if (!HasActiveStun(battleEvent.ActorId))
                        SetUnitStunned(EnsureUnitVisual(battleEvent.ActorId), false);
                    EnqueueMotionAction(battleEvent);
                    break;
                case global::BattleEventType.Damage:
                {
                    var targetVisual = EnsureUnitVisual(battleEvent.TargetId);
                    if (targetVisual == null) break;
                    bool buffered = false;
                    if (battleEvent.StatusInstanceId == 0 && battleEvent.HpBefore > battleEvent.HpAfter &&
                        _unitVisuals.TryGetValue(battleEvent.ActorId, out var source) &&
                        source.LatchedHits.TryGetValue(battleEvent.Action, out var pending))
                    {
                        pending.Add(battleEvent);
                        buffered = true;
                        if (battleEvent.HpAfter <= 0) targetVisual.DeferredDeathAction = battleEvent.Action;
                    }
                    UpdateHealth(battleEvent.TargetId, battleEvent.HpAfter, battleEvent.HpBefore);
                    if (!buffered) PresentDamage(battleEvent, targetVisual);
                    break;
                }
                case global::BattleEventType.Heal:
                {
                    var targetVisual = EnsureUnitVisual(battleEvent.TargetId);
                    UpdateHealth(battleEvent.TargetId, battleEvent.HpAfter, battleEvent.HpBefore);
                    long healing = System.Math.Max(0L, battleEvent.HpAfter - battleEvent.HpBefore);
                    if (healing > 0)
                    {
                        StartTracked(AnimateFloatingNumber(targetVisual, healing, true, false, battleEvent.StatusInstanceId != 0));
                        StartTracked(battleEvent.StatusInstanceId != 0
                            ? AnimatePaintedImpact(targetVisual, "Regrowth", "HealingBloom", .4f)
                            : AnimateHealingImpact(targetVisual));
                        PlayBattleSound(BattleSound.Heal);
                    }
                    // UpdateHealth 已处理死亡/复活；普通回血不重置角色当前姿态。
                    break;
                }
                case global::BattleEventType.StatusApplied:
                {
                    var targetVisual = EnsureUnitVisual(battleEvent.TargetId);
                    var statusType = StatusKind(battleEvent);
                    bool stun = statusType == global::StatusType.Stun;
                    bool wasStunned = targetVisual.IsStunned;
                    if (stun) ApplyStunStatus(battleEvent, targetVisual);
                    if (ApplyStatusMarker(battleEvent, targetVisual) || (stun && !wasStunned))
                    {
                        if (stun || statusType == global::StatusType.Silence) PlayBattleSound(BattleSound.Control);
                        StartTracked(AnimateStatusImpact(targetVisual, StatusSkillKind(statusType)));
                    }
                    break;
                }
                case global::BattleEventType.StatusRemoved:
                    RemoveStatusMarker(battleEvent);
                    RemoveStunStatus(battleEvent);
                    break;
                case global::BattleEventType.ActionSkipped:
                    SetUnitStunned(EnsureUnitVisual(battleEvent.ActorId),
                        battleEvent.Reason == global::BattleEventReason.Stunned || HasActiveStun(battleEvent.ActorId));
                    break;
                case global::BattleEventType.ActionCancelled:
                {
                    if (battleEvent.Reason == global::BattleEventReason.ActorDead)
                    {
                        _cancelledActions.Add(battleEvent.Action);
                        UpdateHealth(battleEvent.ActorId, battleEvent.HpAfter, battleEvent.HpBefore);
                    }
                    else if (battleEvent.Reason != global::BattleEventReason.Stunned && !string.IsNullOrEmpty(battleEvent.TargetId))
                    {
                        // target_dead 的 HP 属于目标；群攻中一个目标失效不取消其他目标。
                        _cancelledActionTargets.Add((battleEvent.Action, battleEvent.TargetId));
                        if (battleEvent.Reason == global::BattleEventReason.TargetDead)
                            UpdateHealth(battleEvent.TargetId, battleEvent.HpAfter, battleEvent.HpBefore);
                    }
                    else
                    {
                        _cancelledActions.Add(battleEvent.Action);
                        if (battleEvent.Reason == global::BattleEventReason.Stunned &&
                            _unitVisuals.TryGetValue(battleEvent.ActorId, out var interrupted) && !interrupted.DeathStarted)
                        {
                            if (interrupted.SwingAction == battleEvent.Action) FinishCharacterAttack(interrupted);
                            CancelSkillCue(interrupted, battleEvent.Action);
                            StartTracked(AnimateCombatPulse(interrupted, StunTint, "招式中断"));
                        }
                    }
                    break;
                }
            }
        }

        private bool IsUnitDefeated(string unitId) =>
            !string.IsNullOrEmpty(unitId) &&
            _unitHp.TryGetValue(unitId, out var hp) && hp <= 0;

        private bool IsActionAborted(ulong action, string actorId) =>
            _cancelledActions.Contains(action) || IsUnitDefeated(actorId);

        private bool IsTargetActionAborted(ulong action, string actorId, string targetId) =>
            IsActionAborted(action, actorId) || _cancelledActionTargets.Contains((action, targetId)) ||
            (IsUnitDefeated(targetId) && !(action != 0 && _unitVisuals.TryGetValue(targetId, out var target) &&
                !target.DeathStarted && target.DeferredDeathAction == action));
        private Coroutine StartTracked(IEnumerator animation)
        {
            if (animation == null)
            {
                return null;
            }
            _runningAnimations++;
            return StartCoroutine(RunTracked(animation));
        }

        private IEnumerator RunTracked(IEnumerator animation)
        {
            var pending = new Stack<IEnumerator>();
            pending.Push(animation);
            try
            {
                // Advance nested iterators here so exceptions unwind our finally,
                // instead of leaving the animation count owned by Unity's runner.
                while (pending.Count > 0)
                {
                    var current = pending.Peek();
                    if (!current.MoveNext())
                    {
                        pending.Pop();
                        (current as System.IDisposable)?.Dispose();
                        continue;
                    }
                    if (current.Current is IEnumerator nested)
                        pending.Push(nested);
                    else
                        yield return current.Current;
                }
            }
            finally
            {
                try
                {
                    while (pending.Count > 0)
                        (pending.Pop() as System.IDisposable)?.Dispose();
                }
                finally
                {
                    _runningAnimations = Mathf.Max(0, _runningAnimations - 1);
                }
            }
            // Cancellation or an exception must never manufacture a result.
            TryApplyFinished();
        }

        private void EnqueueMotionAction(global::BattleEvent skillEvent)
        {
            // 纯治疗/状态技能只消费 Heal、StatusApplied 等生效事件，不占角色动作轨道。
            if (!RequiresAttackMotion(skillEvent)) return;
            if (!_timelinePlanner.TryGetActionWindow(skillEvent.Action, out var window))
            {
                Debug.LogError($"[BattleView] action={skillEvent.Action} 没有完整 timing，拒绝启动 motion");
                return;
            }
            EnsureUnitVisual(window.ActorId).LatchedHits[skillEvent.Action] = new List<global::BattleEvent>();
            if (_motionQueue.Enqueue(window.ActorId, skillEvent))
            {
                // 每个 unit 只启动这一个 worker；队列后续动作不会创建新的 Transform owner。
                StartTracked(PlayMotionTrack(window.ActorId));
            }
        }

        private IEnumerator PlayMotionTrack(string unitId)
        {
            while (_motionQueue.TryTake(unitId, out var skillEvent))
            {
                yield return AnimateAction(skillEvent);
                // 未接敌或已取消的动作也须结清飘字和延后的死亡，但不能凭空制造刀伤。
                if (_unitVisuals.TryGetValue(unitId, out var attacker))
                    PresentLatchedHits(attacker, skillEvent.Action, false);
            }
            _motionQueue.CompleteOwner(unitId);
        }

        private IEnumerator AnimateAction(global::BattleEvent skillEvent)
        {
            if (!RequiresAttackMotion(skillEvent)) yield break;
            if (!_timelinePlanner.TryGetActionWindow(skillEvent.Action, out var timing))
            {
                yield break;
            }
            // 动作已被判定作废，或攻击者在收到这条事件时就已经倒下：不演出。
            if (IsActionAborted(skillEvent.Action, skillEvent.ActorId))
            {
                yield break;
            }

            var attacker = EnsureUnitVisual(skillEvent.ActorId);
            var targets = CollectActionTargets(skillEvent);
            if (attacker == null || targets.Count == 0)
            {
                yield break;
            }
            // 群攻以一名敌人为近身支点，各目标仍分别消费服务端命中事件。
            var target = targets.Find(unit => unit.IsDefender != attacker.IsDefender);
            if (target == null) yield break;

            attacker.MeleeTarget = target;
            bool instant = timing.StartTick == timing.EndTick;
            float reach = MeleeReach(attacker, target) * StrikingDistanceFactor;
            float gap = Mathf.Max(0f, Vector3.Distance(attacker.Sphere.position, target.Sphere.position) - reach);
            float closestGap = gap;
            float remainingGap = gap;
            float pursuit = gap / Mathf.Max(.01f, MeleeRunSpeed(attacker));
            float approachUntil = instant ? PresentationTime + Mathf.Clamp(.26f + 1.3f * pursuit, .65f, 1.35f)
                : _timelineEpoch + timing.ImpactTick * _tickDurationSeconds;
            while (remainingGap > 0f)
            {
                if (target.DeathStarted || attacker.IsStunned ||
                    IsTargetActionAborted(skillEvent.Action, attacker.UnitId, target.UnitId)) yield break;
                // 即时命中的本地接敌可能需要绕过同伴。只在确实缩短距离时续期，卡在原地仍会释放动作队列。
                if (instant && closestGap - remainingGap >= reach * .05f)
                {
                    closestGap = remainingGap;
                    approachUntil = Mathf.Max(approachUntil, PresentationTime + .4f);
                }
                if (PresentationTime >= approachUntil) yield break;
                yield return null;
                reach = MeleeReach(attacker, target) * StrikingDistanceFactor;
                remainingGap = Vector3.Distance(attacker.Sphere.position, target.Sphere.position) - reach;
            }

            float start = PresentationTime;
            bool continuing = attacker.ComboTarget == target && start <= attacker.ComboUntil;
            attacker.ComboBeat = continuing ? (attacker.ComboBeat + 1) % 3 : 0;
            attacker.ComboTarget = null; // 只有完成触击的动作能衔接下一招。
            bool counter = attacker.ComboBeat == 1;
            float ready = skillEvent.BasicAttack
                ? (counter ? .145f : attacker.ComboBeat == 2 ? .22f : .19f)
                : (counter ? .24f : .31f);
            bool heavyHammer = attacker.UsesStoneHammer && !skillEvent.BasicAttack;
            if (heavyHammer) ready = .62f;
            float follow = skillEvent.BasicAttack ? (attacker.ComboBeat == 2 ? .216f : .176f) : .218f;
            float impact = instant ? start + ready : approachUntil;
            float end = instant ? impact + follow
                : _timelineEpoch + timing.EndTick * _tickDurationSeconds;
            if (end <= start || IsTargetActionAborted(skillEvent.Action, attacker.UnitId, target.UnitId)) yield break;
            ConfigureSkillMotion(attacker, skillEvent, targets);
            AimCharacterAttack(attacker, new List<UnitVisual> { target });
            if (counter) attacker.AttackTurnSign = -attacker.AttackTurnSign;
            // Release the action queue on schedule. The outgoing clip can use the time before the next strike.
            float followThrough = skillEvent.BasicAttack ? (attacker.ComboBeat == 2 ? .46f : .36f) : .54f;
            if (heavyHammer) followThrough = .8f;
            PlayCharacterAttack(attacker, Mathf.Max(0, impact - start), Mathf.Max(end, impact + followThrough));
            attacker.WeightOnWeapon = !attacker.SpellGesture;
            attacker.SwingTarget = target;
            if (!skillEvent.BasicAttack && attacker.SkillKind is (SkillKind.Area or SkillKind.Strike))
                StartTracked(AnimateSwingCharge(attacker, impact));
            if (CanShowTransientFeedback && attacker.WeightOnWeapon)
                StartTracked(PlayMeleeSwingSound(attacker, skillEvent.Action, impact));
            bool struck = false;
            try
            {
                while (true)
                {
                    // SkillUsed 已确认出手。后来施加的眩晕不撤销这一击，由服务端取消事件中断。
                    if (IsActionAborted(skillEvent.Action, attacker.UnitId) ||
                        _cancelledActionTargets.Contains((skillEvent.Action, target.UnitId))) break;
                    if (!struck && PresentationTime >= impact)
                    {
                        struck = true;
                        attacker.ComboTarget = target;
                        attacker.ComboUntil = end + .82f;
                        PresentLatchedHits(attacker, skillEvent.Action, true);
                    }
                    if (PresentationTime >= end) break;
                    yield return null;
                }
            }
            finally
            {
                if (!struck || PresentationTime < end || IsActionAborted(skillEvent.Action, attacker.UnitId) ||
                    _cancelledActionTargets.Contains((skillEvent.Action, target.UnitId)))
                {
                    FinishCharacterAttack(attacker);
                    attacker.WeightOnWeapon = false;
                    attacker.SwingTarget = null;
                }
            }
        }

        private static float MeleeReach(UnitVisual unit, UnitVisual target) =>
            CharacterNormalizedHeight * (unit.BaseScale.y + target.BaseScale.y) * .26f;

        private const float StrikingDistanceFactor = 1.12f;
        private static float MeleeRunSpeed(UnitVisual unit) => CharacterNormalizedHeight * unit.BaseScale.y * 2.8f;

        private static bool InStrikingDistance(UnitVisual unit, UnitVisual target) =>
            Vector3.Distance(unit.Sphere.position, target.Sphere.position) <= MeleeReach(unit, target) * StrikingDistanceFactor;

        private UnitVisual NearestOpponent(UnitVisual unit)
        {
            UnitVisual nearest = null;
            float best = float.PositiveInfinity;
            foreach (var enemy in unit.IsDefender ? _attackers : _defenders)
            {
                if (enemy.DeathStarted || IsUnitDefeated(enemy.UnitId)) continue;
                float distance = (enemy.Sphere.position - unit.Sphere.position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = enemy;
            }
            return nearest;
        }

        private void UpdateMeleeMovement(float delta)
        {
            if (delta <= 0f || _battleIsFinished) return;
            // 先计算再提交，两侧在同一帧内按同一组位置接敌。
            foreach (var unit in _unitVisuals.Values)
            {
                var position = unit.Sphere.position;
                unit.NextMeleePosition = position;
                if (unit.DeathStarted || unit.IsStunned) unit.StrideWeight = 0f;
                if (unit.DeathStarted || IsUnitDefeated(unit.UnitId))
                {
                    unit.MoveVelocity = Vector3.zero;
                    continue;
                }
                var opponent = unit.MeleeTarget;
                if (opponent == null || opponent.DeathStarted || (IsUnitDefeated(opponent.UnitId) &&
                    !unit.LatchedHits.ContainsKey(opponent.DeferredDeathAction)))
                    unit.MeleeTarget = opponent = NearestOpponent(unit);
                if (opponent == null || unit.IsStunned)
                {
                    unit.StrideWeight = Mathf.MoveTowards(unit.StrideWeight, 0f, delta * 8f);
                    unit.MoveVelocity = Vector3.zero;
                    continue;
                }

                var toTarget = opponent.Sphere.position - position;
                float distance = toTarget.magnitude;
                float reach = MeleeReach(unit, opponent);
                float height = CharacterNormalizedHeight * unit.BaseScale.y;
                float speed = MeleeRunSpeed(unit);
                float braking = height * 16f;
                float remaining = Mathf.Max(0f, distance - reach);
                float speedAtDistance = Mathf.Sqrt(2f * braking * remaining);
                float advance = distance > reach * StrikingDistanceFactor ? Mathf.Min(speed, speedAtDistance) * delta : 0f;
                // 相向移动时各走一半剩余距离，低帧率下也能在武器距离停住。
                if (opponent.MeleeTarget == unit && !opponent.IsStunned && !IsUnitDefeated(opponent.UnitId))
                    remaining *= .5f;
                advance = Mathf.Min(advance, remaining);
                var step = toTarget.normalized * advance;
                // 正面接近时错开半个身位，让前后排模型的挥击都能看清。
                float lateral = Vector3.Dot(-toTarget, _battleCamera.transform.right);
                float sideGap = reach * .8f;
                if (advance > 0f && Mathf.Abs(lateral) < sideGap)
                {
                    float side = Mathf.Abs(lateral) > reach * .05f ? Mathf.Sign(lateral) : unit.IsDefender ? 1f : -1f;
                    step += _battleCamera.transform.right * (side * Mathf.Min(advance * .85f, sideGap - Mathf.Abs(lateral)));
                }
                foreach (var ally in unit.IsDefender ? _defenders : _attackers)
                {
                    if (ally == unit || ally.DeathStarted || IsUnitDefeated(ally.UnitId)) continue;
                    var away = position - ally.Sphere.position;
                    float gap = away.magnitude;
                    float clearance = CharacterNormalizedHeight * (ally.BaseScale.y + unit.BaseScale.y) * .26f;
                    // 队友挡在正前方时绕其侧面接近，不在同一条线上互相顶住。
                    if (advance > .001f && gap < clearance * 1.5f && Vector3.Dot(-away, toTarget.normalized) > 0f)
                    {
                        var side = Vector3.Cross(_battleCamera.transform.forward, toTarget.normalized);
                        float offset = Vector3.Dot(away, side);
                        float sign = Mathf.Abs(offset) > clearance * .05f ? Mathf.Sign(offset)
                            : (string.CompareOrdinal(unit.UnitId, ally.UnitId) < 0 ? -1f : 1f);
                        step += side * (sign * advance * Mathf.Clamp01(1f - Mathf.Abs(offset) / clearance));
                    }
                    // 站定交锋后保持落脚点，否则队友的持续排斥会带着追击者一起滑离场地。
                    if (advance <= 0f || gap >= clearance) continue;
                    var outward = gap > .001f ? away / gap :
                        _battleCamera.transform.right * (string.CompareOrdinal(unit.UnitId, ally.UnitId) < 0 ? -1f : 1f);
                    step += outward * Mathf.Min((clearance - gap) * .5f, speed * delta * .65f);
                }
                // 换目标时绕过挡路的旧对手，避免从它的模型中心穿过去。
                foreach (var other in unit.IsDefender ? _attackers : _defenders)
                {
                    if (other == opponent || other.DeathStarted || advance <= .001f) continue;
                    var offset = other.Sphere.position - position;
                    var heading = toTarget.normalized;
                    float ahead = Vector3.Dot(offset, heading);
                    if (ahead <= 0 || ahead >= Mathf.Min(distance, height * .9f)) continue;
                    var side = Vector3.Cross(_battleCamera.transform.forward, heading);
                    float lateralGap = Vector3.Dot(offset, side);
                    float clearance = MeleeReach(unit, other) * .8f;
                    if (Mathf.Abs(lateralGap) >= clearance) continue;
                    float turn = Mathf.Abs(lateralGap) < clearance * .05f
                        ? (unit.IsDefender ? 1f : -1f) : -Mathf.Sign(lateralGap);
                    step += side * (turn * advance * (1f - Mathf.Abs(lateralGap) / clearance));
                }
                if (_attackers.Count + _defenders.Count > 2 && distance < reach * 1.55f)
                    step = ClearCrowdedApproach(unit, opponent, position, reach, height, delta, step);
                var desiredVelocity = Vector3.ClampMagnitude(ProjectToArenaFloor(step) / delta, speed);
                bool slowing = Vector3.Dot(desiredVelocity - unit.MoveVelocity, unit.MoveVelocity) < 0f;
                unit.MoveVelocity = Vector3.MoveTowards(unit.MoveVelocity, desiredVelocity,
                    (slowing ? braking : height * 11f) * delta);
                step = unit.MoveVelocity * delta;
                // 惯性只影响走位，不可越过双方剩余的交锋距离。
                var closing = toTarget.normalized;
                float excess = Vector3.Dot(step, closing) - remaining;
                if (excess > 0f)
                {
                    step -= closing * excess;
                    unit.MoveVelocity = step / delta;
                }
                unit.NextMeleePosition += step;
                // 步幅取决于实际移动距离，停在攻击距离后双脚落定。
                AdvanceStride(unit, step.magnitude, height,
                    Mathf.Clamp01(step.magnitude / Mathf.Max(.001f, speed * delta * .5f)), delta);
            }
            foreach (var unit in _unitVisuals.Values)
                unit.Sphere.position = unit.NextMeleePosition;
        }

        private void EnqueueHitReaction(UnitVisual visual)
        {
            if (visual == null || visual.DeathStarted || IsUnitDefeated(visual.UnitId))
            {
                return;
            }
            // 连击直接改变当前受力，已有的表现协程从当前姿态接续。
            visual.RecoilRevision++;
            if (_reactionActive.Contains(visual.UnitId)) return;
            if (!_reactionQueues.TryGetValue(visual.UnitId, out var queue))
            {
                queue = new Queue<UnitVisual>();
                _reactionQueues.Add(visual.UnitId, queue);
            }
            if (queue.Count == 0) queue.Enqueue(visual);
            if (_reactionActive.Add(visual.UnitId))
            {
                StartTracked(PlayHitReactions(visual.UnitId));
            }
        }

        private IEnumerator PlayHitReactions(string unitId)
        {
            var queue = _reactionQueues[unitId];
            while (queue.Count > 0)
            {
                var visual = queue.Dequeue();
                yield return FlashHit(visual);
                ApplyUnitLifeVisual(visual);
            }
            _reactionActive.Remove(unitId);
        }

        private void TryApplyFinished()
        {
            if (_pendingFinished == null || _events.Count > 0 || _playRoutine != null ||
                _runningAnimations > 0 || _motionQueue.ActiveOwnerCount > 0)
            {
                return;
            }
            var finished = _pendingFinished;
            _pendingFinished = null;
            ApplyFinished(finished);
        }

        private IEnumerator HoldVisualAtHome(UnitVisual visual, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                KeepVisualAtHome(visual);
                elapsed += PresentationDelta;
                yield return null;
            }
            KeepVisualAtHome(visual);
        }

        private void KeepVisualAtHome(UnitVisual visual)
        {
            if (visual?.Sphere == null || visual.Body == null)
            {
                return;
            }
            visual.Sphere.position = visual.Home;
            visual.Body.localPosition = visual.BodyBaseLocalPosition;
            visual.Body.localRotation = visual.BodyBaseLocalRotation;
            bool alive = !_unitHp.TryGetValue(visual.UnitId, out var hp) || hp > 0;
            visual.Body.localScale = visual.BodyBaseLocalScale * (alive ? 1f : 0.72f);
        }

        private IEnumerator AnimateCastCharge(UnitVisual attacker, float duration, ulong action)
        {
            var root = new GameObject($"CastCharge-{attacker.UnitId}");
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            var sigil = CreateFxRenderer(root.transform, "CastingSigil", 0, 0, 0.24f, 75);
            if (sigil == null)
            {
                yield return HoldVisualAtHome(attacker, duration);
                DestroyTransientEffect(root);
                yield break;
            }

            float elapsed = 0f;
            duration = Mathf.Max(0.08f, duration);
            while (elapsed < duration)
            {
                KeepVisualAtHome(attacker);
                if (IsActionAborted(action, attacker.UnitId))
                {
                    DestroyTransientEffect(root);
                    yield break;
                }
                elapsed += PresentationDelta;
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = 0.96f + Mathf.Sin(t * Mathf.PI * 5f) * 0.04f;
                sigil.transform.position = attacker.Home + new Vector3(0f, 0.04f, -0.65f);
                sigil.transform.localScale = Vector3.one * Mathf.Lerp(0.22f, 0.48f, Mathf.SmoothStep(0f, 1f, t)) * pulse;
                sigil.transform.Rotate(0f, 0f, -82f * PresentationDelta);
                Color sealTint = attacker.IsDefender
                    ? new Color(1f, 0.30f, 0.52f, 1f)
                    : new Color(0.56f, 0.88f, 1f, 1f);
                sealTint.a = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 4f));
                sigil.color = sealTint;
                yield return null;
            }
            DestroyTransientEffect(root);
        }

        private IEnumerator AnimateBlueBeam(UnitVisual attacker, UnitVisual target,
            float travelDuration, float fadeDuration, ulong action, bool stunSkill = false,
            bool basicAttack = false, bool areaAttack = false)
        {
            var effectRoot = new GameObject($"SkillFx-{attacker.UnitId}-{target.UnitId}");
            effectRoot.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(effectRoot);

            // 普攻金色剑痕，技能青蓝灵流，敌方赤色，控制技保留金色符印。
            Color trailTint = stunSkill ? new Color(1f, .77f, .28f) : attacker.IsDefender
                ? new Color(1f, .35f, .23f) : basicAttack
                    ? new Color(1f, .78f, .38f) : new Color(.20f, .95f, 1f);
            float scale = areaAttack ? 1.1f : basicAttack ? .50f : .9f;
            Color secondaryTint = new Color(trailTint.r, trailTint.g, trailTint.b, .65f);
            var glow = CreateBeamLine(effectRoot.transform, "AuraTrail", .23f * scale,
                new Color(trailTint.r, trailTint.g, trailTint.b, .75f));
            var core = CreateBeamLine(effectRoot.transform, "CoreTrail", .085f * scale,
                Color.Lerp(trailTint, Color.white, .65f));
            var projectile = stunSkill
                ? CreateControlFx(effectRoot.transform, "StunProjectileCore", false, .42f, 85)
                : CreateFxRenderer(effectRoot.transform, "ProjectileCore", 1, 0, 0.42f, 85);
            var swordWave = basicAttack
                ? CreateBattleArt(effectRoot.transform, "SwordWave", "BattleVfx/BasicSlash", 201, 1.1f, 112)
                : CreateFxRenderer(effectRoot.transform, "SwordWave", 1, 1, .72f, 88);
            if (swordWave != null) swordWave.color = Color.clear;
            var echoLeft = basicAttack ? null : CreateBeamLine(effectRoot.transform, "EchoLeft", .045f * scale, new Color(trailTint.r, trailTint.g, trailTint.b, .75f));
            var echoRight = basicAttack ? null : CreateBeamLine(effectRoot.transform, "EchoRight", .045f * scale, secondaryTint);

            int curveSeed = unchecked((attacker.UnitId?.GetHashCode() ?? 0) * 397 ^
                                      (target.UnitId?.GetHashCode() ?? 0) ^
                                      Time.frameCount ^ System.Environment.TickCount);
            var curveRandom = new System.Random(curveSeed);
            float curveSide = curveRandom.NextDouble() < 0.5 ? -1f : 1f;
            float firstBend = curveSide * Mathf.Lerp(0.12f, 0.22f,
                (float)curveRandom.NextDouble());
            float secondBend = -curveSide * Mathf.Lerp(0.08f, 0.18f,
                (float)curveRandom.NextDouble());

            travelDuration = Mathf.Max(0.001f, travelDuration);
            float launchedAt = PresentationTime;
            float elapsed = 0f;
            while (PresentationTime < launchedAt + travelDuration)
            {
                // 目标可能恰被这次命中击杀，不能据此吞掉本次命中特效；失效目标以取消事件为准。
                if (IsActionAborted(action, attacker.UnitId) ||
                    _cancelledActionTargets.Contains((action, target.UnitId)))
                {
                    DestroyTransientEffect(effectRoot);
                    yield break;
                }

                elapsed = PresentationTime - launchedAt;
                float t = Mathf.Clamp01(elapsed / travelDuration);
                float eased = t * t * (3f - 2f * t);
                Vector3 origin = GetBeamOrigin(attacker, target);
                Vector3 destination = GetBeamTarget(target);
                SetBeamCurvePositions(glow, core, origin, destination, eased, firstBend, secondBend);
                SetSingleTrail(echoLeft, origin, destination, eased, firstBend + 0.08f, secondBend - 0.06f);
                SetSingleTrail(echoRight, origin, destination, Mathf.Max(0f, eased - 0.06f), firstBend - 0.07f, secondBend + 0.08f);
                ScrollTrailTexture(glow, core, echoLeft, echoRight);
                if (projectile != null)
                {
                    projectile.transform.position = core.GetPosition(core.positionCount - 1);
                    projectile.transform.Rotate(0f, 0f, 420f * PresentationDelta);
                    float shellScale = (basicAttack ? .40f : .56f) * scale + Mathf.Sin(PresentationTime * 12f) * 0.025f;
                    projectile.transform.localScale = Vector3.one * shellScale;
                }
                if (swordWave != null)
                {
                    Vector3 tip = core.GetPosition(core.positionCount - 1);
                    Vector3 previous = core.GetPosition(Mathf.Max(0, core.positionCount - 2));
                    Vector3 direction = tip - previous;
                    swordWave.transform.position = tip;
                    swordWave.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 20f);
                    swordWave.transform.localScale = new Vector3(1.7f, 1.2f, 1f) * scale * (0.9f + Mathf.Sin(t * Mathf.PI) * 0.14f);
                    swordWave.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t * 4f));
                }
                yield return null;
            }

            // 到达后只淡出尾迹；真正的命中闪光由 Damage 事件同帧触发。
            elapsed = 0f;
            // 尾迹可以在伤害结算后短暂保留，不阻塞下一次动作。
            fadeDuration = Mathf.Clamp(fadeDuration + .10f, .12f, .24f);
            while (elapsed < fadeDuration)
            {
                elapsed += PresentationDelta;
                float t = Mathf.Clamp01(elapsed / fadeDuration);
                Vector3 origin = GetBeamOrigin(attacker, target);
                Vector3 destination = GetBeamTarget(target);
                SetBeamCurvePositions(glow, core, origin, destination, 1f, firstBend, secondBend);
                if (projectile != null) projectile.transform.position = destination;
                if (swordWave != null) swordWave.transform.position = destination;
                SetBeamAlpha(glow, 0.75f * (1f - t));
                SetBeamAlpha(core, 1f - t);
                SetBeamAlpha(echoLeft, 0.38f * (1f - t));
                SetBeamAlpha(echoRight, secondaryTint.a * (1f - t));
                ScrollTrailTexture(glow, core, echoLeft, echoRight);
                if (projectile != null) projectile.color = new Color(1f, 1f, 1f, 1f - t);
                if (swordWave != null) swordWave.color = new Color(1f, 1f, 1f, 1f - t);
                yield return null;
            }

            DestroyTransientEffect(effectRoot);
        }

        private SpriteRenderer CreateFxRenderer(Transform parent, string name, int column, int rowFromTop,
            float initialScale, int sortingOrder)
        {
            string inkId = column == 0 ? "fx-ring" : column == 1 ? "fx-slash" : "fx-impact";
            var inkSprite = GetInkFxSprite(inkId, 100 + column);
            if (inkSprite != null)
            {
                var ink = new GameObject(name).AddComponent<SpriteRenderer>();
                ink.transform.SetParent(parent, false);
                ink.transform.localScale = Vector3.one * initialScale;
                ink.sprite = inkSprite;
                ink.sortingOrder = sortingOrder;
                return ink;
            }
            if (_skillFxAtlas == null)
            {
                _skillFxAtlas = Resources.Load<Texture2D>("UI/Battle/Battle_Skill_Fx");
                if (_skillFxAtlas == null)
                {
                    Debug.LogError("[BattleView] 技能特效图集加载失败: Resources/UI/Battle/Battle_Skill_Fx");
                    return null;
                }
            }
            int key = rowFromTop * 3 + column;
            if (!_skillFxSprites.TryGetValue(key, out var sprite) || sprite == null)
            {
                float cellWidth = _skillFxAtlas.width / 3f;
                float cellHeight = _skillFxAtlas.height / 2f;
                float y = rowFromTop == 0 ? cellHeight : 0f;
                sprite = Sprite.Create(_skillFxAtlas,
                    new Rect(column * cellWidth, y, cellWidth, cellHeight),
                    new Vector2(0.5f, 0.5f), cellHeight);
                sprite.name = $"BattleSkillFx-{column}-{rowFromTop}";
                _skillFxSprites[key] = sprite;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * initialScale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private void AnimateImpactSprite(SpriteRenderer renderer, float t,
            float startScale, float endScale, float alpha)
        {
            if (renderer == null) return;
            float scale = Mathf.Lerp(startScale, endScale, Mathf.SmoothStep(0f, 1f, t));
            renderer.transform.localScale = Vector3.one * scale;
            renderer.transform.Rotate(0f, 0f, 150f * PresentationDelta);
            renderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        }
        private static Vector3 GetBeamOrigin(UnitVisual attacker, UnitVisual target)
        {
            Vector3 targetPoint = GetBeamTarget(target);
            if (attacker?.Renderer == null)
            {
                var fallback = attacker?.Sphere != null ? attacker.Sphere.position : Vector3.zero;
                fallback.z = -2f;
                return fallback;
            }

            var bounds = attacker.Renderer.bounds;
            Vector3 direction = (targetPoint - bounds.center).normalized;
            var origin = bounds.center + Vector3.up * (bounds.extents.y * 0.22f) +
                         direction * (bounds.extents.x * 0.65f);
            origin.z = -2f;
            return origin;
        }

        private static Vector3 GetBeamTarget(UnitVisual target)
        {
            Vector3 destination;
            if (target?.Renderer != null)
            {
                destination = target.Renderer.bounds.center;
            }
            else
            {
                destination = target?.Sphere != null ? target.Sphere.position : Vector3.zero;
            }
            destination.z = -2f;
            return destination;
        }

        private LineRenderer CreateBeamLine(Transform parent, string name, float width, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = width;
            line.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.04f),
                new Keyframe(0.12f, 0.42f),
                new Keyframe(0.38f, 1f),
                new Keyframe(0.78f, 0.58f),
                new Keyframe(1f, 0.08f));
            line.numCapVertices = 12;
            line.numCornerVertices = 10;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Tile;
            line.textureScale = new Vector2(2.8f, 1f);
            line.sortingOrder = name.Contains("Core") ? 64 : 56;
            line.sharedMaterial = GetOrCreateBeamMaterial();

            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(color, Color.white, 0.2f), 0f),
                    new GradientColorKey(color, 0.42f),
                    new GradientColorKey(Color.Lerp(color, Color.white, 0.72f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(color.a * 0.72f, 0.14f),
                    new GradientAlphaKey(color.a, 0.7f),
                    new GradientAlphaKey(color.a * 0.18f, 1f),
                });
            line.colorGradient = gradient;
            return line;
        }

        private Material GetOrCreateBeamMaterial()
        {
            if (_beamMaterial != null) return _beamMaterial;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit") ??
                         Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            _beamMaterial = new Material(shader) { name = "BattleEnergyRibbon", renderQueue = 3100 };
            _beamMaterial.mainTexture = GetOrCreateBeamTrailTexture();
            SetMaterialColor(_beamMaterial, Color.white);
            return _beamMaterial;
        }

        private Texture2D GetOrCreateBeamTrailTexture()
        {
            if (_beamTrailTexture != null) return _beamTrailTexture;
            const int width = 128;
            const int height = 16;
            _beamTrailTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "RuntimeEnergyRibbon",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float vertical = 1f - Mathf.Abs((y + 0.5f) / height * 2f - 1f);
                vertical = Mathf.Pow(Mathf.Clamp01(vertical), 1.7f);
                for (int x = 0; x < width; x++)
                {
                    float along = (x + 0.5f) / width;
                    float bands = 0.58f + 0.24f * Mathf.Sin(along * Mathf.PI * 12f) +
                                  0.18f * Mathf.Sin(along * Mathf.PI * 29f + y * 0.7f);
                    float spark = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(along * Mathf.PI * 7f)), 10f) * 0.5f;
                    float alpha = Mathf.Clamp01(vertical * (bands + spark));
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            _beamTrailTexture.SetPixels(pixels);
            _beamTrailTexture.Apply(false, true);
            return _beamTrailTexture;
        }

        private void ScrollTrailTexture(params LineRenderer[] lines)
        {
            float offset = -PresentationTime * 2.6f;
            foreach (var line in lines)
            {
                if (line != null && line.sharedMaterial != null)
                {
                    line.sharedMaterial.mainTextureOffset = new Vector2(offset, 0f);
                }
            }
        }

        private static void SetMaterialColor(Material material, Color color)
        {
            if (material == null)
            {
                return;
            }
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
        }

        private void SetBeamCurvePositions(LineRenderer glow, LineRenderer core,
            Vector3 origin, Vector3 destination, float progress, float firstBend, float secondBend)
        {
            SetMovingRibbon(glow, origin, destination, progress, firstBend, secondBend, 0.34f, 0f);
            SetMovingRibbon(core, origin, destination, progress, firstBend, secondBend, 0.27f, 0f);
        }

        private void SetSingleTrail(LineRenderer line, Vector3 origin, Vector3 destination,
            float progress, float firstBend, float secondBend)
        {
            SetMovingRibbon(line, origin, destination, progress, firstBend, secondBend, 0.24f, 0.014f);
        }

        private void SetMovingRibbon(LineRenderer line, Vector3 origin, Vector3 destination,
            float progress, float firstBend, float secondBend, float tailRatio, float shimmerStrength)
        {
            if (line == null) return;
            progress = Mathf.Clamp01(progress);
            float startProgress = Mathf.Max(0f, progress - tailRatio);
            float visibleSpan = Mathf.Max(0.01f, progress - startProgress);
            int segments = Mathf.Clamp(Mathf.CeilToInt(visibleSpan * 54f), 3, 22);
            line.positionCount = segments + 1;

            Vector3 delta = destination - origin;
            float distance = delta.magnitude;
            Vector3 side = distance > Mathf.Epsilon
                ? new Vector3(-delta.y, delta.x, 0f).normalized
                : Vector3.up;
            Vector3 control1 = origin + delta * 0.34f + side * (distance * firstBend);
            Vector3 control2 = origin + delta * 0.7f + side * (distance * secondBend);

            for (int i = 0; i <= segments; i++)
            {
                float local = (float)i / segments;
                float t = Mathf.Lerp(startProgress, progress, local);
                float one = 1f - t;
                Vector3 point = one * one * one * origin +
                                3f * one * one * t * control1 +
                                3f * one * t * t * control2 +
                                t * t * t * destination;
                if (shimmerStrength > 0f)
                {
                    float envelope = Mathf.Sin(local * Mathf.PI);
                    float shimmer = Mathf.Sin((t * 13f - PresentationTime * 7f) * Mathf.PI) *
                                    distance * shimmerStrength * envelope;
                    point += side * shimmer;
                }
                line.SetPosition(i, point);
            }
        }
        private static void SetBeamAlpha(LineRenderer line, float alpha)
        {
            if (line == null) return;
            var start = line.startColor;
            var end = line.endColor;
            start.a = alpha;
            end.a = alpha;
            line.startColor = start;
            line.endColor = end;
        }

        private void DestroyTransientEffect(GameObject effect)
        {
            if (effect == null)
            {
                return;
            }
            _transientEffects.Remove(effect);
            if (_pooledTransientEffects.TryGetValue(effect, out var pooled))
            {
                ReturnTransientEffect(pooled, pooled.Lease);
                return;
            }
            // 光带通过顶点颜色区分技能，共享材质由 BattleView 销毁时统一释放。
            Destroy(effect);
        }

        private void ClearTransientEffects()
        {
            ClearHeroDamageOverlay();
            foreach (var effect in new List<GameObject>(_transientEffects))
            {
                DestroyTransientEffect(effect);
            }
            _transientEffects.Clear();
        }

        private IEnumerator FlashHit(UnitVisual visual)
        {
            if (visual == null || visual.Body == null || visual.ReactionRoot == null || visual.DeathStarted)
            {
                yield break;
            }

            Transform root = visual.ReactionRoot;
            try
            {
                while (!visual.DeathStarted)
                {
                    uint revision = visual.RecoilRevision;
                    bool heavy = visual.HeavyRecoil;
                    Vector2 away = visual.RecoilDirection.sqrMagnitude > .01f ? visual.RecoilDirection.normalized :
                        (visual.IsDefender ? Vector2.up : Vector2.down);
                    float weight = visual.AttackPlaying ? .43f : 1f;
                    float rise = heavy ? .034f : .025f;
                    float hold = heavy ? .036f : .017f;
                    float release = heavy ? .137f : .10f;
                    float headDelay = heavy ? .028f : .017f;
                    Vector3 peak = ((Vector3)away * (heavy ? .068f : .032f)
                        + Vector3.down * (heavy ? .016f : .008f)) * weight;
                    Vector3 lean = new Vector3(away.y * 4.8f, 0f, -away.x * 6f) * (heavy ? 1f : .65f) * weight;
                    float crossCut = visual.RecoilCut * (1f - Mathf.Abs(away.x));
                    Vector3 torso = new Vector3(away.y * 22f, away.x * 16f + crossCut * 18f, -away.x * 25f - crossCut * 6f) *
                        (heavy ? 1.12f : .73f) * weight;
                    Vector3 origin = root.localPosition;
                    Quaternion rotation = root.localRotation;
                    Vector3 chestOrigin = visual.RecoilTorsoAngles, headOrigin = visual.RecoilHeadAngles;
                    float start = PresentationTime;
                    bool tinted = true;
                    SetUnitColor(visual, Color.Lerp(visual.BaseColor, Q.Cinnabar, heavy ? .35f : .22f));
                    while (revision == visual.RecoilRevision && !visual.DeathStarted)
                    {
                        float elapsed = PresentationTime - start;
                        if (elapsed >= rise + hold + release + headDelay) yield break;
                        float body = RecoilEnvelope(elapsed, rise, hold, release);
                        float head = RecoilEnvelope(elapsed - headDelay, rise, hold, release);
                        float carry = 1f - Mathf.SmoothStep(0f, 1f, elapsed / rise);
                        root.localPosition = origin * carry + peak * Mathf.Max(0f, body);
                        root.localRotation = Quaternion.Slerp(Quaternion.identity, rotation, carry) * Quaternion.Euler(lean * body);
                        // 胸口先吃力，头颈有惯性；脚下只让一小步，避免整个模型平移。
                        visual.RecoilTorsoAngles = chestOrigin * carry + torso * body;
                        visual.RecoilHeadAngles = headOrigin * carry + torso * (.76f * head - .50f * body);
                        if (tinted && elapsed >= rise + hold)
                        {
                            tinted = false;
                            SetUnitColor(visual, visual.BaseColor);
                        }
                        yield return null;
                    }
                }
            }
            finally
            {
                visual.RecoilTorsoAngles = visual.RecoilHeadAngles = Vector3.zero;
                ClearAppliedHitPose(visual);
                if (visual.ReactionRoot != null)
                {
                    visual.ReactionRoot.localPosition = Vector3.zero;
                    visual.ReactionRoot.localRotation = Quaternion.identity;
                }
                if (!visual.DeathStarted) SetUnitColor(visual, visual.BaseColor);
            }
        }

        private static float RecoilEnvelope(float elapsed, float rise, float hold, float release)
        {
            if (elapsed <= 0f) return 0f;
            if (elapsed < rise)
            {
                float remaining = 1f - elapsed / rise;
                return 1f - remaining * remaining;
            }
            float t = (elapsed - rise - hold) / release;
            if (t <= 0f) return 1f;
            if (t < .76f) return Mathf.Lerp(1f, -.085f, Mathf.SmoothStep(0f, 1f, t / .76f));
            return Mathf.Lerp(-.085f, 0f, Mathf.SmoothStep(0f, 1f, (t - .76f) / .24f));
        }

        private IEnumerator AnimateFloatingNumber(UnitVisual visual, long amount, bool healing, bool critical = false, bool periodic = false)
        {
            if (!CanShowTransientFeedback || visual?.Sphere == null || amount <= 0) yield break;
            var effect = RentTransientEffect(critical ? TransientPoolKind.CriticalNumber : TransientPoolKind.Number,
                healing ? "HealingNumber" : "DamageNumber");
            if (effect == null) yield break;
            uint lease = effect.Lease;
            try
            {
                var label = effect.Number;
                string value = amount >= 1000000000000L ? $"{amount / 1000000000000m:0.#}万亿" :
                    amount >= 100000000 ? $"{amount / 100000000m:0.#}亿" :
                    amount >= 10000 ? $"{amount / 10000m:0.#}万" : amount.ToString();
                label.text = healing ? "+" + value : critical ? "<size=78%>暴击</size> -" + value : "-" + value;
                label.fontSize = critical ? 28f : periodic ? 20f : 24f;
                label.color = healing ? new Color32(153, 231, 193, 255) :
                    critical ? new Color32(255, 215, 126, 255) : new Color32(255, 167, 135, 255);
                var rows = visual.NumberRows;
                int row = rows[0] == null ? 0 : rows[1] == null ? 1 : 1 - visual.LatestNumberRow;
                if (rows[row] != null) ReturnTransientEffect(rows[row], rows[row].Lease);
                rows[row] = effect;
                visual.LatestNumberRow = row;
                effect.NumberOwner = visual;
                effect.NumberRow = row;
                PositionDamageNumber(effect);
                float duration = critical ? .58f : .48f;
                float startedAt = PresentationTime;
                while (PresentationTime - startedAt < duration && CanShowTransientFeedback && HasTransientLease(effect, lease))
                {
                    float t = Mathf.Clamp01((PresentationTime - startedAt) / duration);
                    var color = label.color;
                    color.a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, 1f, t));
                    label.color = color;
                    yield return null;
                }
            }
            finally { ReturnTransientEffect(effect, lease); }
        }

        private const float NumberRowHeight = 31f;

        private void PositionDamageNumber(PooledTransient effect)
        {
            var unit = effect.NumberOwner;
            if (_battleCamera == null || unit?.Sphere == null || _referenceDesign == null) return;
            var screen = _battleCamera.WorldToScreenPoint(unit.Sphere.position);
            float pixelsPerUnit = Mathf.Abs(_referenceDesign.lossyScale.y);
            if (_referenceUnitHuds.TryGetValue(unit.UnitId, out var hud) && hud.Root != null)
            {
                var offset = new Vector3(UnitHudWidth * .5f, hud.StatusHeight +
                    (effect.NumberRow + .5f) * NumberRowHeight, 0f);
                var point = RectTransformUtility.WorldToScreenPoint(null, hud.Root.TransformPoint(offset));
                screen.x = point.x;
                screen.y = point.y;
            }
            screen.z = _battleCamera.nearClipPlane + .5f;
            var root = effect.Root.transform;
            root.SetPositionAndRotation(_battleCamera.ScreenToWorldPoint(screen), _battleCamera.transform.rotation);
            float worldPerPixel = 2f * _battleCamera.orthographicSize / Mathf.Max(1, _battleCamera.pixelHeight);
            root.localScale = Vector3.one * (8f * pixelsPerUnit * worldPerPixel);
        }

        private IEnumerator AnimateCombatPulse(UnitVisual visual, Color tint, string caption)
        {
            if (!CanShowTransientFeedback || visual?.Sphere == null)
            {
                yield break;
            }

            var effect = new GameObject("CombatFeedback");
            effect.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(effect);
            var ring = caption == "眩晕"
                ? CreateControlFx(effect.transform, "StunImpactRing", true, .1f, 94)
                : CreateFxRenderer(effect.transform, "FeedbackRing", 0, 1, 0.1f, 94);
            TextMeshPro label = null;
            if (!string.IsNullOrEmpty(caption))
            {
                var captionObject = new GameObject("FeedbackCaption");
                captionObject.transform.SetParent(effect.transform, false);
                label = captionObject.AddComponent<TextMeshPro>();
            }
            if (label != null)
            {
                label.text = caption;
                label.alignment = TextAlignmentOptions.Center;
                label.fontSize = 1.45f;
                label.fontStyle = FontStyles.Bold;
                label.color = tint;
                label.outlineColor = new Color(0.015f, 0.055f, 0.075f, 0.9f);
                label.outlineWidth = 0.18f;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Overflow;
                if (_uiFont != null) label.font = _uiFont;
                label.sortingOrder = 122;
            }

            const float duration = 0.34f;
            float startedAt = PresentationTime;
            while (PresentationTime - startedAt < duration && CanShowTransientFeedback)
            {
                float t = Mathf.Clamp01((PresentationTime - startedAt) / duration);
                Vector3 target = GetBeamTarget(visual);
                target.z = -0.62f;
                effect.transform.position = target;
                if (ring != null)
                {
                    ring.transform.localPosition = Vector3.zero;
                    AnimateImpactSprite(ring, t, 0.1f, 0.46f, 0.72f * (1f - t));
                    ring.color = new Color(tint.r, tint.g, tint.b, 0.72f * (1f - t));
                }
                if (label != null)
                {
                    label.transform.localPosition = Vector3.up * (0.32f + t * 0.34f);
                    var color = tint;
                    color.a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1f, t));
                    label.color = color;
                    label.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(t * 4f));
                }
                yield return null;
            }
            DestroyTransientEffect(effect);
        }


        private void UpdateHealth(string unitId, long hp, long knownMax)
        {
            if (string.IsNullOrEmpty(unitId))
            {
                return;
            }

            var visual = EnsureUnitVisual(unitId);
            _unitHp[unitId] = System.Math.Max(0L, hp);
            long previousMax = _unitMaxHp.TryGetValue(unitId, out var value) ? value : 0;
            _unitMaxHp[unitId] = System.Math.Max(previousMax, System.Math.Max(hp, knownMax));
            UpdateHealthBar(visual);
            // 致死时当帧停攻，不等受击协程收尾；正血快照也须同步修复旧的死亡显示状态。
            if (hp > 0) visual.DeferredDeathAction = 0;
            if ((hp <= 0 && visual.DeferredDeathAction == 0) || visual.DeathStarted) ApplyUnitLifeVisual(visual);
        }

        private void CreateHealthBar(UnitVisual visual)
        {
            if (visual?.Sphere == null)
            {
                return;
            }

            var root = new GameObject("HealthBar").transform;
            root.SetParent(visual.Sphere, false);
            float verticalOffset = visual.IsDefender
                ? DefenderHealthBarVerticalOffset
                : AttackerHealthBarVerticalOffset;
            root.localPosition = new Vector3(0f, verticalOffset, -0.55f);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;

            Color frameColor = visual.IsDefender
                ? new Color(0.48f, 0.075f, 0.045f, 1f)
                : new Color(0.035f, 0.34f, 0.23f, 1f);
            CreateHealthBarLayer(
                root, "Frame", new Vector2(HealthBarWidth + 0.075f, HealthBarHeight + 0.055f),
                Vector3.zero, frameColor, 29);
            CreateHealthBarLayer(
                root, "Track", new Vector2(HealthBarWidth + 0.025f, HealthBarHeight + 0.018f),
                new Vector3(0f, 0f, -0.01f), new Color(0.035f, 0.045f, 0.055f, 0.98f), 30);

            // 拖尾层夹在 Track 与 Fill 之间：Fill 盖住它左半段，露出来的右半段
            // 就是刚刚掉掉的那截血。排序靠后(数字大)的盖在上面。
            var ghostRenderer = CreateHealthBarLayer(
                root, "Ghost", new Vector2(HealthBarWidth, HealthBarHeight),
                new Vector3(0f, 0f, -0.015f), new Color(1f, 0.93f, 0.86f, 0.55f), 31);
            var fillRenderer = CreateHealthBarLayer(
                root, "Fill", new Vector2(HealthBarWidth, HealthBarHeight),
                new Vector3(0f, 0f, -0.02f), Color.white, 32);
            var highlightRenderer = CreateHealthBarLayer(
                root, "Highlight", new Vector2(HealthBarWidth, HealthBarHeight * 0.28f),
                new Vector3(0f, HealthBarHeight * 0.23f, -0.03f),
                new Color(1f, 1f, 1f, 0.34f), 33);

            visual.HealthBarRoot = root;
            visual.HealthBarFill = fillRenderer.transform;
            visual.HealthBarFillRenderer = fillRenderer;
            visual.HealthBarGhost = ghostRenderer.transform;
            visual.HealthBarGhostRenderer = ghostRenderer;
            visual.HealthBarHighlight = highlightRenderer.transform;
            visual.HealthBarHighlightRenderer = highlightRenderer;
            UpdateHealthBar(visual);
            // 首次出场直接就位，不要从空血条涨上来。
            visual.HealthBarFillRatio = visual.HealthBarTargetRatio;
            visual.HealthBarGhostRatio = visual.HealthBarTargetRatio;
            ApplyHealthBarWidths(visual);
        }

        // 生成一条圆角胶囊贴图：左右两端是抗锯齿圆帽，中段可横向拉伸。
        // 九宫格只切左右两边、上下不切，所以拉伸时圆帽始终是正圆而不会被压扁。
        private Sprite GetRoundedBarSprite(float worldHeight)
        {
            int key = Mathf.Max(1, Mathf.RoundToInt(worldHeight * 1000f));
            if (_roundedBarSprites.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            const int radius = 16;
            const int height = radius * 2;
            const int width = height * 2;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = $"BattleHealthBarRounded-{key}",
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float dy = Mathf.Abs(y + 0.5f - height * 0.5f);
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f;
                    // 到胶囊中轴线（y=height/2 上的一段线段）的距离，超出半径即在形外。
                    float dx = Mathf.Max(radius - px, px - (width - radius), 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                    pixels[y * width + x] = new Color32(255, 255, 255,
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, false);

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),
                height / Mathf.Max(0.0001f, worldHeight),
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, 0f, radius, 0f));
            sprite.name = texture.name;
            _roundedBarSprites[key] = sprite;
            return sprite;
        }

        private SpriteRenderer CreateHealthBarLayer(
            Transform parent,
            string layerName,
            Vector2 size,
            Vector3 localPosition,
            Color color,
            int sortingOrder)
        {
            var layer = new GameObject(layerName);
            layer.transform.SetParent(parent, false);
            layer.transform.localPosition = localPosition;
            layer.transform.localScale = Vector3.one;
            var renderer = layer.AddComponent<SpriteRenderer>();
            // 九宫格拉伸：宽度变化由 renderer.size 驱动，不再靠 transform 缩放，
            // 否则圆帽会跟着横向压扁。
            renderer.sprite = GetRoundedBarSprite(size.y);
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = size;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private void UpdateHealthBar(UnitVisual visual)
        {
            if (visual?.HealthBarFill == null)
            {
                return;
            }

            float ratio = 1f;
            if (_unitHp.TryGetValue(visual.UnitId, out var hp) &&
                _unitMaxHp.TryGetValue(visual.UnitId, out var maxHp) && maxHp > 0)
            {
                ratio = Mathf.Clamp01((float)((double)hp / maxHp));
            }

            // 掉血才动拖尾：让它停在掉血前的位置，并重新开始停留计时。
            // 之后宽度由 AnimateHealthBars 每帧推进，这里只更新目标值。
            if (ratio < visual.HealthBarTargetRatio - 0.0001f)
            {
                visual.HealthBarGhostRatio = Mathf.Max(
                    visual.HealthBarGhostRatio, visual.HealthBarTargetRatio);
                visual.HealthBarDrainHold = HealthBarDrainHoldSeconds;
            }
            visual.HealthBarTargetRatio = ratio;

            Color lowHealthColor = new Color(0.95f, 0.10f, 0.045f, 1f);
            Color fullHealthColor = visual.IsDefender
                ? new Color(0.96f, 0.22f, 0.10f, 1f)
                : new Color(0.10f, 0.90f, 0.38f, 1f);
            float colorProgress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ratio / 0.6f));
            Color fillColor = Color.Lerp(lowHealthColor, fullHealthColor, colorProgress);
            if (visual.HealthBarFillRenderer != null)
            {
                visual.HealthBarFillRenderer.color = fillColor;
            }
            if (visual.HealthBarHighlightRenderer != null)
            {
                visual.HealthBarHighlightRenderer.color = Color.Lerp(
                    fillColor, Color.white, 0.42f) * new Color(1f, 1f, 1f, 0.52f);
            }
            ApplyHealthBarWidths(visual);
        }

        // 每帧推进血条动画：填充快速滚向当前血量，拖尾停留一会儿再慢慢退掉，
        // 两者的差值就是那截正在流失的白色拖尾。
        private void AnimateHealthBars()
        {
            float delta = PresentationDelta;
            if (delta <= 0f)
            {
                return;
            }
            foreach (var visual in _unitVisuals.Values)
            {
                if (visual?.HealthBarRoot == null)
                {
                    continue;
                }
                visual.HealthBarFillRatio = Mathf.MoveTowards(
                    visual.HealthBarFillRatio, visual.HealthBarTargetRatio,
                    delta * HealthBarFillSpeed);
                if (visual.HealthBarGhostRatio > visual.HealthBarFillRatio)
                {
                    visual.HealthBarDrainHold -= delta;
                    if (visual.HealthBarDrainHold <= 0f)
                    {
                        // 拖尾只会退到当前血量为止，并且永远不低于填充条。
                        visual.HealthBarGhostRatio = Mathf.Max(
                            visual.HealthBarFillRatio,
                            Mathf.MoveTowards(visual.HealthBarGhostRatio,
                                visual.HealthBarTargetRatio, delta * HealthBarDrainSpeed));
                    }
                }
                else
                {
                    // 回血：拖尾直接跟上，不留反向空隙。
                    visual.HealthBarGhostRatio = visual.HealthBarFillRatio;
                    visual.HealthBarDrainHold = HealthBarDrainHoldSeconds;
                }
                ApplyHealthBarWidths(visual);
            }
        }

        // 按当前动画比例摆放 Fill / Ghost / Highlight。三者都是左锚定的:
        // 宽度收缩时左边缘保持不动，看起来就是血从右侧退去。
        private static void ApplyHealthBarWidths(UnitVisual visual)
        {
            if (visual?.HealthBarFillRenderer == null)
            {
                return;
            }
            SetHealthBarLayerRatio(visual.HealthBarFill, visual.HealthBarFillRenderer,
                visual.HealthBarFillRatio, HealthBarHeight);
            if (visual.HealthBarGhostRenderer != null)
            {
                SetHealthBarLayerRatio(visual.HealthBarGhost, visual.HealthBarGhostRenderer,
                    visual.HealthBarGhostRatio, HealthBarHeight);
            }
            if (visual.HealthBarHighlightRenderer != null)
            {
                SetHealthBarLayerRatio(visual.HealthBarHighlight,
                    visual.HealthBarHighlightRenderer,
                    visual.HealthBarFillRatio, HealthBarHeight * 0.28f);
            }
        }

        private static void SetHealthBarLayerRatio(Transform layer, SpriteRenderer renderer,
            float ratio, float height)
        {
            if (layer == null || renderer == null)
            {
                return;
            }
            float width = HealthBarWidth * Mathf.Clamp01(ratio);
            renderer.size = new Vector2(width, height);
            var position = layer.localPosition;
            layer.localPosition = new Vector3(
                (width - HealthBarWidth) * 0.5f, position.y, position.z);
        }
        private void ApplyUnitLifeVisual(UnitVisual visual)
        {
            if (visual == null || visual.Sphere == null)
            {
                return;
            }

            bool alive = !_unitHp.TryGetValue(visual.UnitId, out var hp) || hp > 0;
            if (!alive)
            {
                if (visual.DeferredDeathAction != 0) return;
                UpdateHealthBar(visual);
                if (!visual.DeathStarted)
                {
                    visual.DeathStarted = true;
                    ClearUnitControlVisual(visual);
                    FreezeCharacterForDeath(visual);
                    SetDeathRendering(visual, true);
                    if (_reactionQueues.TryGetValue(visual.UnitId, out var pendingReactions))
                    {
                        pendingReactions.Clear();
                    }
                    visual.DeathRoutine = StartTracked(AnimateUnitDeath(visual));
                    PlayBattleSound(BattleSound.Defeat);
                }
                return;
            }

            visual.DeferredDeathAction = 0;
            if (visual.DeathRoutine != null)
            {
                StopCoroutine(visual.DeathRoutine);
                visual.DeathRoutine = null;
            }
            if (visual.DeathStarted) { SetDeathRendering(visual, false); StopCharacterAttack(visual); }
            visual.DeathStarted = false;
            visual.Sphere.gameObject.SetActive(true);
            if (visual.Body != null)
            {
                visual.Body.gameObject.SetActive(true);
            }
            UpdateHealthBar(visual);
            if (visual.HealthBarRoot != null)
            {
                visual.HealthBarRoot.localScale = Vector3.one;
            }
            if (visual.CultivationSeal != null)
            {
                visual.CultivationSeal.enabled = true;
            }
            visual.Body.localPosition = visual.BodyBaseLocalPosition;
            visual.Body.localRotation = visual.BodyBaseLocalRotation;
            visual.Body.localScale = visual.BodyBaseLocalScale;
            if (!visual.DeathStarted) SetUnitColor(visual, visual.BaseColor);
        }

        private IEnumerator AnimateUnitDeath(UnitVisual visual)
        {
            if (visual?.Sphere == null || visual.Body == null)
            {
                yield break;
            }

            // 失去飞行支撑后缓缓下落、淡出；不把插画缩成点或沿Y轴翻到侧面。
            float fallDirection = (visual.UnitId.GetHashCode() & 1) == 0 ? -1f : 1f;
            Quaternion standingRotation = visual.BodyBaseLocalRotation;
            Vector3 standingPosition = visual.BodyBaseLocalPosition;
            Vector3 standingScale = visual.BodyBaseLocalScale;
            float startedAt = PresentationTime;
            bool authored = visual.DeathMotion.IsValid();
            float clipLength = authored ? visual.DeathMotion.GetAnimationClip().length : 0f;
            float fallDuration = authored ? Mathf.Min(clipLength, AuthoredDeathFallDuration) : DeathFallDuration;
            while (PresentationTime - startedAt < fallDuration)
            {
                float progress = Mathf.Clamp01((PresentationTime - startedAt) / fallDuration);
                float t = Mathf.SmoothStep(0f, 1f, progress);
                if (authored) SampleAuthoredDeath(visual, progress * clipLength);
                else
                {
                    visual.Body.localRotation = standingRotation * Quaternion.Euler(0f, 0f, fallDirection * 16f * t);
                    visual.Body.localPosition = standingPosition + new Vector3(fallDirection * .08f * t, -.18f * t * t, 0f);
                    visual.Body.localScale = standingScale * Mathf.Lerp(1f, .96f, t);
                }
                SetUnitColor(visual, new Color(.9f, .88f, .85f, authored ? 1f : Mathf.Lerp(1f, .82f, t)));
                if (visual.HealthBarRoot != null)
                {
                    visual.HealthBarRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.72f, t);
                }
                if (visual.CultivationSeal != null)
                {
                    var aura = visual.CultivationSeal.color;
                    aura.a = Mathf.Lerp(aura.a, 0.04f, t);
                    visual.CultivationSeal.color = aura;
                }
                yield return null;
            }

            if (authored) SampleAuthoredDeath(visual, clipLength);
            yield return PresentationWait(DeathHoldDuration);
            startedAt = PresentationTime;
            while (PresentationTime - startedAt < DeathFadeDuration)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((PresentationTime - startedAt) / DeathFadeDuration));
                visual.Body.localPosition = standingPosition + (authored ? new Vector3(0f, -.12f * t, 0f) :
                    new Vector3(fallDirection * (.08f + .12f * t), -.18f - .45f * t, 0f));
                visual.Body.localScale = authored ? standingScale : standingScale * Mathf.Lerp(.96f, .88f, t);
                SetUnitColor(visual, new Color(.9f, .88f, .85f, (authored ? 1f : .82f) * (1f - t)));
                if (visual.HealthBarRoot != null)
                {
                    visual.HealthBarRoot.localScale = Vector3.one * Mathf.Lerp(0.72f, 0f, t);
                }
                if (visual.CultivationSeal != null)
                {
                    var aura = visual.CultivationSeal.color;
                    aura.a = Mathf.Lerp(aura.a, 0f, t);
                    visual.CultivationSeal.color = aura;
                }
                yield return null;
            }

            visual.DeathRoutine = null;
            if (visual.Sphere != null)
            {
                visual.Sphere.gameObject.SetActive(false);
            }
        }

        private void ApplyFinished(global::BattleFinishedNtf message)
        {
            ClearHeroDamageOverlay();
            _battleIsFinished = true;
            ClearStatusMarkers();
            _activeStuns.Clear();
            foreach (var visual in _unitVisuals.Values) ClearUnitControlVisual(visual);
            foreach (var unit in message.Units)
            {
                bool isDefender = unit.Team == global::BattleTeam.Defender;
                var visual = EnsureUnitVisual(unit.InstanceId, isDefender);
                _unitHp[unit.InstanceId] = System.Math.Max(0L, unit.Hp);
                _unitMaxHp[unit.InstanceId] = System.Math.Max(0L, unit.MaxHp);
                ApplyUnitLifeVisual(visual);
            }
            _canBeginBattle = true;
            string result = message.Outcome switch
            {
                global::BattleOutcome.AttackerWin => "胜利 · 仙途再进",
                global::BattleOutcome.DefenderWin => "惜败 · 重整旗鼓",
                global::BattleOutcome.Draw => "势均力敌",
                _ => "战斗结束",
            };
            AppendReferenceLog(result);
            DismissBattleResult();
            _exitControl.gameObject.SetActive(false);
            if (_onTrail && _trailSite >= 0 && message.Outcome == global::BattleOutcome.AttackerWin)
                _trailCleared[_trailSite] = true;
            _resultPage = _onTrail
                ? BattleResultPage.Show(transform, message, ContinueValleyTrail, ReturnToLobby,
                    System.Array.TrueForAll(_trailCleared, defeated => defeated) ? "再探山谷" : "继续探索")
                : BattleResultPage.Show(transform, message, BeginBattle, ReturnToLobby);
        }

        private void DismissBattleResult()
        {
            if (_resultPage != null)
            {
                _resultPage.SetActive(false);
                Destroy(_resultPage);
                _resultPage = null;
            }
            _exitControl.gameObject.SetActive(true);
        }
        private void EnsureEventUnits(global::BattleEvent battleEvent)
        {
            if (battleEvent == null)
            {
                return;
            }
            EnsureUnitVisual(battleEvent.ActorId);
            EnsureUnitVisual(battleEvent.TargetId);
            foreach (var targetId in battleEvent.TargetIds)
            {
                EnsureUnitVisual(targetId);
            }
        }

        private UnitVisual EnsureUnitVisual(string unitId, bool? defenderOverride = null)
        {
            if (string.IsNullOrEmpty(unitId))
            {
                return null;
            }

            if (_unitVisuals.TryGetValue(unitId, out var existing))
            {
                if (defenderOverride.HasValue && existing.IsDefender != defenderOverride.Value)
                {
                    (existing.IsDefender ? _defenders : _attackers).Remove(existing);
                    existing.IsDefender = defenderOverride.Value;
                    StopCharacterAttack(existing);
                    (existing.IsDefender ? _defenders : _attackers).Add(existing);
                    if (existing.HealthBarRoot != null)
                    {
                        float verticalOffset = existing.IsDefender
                            ? DefenderHealthBarVerticalOffset
                            : AttackerHealthBarVerticalOffset;
                        existing.HealthBarRoot.localPosition = new Vector3(0f, verticalOffset, -0.55f);
                    }
                    UpdateInkCharacterSprite(existing);
                    UpdateHealthBar(existing);
                    LayoutUnitSpheres();
                }
                return existing;
            }

            bool isDefender = defenderOverride ?? IsDefender(unitId);
            int trailBoss = _onTrail && isDefender && _defenders.Count == 0 ? _trailSite : -1;
            var visual = CreateInkCharacterVisual(unitId, isDefender, trailBoss);
            visual.UnitId = unitId;
            visual.SoloScale = SoloMonsterScale(unitId);
            visual.IsDefender = isDefender;
            visual.BaseColor = trailBoss >= 0 ? BossColors[trailBoss] : Color.white;
            var control = new GameObject("ControlPoseRoot").transform;
            control.SetParent(visual.Sphere, false);
            visual.ControlRoot = control;
            var reaction = new GameObject("HitReactionRoot").transform;
            reaction.SetParent(control, false);
            var cast = new GameObject("CastPoseRoot").transform;
            cast.SetParent(reaction, false);
            visual.CastRoot = cast;
            visual.Body.SetParent(cast, false);
            visual.ReactionRoot = reaction;
            PrepareUnitControlVisuals(visual);
            CreateHealthBar(visual);
            CreateCultivationSeal(visual);
            _unitVisuals.Add(unitId, visual);
            CreateGroundShadow(visual);
            (isDefender ? _defenders : _attackers).Add(visual);
            LayoutUnitSpheres();
            return visual;
        }

        private void CreateCultivationSeal(UnitVisual visual)
        {
            if (visual?.Sphere == null)
            {
                return;
            }

            // 图集首格是施法阵纹；压成地面灵环，作为角色的持续仙气视觉锚点。
            var seal = CreateFxRenderer(visual.Sphere, "CultivationSeal", 0, 0, 0.55f, 18);
            if (seal == null)
            {
                return;
            }
            seal.transform.localPosition = new Vector3(0f, 0.035f, -0.36f);
            seal.transform.localScale = new Vector3(0.72f, 0.22f, 1f);
            seal.color = visual.IsDefender
                ? new Color(0.76f, 0.18f, 0.42f, 0.32f)
                : new Color(0.28f, 0.82f, 1f, 0.34f);
            visual.CultivationSeal = seal;
            visual.CultivationSealBaseScale = seal.transform.localScale;
        }

        private void ClearUnitVisuals()
        {
            if (!_onTrail) RemoveTrailActors();
            _localDamageUnitId = null;
            ClearSkillCues();
            ClearReferenceUnits();
            ClearStatusMarkers();
            ClearTransientEffects();
            foreach (var visual in _unitVisuals.Values)
            {
                if (visual?.Sphere == null)
                {
                    continue;
                }
                StopCharacterAttack(visual);
                if (visual.AttackGraph.IsValid()) visual.AttackGraph.Destroy();
            }
            // Play Mode 热重载会保留场景对象，但丢失按实例编号建立的索引。
            if (_worldRoot != null) foreach (Transform child in _worldRoot.transform)
            {
                if (!child.name.StartsWith("BattleUnit-", System.StringComparison.Ordinal)) continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            _unitVisuals.Clear();
            ReleaseModelMaterials();
            _attackers.Clear();
            _defenders.Clear();
            _unitHp.Clear();
            _unitMaxHp.Clear();
        }

        private void LayoutUnitSpheres()
        {
            LayoutReferenceFormation();
        }

        private void LayoutLegacyUnitSpheres()
        {
            bool portrait = Screen.height > Screen.width;
            float halfHeight = _battleCamera != null ? _battleCamera.orthographicSize : 5f;
            float aspect = _battleCamera != null && _battleCamera.aspect > 0f
                ? _battleCamera.aspect
                : (portrait ? 9f / 16f : 16f / 9f);

            // 按实际背景尺寸映射擂台 UV；等比铺满时兼容视口裁切。
            float viewportWidth = halfHeight * 2f * aspect;
            float viewportHeight = halfHeight * 2f;
            float centerU = portrait ? PortraitArenaCenterU : LandscapeArenaCenterU;
            float centerV = portrait ? PortraitArenaCenterV : LandscapeArenaCenterV;
            float radiusU = portrait ? PortraitArenaRadiusU : LandscapeArenaRadiusU;
            float radiusV = portrait ? PortraitArenaRadiusV : LandscapeArenaRadiusV;

            Vector2 backgroundSize = _battleBackground != null && _battleBackground.sprite != null
                ? (Vector2)_battleBackground.bounds.size : new Vector2(viewportWidth, viewportHeight);
            var arenaCenter = new Vector2((centerU - 0.5f) * backgroundSize.x,
                (centerV - 0.5f) * backgroundSize.y);
            // Keep edge formations visible when a non-native screen ratio crops the artwork.
            var arenaRadius = new Vector2(Mathf.Min(radiusU * backgroundSize.x, viewportWidth * 0.44f),
                Mathf.Min(radiusV * backgroundSize.y, viewportHeight * 0.20f));

            float standRx = arenaRadius.x * ArenaStandRadiusScale;
            float standRy = arenaRadius.y * ArenaStandRadiusScale;

            LayoutTeamOnArena(_attackers, false, arenaCenter, standRx, standRy);
            LayoutTeamOnArena(_defenders, true, arenaCenter, standRx, standRy);
        }

        // 队伍各自缩放，采用缓和的幂次曲线，避免从 1v1 切到多人关卡时人物突然缩成很小。
        private static float ArenaTeamScale(int count)
        {
            return Mathf.Clamp(ArenaSoloScale / Mathf.Pow(Mathf.Max(1, count), 0.22f),
                ArenaMinUnitScale, ArenaMaxUnitScale);
        }

        // 按一名前排核心 + 两翼后排展开。双方镜像站位、朝向战场中央；人数变化时
        // 只增加外侧编队槽，不再把所有单位挤在同一条弧线上。
        private static void LayoutTeamOnArena(List<UnitVisual> units, bool defender,
            Vector2 arenaCenter, float standRx, float standRy)
        {
            int count = units.Count;
            if (count == 0)
            {
                return;
            }

            float side = defender ? 1f : -1f;
            float teamScale = ArenaTeamScale(count);

            for (int i = 0; i < count; i++)
            {
                GetFormationSlot(i, count, out int rank, out float lateral);
                float inwardOffset = Mathf.Min(0.46f + rank * 0.17f, 0.90f);
                var home = new Vector3(
                    arenaCenter.x + side * standRx * inwardOffset,
                    arenaCenter.y + standRy * lateral,
                    0f);

                // 台面是斜俯视的：越靠前(屏幕下方)越大，越靠后越小。
                // 少了这一层，所有单位一样大，就会像是浮在画面上而不是站在台面上。
                float depth01 = Mathf.Clamp01((arenaCenter.y - home.y) / standRy * 0.5f + 0.5f);
                float roleScale = i == 0 ? ArenaLeaderScale : ArenaSupportScale;
                float scaled = Mathf.Clamp(teamScale * roleScale *
                    Mathf.Lerp(ArenaFarScale, ArenaNearScale, depth01),
                    ArenaMinUnitScale, ArenaMaxUnitScale);

                var visual = units[i];
                visual.Home = home;
                visual.BaseScale = Vector3.one * (scaled * (visual.IsDefender && count == 1 ? visual.SoloScale : 1f));
                visual.Sphere.position = home;
                visual.Sphere.localScale = visual.BaseScale;
            }
        }

        private static void GetFormationSlot(int index, int count, out int rank, out float lateral)
        {
            if (count == 1)
            {
                rank = 0;
                lateral = 0f;
                return;
            }

            if (count == 2)
            {
                rank = 0;
                lateral = index == 0 ? -0.36f : 0.36f;
                return;
            }

            if (count == 3)
            {
                rank = index == 0 ? 0 : 1;
                lateral = index == 0 ? 0f : (index == 1 ? -0.43f : 0.43f);
                return;
            }

            if (count == 4)
            {
                rank = index < 2 ? 0 : 1;
                int withinRank = index % 2;
                lateral = withinRank == 0 ? -0.24f : 0.24f;
                if (rank == 1) lateral *= 1.85f;
                return;
            }

            if (index == 0)
            {
                rank = 0;
                lateral = 0f;
                return;
            }

            int supportIndex = index - 1;
            rank = 1 + supportIndex / 3;
            int firstInRank = (rank - 1) * 3;
            int rankCount = Mathf.Min(3, count - 1 - firstInRank);
            int column = supportIndex - firstInRank;
            lateral = (column - (rankCount - 1) * 0.5f) * 0.42f;
        }

        private Color UnitColor(string unitId, bool defender)
        {
            uint hash = 2166136261;
            foreach (char character in unitId)
            {
                hash ^= character;
                hash *= 16777619;
            }
            float variant = hash % 5u * 0.022f;
            float hue = defender ? variant : 0.5f + variant;
            return Color.HSVToRGB(hue, 0.82f, 1f);
        }

        private static bool IsDefender(string unitId) =>
            !string.IsNullOrEmpty(unitId) && unitId.StartsWith("monster-", System.StringComparison.Ordinal);

        private void BuildWorld()
        {
            WarmupInkCharacterAssets();
            _worldRoot = new GameObject("BattleWorld");
            var cameraGo = new GameObject("BattleCamera");
            cameraGo.transform.SetParent(_worldRoot.transform, false);
            cameraGo.transform.localRotation = DuelViewAngle;
            cameraGo.transform.localPosition = DuelViewAngle * (Vector3.back * 10f);
            _cameraHomePosition = cameraGo.transform.localPosition;
            _battleCamera = cameraGo.AddComponent<Camera>();
            _battleCamera.clearFlags = CameraClearFlags.SolidColor;
            _battleCamera.backgroundColor = Q.Paper;
            _battleCamera.orthographic = true;
            _battleCamera.orthographicSize = NeutralCameraSize;
            _battleCamera.depth = 20f;
            var lightObject = new GameObject("BattleModelLight");
            lightObject.transform.SetParent(_worldRoot.transform, false);
            lightObject.transform.rotation = Quaternion.Euler(48f, -36f, 0f);
            var modelLight = lightObject.AddComponent<Light>();
            modelLight.type = LightType.Directional;
            modelLight.color = new Color(1f, .89f, .73f);
            modelLight.intensity = 1.08f;
            WarmupTransientPool();

            SelectBattleEnvironment();
            if (_landscapeBackgroundSprite == null && _portraitBackgroundSprite == null)
            {
                return;
            }

            var backgroundGo = new GameObject("BattleBackground");
            backgroundGo.transform.SetParent(_worldRoot.transform, false);
            backgroundGo.transform.position = new Vector3(0f, 0f, 3f);
            _battleBackground = backgroundGo.AddComponent<SpriteRenderer>();
            _battleBackground.sortingOrder = -100;
            UpdateBackgroundSprite();
            FitBattleBackground();
        }

        private void LateUpdate()
        {
            UpdateBattleDesignLayout();
            bool isPortrait = Screen.height > Screen.width;
            if (_battleCamera != null && _battleBackground != null &&
                (_backgroundScreenWidth != Screen.width || _backgroundScreenHeight != Screen.height ||
                 _backgroundIsPortrait != isPortrait))
            {
                UpdateBackgroundSprite();
                FitBattleBackground();
                LayoutUnitSpheres();
            }

            AnimateHealthBars();
            AnimateCultivationSeals();
            RefreshReferenceViewport();
            UpdateTrailActors();
            UpdateUnitControlVisuals();
            if (_hasBattleSession && _registered) UpdateMeleeMovement(PresentationDelta);
            UpdateDuelCamera();
            if (IsPortraitStage) FitPortraitStage();
            UpdateCharacterAnimations();
            foreach (var unit in _unitVisuals.Values)
            {
                if (unit.Sphere == null || unit.DeathStarted) continue;
                unit.Sphere.localRotation = unit.Illustration != null ? DuelViewAngle : Quaternion.identity;
                PlaceGroundShadow(unit);
            }
            UpdateUnitControlStars();
            UpdateSkillCues();
            RefreshReferenceHealth();
            SeparateNameplates();
            foreach (var unit in _unitVisuals.Values)
                foreach (var number in unit.NumberRows)
                    if (number != null) PositionDamageNumber(number);
        }

        private void AnimateCultivationSeals()
        {
            float time = PresentationTime;
            foreach (var visual in _unitVisuals.Values)
            {
                if (visual?.CultivationSeal == null)
                {
                    continue;
                }

                bool alive = !_unitHp.TryGetValue(visual.UnitId, out var hp) || hp > 0;
                float phaseOffset = Mathf.Abs(visual.UnitId.GetHashCode() % 628) * 0.01f;
                float phase = time * 1.7f + phaseOffset;
                float pulse = 1f + Mathf.Sin(phase) * 0.045f;
                visual.CultivationSeal.transform.localScale = visual.CultivationSealBaseScale *
                    pulse * (alive ? 1f : 0.72f);
                visual.CultivationSeal.transform.Rotate(0f, 0f,
                    (visual.IsDefender ? -1f : 1f) * 7f * PresentationDelta);
                Color aura = visual.IsDefender
                    ? new Color(0.76f, 0.18f, 0.42f, alive ? 0.32f : 0.10f)
                    : new Color(0.28f, 0.82f, 1f, alive ? 0.34f : 0.10f);
                aura.a *= 0.9f + Mathf.Sin(phase) * 0.1f;
                visual.CultivationSeal.color = aura;
            }
        }

        private void UpdateBackgroundSprite()
        {
            if (_battleBackground == null)
            {
                return;
            }

            _backgroundIsPortrait = Screen.height > Screen.width;
            var selected = _backgroundIsPortrait ? _portraitBackgroundSprite : _landscapeBackgroundSprite;
            selected ??= _backgroundIsPortrait ? _landscapeBackgroundSprite : _portraitBackgroundSprite;
            _battleBackground.sprite = selected;
            _battleCamera.backgroundColor = IsPortraitStage ? new Color32(15, 19, 24, 255) : Q.Paper;
        }

        private void FitBattleBackground()
        {
            if (_battleCamera == null || _battleBackground == null || _battleBackground.sprite == null ||
                Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            var spriteSize = _battleBackground.sprite.bounds.size;

            // 等比铺满完整视口，保留场景比例；超出屏幕的部分由相机裁切。
            _battleCamera.rect = new Rect(0f, 0f, 1f, 1f);
            _battleCamera.ResetAspect();

            float viewportHeight = NeutralCameraSize * 2f;
            float viewportWidth = viewportHeight * _battleCamera.aspect;
            float scaleX = viewportWidth / spriteSize.x;
            float scaleY = viewportHeight / spriteSize.y;
            float coverScale = Mathf.Max(scaleX, scaleY);
            _battleBackground.transform.localScale = new Vector3(coverScale, coverScale, 1f);
            _battleBackground.transform.localRotation = DuelViewAngle;
            _battleBackground.transform.localPosition = DuelViewAngle * (Vector3.forward * 8f);
            _backgroundScreenWidth = Screen.width;
            _backgroundScreenHeight = Screen.height;
        }

        // 战斗人物独立推镜，竖屏原画始终在当前视口内等比完整显示。
        private void FitPortraitStage()
        {
            if (_battleCamera == null || _battleBackground == null || _battleBackground.sprite == null) return;
            Vector2 size = _battleBackground.sprite.bounds.size;
            float height = 2f * _battleCamera.orthographicSize;
            float scale = Mathf.Min(height / size.y, height * _battleCamera.aspect / size.x);
            _battleBackground.transform.localScale = new Vector3(scale, scale, 1f);
            var cameraTransform = _battleCamera.transform;
            _battleBackground.transform.position = cameraTransform.position + cameraTransform.forward * 18f;
        }

        private void BuildUi()
        {
            if (_referenceDesign != null) return;
            BuildReferenceUi();
        }

        private string BattleClockLabel(long tick)
        {
            int seconds = Mathf.Max(0, (int)(tick * _tickDurationSeconds));
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }
}
