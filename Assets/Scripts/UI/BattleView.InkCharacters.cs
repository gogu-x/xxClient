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

        // 正交镜头的视线彼此平行，怪物在画面各处都使用同一水平朝向。
        private static float MonsterScreenYaw => 180f + DuelViewAngle.eulerAngles.y;
        private static float RestingCharacterYaw(UnitVisual unit) => unit.IsDefender ? MonsterScreenYaw : 0f;

        private void ApplyModelTextures(GameObject model, bool defender, string modelPath)
        {
            string directory = modelPath.Substring(0, modelPath.LastIndexOf('/') + 1);
            bool atlasMaterial = modelPath == StoneKingModelPath;
            var surface = atlasMaterial ? null : Resources.Load<Shader>("BattleVfx/CombatantSurface");
            var normal = defender ? null : Resources.Load<Texture2D>("Characters/DreyarHero/Dreyar_normal");
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var source = renderer.sharedMaterials;
                var materials = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    if (source[i] == null) continue;
                    var material = new Material(source[i]);
                    // StoneKing's imported material already binds its albedo, normals and metal/smoothness atlas.
                    var diffuse = atlasMaterial ? null :
                        LoadCharacterAsset<Texture2D>(directory + (defender ? source[i].name : "Dreyar_diffuse"));
                    if (surface != null && surface.isSupported)
                    {
                        material.shader = surface;
                        material.SetFloat("_BattlePalette", 0f);
                        if (normal != null) material.SetTexture("_BumpMap", normal);
                    }
                    if (diffuse != null) material.mainTexture = diffuse;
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
            Q.Sprite("battle-player");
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

        private Sprite _portraitQuad;

        private UnitVisual CreateDuelPortrait(string unitId, bool defender, int boss)
        {
            var motion = new GameObject("BattleUnit-" + unitId).transform;
            motion.SetParent(_worldRoot.transform, false);
            var body = new GameObject("DuelPortrait").transform;
            body.SetParent(motion, false);
            if (_portraitQuad == null)
            {
                var white = Texture2D.whiteTexture;
                _portraitQuad = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                    new Vector2(.5f, .5f), white.width, 0, SpriteMeshType.FullRect);
            }
            var face = body.gameObject.AddComponent<SpriteRenderer>();
            face.sprite = _portraitQuad;
            var material = new Material(Resources.Load<Shader>("BattleVfx/DuelPortrait"));
            face.sharedMaterial = material;
            _battleModelMaterials.Add(material);
            var unit = new UnitVisual { UnitId = unitId, IsDefender = defender, Sphere = motion,
                Body = body, Renderer = face, Illustration = face, BaseColor = Color.white,
                BodyBaseLocalRotation = Quaternion.identity };
            SetDuelPortrait(unit, boss);
            UpdateInkCharacterSprite(unit);
            return unit;
        }

        private static void SetDuelPortrait(UnitVisual unit, int boss)
        {
            Sprite art;
            Vector2 center;
            float crop;
            if (unit.IsDefender)
            {
                var path = MonsterModelPath(unit.UnitId, boss);
                var name = path.Substring(path.LastIndexOf('/') + 1);
                if (boss >= 0) name = Bosses[boss].WxModel;
                art = HudArt("CloudGate/Enemies/" + (name == "StoneKing" ? "Brute" : name));
                center = name switch {
                    "Maw" => new Vector2(.43f, .58f), "Parasite" => new Vector2(.52f, .58f),
                    "Goblin" => new Vector2(.45f, .64f), _ => new Vector2(.52f, .70f)
                };
                crop = .57f;
            }
            else
            {
                bool female = PlayerPrefs.GetInt(CharacterPanel.SelectedCharacterKey, 0) == 1;
                art = Resources.Load<Sprite>("UI/RealmMapV1/lobby-avatar-" + (female ? "female" : "male"));
                center = new Vector2(.61f, .63f);
                crop = .70f;
            }
            if (art == null) art = Q.Sprite(unit.IsDefender ? "battle-enemy-mage" : "avatar");
            var mat = unit.Illustration.sharedMaterial;
            var tex = art.texture;
            float span = crop * Mathf.Min(tex.width, tex.height);
            mat.SetTexture("_Portrait", tex);
            mat.SetVector("_Crop", new Vector4(center.x, center.y, span / tex.width, span / tex.height));
            mat.SetColor("_Rim", unit.IsDefender ? EnemyRed : AllyJade);
        }

        private UnitVisual CreateInkCharacterVisual(string unitId, bool defender, int trailBoss = -1, bool walking = false)
        {
            var motion = new GameObject("BattleUnit-" + unitId).transform;
            motion.SetParent(_worldRoot.transform, false);
            var body = new GameObject("Body").transform;
            body.SetParent(motion, false);
            string path = defender ? MonsterModelPath(unitId, trailBoss) : HeroModelPath;
            var prefab = LoadCharacterAsset<GameObject>(path);
            if (prefab != null)
            {
                // 我方背对镜头朝敌阵，敌方面向镜头；此节点独立于骨骼、受击和控制层。
                var facing = new GameObject("ModelFacing").transform;
                facing.SetParent(body, false);
                float restingYaw = defender ? MonsterScreenYaw : 0f;
                facing.localRotation = Quaternion.Euler(0f, restingYaw, 0f);
                var model = Instantiate(prefab, facing);
                model.name = "BattleModel3D";
                ApplyModelTextures(model, defender, path);
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    var clips = LoadCharacterClips(path);
                    var idle = System.Array.Find(clips, clip => clip.name == (defender ? "Idle" : "CastIdle"));
                    idle.SampleAnimation(model, 0f);
                    Bounds bounds = StandingBounds(path, model);
                    float height = defender ? Mathf.Max(bounds.size.y, bounds.size.x / 1.5f) : bounds.size.y;
                    float scale = CharacterNormalizedHeight / Mathf.Max(.01f, height);
                    model.transform.localScale = Vector3.one * scale;
                    model.transform.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) * scale;
                    if (defender && bounds.min.y > .2f * bounds.size.y)
                        model.transform.localPosition += Vector3.up * (CharacterNormalizedHeight * .14f);
                    var unit = new UnitVisual { UnitId = unitId, IsDefender = defender, Sphere = motion,
                        UsesStoneHammer = path == StoneKingModelPath,
                        Body = body, Renderer = renderers[0], BaseColor = Color.white,
                        ModelRenderers = renderers,
                        // 按现有片段手部前伸/下劈帧采样标定，发射点不再随前后摇比例漂移。
                        AttackClipReleaseNormalized = defender ? .35f : .40f,
                        ModelFacing = facing, FacingYaw = restingYaw, AttackTargetYaw = restingYaw,
                        BodyBaseLocalRotation = Quaternion.identity, BodyBaseLocalScale = Vector3.one };
                    if (clips.Length > 0)
                    {
                        var animator = model.GetComponent<Animator>();
                        if (animator == null) animator = model.AddComponent<Animator>();
                        animator.applyRootMotion = false;
                        unit.AttackGraph = PlayableGraph.Create("BattleAttack-" + unitId);
                        unit.AttackGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                        PrepareAuthoredAnimations(unit, clips, walking);
                        unit.AttackMixer = AnimationMixerPlayable.Create(unit.AttackGraph, 4);
                        unit.StrideLength = walking ? .93f : defender ? .95f : 1.49f;
                        unit.AttackGraph.Connect(unit.Locomotion, 0, unit.AttackMixer, 3);
                        unit.AttackGraph.Connect(unit.IdleClip, 0, unit.AttackMixer, 0);
                        unit.AttackGraph.Connect(unit.AttackClip, 0, unit.AttackMixer, 1);
                        unit.AttackGraph.Connect(unit.GuardMotion, 0, unit.AttackMixer, 2);
                        unit.AttackMixer.SetInputWeight(0, 1f);
                        unit.AttackMixer.SetInputWeight(1, 0f);
                        unit.AttackOutput = AnimationPlayableOutput.Create(unit.AttackGraph, "BattleAttack", animator);
                        unit.AttackOutput.SetSourcePlayable(unit.AttackMixer);
                        unit.AttackGraph.Play();
                        unit.AttackGraph.Evaluate(0f);
                    }
                    PrepareCharacterCastBones(unit, model);
                    if (unit.HeadTop != null)
                        unit.CrownHeight = Mathf.Max(0f, model.transform.localPosition.y + bounds.max.y * scale -
                            motion.InverseTransformPoint(unit.HeadTop.position).y);
                    if (!defender) EquipMeleeWeapon(unit);
                    if (trailBoss >= 0)
                    {
                        unit.BaseColor = BossTint(trailBoss);
                        SetUnitColor(unit, unit.BaseColor);
                    }
                    return unit;
                }
                Destroy(facing.gameObject);
            }
            var illustration = body.gameObject.AddComponent<SpriteRenderer>();
            string modelName = path.Substring(path.LastIndexOf('/') + 1);
            illustration.sprite = defender
                ? HudArt("CloudGate/Enemies/" + (path == StoneKingModelPath ? "Brute" : modelName))
                : Q.Sprite("battle-player");
            var fallback = new UnitVisual { UnitId = unitId, IsDefender = defender, Sphere = motion,
                Body = body, Renderer = illustration, Illustration = illustration, BaseColor = Color.white,
                BodyBaseLocalRotation = Quaternion.identity };
            UpdateInkCharacterSprite(fallback);
            return fallback;
        }

        private readonly System.Collections.Generic.Dictionary<string, Bounds> _standingBounds = new();

        private Bounds StandingBounds(string path, GameObject model)
        {
            if (_standingBounds.TryGetValue(path, out var bounds)) return bounds;
            // Import bounds include every animation, including jumps and falls. Fit the actual idle skin.
            var baked = new Mesh();
            bool first = true;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, true);
                var matrix = model.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var part = GeometryUtility.CalculateBounds(baked.vertices, matrix);
                if (first) bounds = part;
                else bounds.Encapsulate(part);
                first = false;
            }
            Destroy(baked);
            _standingBounds.Add(path, bounds);
            return bounds;
        }

        private void EquipMeleeWeapon(UnitVisual unit)
        {
            var hand = unit.StrikeHand;
            if (hand == null) return;
            var index = hand.Find("mixamorig:RightHandIndex1");
            var outer = hand.Find("mixamorig:RightHandPinky1") ?? hand.Find("mixamorig:RightHandRing1");
            if (index == null || outer == null) return;
            var prefab = Resources.Load<GameObject>("BattleWeapons/Axe");
            if (prefab == null) return;
            if (!unit.IsDefender && unit.HasAuthoredAttacks)
            {
                // Sample the closed grip before attaching the axe, while the hand subtree contains only bones.
                unit.AttackMixer.SetInputWeight(0, 0f);
                unit.AttackMixer.SetInputWeight(1, 1f);
                unit.BasicMotion.SetTime(26f / 30f);
                unit.AttackGraph.Evaluate(0f);
                var fingers = System.Array.FindAll(hand.GetComponentsInChildren<Transform>(true),
                    bone => bone != hand && bone.name.StartsWith("mixamorig:RightHand", System.StringComparison.Ordinal));
                unit.AxeGripFingers = System.Array.ConvertAll(fingers, bone => (bone, bone.localRotation));
                unit.BasicMotion.SetTime(0f);
                unit.AttackMixer.SetInputWeight(1, 0f);
                unit.AttackMixer.SetInputWeight(0, 1f);
                unit.AttackGraph.Evaluate(0f);
            }

            // 两副骨架的手掌宽度和手指数量不同。由指根标定握柄，刀刃从虎口伸出。
            var knuckles = (index.localPosition + outer.localPosition) * .5f;
            var across = (index.localPosition - outer.localPosition).normalized;
            var palm = Vector3.Cross(knuckles, across).normalized;
            var thumb = hand.Find("mixamorig:RightHandThumb1");
            if (thumb != null && Vector3.Dot(thumb.localPosition - knuckles, palm) < 0f) palm = -palm;
            var weapon = Instantiate(prefab, hand, false).transform;
            unit.WeaponGrip = weapon;
            float width = Vector3.Distance(index.localPosition, outer.localPosition);
            weapon.localPosition = knuckles + palm * (width * .22f);
            // The FBX cutting edge is on local -X. Orient that side into the authored sweep.
            weapon.localRotation = Quaternion.LookRotation(palm, across) * Quaternion.AngleAxis(198f, Vector3.up);
            // 模型以米制作，场内角色经过身高归一化，两者须使用同一长度比例。
            float scale = CharacterNormalizedHeight * (unit.IsDefender ? .62f : .65f);
            weapon.localScale = new Vector3(1.18f, 1f, 1f) * (scale / Mathf.Max(.001f, Mathf.Abs(hand.lossyScale.x)));
            unit.WeaponHandPosition = weapon.localPosition;
            unit.WeaponHandRotation = weapon.localRotation;
            unit.WeaponHandScale = weapon.localScale;
            unit.WeaponTip = System.Array.Find(weapon.GetComponentsInChildren<Transform>(), bone => bone.name == "WeaponTip");

            unit.WeaponRenderer = weapon.GetComponentInChildren<MeshRenderer>();
            // 受击和死亡会临时更换着色，不能修改其他角色共享的武器材质。
            unit.WeaponMaterials = unit.WeaponRenderer.materials;
            foreach (var material in unit.WeaponMaterials)
            {
                _battleModelMaterials.Add(material);
                _battleModelShaders[material] = material.shader;
            }
            int last = unit.ModelRenderers.Length;
            System.Array.Resize(ref unit.ModelRenderers, last + 1);
            unit.ModelRenderers[last] = unit.WeaponRenderer;
        }

        private void UpdateInkCharacterSprite(UnitVisual unit)
        {
            if (unit?.Illustration == null) return;
            var sprite = unit.Illustration.sprite;
            if (sprite == null) return;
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
            // 保留屏幕上一帧的手腕、肩、重心，从该姿态收势或衔接下一击。
            CapturePoseTransition(unit, PresentationTime < unit.AttackBlendEnd ? .14f : .075f);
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
                center += target.Sphere.position;
                count++;
            }
            unit.AttackTargetYaw = RestingCharacterYaw(unit);
            unit.AttackTurnSign = unit.IsDefender ? -1f : 1f;
            if (count == 0) return; // 自身治疗沿默认朝向施法。
            // 当前阵型用屏幕 XY 排列，将屏幕纵向视作战场纵深来求模型的 Y 轴朝向。
            Vector3 direction = unit.Sphere.InverseTransformDirection(center / count - unit.Sphere.position);
            if (direction.sqrMagnitude < .0001f) return;
            float yaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
            if (unit.UsesStoneHammer && !unit.IsBasicAttack)
            {
                // 锤头落在角色前方，两脚随起势转向目标在地面上的方位。
                if (direction.x * direction.x + direction.z * direction.z > .0001f)
                    unit.AttackTargetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            }
            else if (!unit.IsDefender) unit.AttackTargetYaw += Mathf.DeltaAngle(unit.AttackTargetYaw, yaw);
            if (Mathf.Abs(direction.x) > .01f) unit.AttackTurnSign = Mathf.Sign(direction.x);
        }

        private void UpdateCharacterFacing(UnitVisual unit)
        {
            if (unit.ModelFacing == null) return;
            float restingYaw = RestingCharacterYaw(unit);
            if (!unit.IsDefender && unit.MeleeTarget != null && !unit.MeleeTarget.DeathStarted)
            {
                var direction = unit.Sphere.InverseTransformDirection(unit.MeleeTarget.Sphere.position - unit.Sphere.position);
                if (direction.sqrMagnitude > .0001f)
                {
                    restingYaw = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
                    unit.AttackTargetYaw = restingYaw;
                }
                if (!unit.AttackPlaying && !InStrikingDistance(unit, unit.MeleeTarget) &&
                    unit.MoveVelocity.sqrMagnitude > .0001f)
                {
                    var step = unit.Sphere.InverseTransformDirection(unit.MoveVelocity);
                    restingYaw = Mathf.Atan2(step.x, step.y) * Mathf.Rad2Deg;
                }
            }
            float yaw = Mathf.MoveTowardsAngle(unit.FacingYaw, restingYaw, PresentationDelta * 720f);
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
                    case "head": case "Head": unit.HeadTop = bone; continue;
                    case "chest": case "Torso": unit.Chest = bone; continue;
                    case "pelvis": case "Root": unit.Pelvis = bone; continue;
                    case "Foot.L": unit.LeftToe = bone; continue;
                    case "Foot.R": unit.RightToe = bone; continue;
                    case "forearm.R": case "LowerArm.R": unit.StrikeForearm = bone; continue;
                    case "upper_arm.R": case "UpperArm.R": unit.StrikeArm = bone; continue;
                    case "mixamorig:HeadTop_End":
                        unit.HeadTop = bone;
                        // 模型顶点相对头顶骨骼的帽沿 / 角冠高度，不含举起的手臂和兵器。
                        unit.CrownHeight = model.transform.TransformVector(Vector3.up * (unit.IsDefender ? .51f : .043f)).magnitude;
                        continue;
                    case "mixamorig:Hips": unit.Pelvis = bone; continue;
                    case "hand.R": case "mixamorig:RightHand": unit.StrikeHand = bone; continue;
                    case "mixamorig:LeftUpLeg": unit.LeftThigh = bone; continue;
                    case "mixamorig:RightUpLeg": unit.RightThigh = bone; continue;
                    case "mixamorig:LeftToeBase": unit.LeftToe = bone; continue;
                    case "mixamorig:RightToeBase": unit.RightToe = bone; continue;
                    case "mixamorig:Spine2": unit.Chest = bone; charge = new Vector3(-7f, -12f, 0f); release = new Vector3(9f, 14f, 0f); break;
                    case "mixamorig:RightArm": unit.StrikeArm = bone; charge = new Vector3(-18f, 12f, -24f); release = new Vector3(-32f, -16f, -12f); break;
                    case "mixamorig:LeftArm": charge = new Vector3(-16f, -12f, 22f); release = new Vector3(-26f, 14f, 10f); break;
                    case "mixamorig:RightForeArm": unit.StrikeForearm = bone; charge = new Vector3(0f, 0f, 18f); release = new Vector3(0f, 0f, -25f); break;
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
            float strikeSpeed = beforeSpeed + afterSpeed > .001f
                ? 2f * beforeSpeed * afterSpeed / (beforeSpeed + afterSpeed) : 0f;
            float startTangent = strike, endTangent = unit.AttackClipDuration - strike;
            if (unit.WeightOnWeapon)
            {
                // 把更多时间留给起势和收势；同一条速度曲线连续穿过作者标定的触击帧。
                strikeSpeed = Mathf.Min(strikeSpeed * 1.7f, 2.4f * Mathf.Min(beforeSpeed, afterSpeed));
                startTangent *= .58f;
                endTangent *= .47f;
            }
            if (PresentationTime < release)
                return SamplePoseTime(0f, strike, startTangent, strikeSpeed * windup,
                    Mathf.InverseLerp(unit.AttackBlendStart, release, PresentationTime));
            return SamplePoseTime(strike, unit.AttackClipDuration, strikeSpeed * recovery, endTangent,
                unit.AttackBlendEnd <= release ? 1f : Mathf.InverseLerp(release, unit.AttackBlendEnd, PresentationTime));
        }

        private float AttackClipWeight(UnitVisual unit)
        {
            if (!unit.AttackPlaying) return 0f;
            if (unit.AttackRecovering)
                return unit.AttackRecoveryClipWeight * (1f - Mathf.SmoothStep(0f, 1f,
                    (PresentationTime - unit.FacingRecoverAt) / .14f));
            float tail = Mathf.Min(.24f, Mathf.Max(0f, unit.AttackBlendEnd - unit.AttackReleaseAt) * .5f);
            if (tail <= 0f) return PresentationTime < unit.AttackBlendEnd ? 1f : 0f;
            return Mathf.SmoothStep(0f, 1f, (unit.AttackBlendEnd - PresentationTime) / tail);
        }

        private void UpdateCharacterAnimations()
        {
            foreach (var unit in _unitVisuals.Values)
            {
                ClearAppliedHitPose(unit);
                if (unit.CastRoot == null || unit.DeathStarted || !unit.Sphere.gameObject.activeInHierarchy) continue;
                float phase = PresentationTime * 1.7f + Mathf.Abs(unit.UnitId.GetHashCode() % 628) * .01f;
                float charge = 0f, release = 0f;
                float attackWeight = AttackClipWeight(unit);
                if (unit.AttackPlaying)
                {
                    if (unit.AttackGraph.IsValid()) unit.AttackClip.SetTime(AttackClipTime(unit));
                    float windup = Mathf.Max(.01f, unit.AttackReleaseAt - unit.AttackBlendStart);
                    charge = Mathf.SmoothStep(0, 1, Mathf.Clamp01((PresentationTime - unit.AttackBlendStart) / windup));
                    float released = PresentationTime - unit.AttackReleaseAt;
                    // Release duration follows the server recovery window, so a fast attack
                    // still shows a complete stroke before the next action starts.
                    float recovery = Mathf.Max(.025f, unit.AttackBlendEnd - unit.AttackReleaseAt);
                    float strokeDuration = Mathf.Clamp(recovery * .7f, .025f, .18f);
                    if (released >= 0f) release = Mathf.Sin(Mathf.Clamp01(released / strokeDuration) * Mathf.PI);
                    if (released >= 0f) charge *= 1f - Mathf.SmoothStep(0f, 1f, released / strokeDuration);
                    charge *= attackWeight;
                    release *= attackWeight;
                    if (attackWeight <= 0f)
                    {
                        unit.AttackPlaying = false;
                        unit.WeightOnWeapon = false;
                        unit.SwingTarget = null;
                    }
                }
                RestoreCharacterCastBones(unit);
                if (unit.AttackGraph.IsValid())
                {
                    float weight = attackWeight;
                    if (unit.MotionStyle == AttackStyle.Support && !unit.HasAuthoredAction) weight *= .22f;
                    // 使用绝对表现时钟，反复采样不加速；各角色错开呼吸节奏。
                    float idleLength = unit.IdleClip.GetAnimationClip().length;
                    float idleTime = unit.HasAuthoredIdle ? Mathf.Repeat(PresentationTime +
                        Mathf.Abs(unit.UnitId.GetHashCode() % 97) * .019f, idleLength) : 0f;
                    unit.IdleClip.SetTime(idleTime);
                    float guard = 0f;
                    if (!unit.IsDefender && unit.MeleeTarget != null && !unit.MeleeTarget.DeathStarted &&
                        !unit.IsStunned && InStrikingDistance(unit, unit.MeleeTarget))
                    {
                        // 使用挥砍片段抬刀后的活护架。下一招从护架接出，两次出手间不会垂手立正。
                        // 呼吸、手腕和刀尖共用待机片段的循环相位。
                        float breath = Mathf.Sin(unit.HasAuthoredIdle ? idleTime * (2f * Mathf.PI / idleLength) : phase);
                        float guardPhase = .52f + .035f * breath;
                        unit.GuardMotion.SetTime(guardPhase * unit.GuardMotion.GetAnimationClip().length);
                        guard = (1f - weight) * .72f;
                    }
                    float travel = SampleLocomotion(unit, unit.IsStunned ? 0f : 1f - weight);
                    guard *= 1f - unit.StrideWeight;
                    unit.AttackMixer.SetInputWeight(0, Mathf.Max(0f, 1f - weight - guard - travel));
                    unit.AttackMixer.SetInputWeight(1, weight);
                    unit.AttackMixer.SetInputWeight(2, guard);
                    unit.AttackGraph.Evaluate(0f);
                    if (weight > 0f && unit.WeaponGrip != null && unit.StrikeForearm != null &&
                        unit.HasAuthoredAttacks && unit.AttackClip.Equals(unit.FollowUpMotion))
                    {
                        // The stabbing take was authored for a point. Turn the forearm
                        // during the wind-up so the axe edge is already leading on entry.
                        float windup = Mathf.Max(.01f, unit.AttackClipDuration * unit.AttackClipReleaseNormalized);
                        float roll = -32f * weight * Mathf.SmoothStep(0f, 1f, AttackClipTime(unit) / windup);
                        var hand = unit.StrikeHand;
                        var forearm = unit.StrikeForearm;
                        var forearmAxis = (hand.position - forearm.position).normalized;
                        var shaft = unit.WeaponGrip.up;
                        var wrist = Quaternion.AngleAxis(roll, shaft) * hand.rotation;
                        forearm.rotation = Quaternion.AngleAxis(roll * .65f * Vector3.Dot(shaft, forearmAxis),
                            forearmAxis) * forearm.rotation;
                        hand.rotation = wrist;
                    }
                }
                ApplyCharacterCastBones(unit, charge, release);
                UpdateCharacterFacing(unit);

                if (unit.IsStunned) unit.ComboTarget = null;
                // The hammer clips already carry the hips through the stroke over planted feet.
                if (!unit.UsesStoneHammer && unit.WeightOnWeapon && unit.AttackPlaying && unit.SwingTarget?.Sphere != null)
                {
                    ApplyMeleeFootwork(unit);
                }
                else if (unit.HasAuthoredAction || unit.HasAuthoredIdle)
                {
                    // 骨骼片段已含重心变化，取消旧的整体上下弹跳和左右摆动。
                    unit.CastRoot.localPosition = Vector3.zero;
                    unit.CastRoot.localRotation = Quaternion.identity;
                }
                else
                {
                    float direction = unit.IsDefender ? -1f : 1f;
                    float idle = Mathf.Lerp(1f, .45f, unit.StunPoseWeight);
                    float castLift = unit.IsBasicAttack ? .015f * charge + .025f * release : .035f * charge + .045f * release;
                    const float accent = .5f;
                    unit.CastRoot.localPosition = new Vector3(direction * (unit.IsBasicAttack ? .045f * release : 0f),
                        Mathf.Cos(phase * .82f) * .012f * idle + castLift, 0f) * accent;
                    unit.CastRoot.localRotation = Quaternion.Euler(0f, 0f,
                        (Mathf.Sin(phase * .75f) * .8f * idle + direction *
                        (unit.IsBasicAttack ? -1.5f * charge + 3f * release : 1.5f * charge - 2f * release)) * accent);
                }
                if (unit.ComboTarget?.Sphere != null && unit.ComboTarget == unit.MeleeTarget && !unit.ComboTarget.DeathStarted)
                {
                    float guard = (1f - attackWeight) * Mathf.SmoothStep(0f, 1f, (unit.ComboUntil - PresentationTime) / .22f);
                    var along = unit.Sphere.InverseTransformDirection(unit.ComboTarget.Sphere.position - unit.Sphere.position);
                    along.z = 0f;
                    along.Normalize();
                    var side = new Vector3(-along.y, along.x) * unit.AttackTurnSign;
                    unit.CastRoot.localPosition += guard * (.025f * along + .025f * side - .014f * Vector3.up);
                    unit.CastRoot.localRotation *= Quaternion.Euler(0f, 8f * guard * unit.AttackTurnSign, 0f);
                }
                SetWeaponStowed(unit, false);
                if (unit.AxeGripFingers != null)
                    foreach (var finger in unit.AxeGripFingers)
                        finger.Bone.localRotation = finger.Rotation;
                ApplyPoseTransition(unit);
            }
            foreach (var unit in _unitVisuals.Values) ApplyHitPose(unit);
            // 先完成双方本帧的走位、动画和受击倾斜，再用目标的实际胸部位置校正刀刃。
            foreach (var unit in _unitVisuals.Values)
                if (unit.WeightOnWeapon && !unit.DeathStarted && unit.SwingTarget?.Sphere != null)
                    GuideBladeToContact(unit);
        }

        private static Vector3 MeleeContactPoint(UnitVisual attacker, UnitVisual target)
        {
            if (target.Illustration != null) return target.Body.position;
            float height = CharacterNormalizedHeight * target.BaseScale.y;
            var chest = target.Chest != null ? target.Chest.position :
                target.Sphere.position + target.Sphere.up * (height * .62f);
            Vector3 incoming = attacker == null ? -target.Sphere.forward :
                Vector3.ProjectOnPlane(attacker.Sphere.position - target.Sphere.position, target.Sphere.up);
            if (incoming.sqrMagnitude < .000001f) incoming = -target.ModelFacing.forward;
            return chest + incoming.normalized * (height * .105f);
        }

        private static void SetWeaponStowed(UnitVisual unit, bool stowed)
        {
            Transform grip = unit.WeaponGrip;
            if (grip == null || unit.Chest == null || unit.ModelFacing == null) return;
            Transform parent = stowed ? unit.Chest : unit.StrikeHand;
            if (grip.parent == parent) return;
            grip.SetParent(parent, true);
            if (!stowed)
            {
                grip.SetLocalPositionAndRotation(unit.WeaponHandPosition, unit.WeaponHandRotation);
                grip.localScale = unit.WeaponHandScale;
                return;
            }
            float height = CharacterNormalizedHeight * unit.BaseScale.y;
            var facing = unit.ModelFacing;
            grip.position = unit.Chest.position + height * (.13f * facing.up + .11f * facing.right - .13f * facing.forward);
            grip.rotation = Quaternion.LookRotation(-facing.forward, -facing.up - .52f * facing.right);
        }

        private static void AdvanceStride(UnitVisual unit, float distance, float height, float targetWeight, float delta)
        {
            unit.StepPhase = Mathf.Repeat(unit.StepPhase + distance / Mathf.Max(.001f, height * unit.StrideLength), 1f);
            unit.StrideWeight = Mathf.MoveTowards(unit.StrideWeight, targetWeight, 8f * delta);
        }

        private static float SampleLocomotion(UnitVisual unit, float availableWeight)
        {
            if (!unit.Locomotion.IsValid()) return 0f;
            float weight = availableWeight * unit.StrideWeight;
            unit.Locomotion.SetTime(unit.StepPhase * unit.Locomotion.GetAnimationClip().length);
            unit.AttackMixer.SetInputWeight(3, weight);
            return weight;
        }

        private void GuideBladeToContact(UnitVisual unit)
        {
            var shoulder = unit.StrikeArm;
            var elbow = unit.StrikeForearm;
            var hand = unit.StrikeHand;
            if (shoulder == null || elbow == null || hand == null || unit.WeaponTip == null || unit.WeaponGrip == null) return;
            float sinceImpact = PresentationTime - unit.AttackReleaseAt;
            float approach = Mathf.Clamp((unit.AttackReleaseAt - unit.AttackBlendStart) * .48f, .025f, .078f);
            float recover = Mathf.Clamp((unit.AttackBlendEnd - unit.AttackReleaseAt) * .56f, .04f, .108f);
            float weight = sinceImpact <= 0f ? Mathf.InverseLerp(-approach, -.008f, sinceImpact)
                : 1f - Mathf.InverseLerp(.018f, recover, sinceImpact);
            weight = Mathf.SmoothStep(0f, 1f, weight);
            if (weight <= 0f) return;

            Vector3 contact = MeleeContactPoint(unit, unit.SwingTarget);
            // 只在刃口切入时引导手腕。斩与刺沿各自轨迹穿过碰撞点，过了目标再放开手臂。
            float cut = sinceImpact < 0f ? -Mathf.InverseLerp(0f, approach, -sinceImpact) :
                Mathf.InverseLerp(.014f, recover, sinceImpact);
            bool thrust = unit.HasAuthoredAttacks && unit.AttackClip.Equals(unit.FollowUpMotion);
            bool overhead = unit.HasAuthoredAttacks && unit.AttackClip.Equals(unit.SkillMotion);
            Vector3 path = thrust ? unit.ModelFacing.forward :
                unit.SweepAttack ? unit.ModelFacing.right * unit.AttackTurnSign :
                unit.ModelFacing.right * unit.AttackTurnSign + unit.ModelFacing.up *
                    (unit.SkillKind == SkillKind.Stun && !unit.IsBasicAttack ? 1f : overhead ? -2.4f : -.95f);
            float width = thrust ? .09f : unit.SweepAttack ? .26f : .19f;
            contact += path.normalized * (cut * CharacterNormalizedHeight * unit.BaseScale.y * width);
            Vector3 grip = unit.WeaponGrip.position, blade = unit.WeaponTip.position - grip;
            float bladeLength = blade.magnitude;
            Vector3 toContact = contact - shoulder.position;
            float distance = toContact.magnitude;
            if (bladeLength < .001f || distance < .001f) return;
            // 近身斩用刃身，较远的目标用近尖端；武器始终保持原来的握把和长度。
            // On an axe only the head cuts. Aim the authored edge marker at the torso.
            float fraction = unit.IsDefender ? Mathf.Clamp(Vector3.Distance(grip, contact) / bladeLength, .45f, .96f) : 1f;
            float handToEdge = Vector3.Distance(hand.position, grip + fraction * blade);
            Vector3 upper = elbow.position - shoulder.position, fore = hand.position - elbow.position;
            float upperLength = upper.magnitude, foreLength = fore.magnitude;
            if (upperLength < .001f || foreLength < .001f) return;

            // A hunched enemy can lean inside the axe head's minimum radius. Shift
            // the fighter's weight back on the ground before solving the arm.
            float innerRadius = handToEdge - upperLength - foreLength;
            if (distance < innerRadius)
            {
                Vector3 planar = Vector3.ProjectOnPlane(toContact, unit.Sphere.up);
                if (planar.sqrMagnitude > .000001f)
                {
                    float vertical = Vector3.Dot(toContact, unit.Sphere.up);
                    float desired = Mathf.Sqrt(Mathf.Max(0f, innerRadius * innerRadius - vertical * vertical));
                    float retreat = Mathf.Min(desired - planar.magnitude, CharacterNormalizedHeight * unit.BaseScale.y * .18f);
                    unit.CastRoot.position -= planar.normalized * (retreat * weight);
                    toContact = contact - shoulder.position;
                    distance = toContact.magnitude;
                }
            }
            var originalShoulder = shoulder.localRotation;
            var originalElbow = elbow.localRotation;
            var originalHand = hand.localRotation;
            float minimumReach = Mathf.Abs(distance - handToEdge);
            if ((hand.position - shoulder.position).magnitude < minimumReach)
            {
                // 保留片段原有的肘部弯曲方向；仅在够不到时展开前臂。
                float cosine = (minimumReach * minimumReach - upperLength * upperLength - foreLength * foreLength)
                    / (2f * upperLength * foreLength);
                float bend = Mathf.Acos(Mathf.Clamp(cosine, -1f, 1f)) * Mathf.Rad2Deg;
                float extension = Mathf.Max(0f, Vector3.Angle(upper, fore) - bend);
                elbow.rotation = Quaternion.RotateTowards(elbow.rotation,
                    Quaternion.FromToRotation(fore, upper) * elbow.rotation, extension);
            }

            Vector3 arm = hand.position - shoulder.position;
            // 肩到手腕、手腕到刃身两段组成三角形。取最靠近作者姿势的手腕落点。
            Vector3 axis = toContact / distance;
            float along = Mathf.Clamp((arm.sqrMagnitude + distance * distance - handToEdge * handToEdge)
                / (2f * distance), -arm.magnitude, arm.magnitude);
            Vector3 side = Vector3.ProjectOnPlane(arm, axis);
            if (side.sqrMagnitude < .000001f) side = Vector3.ProjectOnPlane(upper, axis);
            Vector3 aimedArm = axis * along + side.normalized * Mathf.Sqrt(Mathf.Max(0f, arm.sqrMagnitude - along * along));
            shoulder.rotation = Quaternion.FromToRotation(arm, aimedArm) * shoulder.rotation;
            Vector3 edge = Vector3.Lerp(unit.WeaponGrip.position, unit.WeaponTip.position, fraction);
            var aimedWrist = Quaternion.FromToRotation(edge - hand.position, contact - hand.position) * hand.rotation;
            hand.rotation = unit.IsDefender ? Quaternion.RotateTowards(hand.rotation, aimedWrist, 55f) : aimedWrist;
            // Keep the corrected wrist fixed. Solve the upper arm and the rigid elbow-to-edge segment together.
            grip = unit.WeaponGrip.position;
            blade = unit.WeaponTip.position - grip;
            float best = float.PositiveInfinity;
            for (int i = unit.IsDefender ? 0 : 12; i <= 12; i++)
            {
                float t = Mathf.Lerp(.35f, 1f, i / 12f);
                Vector3 candidate = grip + t * blade;
                float span = Vector3.Distance(elbow.position, candidate);
                float miss = Mathf.Max(0f, Mathf.Max(distance - upperLength - span, Mathf.Abs(upperLength - span) - distance));
                float score = miss + .001f * bladeLength * Mathf.Abs(t - fraction);
                if (score >= best) continue;
                best = score;
                edge = candidate;
            }
            var elbowToEdge = elbow.InverseTransformPoint(edge);
            float lowerSpan = Vector3.Distance(elbow.position, edge);
            float elbowAlong = Mathf.Clamp((distance * distance + upperLength * upperLength - lowerSpan * lowerSpan)
                / (2f * distance), -upperLength, upperLength);
            Vector3 upperArm = elbow.position - shoulder.position;
            Vector3 pole = Vector3.ProjectOnPlane(upperArm, axis).normalized;
            Vector3 elbowGoal = axis * elbowAlong + pole * Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - elbowAlong * elbowAlong));
            shoulder.rotation = Quaternion.FromToRotation(upperArm, elbowGoal) * shoulder.rotation;
            elbow.rotation = Quaternion.FromToRotation(elbow.TransformPoint(elbowToEdge) - elbow.position,
                contact - elbow.position) * elbow.rotation;

            shoulder.localRotation = Quaternion.Slerp(originalShoulder, shoulder.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(originalElbow, elbow.localRotation, weight);
            hand.localRotation = Quaternion.Slerp(originalHand, hand.localRotation, weight);
            if (!unit.IsDefender)
            {
                // A tip target alone leaves wrist roll undetermined. Twist about wrist-to-tip
                // so the edge leads the stroke without moving the point we just solved.
                var wristToTip = (unit.WeaponTip.position - hand.position).normalized;
                var cuttingEdge = Vector3.ProjectOnPlane(unit.WeaponTip.position - unit.WeaponGrip.position, unit.WeaponGrip.up);
                var edgeOnPlane = Vector3.ProjectOnPlane(cuttingEdge, wristToTip);
                var strokeOnPlane = Vector3.ProjectOnPlane(path, wristToTip);
                if (edgeOnPlane.sqrMagnitude > .000001f && strokeOnPlane.sqrMagnitude > .001f)
                {
                    float angle = Vector3.SignedAngle(edgeOnPlane, strokeOnPlane, wristToTip);
                    unit.EdgeRoll += Mathf.DeltaAngle(unit.EdgeRoll, angle);
                    hand.rotation = Quaternion.AngleAxis(weight * unit.EdgeRoll, wristToTip) * hand.rotation;
                }
            }
        }

        private void ApplyMeleeFootwork(UnitVisual unit)
        {
            float draw = Mathf.InverseLerp(unit.AttackBlendStart, unit.AttackReleaseAt, PresentationTime);
            float recover = Mathf.InverseLerp(unit.AttackReleaseAt, unit.AttackBlendEnd, PresentationTime);
            bool heavy = !unit.IsBasicAttack || unit.ComboBeat == 2;
            bool thrust = unit.HasAuthoredAttacks && unit.AttackClip.Equals(unit.FollowUpMotion);
            bool sweep = unit.SweepAttack;
            float settle = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, 1f, recover));
            float load = Mathf.SmoothStep(0f, 1f, draw / .44f) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.48f, .94f, draw)));
            float hips = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.38f, .94f, draw)) * settle;
            float shoulders = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, 1f, draw)) *
                (.68f + .32f * Mathf.SmoothStep(0f, 1f, recover / .28f)) * settle;
            Vector3 along = unit.Sphere.InverseTransformDirection(unit.SwingTarget.Sphere.position - unit.Sphere.position);
            along.z = 0f;
            along.Normalize();
            float sign = unit.AttackTurnSign;
            var side = new Vector3(-along.y, along.x) * sign;
            // 刃口过目标后，突刺先收手撤重心，横斩随肩转体，重劈先沉身再回架。
            float followThrough = Mathf.Sin(Mathf.PI * Mathf.Clamp01(recover / .72f));
            float travel = hips * (thrust ? .17f : sweep ? .08f : .12f) - load * (heavy ? .047f : .025f)
                - (thrust ? .06f * followThrough : 0f);
            var cast = unit.CastRoot;
            var turn = Quaternion.Euler(0f, sign * (sweep ? 12f : 5f) * (hips - load),
                along.x * ((heavy ? 4f : 2f) * load - (heavy ? 6f : 3f) * hips));

            // 转髋先于肩、肩先于刀。支撑脚作为转轴，躯干在击中之后继续走完剩余弧线。
            var support = thrust ? unit.RightToe : unit.LeftToe;
            Vector3 pivot = support != null ? cast.InverseTransformPoint(support.position) : Vector3.zero;
            cast.localRotation = turn;
            cast.localPosition = (pivot - turn * pivot) + along * travel +
                side * ((sweep ? .058f : .027f) * (hips - load)) - Vector3.up *
                ((heavy ? .046f : .023f) * load + (heavy && !sweep ? .035f * followThrough : 0f));
            if (unit.Pelvis != null && unit.ModelFacing != null)
            {
                var up = unit.ModelFacing.up;
                float hipTurn = (sweep ? 13f : thrust ? 5f : 9f) * sign * (hips - load);
                unit.Pelvis.rotation = Quaternion.AngleAxis(hipTurn, up) * unit.Pelvis.rotation;
                if (unit.Chest != null)
                {
                    float chestTurn = sign * ((sweep ? 21f : thrust ? 6f : heavy ? 17f : 12f) * (shoulders - load)
                        + (sweep ? 12f : thrust ? 0f : 7f) * followThrough);
                    float lean = (thrust ? 10f : heavy ? 8f : 5f) * shoulders - 4f * load;
                    unit.Chest.rotation = Quaternion.AngleAxis(chestTurn, up) *
                        Quaternion.AngleAxis(lean, unit.ModelFacing.right) * unit.Chest.rotation;
                }
            }
        }

        private void StopCharacterAttack(UnitVisual unit)
        {
            if (unit == null) return;
            unit.StrideWeight = 0f;
            ClearAppliedHitPose(unit);
            unit.ComboTarget = null;
            unit.ComboBeat = 0;
            unit.WeightOnWeapon = false;
            SetWeaponStowed(unit, false);
            unit.SwingTarget = null;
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
                unit.AttackMixer.SetInputWeight(2, 0f);
                unit.AttackMixer.SetInputWeight(3, 0f);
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
            if (unit?.HeadTop != null)
                return unit.HeadTop.position + unit.Sphere.up * (unit.CrownHeight * unit.BaseScale.y);
            if (unit?.Illustration != null)
            {
                return unit.Body.TransformPoint(Vector3.up * unit.Illustration.sprite.bounds.max.y);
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
