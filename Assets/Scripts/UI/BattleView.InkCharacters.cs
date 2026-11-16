using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private readonly System.Collections.Generic.List<Material> _battleModelMaterials = new();
        private readonly System.Collections.Generic.Dictionary<Material, Shader> _battleModelShaders = new();

        private sealed class CastBonePose
        {
            public Transform Bone;
            public Quaternion Rest;
            public Vector3 Charge;
            public Vector3 Release;
        }

        private static float RestingCharacterYaw(UnitVisual unit) => unit.IsDefender ? 180f : 0f;

        private void ApplyModelTextures(GameObject model, bool defender)
        {
            string diffusePath = defender ? "Characters/MawTextures/MAW_diffuse" :
                "Characters/VampireTextures/Vampire_diffuse";
            string transparentPath = "Characters/VampireTextures/Vampire_diffuse_transparent";
            var diffuse = Resources.Load<Texture2D>(diffusePath);
            var transparent = defender ? null : Resources.Load<Texture2D>(transparentPath);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var source = renderer.sharedMaterials;
                var materials = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    if (source[i] == null) continue;
                    var material = new Material(source[i]);
                    var texture = transparent != null && source[i].name.IndexOf("Transparent", System.StringComparison.OrdinalIgnoreCase) >= 0
                        ? transparent : diffuse;
                    if (texture != null)
                    {
                        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
                        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                    }
                    // FBX 材质默认白色自发光会盖住贴图，关闭后由战斗灯光照亮。
                    material.DisableKeyword("_EMISSION");
                    if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
                    materials[i] = material;
                    _battleModelMaterials.Add(material);
                    _battleModelShaders[material] = material.shader;
                }
                renderer.sharedMaterials = materials;
            }
        }

        private void ReleaseModelMaterials()
        {
            foreach (var material in _battleModelMaterials) if (material != null) Destroy(material);
            _battleModelMaterials.Clear();
            _battleModelShaders.Clear();
        }

        private void WarmupInkCharacterAssets()
        {
            WarmupBattleFeedback();
            LoadAuthoredAnimations();
            // Resolve the three independent foregrounds before combat starts.
            Q.Sprite("battle-player");
            Q.Sprite("battle-enemy-swordsman");
            Q.Sprite("battle-enemy-mage");
            GetInkFxSprite("fx-ring", 100);
            GetInkFxSprite("fx-slash", 101);
            GetInkFxSprite("fx-impact", 102);
            GetOrCreateBeamMaterial();
        }

        private Sprite GetInkFxSprite(string id, int key)
        {
            if (_skillFxSprites.TryGetValue(key, out var cached) && cached != null) return cached;
            var source = Q.Sprite(id);
            if (source == null) return null;
            // Effect motion is authored in world units; normalize imported sprite pixels to height one.
            var sprite = Sprite.Create(source.texture, source.rect, new Vector2(.5f, .5f),
                Mathf.Max(1, source.rect.height), 0, SpriteMeshType.FullRect);
            sprite.name = id + "-world";
            _skillFxSprites[key] = sprite;
            return sprite;
        }

        private UnitVisual CreateInkCharacterVisual(string unitId, bool defender)
        {
            var motion = new GameObject("BattleUnit-" + unitId).transform;
            motion.SetParent(_worldRoot.transform, false);
            var body = new GameObject("Body").transform;
            body.SetParent(motion, false);
            string path = defender ? "Characters/Maw J Laygo@Standing Melee Attack Downward" :
                "Characters/Vampire A Lusth@Double Dagger Stab";
            var prefab = Resources.Load<GameObject>(path);
            if (prefab != null)
            {
                // 我方背对镜头朝敌阵，敌方面向我方；此节点独立于骨骼、受击和控制层。
                var facing = new GameObject("ModelFacing").transform;
                facing.SetParent(body, false);
                float restingYaw = defender ? 180f : 0f;
                facing.localRotation = Quaternion.Euler(0f, restingYaw, 0f);
                var model = Instantiate(prefab, facing);
                model.name = "BattleModel3D";
                ApplyModelTextures(model, defender);
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    var bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    float scale = CharacterNormalizedHeight / Mathf.Max(.01f, bounds.size.y);
                    model.transform.localScale = Vector3.one * scale;
                    bounds = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                    model.transform.position += motion.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                    var unit = new UnitVisual { UnitId = unitId, IsDefender = defender, Sphere = motion,
                        Body = body, Renderer = renderers[0], BaseColor = Color.white,
                        ModelRenderers = renderers,
                        // 按现有片段手部前伸/下劈帧采样标定，发射点不再随前后摇比例漂移。
                        AttackClipReleaseNormalized = defender ? .35f : .40f,
                        ModelFacing = facing, FacingYaw = restingYaw, AttackTargetYaw = restingYaw,
                        BodyBaseLocalRotation = Quaternion.identity, BodyBaseLocalScale = Vector3.one };
                    var clips = System.Array.FindAll(Resources.LoadAll<AnimationClip>(path),
                        clip => !clip.name.StartsWith("__preview__", System.StringComparison.Ordinal));
                    if (clips.Length > 0)
                    {
                        var animator = model.GetComponent<Animator>();
                        if (animator == null) animator = model.AddComponent<Animator>();
                        animator.applyRootMotion = false;
                        unit.AttackGraph = PlayableGraph.Create("BattleAttack-" + unitId);
                        unit.AttackGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                        PrepareAuthoredAnimations(unit, clips[0]);
                        unit.AttackMixer = AnimationMixerPlayable.Create(unit.AttackGraph, 2);
                        unit.AttackGraph.Connect(unit.IdleClip, 0, unit.AttackMixer, 0);
                        unit.AttackGraph.Connect(unit.AttackClip, 0, unit.AttackMixer, 1);
                        unit.AttackMixer.SetInputWeight(0, 1f);
                        unit.AttackMixer.SetInputWeight(1, 0f);
                        unit.AttackOutput = AnimationPlayableOutput.Create(unit.AttackGraph, "BattleAttack", animator);
                        unit.AttackOutput.SetSourcePlayable(unit.AttackMixer);
                        unit.AttackGraph.Play();
                        unit.AttackGraph.Evaluate(0f);
                    }
                    PrepareCharacterCastBones(unit, model);
                    return unit;
                }
                Destroy(facing.gameObject);
            }
            var illustration = body.gameObject.AddComponent<SpriteRenderer>();
            var fallback = new UnitVisual { UnitId = unitId, IsDefender = defender, Sphere = motion,
                Body = body, Renderer = illustration, Illustration = illustration, BaseColor = Color.white,
                BodyBaseLocalRotation = Quaternion.identity };
            UpdateInkCharacterSprite(fallback);
            return fallback;
        }

        private void UpdateInkCharacterSprite(UnitVisual unit)
        {
            if (unit?.Illustration == null) return;
            var sprite = Q.Sprite(unit.IsDefender ? "battle-enemy-swordsman" : "battle-player");
            if (sprite == null) return;
            unit.Illustration.sprite = sprite;
            var bounds = sprite.bounds;
            float scale = CharacterNormalizedHeight / Mathf.Max(.001f, bounds.size.y);
            unit.BodyBaseLocalScale = Vector3.one * scale;
            unit.BodyBaseLocalPosition = new Vector3(-bounds.center.x * scale, -bounds.min.y * scale, 0);
            if (!unit.DeathStarted)
            {
                unit.Body.localPosition = unit.BodyBaseLocalPosition;
                unit.Body.localScale = unit.BodyBaseLocalScale;
            }
        }

        private void PlayCharacterAttack(UnitVisual unit, float secondsUntilRelease, float endTime)
        {
            if (unit == null || unit.DeathStarted) return;
            CapturePoseTransition(unit, Mathf.Min(.08f, Mathf.Max(.008f, secondsUntilRelease * .35f)));
            // 从上一动作当前角度接续，不在高攻速连招开始时强制归零。
            unit.AttackStartYaw = unit.FacingYaw;
            if (unit.IsBasicAttack) unit.MotionStyle = AttackStyle.Basic;
            else if (unit.MotionStyle == AttackStyle.Basic) unit.MotionStyle = AttackStyle.Magic;
            SelectAttackMotion(unit);
            unit.AttackWindupYaw = unit.AttackFollowThroughYaw = unit.AttackTargetYaw;
            unit.AttackRecovering = false;
            unit.AttackBlendStart = PresentationTime;
            unit.AttackReleaseAt = PresentationTime + Mathf.Max(0, secondsUntilRelease);
            unit.AttackBlendEnd = endTime;
            unit.AttackPlaying = true;
            if (unit.AttackGraph.IsValid())
                unit.AttackOutput.SetSourcePlayable(unit.AttackMixer);
        }

        private void FinishCharacterAttack(UnitVisual unit)
        {
            if (unit == null || !unit.AttackPlaying || unit.AttackRecovering) return;
            if (PresentationTime < unit.AttackBlendEnd) CapturePoseTransition(unit, .14f);
            else if (unit.PoseBlend != null) unit.PoseBlend.Active = false;
            // 正常结束停在完整片段末帧；提前取消停在当前帧，再淡出到待机。
            // 必须在缩短动作窗口之前保存，避免取消时突然跳到收招末帧。
            unit.AttackRecoveryClipTime = AttackClipTime(unit);
            unit.AttackRecoveryClipWeight = AttackClipWeight(unit);
            UpdateCharacterFacing(unit);
            unit.FacingRecoverFrom = unit.FacingYaw;
            unit.FacingRecoverAt = PresentationTime;
            unit.AttackRecovering = true;
            unit.AttackBlendEnd = Mathf.Min(unit.AttackBlendEnd, PresentationTime);
        }

        private static void AimCharacterAttack(UnitVisual unit, System.Collections.Generic.List<UnitVisual> targets)
        {
            Vector3 center = Vector3.zero;
            int count = 0;
            foreach (var target in targets)
            {
                if (target == null || target == unit || target.DeathStarted) continue;
                center += target.Home;
                count++;
            }
            unit.AttackTargetYaw = RestingCharacterYaw(unit);
            unit.AttackTurnSign = unit.IsDefender ? -1f : 1f;
            if (count == 0) return; // 自身治疗沿默认朝向施法。
            // 当前阵型用屏幕 XY 排列，将屏幕纵向视作战场纵深来求模型的 Y 轴朝向。
            Vector3 direction = unit.Sphere.InverseTransformDirection(center / count - unit.Home);
            if (direction.sqrMagnitude < .0001f) return;
            float yaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
            unit.AttackTargetYaw += Mathf.DeltaAngle(unit.AttackTargetYaw, yaw);
            if (Mathf.Abs(direction.x) > .01f) unit.AttackTurnSign = Mathf.Sign(direction.x);
        }

        private void UpdateCharacterFacing(UnitVisual unit)
        {
            if (unit.ModelFacing == null) return;
            float restingYaw = RestingCharacterYaw(unit);
            float yaw = restingYaw;
            if (unit.AttackRecovering)
            {
                float settle = Mathf.SmoothStep(0f, 1f, (PresentationTime - unit.FacingRecoverAt) / .14f);
                yaw = Mathf.LerpAngle(unit.FacingRecoverFrom, restingYaw, settle);
            }
            else if (unit.AttackPlaying)
            {
                float windup = Mathf.Max(.001f, unit.AttackReleaseAt - unit.AttackBlendStart);
                // 单次平滑朝向目标并保持到收招，不叠加预转、反摆和提前回正。
                yaw = Mathf.LerpAngle(unit.AttackStartYaw, unit.AttackTargetYaw,
                    Mathf.SmoothStep(0f, 1f, (PresentationTime - unit.AttackBlendStart) / windup));
            }
            unit.FacingYaw = yaw;
            unit.ModelFacing.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static void PrepareCharacterCastBones(UnitVisual unit, GameObject model)
        {
            var poses = new System.Collections.Generic.List<CastBonePose>();
            foreach (var bone in model.GetComponentsInChildren<Transform>(true))
            {
                Vector3 charge, release;
                switch (bone.name)
                {
                    case "mixamorig:Spine2": charge = new Vector3(-7f, -12f, 0f); release = new Vector3(9f, 14f, 0f); break;
                    case "mixamorig:RightArm": charge = new Vector3(-18f, 12f, -24f); release = new Vector3(-32f, -16f, -12f); break;
                    case "mixamorig:LeftArm": charge = new Vector3(-16f, -12f, 22f); release = new Vector3(-26f, 14f, 10f); break;
                    case "mixamorig:RightForeArm": charge = new Vector3(0f, 0f, 18f); release = new Vector3(0f, 0f, -25f); break;
                    case "mixamorig:LeftForeArm": charge = new Vector3(0f, 0f, -18f); release = new Vector3(0f, 0f, 25f); break;
                    default: continue;
                }
                poses.Add(new CastBonePose { Bone = bone, Rest = bone.localRotation, Charge = charge, Release = release });
            }
            unit.CastBones = poses.ToArray();
            unit.PoseBlend = new PoseTransition(model.GetComponentsInChildren<Transform>(true));
        }

        private static void RestoreCharacterCastBones(UnitVisual unit)
        {
            if (unit.CastBones == null) return;
            foreach (var pose in unit.CastBones)
                if (pose.Bone != null) pose.Bone.localRotation = pose.Rest;
        }

        private static void ApplyCharacterCastBones(UnitVisual unit, float charge, float release)
        {
            if (unit.IsBasicAttack || unit.CastBones == null) return;
            // 新动作本身已有完整挥斩，避免叠加旧的手臂旋转破坏作者姿态。
            if (unit.HasAuthoredAction) return;
            foreach (var pose in unit.CastBones)
                if (pose.Bone != null)
                {
                    if (unit.MotionStyle == AttackStyle.Support)
                    {
                        // 辅助施法抬手聚气；减弱底层挥砍，避免治疗也像在攻击队友。
                        Vector3 lift = pose.Bone.name == "mixamorig:RightArm" ? new Vector3(-22f, 8f, -22f)
                            : pose.Bone.name == "mixamorig:LeftArm" ? new Vector3(-22f, -8f, 22f)
                            : pose.Charge * .25f;
                        pose.Bone.localRotation *= Quaternion.Euler(lift * Mathf.Clamp01(charge + release));
                        continue;
                    }
                    // 技能姿态轻量叠加在已采样的完整动画上，不能覆盖挥击骨骼。
                    pose.Bone.localRotation *= Quaternion.Euler(
                        Vector3.Lerp(pose.Charge * charge, pose.Release, release) * .35f);
                }
        }

        private float AttackClipTime(UnitVisual unit)
        {
            if (!unit.AttackPlaying) return 0f;
            if (unit.AttackRecovering) return unit.AttackRecoveryClipTime;
            float release = Mathf.Clamp(unit.AttackReleaseAt, unit.AttackBlendStart, unit.AttackBlendEnd);
            float strike = unit.AttackClipDuration * unit.AttackClipReleaseNormalized;
            float windup = Mathf.Max(.001f, release - unit.AttackBlendStart);
            float recovery = Mathf.Max(.001f, unit.AttackBlendEnd - release);
            float beforeSpeed = strike / windup;
            float afterSpeed = (unit.AttackClipDuration - strike) / recovery;
            // 原片段已有起落节奏，不再强制把首尾速度拉到零而造成每招急加速、急停。
            float strikeSpeed = beforeSpeed + afterSpeed > .001f
                ? 2f * beforeSpeed * afterSpeed / (beforeSpeed + afterSpeed) : 0f;
            if (PresentationTime < release)
                return SamplePoseTime(0f, strike, strike, strikeSpeed * windup,
                    Mathf.InverseLerp(unit.AttackBlendStart, release, PresentationTime));
            return SamplePoseTime(strike, unit.AttackClipDuration, strikeSpeed * recovery, unit.AttackClipDuration - strike,
                unit.AttackBlendEnd <= release ? 1f : Mathf.InverseLerp(release, unit.AttackBlendEnd, PresentationTime));
        }

        private float AttackClipWeight(UnitVisual unit)
        {
            if (!unit.AttackPlaying) return 0f;
            float from = unit.AttackRecovering ? unit.FacingRecoverAt : unit.AttackBlendEnd;
            float weight = unit.AttackRecovering ? unit.AttackRecoveryClipWeight : 1f;
            return weight * (1f - Mathf.SmoothStep(0f, 1f, (PresentationTime - from) / .14f));
        }

        private void UpdateCharacterAnimations()
        {
            foreach (var unit in _unitVisuals.Values)
            {
                if (unit.CastRoot == null || unit.DeathStarted || !unit.Sphere.gameObject.activeInHierarchy) continue;
                float phase = PresentationTime * 1.7f + Mathf.Abs(unit.UnitId.GetHashCode() % 628) * .01f;
                float charge = 0f, release = 0f;
                if (unit.AttackPlaying)
                {
                    float windup = Mathf.Max(.01f, unit.AttackReleaseAt - unit.AttackBlendStart);
                    charge = Mathf.SmoothStep(0, 1, Mathf.Clamp01((PresentationTime - unit.AttackBlendStart) / windup));
                    float released = PresentationTime - unit.AttackReleaseAt;
                    // Release duration follows the server recovery window, so a fast attack
                    // still shows a complete stroke before the next action starts.
                    float recovery = Mathf.Max(.025f, unit.AttackBlendEnd - unit.AttackReleaseAt);
                    float strokeDuration = Mathf.Clamp(recovery * .7f, .025f, .18f);
                    if (released >= 0f) release = Mathf.Sin(Mathf.Clamp01(released / strokeDuration) * Mathf.PI);
                    if (released >= 0f) charge *= 1f - Mathf.SmoothStep(0f, 1f, released / strokeDuration);
                    float settle = 1f - Mathf.SmoothStep(0, 1, Mathf.Clamp01((PresentationTime - unit.AttackBlendEnd) / .14f));
                    charge *= settle;
                    release *= settle;
                    if (settle <= 0f) unit.AttackPlaying = false;
                }
                RestoreCharacterCastBones(unit);
                if (unit.AttackGraph.IsValid())
                {
                    float weight = AttackClipWeight(unit);
                    if (unit.MotionStyle == AttackStyle.Support && !unit.HasAuthoredAction) weight *= .22f;
                    // 使用绝对表现时钟，反复采样不加速；各角色错开呼吸节奏。
                    unit.IdleClip.SetTime(unit.HasAuthoredIdle
                        ? Mathf.Repeat(PresentationTime + Mathf.Abs(unit.UnitId.GetHashCode() % 97) * .019f,
                            unit.IdleClip.GetAnimationClip().length) : 0f);
                    unit.AttackClip.SetTime(AttackClipTime(unit));
                    unit.AttackMixer.SetInputWeight(0, 1f - weight);
                    unit.AttackMixer.SetInputWeight(1, weight);
                    unit.AttackGraph.Evaluate(0f);
                }
                ApplyCharacterCastBones(unit, charge, release);
                UpdateCharacterFacing(unit);
                if (unit.HasAuthoredAction || unit.HasAuthoredIdle)
                {
                    // 骨骼片段已含重心变化，取消旧的整体上下弹跳和左右摆动。
                    unit.CastRoot.localPosition = Vector3.zero;
                    unit.CastRoot.localRotation = Quaternion.identity;
                    ApplyPoseTransition(unit);
                    continue;
                }
                float direction = unit.IsDefender ? -1f : 1f;
                float idle = Mathf.Lerp(1f, .45f, unit.StunPoseWeight);
                // Only a small local casting accent; flight stays inside this unit's formation slot.
                float castLift = unit.IsBasicAttack ? .015f * charge + .025f * release : .035f * charge + .045f * release;
                float accent = unit.HasAuthoredAction ? .2f : .5f;
                unit.CastRoot.localPosition = new Vector3(direction * (unit.IsBasicAttack ? .045f * release : 0f),
                    Mathf.Cos(phase * .82f) * .012f * idle + castLift, 0f) * accent;
                unit.CastRoot.localRotation = Quaternion.Euler(0f, 0f,
                    (Mathf.Sin(phase * .75f) * .8f * idle + direction *
                    (unit.IsBasicAttack ? -1.5f * charge + 3f * release : 1.5f * charge - 2f * release)) * accent);
                ApplyPoseTransition(unit);
            }
        }

        private void StopCharacterAttack(UnitVisual unit)
        {
            if (unit == null) return;
            unit.AttackPlaying = false;
            unit.AttackRecovering = false;
            if (unit.PoseBlend != null) unit.PoseBlend.Active = false;
            unit.FacingYaw = unit.AttackTargetYaw = RestingCharacterYaw(unit);
            if (unit.ModelFacing != null)
                unit.ModelFacing.localRotation = Quaternion.Euler(0f, unit.FacingYaw, 0f);
            if (unit.AttackGraph.IsValid())
            {
                ConnectActionMotion(unit, unit.AttackClip);
                unit.AttackClip.SetTime(0f);
                unit.IdleClip.SetTime(0f);
                unit.AttackMixer.SetInputWeight(0, 1f);
                unit.AttackMixer.SetInputWeight(1, 0f);
                unit.AttackGraph.Evaluate(0f);
            }
            RestoreCharacterCastBones(unit);
            if (unit.CastRoot != null)
            {
                unit.CastRoot.localPosition = Vector3.zero;
                unit.CastRoot.localRotation = Quaternion.identity;
            }
        }

        private static Vector3 UnitHeadPosition(UnitVisual unit)
        {
            if (unit?.Illustration != null)
            {
                var bounds = unit.Illustration.bounds;
                return new Vector3(bounds.center.x, bounds.max.y + .12f, -.65f);
            }
            if (unit?.Renderer != null)
            {
                var bounds = unit.Renderer.bounds;
                return new Vector3(bounds.center.x, bounds.max.y + .12f, -.65f);
            }
            return unit.Sphere.position + Vector3.up * CharacterNormalizedHeight * unit.Sphere.localScale.y;
        }

        private static void SetRendererColor(Renderer renderer, Color color)
        {
            // SpriteRenderer.color preserves the shared unlit material and its alpha blend.
            if (renderer is SpriteRenderer sprite) { sprite.color = color; return; }
            if (renderer == null) return;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_Color", color);
            block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
        }
    }
}
