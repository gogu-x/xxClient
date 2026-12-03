using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Playables;
using UnityEngine.UI;
using XiuXian.Core;
using XiuXian.Network;

namespace XiuXian.EditorTools
{
    /// <summary>在隔离视图中验证战斗表现；不创建战斗请求，不读写玩家数据。</summary>
    public static partial class BattlePresentationValidation
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo InstanceField = typeof(BattleView).GetField("_instance",
            BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly string[] BattleMessages =
            { "StartBattleAck", "BattleCreatedNtf", "BattleActionNtf", "BattleFinishedNtf",
                "BattleInputAck", "BattleAdmissionFailedNtf", "ClaimBattleGrantAck" };

        public static string Run()
        {
            Check(Application.isPlaying, "Enter Play Mode before validating battle presentation.");
            var previous = (BattleView)InstanceField.GetValue(null);
            RequireIdle(previous);
            var network = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Check(network != null, "Run in the initialized Bootstrap scene; validation will not create a NetworkManager.");
            var saved = new SavedView(previous, network);
            GameObject root = null;
            BattleView view = null;
            try
            {
                saved.Suspend();
                root = new GameObject("BattlePresentationValidation", typeof(RectTransform), typeof(Canvas));
                root.hideFlags = HideFlags.HideAndDontSave;
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                root.GetComponent<Canvas>().enabled = false;
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(Screen.width, Screen.height);
                var page = new GameObject("IsolatedBattleView", typeof(RectTransform));
                page.transform.SetParent(root.transform, false);
                var rect = page.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                view = page.AddComponent<BattleView>();
                // Awake 构造真实页面。OnEnable 短暂注册后立即解绑，全程不执行 Show/BeginBattle。
                Invoke(view, "UnregisterNetworkHandlers");
                var world = Read<GameObject>(view, "_worldRoot");
                world.hideFlags = HideFlags.HideAndDontSave;
                foreach (var camera in world.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                foreach (var light in world.GetComponentsInChildren<Light>(true)) light.enabled = false;
                Invoke(view, "UpdateBattleDesignLayout");

                VerifyMonsterRoster(view);
                Invoke(view, "ClearUnitVisuals");
                VerifyEnemiesAttackStunnedTarget(view);
                Invoke(view, "ClearUnitVisuals");
                VerifyPartyMeleeFooting(view);
                Invoke(view, "ClearUnitVisuals");
                const string actor = "validation-actor";
                const string first = "monster-validation-first";
                const string second = "monster-validation-second";
                const string dead = "monster-validation-dead";
                Seed(view, actor, false, 671, 1208);
                Seed(view, first, true, 3, 1208);
                Seed(view, second, true, 200, 250);
                Seed(view, dead, true, 0, 50);

                VerifyDuelCamera(view, actor, first);
                VerifyCombatantSurface(view, actor, false);
                VerifyCombatantSurface(view, first, true);
                VerifyBattleHudLayouts(view, actor, first, second);
                VerifyDamageNumberRows(view, first);
                VerifyBattlefieldTap(view, actor, first);
                VerifyAutomaticSkillRotation();
                VerifyGrantInputCooldown(view, actor);
                VerifyInkLayers(view, actor);
                VerifyAttackAnimationSelection(view, actor);
                VerifyAttackAnimationSelection(view, first);
                VerifyPoseContinuity(view, actor);
                VerifyPoseContinuity(view, first);
                VerifyCharacterCastTurning(view, actor, first, second);
                VerifyAttackLabels(view, actor, first);
                VerifyControlState(view, actor);
                VerifyServerEventAlignment(view, actor);
                VerifyLowHealth(view, first);
                VerifyTargets(view, actor, first, second, dead);
                VerifySkillReadability(view, actor, second);
                VerifyDetailedFeedback(view, actor, second);
                VerifyRestrainedHitMotion(view, actor);
                VerifySpellMotions(view, actor, first, second);
                VerifyMotionPacing(view, actor, first);
                VerifyEffectsOnlySkills(view);
                VerifyTargetCancellation(view, actor, first, second);
                VerifyLethalDamage(view, actor, second);
                VerifyImportedVampireMotions(view, actor);
                VerifyMeleeHitTiming(view, actor);
                VerifyMeleeContactShapes(view);
                VerifyHeroDamageOverlay(view);
                return "PASS: portrait and landscape controls, manual field taps, target selection, local HP-loss screen effects, 2v2 melee choreography, blade contact, cancellation, healing and revival.";
            }
            finally
            {
                try
                {
                    if (view == null && root != null) view = root.GetComponentInChildren<BattleView>(true);
                    if (view != null)
                    {
                        view.gameObject.SetActive(false);
                        Invoke(view, "UnregisterNetworkHandlers");
                        Invoke(view, "ClearUnitVisuals");
                        var world = Read<GameObject>(view, "_worldRoot");
                        if (world != null) UnityEngine.Object.DestroyImmediate(world);
                        Write(view, "_worldRoot", null);
                    }
                }
                finally
                {
                    try
                    {
                        if (root != null) UnityEngine.Object.DestroyImmediate(root);
                    }
                    finally
                    {
                        saved.Restore();
                    }
                }
            }
        }

        private static void RequireIdle(BattleView view)
        {
            if (view == null) return;
            Check(Read<object>(view, "_playRoutine") == null &&
                Read<object>(view, "_battleCreateTimeout") == null &&
                Read<object>(view, "_pendingFinished") == null &&
                Read<int>(view, "_runningAnimations") == 0,
                "Wait for battle playback and result settlement before running isolated validation.");
            Check(string.IsNullOrEmpty(Read<string>(view, "_battleId")) ||
                Read<GameObject>(view, "_resultPage") != null || Read<bool>(view, "_canBeginBattle"),
                "An unfinished live battle cannot be suspended safely for this check.");
            foreach (var unit in Read<IDictionary>(view, "_unitVisuals").Values)
                Check(!Read<bool>(unit, "AttackPlaying") && Read<object>(unit, "DeathRoutine") == null,
                    "Wait for attack/death animation recovery before running validation.");
        }

        private static object Seed(BattleView view, string id, bool enemy, long hp, long maxHp)
        {
            var unit = Invoke(view, "EnsureUnitVisual", id, (bool?)enemy);
            Invoke(view, "UpdateHealth", id, hp, maxHp);
            return unit;
        }

        private static Rect InFrame(RectTransform element, RectTransform frame)
        {
            var corners = new Vector3[4];
            element.GetWorldCorners(corners);
            return Rect.MinMaxRect(frame.InverseTransformPoint(corners[0]).x,
                frame.InverseTransformPoint(corners[0]).y, frame.InverseTransformPoint(corners[2]).x,
                frame.InverseTransformPoint(corners[2]).y);
        }

        private static void VerifyBattlefieldTap(BattleView view, string actor, string enemy)
        {
            var surface = view.transform.Find("BattlefieldTap");
            Check(surface != null && surface.GetSiblingIndex() == 0 && surface.GetComponent<Image>().raycastTarget,
                "The field must receive taps behind the HUD.");
            Check(Read<RectTransform>(view, "_logPlate").GetComponent<Image>().raycastTarget,
                "The combat log must stop taps from reaching the field.");
            var holder = new GameObject("IsolatedTapConnection");
            holder.SetActive(false);
            var net = holder.AddComponent<NetworkManager>();
            var socket = new XiuXian.Editor.ImmortalV3IntegrationCheck.Socket();
            Write(net, "_transport", socket);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            void Tap() => ExecuteEvents.Execute(surface.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            var canvas = view.GetComponentInParent<Canvas>();
            bool canvasEnabled = canvas.enabled;
            var canvasRect = (RectTransform)canvas.transform;
            var canvasSize = canvasRect.sizeDelta;
            var canvasScale = canvasRect.localScale;
            var canvasPosition = canvasRect.localPosition;
            var cameraObject = new GameObject("TapValidationCamera");
            var uiCamera = cameraObject.AddComponent<Camera>();
            uiCamera.enabled = false;
            uiCamera.orthographic = true;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 16);
            uiCamera.targetTexture = target;
            var raycaster = canvas.gameObject.AddComponent<GraphicRaycaster>();
            void RequireHit(Button button)
            {
                var rect = (RectTransform)button.transform;
                // Project onto the Game View surface: a render-texture GPU projection can invert Y on D3D.
                var viewportPoint = uiCamera.WorldToViewportPoint(rect.TransformPoint(rect.rect.center));
                pointer.position = new Vector2(viewportPoint.x * target.width, viewportPoint.y * target.height);
                var hits = new List<RaycastResult>();
                raycaster.Raycast(pointer, hits);
                var top = hits.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
                Check(top == button.gameObject, $"Expected {button.name} at {pointer.position} in {canvas.pixelRect}. " +
                    $"Depth={button.image.depth}, culled={button.image.canvasRenderer.cull}, " +
                    $"target={button.GetComponent<Image>().raycastTarget}, contains={RectTransformUtility.RectangleContainsScreenPoint(rect, pointer.position, uiCamera)}, " +
                    $"accepts={button.GetComponent<Image>().Raycast(pointer.position, uiCamera)}, viewport={uiCamera.pixelRect}, hits=[{string.Join(", ", hits.Select(hit => hit.gameObject.name))}].");
            }
            try
            {
                Write(view, "_battleConnection", net);
                Write(view, "_battleId", "tap-validation");
                Write(view, "_hasBattleSession", true);
                var control = new BattleControl { UnitId = actor, BasicSkill = "1" };
                control.ActiveSkills.Add("2");
                Write(view, "_control", control);
                Write(view, "_target", enemy);
                Tap(); // Still unregistered.
                Write(view, "_registered", true);
                Write(view, "_automatic", true);
                Tap();
                Write(view, "_automatic", false);
                Write(view, "_readyAt", Time.realtimeSinceStartupAsDouble + 10d);
                Tap();
                Write(view, "_readyAt", 0d);
                Write(view, "_battleIsFinished", true);
                Tap();
                Write(view, "_battleIsFinished", false);
                Check(socket.Sent.Count == 0, "Out-of-session, automatic, cooldown and result taps must send no input.");
                Tap();
                Tap();
                var request = Read<BattleInputReq>(view, "_pendingInput");
                Check(socket.Sent.Count == 1 && socket.Sent[0] == "BattleInputReq" && request?.SkillId == "1" &&
                    request.UnitId == actor && request.TargetId == enemy && request.Sequence == 1,
                    "Two consecutive manual taps must send one normal basic attack against the selected target.");
                // A disabled overlay in a synchronous editor check has not submitted any UI geometry.
                // Render this fixture once, then perform and raycast every state change within the same frame.
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = 1f;
                canvas.enabled = true;
                Canvas.ForceUpdateCanvases();
                Invoke(view, "UpdateBattleDesignLayout");
                Invoke(view, "RebuildInputButtons");
                uiCamera.Render();
                var mode = Read<Button>(view, "_modeButton");
                var skill = Read<List<Button>>(view, "_attackButtons")[1];
                RequireHit(mode);
                ExecuteEvents.Execute(mode.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                Invoke(view, "SelectTarget", enemy);
                Invoke(view, "ApplyControlUpdate", new BattleEvent { UpdatedControl = control.Clone() });
                Check(Read<Button>(view, "_modeButton") == mode && Read<List<Button>>(view, "_attackButtons")[1] == skill,
                    "Mode, selection and same-layout server updates must retain the original controls.");
                RequireHit(skill);
                ExecuteEvents.Execute(mode.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                Check(!skill.interactable, "A pending input must disable manual skill buttons.");
                RequireHit(skill);
                Invoke(view, "SetScreenVisible", false);
                Invoke(view, "SetScreenVisible", true);
                Check(!Read<bool>(view, "_automatic"), "Returning to the same battle must preserve manual mode.");
            }
            finally
            {
                Invoke(view, "ResetBattleInput");
                Write(view, "_battleConnection", null);
                Write(view, "_battleId", "");
                Write(view, "_hasBattleSession", false);
                Write(view, "_registered", false);
                Write(view, "_battleIsFinished", false);
                Write(view, "_readyAt", 0d);
                canvas.worldCamera = null;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Canvas.ForceUpdateCanvases();
                canvas.enabled = canvasEnabled;
                canvasRect.localScale = canvasScale;
                canvasRect.localPosition = canvasPosition;
                canvasRect.sizeDelta = canvasSize;
                Invoke(view, "UpdateBattleDesignLayout");
                uiCamera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(raycaster);
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        private static void VerifyBattleHudLayouts(BattleView view, string actor, string first, string second)
        {
            var page = (RectTransform)view.transform;
            var originalSize = page.sizeDelta;
            var originalAnchorMin = page.anchorMin;
            var originalAnchorMax = page.anchorMax;
            var originalPosition = page.anchoredPosition;
            var frame = Read<RectTransform>(view, "_hudFrame");
            var previousControl = Read<BattleControl>(view, "_control");
            var previousTarget = Read<string>(view, "_target");
            var previousFallback = Read<bool>(view, "_fallback");
            var control = new BattleControl { UnitId = actor, BasicSkill = "1" };
            control.ActiveSkills.Add(new[] { "2", "3", "4" });
            control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 1, Name = "青锋剑", IconKey = "sword", SkillId = "4" });
            control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 5, Name = "温玉佩", IconKey = "jade_pendant" });
            control.CarriedItems.Add(new BattleCarriedItem { ConfigId = 4, Name = "护腕", IconKey = "bracers", SkillId = "4" });
            control.AvailableGrants.Add(new BattleGrant { GrantId = "validation", EquipConfigId = 4 });
            Write(view, "_control", control);
            try
            {
                // Canvas submission can update a screen-space canvas's driven size.
                // A stretched child would inherit that delta after we sized it,
                // invalidating the simulated viewport during RebuildInputButtons.
                page.anchorMin = page.anchorMax = new Vector2(.5f, .5f);
                page.anchoredPosition = Vector2.zero;
                foreach (var size in new[] { new Vector2(900, 1600), new Vector2(1600, 900) })
                {
                    page.sizeDelta = size;
                    Invoke(view, "UpdateBattleDesignLayout");
                    Invoke(view, "RebuildInputButtons");
                    Canvas.ForceUpdateCanvases();
                    Check((page.rect.size - size).sqrMagnitude < .01f,
                        $"The HUD fixture must retain its requested viewport: expected {size}, actual {page.rect.size}.");
                    Check(Read<bool>(view, "_wideBattleLayout") == (size.x > size.y),
                        $"The combat HUD must select the layout for the current viewport: requested {size}, " +
                        $"actual {page.rect.size}, screen {Screen.width}x{Screen.height}, safe area {Screen.safeArea}.");
                    if (size.x < size.y)
                    {
                        var front = Unit(view, first);
                        var back = Unit(view, second);
                        var spacing = Read<Vector3>(back, "Home") - Read<Vector3>(front, "Home");
                        float height = Read<Vector3>(front, "BaseScale").y * 1.105f;
                        Check(spacing.x > height * .25f && spacing.y > height * .75f,
                            "Portrait reinforcements need a distinct horizontal position and a full depth lane.");
                        var doorway = (Vector3)Invoke(view, "ReferenceWorld", 470f, 812f);
                        var commands = (Vector3)Invoke(view, "ReferenceWorld", 470f, 1380f);
                        foreach (var visual in Read<IDictionary>(view, "_unitVisuals").Values)
                        {
                            float floor = Read<Vector3>(visual, "Home").y;
                            Check(floor < doorway.y && floor > commands.y,
                                "Portrait units must enter on the courtyard floor between the doorway and controls.");
                        }
                    }
                    var log = InFrame(Read<RectTransform>(view, "_logPlate"), frame);
                    var exit = InFrame(Read<RectTransform>(view, "_exitControl"), frame);
                    var returnRect = Read<RectTransform>(view, "_exitControl");
                    Check(returnRect.GetComponent<MobileBackButtonLayout>() != null &&
                        returnRect.GetComponent<Button>().targetGraphic is Image returnArt &&
                        returnArt.sprite == Resources.Load<Sprite>("UI/JadeBack"),
                        "Combat must use the same back artwork and docking as the lobby.");
                    Check(returnRect.anchorMin == Vector2.zero && returnRect.pivot == Vector2.zero &&
                        returnRect.parent == frame &&
                        frame.anchoredPosition.y == QuietInkUI.BackFooterHeight * .5f &&
                        frame.Find("CombatHeader") == null,
                        "The return control must occupy the safe lower-left footer below the combat log.");
                    var actions = Read<List<Button>>(view, "_attackButtons");
                    Check(actions.Count == control.ActiveSkills.Count + 1, "Each server skill needs a distinct attack button.");
                    var basic = InFrame((RectTransform)actions[0].transform, frame);
                    var occupied = new List<Rect>();
                    foreach (var action in actions)
                    {
                        var bounds = InFrame((RectTransform)action.transform, frame);
                        bool gear = action.name == "Attack-4";
                        Check((gear ? bounds.xMax < frame.rect.center.x : bounds.xMin > frame.rect.center.x)
                            && frame.rect.Contains(bounds.center) && Mathf.Abs(bounds.width - bounds.height) < 1f
                            && action.image.sprite != null && !bounds.Overlaps(log)
                            && !occupied.Any(other => bounds.Overlaps(other)),
                            "Each skill needs its own round touch area on the correct side.");
                        occupied.Add(bounds);
                    }
                    var input = Read<RectTransform>(view, "_inputPanel");
                    var carried = input.Find("CarriedItems/Viewport/Items");
                    Check(carried.GetComponentsInChildren<TMP_Text>().Count() == 3 &&
                        input.Find("EquipmentActions/Viewport/Items").GetComponentsInChildren<Button>().Length == 1,
                        "All carried items must be visible, with one action for a shared skill and none for passive gear.");
                    var choices = InFrame(Read<RectTransform>(view, "_battleChoices"), frame);
                    Check(choices.xMin >= exit.xMax && choices.yMax < log.yMin &&
                        !choices.Overlaps(basic) && !Read<RectTransform>(view, "_logPlate").gameObject.activeSelf,
                        $"Utilities must sit beside return, below the report. Utilities={choices}, return={exit}, report={log}, basic={basic}.");
                    var report = Read<RectTransform>(view, "_inputPanel").GetComponentsInChildren<Button>()
                        .Single(b => b.name == "BattleReport");
                    report.onClick.Invoke();
                    Check(Read<RectTransform>(view, "_logPlate").gameObject.activeSelf, "The report must open on demand.");
                    report.onClick.Invoke();
                    var sprites = actions.Select(a => a.image.sprite.name).ToArray();
                    Check(sprites[0] == "Basic" && sprites.Contains("RelicMount") && sprites.Contains("Gale")
                        && !sprites.Contains("ToolMount"), "Attack, skills, equipment and utilities require distinct assets.");
                    var areaCommand = actions.First(a => a.image.sprite.name == "Gale");
                    var cooldown = areaCommand.transform.Find("Cooldown").GetComponent<Image>();
                    var sealedFace = areaCommand.transform.Find("SilenceSeal").GetComponent<Image>();
                    Check(areaCommand.spriteState.pressedSprite?.name == "GalePressed" &&
                        sealedFace.sprite?.name == "GaleSealed" && cooldown.sprite?.name == "Cooldown" &&
                        cooldown.type == Image.Type.Filled && cooldown.fillMethod == Image.FillMethod.Radial360,
                        "A skill must retain its pressed and sealed art and a radial fill driven by the live cooldown.");
                    float availableHeight = page.rect.height * Screen.safeArea.height / Mathf.Max(1, Screen.height) /
                        Read<RectTransform>(view, "_referenceDesign").localScale.y;
                    Check(Math.Abs(frame.rect.height + QuietInkUI.BackFooterHeight + 32f - availableHeight) < 1f &&
                        basic.yMin >= frame.rect.yMin - 8f && log.yMin >= frame.rect.yMin - 1f,
                        "Combat commands and log must stay above the reserved navigation footer.");
                    var visibleField = (Rect)Invoke(view, "CombatScreenRect");
                    Check(Math.Abs(visibleField.yMax - Screen.safeArea.yMax) < 1f,
                        "Moving return to the footer must not crop the top of the combat camera area.");
                    var panel = Read<RectTransform>(view, "_inputPanel");
                    Check(panel.Find("BattleChoices/AutoMode") != null &&
                        panel.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("Grant-")),
                        "The utility row must retain the manual/auto switch and server grant action.");
                }
                VerifyIdleStunPrompt(view, actor, first);
                var targetButtons = Read<Dictionary<string, Button>>(view, "_targetButtons");
                var huds = Read<IDictionary>(view, "_referenceUnitHuds");
                foreach (var id in new[] { actor, first, second })
                {
                    var root = Read<RectTransform>(huds[id], "Root");
                    Check(root.Find("UnitName") == null && root.Find("Nameplate") == null && root.Find("TeamEdge") == null,
                        "The overhead HP bar must identify the side using its fill color alone.");
                    var fill = Read<RectTransform>(huds[id], "Fill").GetComponent<Image>();
                    var allyFill = Read<RectTransform>(huds[actor], "Fill").GetComponent<Image>();
                    Check((fill.color == allyFill.color) == (id == actor), "Units must retain distinct ally and enemy HP colors.");
                }
                Write(view, "_fallback", true);
                targetButtons[second].onClick.Invoke();
                Invoke(view, "RefreshReferenceHealth");
                Check(Read<string>(view, "_target") == second && !Read<bool>(view, "_fallback") &&
                    Read<GameObject>(huds[second], "TargetMark").activeSelf && !Read<GameObject>(huds[first], "TargetMark").activeSelf,
                    "Selecting an enemy must move the overhead lock and clear default-target fallback.");
                string RequestedTarget(string skill) => (string)Invoke(view, "ResolveInputTarget", skill);
                Check(RequestedTarget("1") == second && RequestedTarget("3") == second &&
                    string.IsNullOrEmpty(RequestedTarget("2")) && string.IsNullOrEmpty(RequestedTarget("4")),
                    "Only basic and enemy-single attacks may send the locked enemy as target.");
                Write(view, "_fallback", true);
                Check(string.IsNullOrEmpty(RequestedTarget("1")), "Retry fallback must use server target selection.");
                Read<RectTransform>(huds[first], "Root").GetComponent<Button>().onClick.Invoke();
                Check(Read<string>(view, "_target") == first && RequestedTarget("3") == first,
                    "Tapping an enemy HP bar must update the attack request just like the command panel.");
                targetButtons[second].onClick.Invoke();
                var playfield = (Rect)Invoke(view, "CombatScreenRect");
                var design = Read<RectTransform>(view, "_referenceDesign");
                RectTransformUtility.ScreenPointToLocalPointInRectangle(design, playfield.center, null, out var mid);
                Vector2 overlap = mid - new Vector2(design.rect.xMin + 90f, design.rect.yMax);
                var selectedPlate = Read<RectTransform>(huds[second], "Root");
                var neighbor = Read<RectTransform>(huds[first], "Root");
                selectedPlate.anchoredPosition = neighbor.anchoredPosition = overlap;
                Invoke(view, "SeparateNameplates");
                Check(Vector2.Distance(selectedPlate.anchoredPosition, overlap) < 1f &&
                    Vector2.Distance(neighbor.anchoredPosition, selectedPlate.anchoredPosition) > 40f,
                    "Overlapping nameplates must separate while the selected enemy retains priority.");
                var hp = Read<Dictionary<string, long>>(view, "_unitHp");
                long previousHp = hp[second];
                try
                {
                    hp[second] = 0;
                    Invoke(view, "RebuildInputButtons");
                    Invoke(view, "RefreshReferenceHealth");
                    Check(Read<string>(view, "_target") == first && !targetButtons[second].interactable &&
                        Read<GameObject>(huds[first], "TargetMark").activeSelf && !Read<GameObject>(huds[second], "TargetMark").activeSelf,
                        "A defeated selection must transfer the lock to a living enemy.");
                }
                finally { hp[second] = previousHp; }
            }
            finally
            {
                Write(view, "_control", previousControl);
                Write(view, "_target", previousTarget);
                Write(view, "_fallback", previousFallback);
                Invoke(view, "ClearInputButtons");
                Invoke(view, "RefreshReferenceHealth");
                page.anchorMin = originalAnchorMin;
                page.anchorMax = originalAnchorMax;
                page.sizeDelta = originalSize;
                page.anchoredPosition = originalPosition;
                Invoke(view, "UpdateBattleDesignLayout");
            }
        }

        private static void VerifyInkLayers(BattleView view, string actor)
        {
            var camera = Read<Camera>(view, "_battleCamera");
            foreach (var unit in Read<IDictionary>(view, "_unitVisuals").Values)
            {
                var body = Read<Transform>(unit, "Body");
                var renderer = Read<Renderer>(unit, "Renderer");
                var motion = Read<Transform>(unit, "Sphere");
                var cast = Read<Transform>(unit, "CastRoot");
                var leftToe = Read<Transform>(unit, "LeftToe");
                var rightToe = Read<Transform>(unit, "RightToe");
                var shadow = Read<Transform>(unit, "FootShadow");
                Check(shadow != null, "Ground and flying units need a shadow.");
                if (leftToe != null && rightToe != null)
                {
                    float toeHeight = Mathf.Min(motion.InverseTransformPoint(leftToe.position).y,
                        motion.InverseTransformPoint(rightToe.position).y);
                    Check(Mathf.Abs(shadow.localPosition.y - toeHeight) < .06f,
                        "The entry shadow must touch the lower shoe: " + Read<string>(unit, "UnitId"));
                }
                else Check(shadow.localPosition.sqrMagnitude < .04f, "Flying shadows must remain on the floor.");
                var hit = Read<Transform>(unit, "ReactionRoot");
                var control = Read<Transform>(unit, "ControlRoot");
                Check(renderer is SkinnedMeshRenderer || renderer is MeshRenderer,
                    "Each battle unit must use an available 3D model renderer.");
                Check(body.parent == cast && cast.parent == hit && hit.parent == control && control.parent == motion,
                    "Control, hit reaction and casting must have independent transform ownership.");
                Check(renderer.bounds.size.y > 0f, "A 3D battle model must have nonempty bounds.");
                foreach (var material in renderer.sharedMaterials)
                    Check(material != null && material.mainTexture != null && !material.IsKeywordEnabled("_EMISSION"),
                        "Battle model materials must have visible textures without white emission.");
                var facing = body.Find("ModelFacing");
                Check(facing != null && Quaternion.Angle(facing.localRotation, Quaternion.Euler(0f,
                    RestingYaw(unit), 0f)) < .1f, "The model must start with its team's entry facing.");
                Check(Read<UnityEngine.Playables.PlayableGraph>(unit, "AttackGraph").IsValid(),
                    "The 3D model must have an attack animation playable.");
            }
        }

        private static void VerifyAttackAnimationSelection(BattleView view, string actor)
        {
            var unit = Unit(view, actor);
            var clip = Read<UnityEngine.Animations.AnimationClipPlayable>(unit, "AttackClip");
            var mixer = Read<UnityEngine.Animations.AnimationMixerPlayable>(unit, "AttackMixer");
            var output = Read<UnityEngine.Animations.AnimationPlayableOutput>(unit, "AttackOutput");
            float time = Read<float>(view, "_presentationTime");
            float clipDuration = Read<float>(unit, "AttackClipDuration");
            Check(clip.IsValid(), "The main character needs a valid battle animation.");
            try
            {
                foreach (bool basic in new[] { true, false })
                foreach (float duration in new[] { 1f, .12f })
                {
                    Invoke(view, "StopCharacterAttack", unit);
                    Write(view, "_presentationTime", time);
                    Write(unit, "IsBasicAttack", basic);
                    Invoke(view, "PlayCharacterAttack", unit, duration * .25f, time + duration);
                    clip = Read<UnityEngine.Animations.AnimationClipPlayable>(unit, "AttackClip");
                    clipDuration = Read<float>(unit, "AttackClipDuration");
                    Check(output.GetSourcePlayable().GetHandle().Equals(mixer.GetHandle()) &&
                        mixer.GetInput(1).GetHandle().Equals(clip.GetHandle()),
                        "Attack and skill must blend the character's own skeleton animation with idle.");
                    Check(Read<bool>(unit, "IsBasicAttack") == basic, "Attack type must survive motion setup.");
                    double previous = -1;
                    foreach (float progress in new[] { 0f, .25f, .5f, .75f, .90f, .99f, 1f })
                    {
                        Write(view, "_presentationTime", time + duration * progress);
                        Invoke(view, "UpdateCharacterAnimations");
                        double current = clip.GetTime();
                        Check(current >= previous && current <= clipDuration + .002,
                            "Every attack must advance through the full clip, including the strike and follow-through.");
                        if (progress == .25f)
                            Check(Math.Abs(current - clipDuration * Read<float>(unit, "AttackClipReleaseNormalized")) < .002,
                                "The authored strike frame must coincide with projectile release, regardless of attack speed.");
                        if (progress == 0f || progress == 1f)
                            Check(Math.Abs(current - clipDuration * progress) < .002, "Both clip endpoints must play.");
                        if (progress == .90f)
                            Check(mixer.GetInputWeight(1) > 0f && mixer.GetInputWeight(1) < .95f,
                                "Idle must blend in while the authored recovery is still moving.");
                        previous = current;
                    }
                    Invoke(view, "FinishCharacterAttack", unit);
                    Write(view, "_presentationTime", time + duration + .07f);
                    Invoke(view, "UpdateCharacterAnimations");
                    Check(Math.Abs(clip.GetTime() - clipDuration) < .002 &&
                        mixer.GetInputWeight(1) == 0f,
                        "After the final frame the attack must yield fully to idle without replaying a held pose.");
                    Write(view, "_presentationTime", time + duration + .2f);
                    Invoke(view, "UpdateCharacterAnimations");
                    Check(!Read<bool>(unit, "AttackPlaying") && mixer.GetInputWeight(1) == 0f,
                        "A finished attack must return to idle.");
                }

                Write(view, "_presentationTime", time);
                Invoke(view, "PlayCharacterAttack", unit, .2f, time + 1f);
                clip = Read<UnityEngine.Animations.AnimationClipPlayable>(unit, "AttackClip");
                Write(view, "_presentationTime", time + .4f);
                Invoke(view, "UpdateCharacterAnimations");
                var bones = Read<Array>(unit, "CastBones");
                var rotations = new List<Quaternion>();
                foreach (var pose in bones) rotations.Add(Read<Transform>(pose, "Bone").localRotation);
                Invoke(view, "UpdateCharacterAnimations");
                for (int i = 0; i < bones.Length; i++)
                    Check(Quaternion.Angle(rotations[i], Read<Transform>(bones.GetValue(i), "Bone").localRotation) < .1f,
                        "Skill offsets must not accumulate over the sampled animation.");
                double cancelledAt = clip.GetTime();
                Invoke(view, "FinishCharacterAttack", unit);
                Write(view, "_presentationTime", time + .47f);
                Invoke(view, "UpdateCharacterAnimations");
                Check(Math.Abs(clip.GetTime() - cancelledAt) < .002 && mixer.GetInputWeight(1) < .9f,
                    "An interrupted attack must fade from its current frame, not jump to the clip end.");
            }
            finally
            {
                Invoke(view, "StopCharacterAttack", unit);
                Write(view, "_presentationTime", time);
            }
        }

        private static void VerifyCharacterCastTurning(BattleView view, string actor, string left, string center)
        {
            var unit = Unit(view, actor);
            var facing = Read<Transform>(unit, "ModelFacing");
            var pivot = facing.localPosition;
            var home = Read<Vector3>(unit, "Home");
            var bones = Read<Array>(unit, "CastBones");
            Check(bones.Length == 5, "The current model needs chest and arm bones for its cast pose.");
            float time = Read<float>(view, "_presentationTime");
            var aim = typeof(BattleView).GetMethod("AimCharacterAttack", BindingFlags.Static | BindingFlags.NonPublic);
            var sphere = Read<Transform>(unit, "Sphere");
            var enemy = Unit(view, left);
            var enemySphere = Read<Transform>(enemy, "Sphere");
            var enemyStart = enemySphere.position;
            var previousTarget = Read<object>(unit, "MeleeTarget");
            float FacingTo(Transform target)
            {
                var offset = sphere.InverseTransformDirection(target.position - sphere.position);
                return Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
            }
            try
            {
                enemySphere.position = sphere.position + sphere.TransformDirection(new Vector3(-1f, 1f, 0f));
                foreach (string id in new[] { left, center, actor })
                {
                    var targets = Invoke(view, "CollectActionTargets", new BattleEvent { ActorId = actor, TargetId = id });
                    aim.Invoke(null, new[] { unit, targets });
                    float yaw = Read<float>(unit, "AttackTargetYaw");
                    float expected = id == actor ? RestingYaw(unit) : FacingTo(Read<Transform>(Unit(view, id), "Sphere"));
                    Check(Mathf.Abs(Mathf.DeltaAngle(yaw, expected)) < .1f,
                        "Aim must follow the current world position of the selected target.");
                }
                foreach (bool basic in new[] { true, false })
                {
                    Invoke(view, "StopCharacterAttack", unit);
                    Write(unit, "MeleeTarget", enemy);
                    Write(view, "_presentationTime", time);
                    Write(unit, "IsBasicAttack", basic);
                    Invoke(view, "PlayCharacterAttack", unit, .2f, time + .6f);
                    Write(view, "_presentationTime", time + .13f);
                    Invoke(view, "UpdateCharacterAnimations");
                    float turned = Mathf.Abs(Mathf.DeltaAngle(Read<float>(unit, "AttackStartYaw"), Read<float>(unit, "FacingYaw")));
                    float requested = Mathf.Abs(Mathf.DeltaAngle(Read<float>(unit, "AttackStartYaw"), FacingTo(enemySphere)));
                    Check(turned <= requested + .1f, "An approaching fighter must turn toward its opponent without overshoot.");
                    if (!basic)
                    {
                        foreach (var pose in bones)
                        {
                            var bone = Read<Transform>(pose, "Bone");
                            float angle = Quaternion.Angle(bone.localRotation, Read<Quaternion>(pose, "Rest"));
                            if (bone.name == "mixamorig:Spine2") Check(angle > 3f, "Skills must animate the chest.");
                            if (bone.name == "mixamorig:RightArm" || bone.name == "mixamorig:LeftArm")
                                Check(angle > 15f, "Skills must animate both upper arms.");
                        }
                    }
                    Check(facing.localPosition == pivot && Read<Vector3>(unit, "Home") == home,
                        "Turning must pivot in place, without moving the formation slot.");
                    Write(view, "_presentationTime", time + .2f);
                    Invoke(view, "UpdateCharacterAnimations");
                    Check(Mathf.Abs(Mathf.DeltaAngle(Read<float>(unit, "FacingYaw"),
                        Read<float>(unit, "AttackTargetYaw"))) < .1f,
                        "The character must face the target at melee contact.");
                }

                // 在半转身状态接续极短动作，首帧不能瞬间跳回默认角度。
                Write(view, "_presentationTime", time + .13f);
                Invoke(view, "UpdateCharacterAnimations");
                var previous = facing.localRotation;
                Invoke(view, "PlayCharacterAttack", unit, .02f, time + .29f);
                Invoke(view, "UpdateCharacterAnimations");
                Check(Quaternion.Angle(previous, facing.localRotation) < .1f,
                    "Rapid chained casts must inherit the previous visible facing.");
                Write(view, "_presentationTime", time + .24f);
                Invoke(view, "UpdateCharacterAnimations");
                previous = facing.localRotation;
                Invoke(view, "FinishCharacterAttack", unit);
                Invoke(view, "UpdateCharacterAnimations");
                Check(Quaternion.Angle(previous, facing.localRotation) < .1f,
                    "Cancellation must begin recovery from the current pose without a snap.");
                Write(view, "_presentationTime", time + .5f);
                Invoke(view, "UpdateCharacterAnimations");
                Check(Mathf.Abs(Mathf.DeltaAngle(FacingTo(enemySphere), Read<float>(unit, "FacingYaw"))) < .1f &&
                    !Read<bool>(unit, "AttackPlaying"), "After cancellation the fighter must keep facing its opponent.");
                Invoke(view, "StopCharacterAttack", unit);
                foreach (var pose in bones)
                    Check(Quaternion.Angle(Read<Transform>(pose, "Bone").localRotation,
                        Read<Quaternion>(pose, "Rest")) < .1f, "Stopping must clear all procedural bone offsets.");
            }
            finally
            {
                enemySphere.position = enemyStart;
                Write(unit, "MeleeTarget", previousTarget);
                Invoke(view, "StopCharacterAttack", unit);
                Write(view, "_presentationTime", time);
            }
        }

        private static void VerifyIdleStunPrompt(BattleView view, string player, string enemy)
        {
            Write(view, "_automatic", false);
            var detail = Read<TMP_Text>(view, "_basicActionDetail");
            var hud = Read<IDictionary>(view, "_referenceUnitHuds")[player];
            var badge = Read<RectTransform>(hud, "StatusRoot").gameObject;
            var effects = Read<HashSet<GameObject>>(view, "_transientEffects");
            int Imprints() => effects.Count(effect => effect != null && effect.name == "StatusImpact-Stun");
            void CheckPrompt(bool stunned)
            {
                Invoke(view, "UpdateCommandState", Time.realtimeSinceStartupAsDouble);
                Invoke(view, "RefreshReferenceHealth");
                Check(badge.activeInHierarchy == stunned && detail.text == (stunned ? "眩晕中" : "点击出手"),
                    "An idle manual player must see the stun on both the overhead HUD and attack button until removal.");
            }
            var applied = new BattleEvent { Type = BattleEventType.StatusApplied, ActorId = enemy,
                TargetId = player, StatusType = StatusType.Stun, StatusInstanceId = 77101, StatusVersion = 1 };
            CheckPrompt(false);
            int before = Imprints();
            Invoke(view, "DispatchEvent", applied);
            CheckPrompt(true);
            applied.StatusVersion++;
            Invoke(view, "DispatchEvent", applied);
            CheckPrompt(true);
            Check(Imprints() == before + 1, "Entering stun must show one impact without repeating it on refresh.");
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusRemoved,
                TargetId = player, StatusInstanceId = applied.StatusInstanceId, StatusVersion = applied.StatusVersion });
            CheckPrompt(false);

            var savedTime = Read<float>(view, "_presentationTime");
            var epoch = Read<float>(view, "_timelineEpoch");
            try
            {
                var snapshot = new BattleCreatedNtf { CurrentMs = 1000 };
                snapshot.Statuses.Add(new BattleStatusView { InstanceId = 77102, Version = 2, StatusId = "2",
                    UnitId = player, ExpireMs = 3000 });
                snapshot.Statuses.Add(new BattleStatusView { InstanceId = 77103, Version = 1, StatusId = "3",
                    UnitId = player, ExpireMs = 4000 });
                Write(view, "_timelineEpoch", savedTime - 1f);
                Invoke(view, "RestoreSnapshotStatuses", snapshot);
                Invoke(view, "RefreshReferenceHealth");
                var seal = badge.transform.Find("Silence");
                var dot = badge.transform.Find("Dot");
                var basic = Read<BattleControl>(view, "_control").BasicSkill;
                var buttons = Read<List<Button>>(view, "_attackButtons");
                Check(seal.gameObject.activeInHierarchy && dot.gameObject.activeInHierarchy &&
                    seal.GetComponentInChildren<TMP_Text>().text == "沉默" &&
                    seal.Find("Icon").GetComponent<Image>().sprite != dot.Find("Icon").GetComponent<Image>().sprite &&
                    (string)Invoke(view, "NextAutomaticSkill") == basic &&
                    buttons.Where(b => b.name != "Attack-" + basic).All(b => !b.interactable),
                    "Snapshot silence and DOT need distinct badges and a basic-only skill rotation.");
                Write(view, "_presentationTime", savedTime + 1f);
                Invoke(view, "RefreshReferenceHealth");
                Check(Mathf.Abs(seal.Find("TimeLeft").GetComponent<Image>().fillAmount - .5f) < .01f,
                    "An idle unit must show the remaining server time.");
                void Remove(ulong version) => Invoke(view, "DispatchEvent", new BattleEvent {
                    Type = BattleEventType.StatusRemoved, TargetId = player, StatusInstanceId = 77102, StatusVersion = version });
                Remove(1);
                Invoke(view, "RefreshReferenceHealth");
                Check(seal.gameObject.activeSelf, "An older removal must preserve refreshed silence.");
                Remove(2);
                Invoke(view, "RefreshReferenceHealth");
                Check(!seal.gameObject.activeSelf && dot.gameObject.activeSelf &&
                    (string)Invoke(view, "NextAutomaticSkill") != basic,
                    "Releasing silence must restore active skills and leave the independent DOT visible.");
            }
            finally
            {
                Invoke(view, "ClearStatusMarkers");
                Write(view, "_presentationTime", savedTime);
                Write(view, "_timelineEpoch", epoch);
                Invoke(view, "RefreshReferenceHealth");
            }
        }

        private static void VerifyAttackLabels(BattleView view, string actor, string target)
        {
            Invoke(view, "RecordReferenceEvent", new BattleEvent { Type = BattleEventType.SkillUsed,
                ActorId = actor, TargetId = target, SkillId = "basic-test", BasicAttack = true });
            var log = Read<Queue<string>>(view, "_referenceLog");
            Check(string.Join("|", log).Contains("普攻"), "Basic attacks must be labelled as basic attacks.");
            Invoke(view, "RecordReferenceEvent", new BattleEvent { Type = BattleEventType.SkillUsed,
                ActorId = actor, TargetId = target, SkillId = "skill-test", BasicAttack = false });
            Check(string.Join("|", log).Contains("技能"), "Skills must be labelled separately.");
            Check(Array.TrueForAll(view.GetComponentsInChildren<UnityEngine.UI.Button>(true),
                button => !button.name.StartsWith("SkillSlot", StringComparison.Ordinal)),
                "Automatic battle must not show decorative skill buttons with no casting or cooldown action.");
        }

        public static string VerifyAutomaticSkillRotation()
        {
            const string actor = "rotation-actor", enemy = "rotation-enemy", battle = "rotation-test";
            var root = new GameObject("IsolatedSkillRotation");
            root.SetActive(false);
            try
            {
                var view = root.AddComponent<BattleView>();
                var net = root.AddComponent<NetworkManager>();
                var socket = new XiuXian.Editor.ImmortalV3IntegrationCheck.Socket();
                Write(net, "_transport", socket);
                Write(view, "_battleConnection", net);
                Write(view, "_battleId", battle);
                Write(view, "_registered", true);
                Write(view, "_hasBattleSession", true);
                Invoke(view, "ResetBattleInput");
                Check(Read<bool>(view, "_automatic"), "A new battle must start in automatic mode.");
                var hp = Read<Dictionary<string, long>>(view, "_unitHp");
                hp[actor] = hp[enemy] = 100;
                Write(view, "_target", enemy);
                var control = new BattleControl { UnitId = actor, BasicSkill = "1" };
                Write(view, "_control", control);

                void Observe(BattleEventType type, string unit, string skill) =>
                    Invoke(view, "ObserveSkillRotation", new BattleEvent { Type = type, ActorId = unit,
                        SkillId = skill, BasicAttack = skill == "1" });

                void Expect(string skill, bool accepted = true, bool early = false)
                {
                    Write(view, "_readyAt", 0d);
                    int sent = socket.Sent.Count;
                    Invoke(view, "UpdateBattleInput");
                    Invoke(view, "UpdateBattleInput");
                    var req = Read<BattleInputReq>(view, "_pendingInput");
                    Check(socket.Sent.Count == sent + 1 && socket.Sent[sent] == "BattleInputReq" &&
                        req?.SkillId == skill && req.Sequence == (ulong)sent + 1,
                        $"Input {sent + 1} expected {skill}, received {req?.SkillId}.");
                    if (skill == "3") Check(req.TargetId == enemy, "Single-target skills must follow the lock.");
                    if (skill == "2" || skill == "4") Check(req.TargetId == "", "Area and heal skills must use server targeting.");
                    Observe(BattleEventType.ActionStarted, enemy, "1");
                    if (accepted)
                    {
                        Observe(BattleEventType.ActionStarted, actor, skill);
                        Observe(BattleEventType.SkillUsed, actor, skill);
                    }
                    long now = (long)req.Sequence * 1000;
                    Invoke(view, "OnInputAck", new BattleInputAck { BattleId = battle, UnitId = actor,
                        Sequence = req.Sequence, CurrentMs = now, ReadyMs = accepted || early ? now + 500 : now,
                        Code = accepted ? XiuXian.Actv.ErrCode.Ok : XiuXian.Actv.ErrCode.InvalidBattleRequest });
                }

                Expect("1"); // No equipped active skills.
                var updated = control.Clone();
                updated.ActiveSkills.Add(new[] { "2", "3", "4" });
                Invoke(view, "ApplyControlUpdate", new BattleEvent { UpdatedControl = updated });
                foreach (string skill in new[] { "2", "3", "4", "2", "3", "1", "2", "3", "4" }) Expect(skill);
                Invoke(view, "ResetSkillRotation");
                Expect("2", false, true); // Shared action interval has not elapsed.
                Expect("2", false);
                Expect("3", false);
                Expect("4", false);
                Expect("1");
                Expect("2");
                return $"PASS: {socket.Sent.Count} battle inputs, skill rotation, action cooldowns, server rejection and basic fallback.";
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void VerifyGrantInputCooldown(BattleView view, string actor)
        {
            const string battleId = "grant-cooldown-validation";
            var control = new BattleControl { UnitId = actor, BasicSkill = "1", LastInputSequence = 3 };
            var grant = new BattleEvent { Type = BattleEventType.GrantApplied, Sequence = 45, ElapsedMs = 1960,
                ActorId = actor, TargetId = actor, UpdatedControl = control.Clone() };
            grant.UpdatedControl.ActiveSkills.Add("3");
            var clock = Read<float>(view, "_timelineEpoch");
            var accepted = Read<bool>(view, "_startAckAccepted");
            var rejected = Read<bool>(view, "_battleResponseRejected");
            try
            {
                Write(view, "_battleId", battleId);
                Write(view, "_startAckAccepted", true);
                Write(view, "_battleResponseRejected", false);
                Write(view, "_control", control);
                Invoke(view, "OnBattleAction", new BattleActionNtf { BattleId = battleId, Event = grant });
                Check(Read<BattleControl>(view, "_control").ActiveSkills.Contains("3"),
                    "Grant controls must apply at packet receipt, before visual playback.");
                Write(view, "_pendingInput", new BattleInputReq { UnitId = actor, Sequence = 4 });
                Invoke(view, "OnInputAck", new BattleInputAck { BattleId = battleId, UnitId = actor,
                    Sequence = 4, CurrentMs = 2048, ReadyMs = 2628 });
                var deadline = Read<double>(view, "_readyAt");
                Check(Math.Abs(deadline - Read<double>(view, "_readySampleAt") - .580) < .001,
                    "An accepted normal attack must use the full server interval.");
                Invoke(view, "DispatchEvent", grant);
                var oldSnapshot = new BattleCreatedNtf { CurrentMs = 2000 };
                oldSnapshot.Controls.Add(grant.UpdatedControl.Clone());
                Invoke(view, "RestoreInputSnapshot", oldSnapshot);
                Check(Read<double>(view, "_readyAt") == deadline,
                    "Playing an earlier grant or receiving an earlier snapshot must preserve the newer attack cooldown.");

                var faster = grant.Clone();
                faster.Sequence++;
                faster.ElapsedMs = 2100;
                faster.UpdatedControl.LastInputSequence = 4;
                faster.UpdatedControl.NextReadyMs = 2310;
                Invoke(view, "OnBattleAction", new BattleActionNtf { BattleId = battleId, Event = faster });
                Check(Math.Abs(Read<double>(view, "_readyAt") - Read<double>(view, "_readySampleAt") - .210) < .001,
                    "A later speed grant must shorten the current cooldown to the server's revised deadline.");
                Write(view, "_pendingInput", new BattleInputReq { UnitId = actor, Sequence = 5 });
                Invoke(view, "OnInputAck", new BattleInputAck { BattleId = battleId, UnitId = actor,
                    Sequence = 5, CurrentMs = 2140, ReadyMs = 2310, Code = XiuXian.Actv.ErrCode.InvalidBattleRequest });
                Check(Read<bool>(view, "_fallback") && Read<BattleInputReq>(view, "_pendingInput") == null &&
                    Math.Abs(Read<double>(view, "_readyAt") - Read<double>(view, "_readySampleAt") - .170) < .001,
                    "A rejected request must honor the server's remaining cooldown and release the pending input.");
            }
            finally
            {
                var playback = Read<Coroutine>(view, "_playRoutine");
                if (playback != null) view.StopCoroutine(playback);
                Write(view, "_playRoutine", null);
                Read<List<BattleEvent>>(view, "_events").Clear();
                Write(view, "_timelineEpoch", clock);
                Write(view, "_startAckAccepted", accepted);
                Write(view, "_battleResponseRejected", rejected);
                Write(view, "_battleId", "");
                Write(view, "_localDamageUnitId", null);
                Invoke(view, "ResetBattleInput");
            }
        }

        private static void VerifyControlState(BattleView view, string actor)
        {
            foreach (var created in Read<IDictionary>(view, "_unitVisuals").Values)
            {
                Check(!Read<bool>(created, "IsStunned"), "New units must not start stunned.");
                var prepared = Read<SpriteRenderer[]>(created, "StunStars");
                Check(prepared != null && prepared.Length > 0,
                    "Stun stars must be prepared when the unit is created, before its first control event.");
                RequireControlStars(created, prepared, false);
            }

            var unit = Unit(view, actor);
            var stars = (SpriteRenderer[])Read<SpriteRenderer[]>(unit, "StunStars").Clone();
            float time = Read<float>(view, "_presentationTime");
            try
            {
                Invoke(view, "PlayCharacterAttack", unit, .1f, time + 2f);
                RequireScheduledAttack(unit, time, time + .1f, time + 2f);
                // 使用真实跳过事件进入控制状态，不伪造缺少 motion window 的 SkillUsed。
                Invoke(view, "DispatchEvent", new BattleEvent
                {
                    Type = BattleEventType.ActionSkipped, Action = 790, ActorId = actor, Reason = BattleEventReason.Stunned,
                });
                Invoke(view, "UpdateUnitControlVisuals");
                Invoke(view, "UpdateCharacterAnimations");
                Invoke(view, "UpdateUnitControlStars");
                Check(Read<bool>(unit, "IsStunned"), "A stun ActionSkipped event must enter the control state.");
                RequireControlStars(unit, stars, true);
                RequireScheduledAttack(unit, time, time + .1f, time + 2f);

                Invoke(view, "DispatchEvent", new BattleEvent
                {
                    Type = BattleEventType.ActionSkipped, Action = 791, ActorId = actor, Reason = BattleEventReason.Unspecified,
                });
                Invoke(view, "UpdateUnitControlVisuals");
                Invoke(view, "UpdateCharacterAnimations");
                Invoke(view, "UpdateUnitControlStars");
                Check(!Read<bool>(unit, "IsStunned"), "A non-stun skipped action must clear the stun presentation.");
                RequireControlStars(unit, stars, false);
                RequireScheduledAttack(unit, time, time + .1f, time + 2f);
            }
            finally
            {
                Invoke(view, "SetUnitStunned", unit, false);
                Invoke(view, "FinishCharacterAttack", unit);
                try
                {
                    // 仅推进隔离视图的表现时钟，让施法层回到待机；不改全局 Time。
                    Write(view, "_presentationTime", time + 1f);
                    Invoke(view, "UpdateCharacterAnimations");
                }
                finally
                {
                    Write(view, "_presentationTime", time);
                }
                Invoke(view, "UpdateUnitControlStars");
            }
            Check(!Read<bool>(unit, "AttackPlaying"), "The isolated control test must finish its attack before other regressions.");
        }

        private static void VerifyServerEventAlignment(BattleView view, string actor)
        {
            // 回合 DOT 在行动开始时结算，携带当前 action 与原技能 ID，但不是这次攻击的命中。
            Invoke(view, "RecordTimelineMarker", new BattleEvent { Type = BattleEventType.ActionStarted,
                Action = 990, ElapsedMs = 10, ActorId = actor });
            Invoke(view, "RecordTimelineMarker", new BattleEvent { Type = BattleEventType.Damage,
                Action = 990, ElapsedMs = 10, ActorId = "source", TargetId = actor,
                SkillId = "dot-skill", StatusInstanceId = 101 });
            Invoke(view, "RecordTimelineMarker", new BattleEvent { Type = BattleEventType.SkillUsed,
                Action = 990, ElapsedMs = 10, ActorId = actor, StartMs = 10, ImpactMs = 12, EndMs = 14 });
            Invoke(view, "RecordTimelineMarker", new BattleEvent { Type = BattleEventType.Damage,
                Action = 990, ElapsedMs = 12, ActorId = actor, SkillId = "attack" });
            var planner = Read<BattleTimelinePlanner>(view, "_timelinePlanner");
            Check(planner.TryGetActionWindow(990, out var window) && window.ImpactTick == 12,
                "Periodic damage must not replace the attack impact tick.");

            var unit = Unit(view, actor);
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusApplied,
                TargetId = actor, StatusType = StatusType.Stun, StatusInstanceId = 201, StatusVersion = 1 });
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusApplied,
                TargetId = actor, StatusType = StatusType.Stun, StatusInstanceId = 201, StatusVersion = 2 });
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusApplied,
                TargetId = actor, StatusType = StatusType.Stun, StatusInstanceId = 202, StatusVersion = 1 });
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusRemoved,
                StatusInstanceId = 201, StatusVersion = 1 });
            Check(Read<bool>(unit, "IsStunned"), "A stale removal must not remove a refreshed stun.");
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusRemoved,
                StatusInstanceId = 201, StatusVersion = 2 });
            Check(Read<bool>(unit, "IsStunned"), "A second stun instance must remain active.");
            Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusRemoved,
                StatusInstanceId = 202, StatusVersion = 1 });
            Check(!Read<bool>(unit, "IsStunned"), "The final stun removal must clear the visual.");
            foreach (var kind in new[] { StatusType.Silence, StatusType.Dot, StatusType.Hot, StatusType.AttributeModifier })
            {
                ulong id = 300 + (ulong)kind;
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusApplied,
                    TargetId = actor, StatusType = kind, StatusInstanceId = id, StatusVersion = 1 });
                var markers = Read<IDictionary>(view, "_statusMarkers");
                Check(markers.Contains(id), "Status instance must create a persistent visual: " + kind);
                Invoke(view, "DispatchEvent", new BattleEvent { Type = BattleEventType.StatusRemoved,
                    StatusInstanceId = id, StatusVersion = 1 });
                Check(!markers.Contains(id), "Removing a status must remove its visual: " + kind);
            }
        }

        private static void RequireControlStars(object unit, SpriteRenderer[] prepared, bool visible)
        {
            var current = Read<SpriteRenderer[]>(unit, "StunStars");
            Check(current != null && current.Length == prepared.Length, "Control transitions must preserve prepared star instances.");
            for (int i = 0; i < prepared.Length; i++)
                Check(current[i] != null && current[i] == prepared[i] && current[i].sprite != null &&
                    current[i].enabled == visible,
                    "Prepared stun star " + i + " must be reused and " + (visible ? "enabled." : "hidden."));
        }

        private static void RequireScheduledAttack(object unit, float start, float release, float end)
        {
            Check(Read<bool>(unit, "AttackPlaying") && Read<Transform>(unit, "CastRoot") != null,
                "Changing stun presentation must not stop an already-started attack.");
            Check(Mathf.Abs(Read<float>(unit, "AttackBlendStart") - start) < .0001f &&
                Mathf.Abs(Read<float>(unit, "AttackReleaseAt") - release) < .0001f &&
                Mathf.Abs(Read<float>(unit, "AttackBlendEnd") - end) < .0001f,
                "Stun entry/recovery must preserve the exact scheduled start, release and end times.");
        }

        private static void VerifyLowHealth(BattleView view, string id)
        {
            var unit = Unit(view, id);
            // 固定在插值结束后的真实比例，避免刚受击的旧满血显示掩盖端点回归。
            Write(unit, "HealthBarFillRatio", 3f / 1208f);
            var design = Read<RectTransform>(view, "_referenceDesign");
            var scale = design.localScale;
            foreach (float factor in new[] { 1f, .5f })
            {
                design.localScale = scale * factor;
                Invoke(view, "RefreshReferenceHealth");
                var hud = Read<IDictionary>(view, "_referenceUnitHuds")[id];
                var fill = Read<RectTransform>(hud, "Fill");
                var corners = new Vector3[4];
                fill.GetWorldCorners(corners);
                float pixels = Vector2.Distance(RectTransformUtility.WorldToScreenPoint(null, corners[0]),
                    RectTransformUtility.WorldToScreenPoint(null, corners[3]));
                Check(fill.gameObject.activeInHierarchy && pixels >= 1.99f,
                    "Living unit with 3/1208 HP must retain at least 2 screen pixels of fill; got " + pixels + ".");
                var camera = Read<Camera>(view, "_battleCamera");
                var crown = Read<Transform>(unit, "HeadTop").position +
                    Read<Transform>(unit, "Sphere").up * (Read<float>(unit, "CrownHeight") * Read<Vector3>(unit, "BaseScale").y);
                float headPixels = camera.WorldToScreenPoint(crown).y;
                float fillBottomPixels = RectTransformUtility.WorldToScreenPoint(null, corners[0]).y;
                Check(fillBottomPixels > headPixels,
                    "The health bar must project above the visible sprite, not down onto the character's body.");
                var label = Read<TMP_Text>(hud, "Health");
                Check(label.gameObject.activeInHierarchy && label.enabled && label.color.a > 0f &&
                    label.text == $"{3:N0}/{1208:N0}", "Low-health label must display exact HP, not the minimum visual ratio.");
                Check(Read<Dictionary<string, long>>(view, "_unitHp")[id] == 3 &&
                    Read<Dictionary<string, long>>(view, "_unitMaxHp")[id] == 1208,
                    "Minimum visible fill must not alter authoritative health.");
            }
            design.localScale = scale;
        }

        private static void VerifyTargets(BattleView view, string actor, string first, string second, string dead)
        {
            var single = new BattleEvent { ActorId = actor, TargetId = second, Action = 801 };
            RequireTargets(view, single, second);
            var multi = new BattleEvent { ActorId = actor, TargetId = first, Action = 801 };
            multi.TargetIds.Add(new[] { first, first, second, dead, second, "" });
            RequireTargets(view, multi, first, second);
        }

        private static void VerifyTargetCancellation(BattleView view, string actor, string first, string second)
        {
            Invoke(view, "DispatchEvent", new BattleEvent
            {
                Type = BattleEventType.ActionCancelled, Action = 801, ActorId = actor,
                TargetId = first, Reason = BattleEventReason.TargetDead, HpBefore = 0, HpAfter = 0,
            });
            Check(Read<Dictionary<string, long>>(view, "_unitHp")[actor] == 671 &&
                !Read<bool>(Unit(view, actor), "DeathStarted"), "target_dead must not overwrite the live actor's 671 HP.");
            Check(!(bool)Invoke(view, "IsActionAborted", 801UL, actor),
                "One invalid AOE target must not abort the actor's whole action.");
            Check((bool)Invoke(view, "IsTargetActionAborted", 801UL, actor, first) &&
                !(bool)Invoke(view, "IsTargetActionAborted", 801UL, actor, second),
                "Only the cancelled target should be excluded from the in-flight action.");
            var remaining = new BattleEvent { ActorId = actor, TargetId = first, Action = 801 };
            remaining.TargetIds.Add(new[] { first, second, second });
            RequireTargets(view, remaining, second);
        }

        private static void VerifyLethalDamage(BattleView view, string actor, string victim)
        {
            var unit = Unit(view, victim);
            Invoke(view, "PlayCharacterAttack", unit, .1f, Read<float>(view, "_presentationTime") + 1f);
            var facingBeforeDeath = Read<Transform>(unit, "ModelFacing").localRotation;
            var clipBeforeDeath = Read<UnityEngine.Animations.AnimationClipPlayable>(unit, "AttackClip").GetTime();
            Check(Read<bool>(unit, "AttackPlaying"), "Validation requires an active ink casting layer.");
            Invoke(view, "DispatchEvent", new BattleEvent
            {
                Type = BattleEventType.Damage, Action = 802, ActorId = actor, TargetId = victim,
                HpBefore = 200, HpAfter = 0, Amount = 200,
            });
            // 不等待帧或受击协程：血量归零的同一次调用必须停止出手并开始死亡。
            Check(Read<bool>(unit, "DeathStarted") && !Read<bool>(unit, "AttackPlaying"),
                "Lethal Damage must start death and stop attack before DispatchEvent returns.");
            var renderer = Read<Renderer>(unit, "Renderer");
            Check(Quaternion.Angle(facingBeforeDeath, Read<Transform>(unit, "ModelFacing").localRotation) < .1f &&
                Math.Abs(Read<UnityEngine.Animations.AnimationClipPlayable>(unit, "AttackClip").GetTime() - clipBeforeDeath) < .002,
                "Death must preserve the current animation and facing instead of snapping to idle.");
            foreach (var modelRenderer in Read<Renderer[]>(unit, "ModelRenderers"))
                foreach (var material in modelRenderer.sharedMaterials)
                    Check(material.shader.name == "XiuXian/Battle/CharacterFade", "Every model submesh must support actual death fading.");
            bool rendererEnabled = renderer.enabled;
            var lateHit = (IEnumerator)Invoke(view, "FlashHit", unit);
            Check(!lateHit.MoveNext() && renderer.enabled == rendererEnabled,
                "A queued late hit reaction must not restore opacity or replay after death starts.");
            (lateHit as IDisposable)?.Dispose();
            Invoke(view, "RefreshReferenceHealth");
            var hud = Read<IDictionary>(view, "_referenceUnitHuds")[victim];
            Check(Read<RectTransform>(hud, "Fill").sizeDelta.x == 0f &&
                !Read<RectTransform>(hud, "Root").gameObject.activeSelf,
                "Dead units must not retain the living-unit minimum health fill or a visible HUD.");
            RequireTargets(view, new BattleEvent { ActorId = actor, TargetId = victim, Action = 803 });
        }

        private static void RequireTargets(BattleView view, BattleEvent action, params string[] expected)
        {
            var actual = new List<string>();
            foreach (var unit in (IEnumerable)Invoke(view, "CollectActionTargets", action))
                actual.Add(Read<string>(unit, "UnitId"));
            Check(actual.Count == expected.Length && new HashSet<string>(actual).SetEquals(expected),
                "Expected targets [" + string.Join(",", expected) + "]; got [" + string.Join(",", actual) + "].");
        }

        private static object Unit(BattleView view, string id) => Read<IDictionary>(view, "_unitVisuals")[id];
        private static float RestingYaw(object unit) =>
            (float)typeof(BattleView).GetMethod("RestingCharacterYaw", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new[] { unit });
        private static T Read<T>(object target, string name) => (T)target.GetType().GetField(name, Fields).GetValue(target);
        private static void Write(object target, string name, object value) => target.GetType().GetField(name, Fields).SetValue(target, value);
        private static object Invoke(BattleView view, string name, params object[] args)
        {
            try { return typeof(BattleView).GetMethod(name, Fields).Invoke(view, args); }
            catch (TargetInvocationException exception)
            {
                throw new InvalidOperationException(name + " failed during isolated validation.", exception.InnerException);
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private sealed class SavedView
        {
            private readonly BattleView _view;
            private readonly bool _active, _registered, _worldActive, _canBeginBattle;
            private readonly GameObject _world;
            private readonly Dictionary<string, Action<byte[]>> _handlers;
            private readonly Dictionary<string, Action<byte[]>> _savedHandlers = new();

            public SavedView(BattleView view, NetworkManager network)
            {
                _view = view;
                _handlers = Read<Dictionary<string, Action<byte[]>>>(network, "_handlers");
                foreach (string name in BattleMessages)
                    if (_handlers.TryGetValue(name, out var handler)) _savedHandlers.Add(name, handler);
                if (view == null) return;
                _active = view.gameObject.activeSelf;
                _registered = Read<bool>(view, "_registered");
                _world = Read<GameObject>(view, "_worldRoot");
                _worldActive = _world != null && _world.activeSelf;
                _canBeginBattle = Read<bool>(view, "_canBeginBattle");
            }

            public void Suspend()
            {
                if (_view == null) return;
                _view.gameObject.SetActive(false);
                Invoke(_view, "UnregisterNetworkHandlers");
            }

            public void Restore()
            {
                InstanceField.SetValue(null, _view);
                try
                {
                    if (_view == null) return;
                    // 抑制 OnEnable 自动注册，避免原本未注册的断线页面被重置。
                    Write(_view, "_registered", true);
                    _view.gameObject.SetActive(_active);
                    Write(_view, "_registered", false);
                    if (_registered) Invoke(_view, "RegisterNetworkHandlers");
                    if (_world != null) _world.SetActive(_worldActive);
                    Write(_view, "_canBeginBattle", _canBeginBattle);
                }
                finally
                {
                    // 保留原委托本身，也保留原本不存在的 handler；不影响其他消息类型。
                    foreach (string name in BattleMessages)
                    {
                        if (_savedHandlers.TryGetValue(name, out var handler)) _handlers[name] = handler;
                        else _handlers.Remove(name);
                    }
                }
            }
        }
    }
}
