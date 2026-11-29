using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private enum AttackStyle { Basic, Magic, Control, Support }
        private enum BattleSound { Swing, Hit, Critical, Heal, Control, Defeat }
        private readonly AudioClip[] _feedbackSounds = new AudioClip[6];
        private readonly float[] _soundReadyAt = new float[6];
        private AudioSource _feedbackAudio;
        private AudioListener _feedbackListener;
        private float _nextBattleSound;
        private Shader _characterFadeShader;
        private Sprite _bloodDrop;

        private void WarmupBattleFeedback()
        {
            for (int i = 0; i < _feedbackSounds.Length; i++)
                _feedbackSounds[i] = Resources.Load<AudioClip>("BattleAudio/" + (BattleSound)i);
            _characterFadeShader = Resources.Load<Shader>("BattleVfx/CharacterFade");
            if (_bloodDrop == null) _bloodDrop = CreateBloodDropSprite();
        }

        private static Sprite CreateBloodDropSprite()
        {
            // 非发光的墨滴带一侧朱红高光，在盔甲和石板两种背景上都有轮廓。
            const int size = 32;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + .5f) * 2f / size - 1f;
                float v = (y + .5f) * 2f / size - 1f;
                float width = Mathf.Lerp(.4f, .92f, (u + 1f) * .5f);
                float radius = Mathf.Sqrt(u * u + v * v / (width * width));
                float light = Mathf.Clamp01(.85f - radius * .65f + v * .28f);
                var color = Color.Lerp(new Color(.39f, .025f, .04f), new Color(1f, .16f, .12f), light);
                float glint = Mathf.Clamp01(1f - 4f * Vector2.Distance(new Vector2(u, v), new Vector2(.25f, .28f)));
                color = Color.Lerp(color, new Color(1f, .49f, .37f), glint);
                color.a = Mathf.Clamp01((1f - radius) * 10f);
                pixels[y * size + x] = color;
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect);
        }

        private void PlayBattleSound(BattleSound sound)
        {
            int index = (int)sound;
            bool contact = sound == BattleSound.Hit || sound == BattleSound.Critical;
            if (!CanShowTransientFeedback || AudioListener.pause || AudioListener.volume <= 0f ||
                PresentationTime < _soundReadyAt[index] || (!contact && PresentationTime < _nextBattleSound) ||
                _feedbackSounds[index] == null) return;
            if (_feedbackListener == null || !_feedbackListener.isActiveAndEnabled)
            {
                _feedbackListener = System.Array.Find(FindObjectsByType<AudioListener>(FindObjectsSortMode.None),
                    listener => listener.isActiveAndEnabled);
                if (_feedbackListener == null)
                {
                    _feedbackListener = _battleCamera.GetComponent<AudioListener>();
                    if (_feedbackListener == null) _feedbackListener = _battleCamera.gameObject.AddComponent<AudioListener>();
                    _feedbackListener.enabled = true;
                }
            }
            if (_feedbackAudio == null)
            {
                _feedbackAudio = _worldRoot.AddComponent<AudioSource>();
                _feedbackAudio.playOnAwake = false;
                _feedbackAudio.spatialBlend = 0f;
            }
            _soundReadyAt[index] = PresentationTime + (sound == BattleSound.Swing ? .12f : .08f);
            _nextBattleSound = PresentationTime + .025f;
            float gain = contact ? (sound == BattleSound.Critical ? .53f : .42f) :
                sound == BattleSound.Swing ? .16f : .30f;
            _feedbackAudio.PlayOneShot(_feedbackSounds[index], gain);
        }

        private void ReleaseBattleListener()
        {
            if (_feedbackListener != null && _battleCamera != null && _feedbackListener.gameObject == _battleCamera.gameObject)
                _feedbackListener.enabled = false;
            _feedbackListener = null;
        }

        private AttackStyle ClassifyAttackStyle(UnitVisual caster, global::BattleEvent action, List<UnitVisual> targets)
        {
            if (action.BasicAttack) return AttackStyle.Basic;
            if (targets.Count > 0 && targets.TrueForAll(t => t.IsDefender == caster.IsDefender))
                return AttackStyle.Support;
            return (BattleStatusPresentationCatalog.GetSkillEffects(action.SkillId) &
                (BattleStatusPresentationCatalog.SkillEffects.Stun | BattleStatusPresentationCatalog.SkillEffects.Silence)) != 0
                ? AttackStyle.Control : AttackStyle.Magic;
        }

        private IEnumerator AnimateSupportLinks(UnitVisual caster, List<UnitVisual> targets, float impactAt, ulong action)
        {
            if (!CanShowTransientFeedback) yield break;
            var root = new GameObject("SupportCast-" + action);
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            try
            {
                Color tint = SkillKindColor(caster.SkillKind);
                var ring = CreateControlFx(root.transform, "SupportSeal", true, .35f, 110);
                var links = new LineRenderer[targets.Count];
                for (int i = 0; i < targets.Count; i++)
                    if (targets[i] != caster)
                        links[i] = CreateBeamLine(root.transform, "SupportLink", .045f, tint);
                float start = PresentationTime;
                while (PresentationTime < impactAt && CanShowTransientFeedback && !IsActionAborted(action, caster.UnitId))
                {
                    float t = Mathf.InverseLerp(start, impactAt, PresentationTime);
                    ring.transform.position = GetBeamTarget(caster);
                    ring.transform.localScale = Vector3.one * Mathf.Lerp(.25f, .45f, t);
                    ring.color = new Color(tint.r, tint.g, tint.b, .65f);
                    for (int i = 0; i < links.Length; i++)
                    {
                        if (links[i] == null) continue;
                        links[i].enabled = !IsTargetActionAborted(action, caster.UnitId, targets[i].UnitId);
                        if (links[i].enabled)
                            SetSingleTrail(links[i], GetBeamOrigin(caster, targets[i]), GetBeamTarget(targets[i]), t, .12f, -.06f);
                    }
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(root); }
        }

        private void PresentLatchedHits(UnitVisual attacker, ulong action, bool madeContact)
        {
            if (madeContact)
            {
                attacker.LastBladeContact = action;
                attacker.LastContactWasSpell = attacker.SpellGesture;
                attacker.BladeContactUntil = Mathf.Max(PresentationTime + .12f, attacker.AttackBlendEnd);
            }
            if (!attacker.LatchedHits.TryGetValue(action, out var hits)) return;
            attacker.LatchedHits.Remove(action);
            foreach (var hit in hits)
                if (_unitVisuals.TryGetValue(hit.TargetId, out var target))
                    PresentDamage(hit, target);
        }

        private void PresentDamage(global::BattleEvent hit, UnitVisual target)
        {
            long damage = System.Math.Max(0L, hit.HpBefore - hit.HpAfter);
            if (damage > 0)
            {
                ShowHeroDamage(hit);
                bool periodic = hit.StatusInstanceId != 0;
                StartTracked(AnimateFloatingNumber(target, damage, false, hit.Critical, periodic));
                if (!periodic && hit.Action != 0 && _unitVisuals.TryGetValue(hit.ActorId, out var source) &&
                    source.LastBladeContact == hit.Action && PresentationTime <= source.BladeContactUntil &&
                    !_cancelledActions.Contains(hit.Action) && !_cancelledActionTargets.Contains((hit.Action, target.UnitId)) &&
                    InStrikingDistance(source, target))
                {
                    target.HeavyRecoil = hit.Critical || (hit.Action == source.SwingAction &&
                        (!source.IsBasicAttack || source.ComboBeat == 2));
                    target.RecoilCut = source.AttackTurnSign;
                    target.RecoilDirection = target.IsDefender ? Vector2.up : Vector2.down;
                    Vector3 incoming = target.ReactionRoot.parent.InverseTransformDirection(
                        target.Sphere.position - source.Sphere.position);
                    if (((Vector2)incoming).sqrMagnitude > .0001f)
                        target.RecoilDirection = ((Vector2)incoming).normalized;
                    Vector3 contact = MeleeContactPoint(source, target);
                    EnqueueHitReaction(target);
                    StartTracked(AnimateDamageImpact(target, contact, hit.Critical, ImpactSkillKind(hit)));
                    if (!source.LastContactWasSpell && source.IsDefender != target.IsDefender &&
                        (hit.EffectType == global::EffectType.Damage || hit.EffectType == global::EffectType.Unspecified))
                        StartTracked(AnimateBloodSpray(target, contact, hit.Sequence));
                    if (!source.LastContactWasSpell) AccentMeleeContact(source, target, hit);
                    PlayBattleSound(target.HeavyRecoil ? BattleSound.Critical : BattleSound.Hit);
                }
            }
            if (hit.EffectType == global::EffectType.IceBurst)
                StartTracked(AnimateChargedEffect(target, true));
            else if (hit.EffectType == global::EffectType.Thunder)
                StartTracked(AnimateChargedEffect(target, false));
            if (hit.HpAfter <= 0 && hit.Action != 0 && target.DeferredDeathAction == hit.Action)
            {
                target.DeferredDeathAction = 0;
                if (IsUnitDefeated(target.UnitId)) ApplyUnitLifeVisual(target);
            }
        }

        private IEnumerator TraceMeleeStroke(UnitVisual caster, ulong action, float contact, float end)
        {
            if (caster.SpellGesture) yield break;
            bool heavy = !caster.IsBasicAttack;
            float begin = contact - (heavy ? .115f : .055f);
            while (PresentationTime < begin && !IsActionAborted(action, caster.UnitId)) yield return null;
            if (!CanShowTransientFeedback || IsActionAborted(action, caster.UnitId)) yield break;
            PlayBattleSound(BattleSound.Swing);
            if (!heavy && caster.WeaponTip == null) yield break;
            var tip = caster.WeaponTip != null ? caster.WeaponTip : caster.StrikeHand;
            if (tip == null) yield break;
            bool sweep = caster.SweepAttack;
            var effect = RentTransientEffect(TransientPoolKind.BladeTrail, sweep ? "SweepingEdge" : "WeaponEdge");
            if (effect == null) yield break;
            uint lease = effect.Lease;
            try
            {
                var trail = effect.BladeTrail;
                trail.transform.SetParent(tip, false);
                float height = caster.BaseScale.y * CharacterNormalizedHeight;
                trail.time = sweep ? .105f : heavy ? .08f : .065f;
                trail.minVertexDistance = Mathf.Max(.001f, height * .007f);
                trail.widthMultiplier = height * (sweep ? .055f : heavy ? .038f : .022f);
                trail.startColor = sweep ? new Color(.65f, .89f, .85f, .8f) :
                    heavy ? new Color(.96f, .68f, .28f, .85f) : new Color(.88f, .93f, 1f, .88f);
                trail.endColor = new Color(trail.startColor.r, trail.startColor.g, trail.startColor.b, 0f);
                trail.Clear();
                trail.emitting = true;
                float until = Mathf.Min(end, contact + (sweep ? .102f : .07f));
                while (PresentationTime < until && CanShowTransientFeedback && HasTransientLease(effect, lease) &&
                       !IsActionAborted(action, caster.UnitId)) yield return null;
                if (!HasTransientLease(effect, lease)) yield break;
                trail.emitting = false;
                float fadeEnd = PresentationTime + trail.time;
                while (PresentationTime < fadeEnd && CanShowTransientFeedback) yield return null;
            }
            finally { ReturnTransientEffect(effect, lease); }
        }

        private IEnumerator AnimateDamageImpact(UnitVisual target, Vector3 contact, bool critical, SkillKind kind)
        {
            if (!CanShowTransientFeedback) yield break;
            bool heavy = critical || target.HeavyRecoil;
            bool sweep = kind == SkillKind.Area;
            var effect = RentTransientEffect(sweep ? TransientPoolKind.SweepImpact :
                heavy ? TransientPoolKind.HeavyImpact : TransientPoolKind.Impact,
                critical ? "CriticalImpact" : "DirectHitImpact");
            if (effect == null) yield break;
            uint lease = effect.Lease;
            var root = effect.Root;
            try
            {
                root.transform.position = contact;
                float size = target.BaseScale.y * CharacterNormalizedHeight;
                float bearing = Mathf.Atan2(target.RecoilDirection.y, target.RecoilDirection.x) * Mathf.Rad2Deg;
                root.transform.rotation = _battleCamera.transform.rotation * Quaternion.Euler(0f, 0f, bearing);
                // 原点保留真实接触点；在镜头方向平移画片，避免被模型深度遮住。
                Vector3 surface = Vector3.back * (size * .35f);
                var flash = effect.Flash;
                flash.transform.localPosition = surface;
                if (sweep) flash.transform.localRotation = Quaternion.Euler(0f, 0f, 68f);
                var core = effect.Core;
                if (core != null) core.transform.localPosition = surface;
                var splinters = effect.Pieces;
                Color tint = critical ? Q.Gold : kind == SkillKind.Unknown || kind == SkillKind.Strike
                    ? new Color(.96f, .78f, .54f) : SkillKindColor(kind);
                float start = PresentationTime, duration = sweep ? .135f : heavy ? .20f : .085f;
                while (PresentationTime - start < duration && CanShowTransientFeedback && HasTransientLease(effect, lease))
                {
                    float t = Mathf.Clamp01((PresentationTime - start) / duration);
                    float trail = 1f - (1f - t) * (1f - t);
                    flash.color = sweep ? new Color(.76f, .98f, .94f, 1f - t) :
                        new Color(1f, .94f, .79f, Mathf.Clamp01(1f - 2.2f * t));
                    flash.transform.localScale = size * (1f - t) *
                        (sweep ? new Vector3(.27f, .046f, 1f) :
                        heavy ? new Vector3(.32f, .105f, 1f) : new Vector3(.15f, .055f, 1f));
                    if (core != null)
                    {
                        core.transform.localScale = Vector3.one * (size * .14f * (1f - trail));
                        core.color = new Color(1f, 1f, .94f, Mathf.Clamp01(1f - 3.5f * t));
                    }
                    for (int i = 0; i < splinters.Length; i++)
                    {
                        var shard = splinters[i];
                        float length = size * ((i & 1) == 0 ? .13f : .085f);
                        var ray = shard.transform.localRotation * Vector3.right;
                        shard.transform.localPosition = surface + ray * (length * (heavy ? 2.55f : 1.9f) * trail);
                        shard.transform.localScale = new Vector3(length * (1.25f - t), length * .18f, 1f);
                        shard.color = new Color(tint.r, tint.g, tint.b, 1f - t);
                    }
                    yield return null;
                }
            }
            finally { ReturnTransientEffect(effect, lease); }
        }

        private IEnumerator AnimateBloodSpray(UnitVisual target, Vector3 contact, ulong sequence)
        {
            if (!CanShowTransientFeedback || _bloodDrop == null) yield break;
            bool heavy = target.HeavyRecoil;
            var effect = RentTransientEffect(heavy ? TransientPoolKind.HeavyBlood : TransientPoolKind.Blood, "BloodSpray");
            if (effect == null) yield break;
            uint lease = effect.Lease;
            var root = effect.Root;
            try
            {
                root.transform.SetPositionAndRotation(contact, _battleCamera.transform.rotation);
                float height = CharacterNormalizedHeight * target.BaseScale.y;
                float duration = heavy ? .32f : .25f;
                var drops = effect.Pieces;
                var travel = effect.Travel;
                float bearing = Mathf.Atan2(target.RecoilDirection.y, target.RecoilDirection.x);
                float seed = (sequence % 23) / 23f;
                for (int i = 0; i < drops.Length; i++)
                {
                    float angle = bearing + Mathf.Lerp(-.86f, .86f, (i + .5f) / drops.Length) + (seed - .5f) * .3f;
                    float reach = Mathf.Lerp(.18f, heavy ? .44f : .33f, Mathf.Repeat(seed + i * .618f, 1f));
                    travel[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
                }
                float start = PresentationTime;
                while (PresentationTime - start < duration && CanShowTransientFeedback && HasTransientLease(effect, lease))
                {
                    float t = (PresentationTime - start) / duration;
                    float drift = .07f + 1.62f * t - .69f * t * t;
                    float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, 1f, t));
                    for (int i = 0; i < drops.Length; i++)
                    {
                        var drop = drops[i];
                        Vector2 offset = travel[i] * drift + Vector2.down * (.19f * t * t);
                        Vector2 tangent = travel[i] * (1.62f - 1.38f * t) + Vector2.down * (.38f * t);
                        drop.transform.localPosition = height * new Vector3(offset.x, offset.y, -.36f);
                        drop.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);
                        float width = height * ((i & 1) == 0 ? .035f : .024f) * (1f - .40f * t);
                        drop.transform.localScale = new Vector3(width * Mathf.Lerp(2.7f, 1.05f, t), width, 1f);
                        drop.color = new Color(1f, 1f, 1f, alpha);
                    }
                    yield return null;
                }
            }
            finally { ReturnTransientEffect(effect, lease); }
        }

        private IEnumerator AnimateHealingImpact(UnitVisual target)
        {
            if (!CanShowTransientFeedback || target.DeathStarted) yield break;
            var root = new GameObject("HealingBloom");
            root.transform.SetParent(_worldRoot.transform, false);
            _transientEffects.Add(root);
            try
            {
                var ring = CreateControlFx(root.transform, "HealingRing", true, .35f, 115);
                var motes = new SpriteRenderer[3];
                for (int i = 0; i < motes.Length; i++)
                    motes[i] = CreateControlFx(root.transform, "HealingMote", false, .075f, 116);
                float start = PresentationTime;
                while (PresentationTime - start < .4f && CanShowTransientFeedback && !target.DeathStarted)
                {
                    float t = Mathf.Clamp01((PresentationTime - start) / .4f);
                    root.transform.position = GetBeamTarget(target);
                    Color tint = new Color(Q.Jade.r, Q.Jade.g, Q.Jade.b, 1f - t);
                    ring.color = tint;
                    ring.transform.localScale = new Vector3(.4f + .25f * t, .20f + .12f * t, 1f);
                    for (int i = 0; i < motes.Length; i++)
                    {
                        motes[i].color = tint;
                        motes[i].transform.localPosition = new Vector3((i - 1) * .15f, -.15f + t * .5f + (i % 2) * .1f, 0f);
                    }
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(root); }
        }

        private void FreezeCharacterForDeath(UnitVisual unit)
        {
            // 倒下从最后一次命中的可见姿态接续。
            unit.RecoilBonesPosed = false;
            HideSkillCue(unit);
            if (unit.DeathMotion.IsValid())
            {
                CapturePoseTransition(unit, .12f);
                ConnectActionMotion(unit, unit.DeathMotion);
            }
            // 保留正在显示的骨骼和朝向，禁止先跳到待机再倒下。
            unit.AttackPlaying = false;
            unit.AttackRecovering = false;
            if (unit.ReactionRoot != null)
            {
                unit.ReactionRoot.localPosition = Vector3.zero;
                unit.ReactionRoot.localRotation = Quaternion.identity;
            }
        }

        private void SetDeathRendering(UnitVisual unit, bool dead)
        {
            if (unit.ModelRenderers == null || _characterFadeShader == null) return;
            foreach (var renderer in unit.ModelRenderers)
                if (renderer != null)
                    foreach (var material in renderer.sharedMaterials)
                        if (material != null && _battleModelShaders.TryGetValue(material, out var original))
                            material.shader = dead ? _characterFadeShader : original;
        }

        private static void SetUnitColor(UnitVisual unit, Color color)
        {
            if (unit.ModelRenderers == null) { SetRendererColor(unit.Renderer, color); return; }
            unit.TintBlock ??= new MaterialPropertyBlock();
            foreach (var renderer in unit.ModelRenderers)
            {
                if (renderer == null) continue;
                if (renderer == unit.WeaponRenderer)
                {
                    for (int i = 0; i < unit.WeaponMaterials.Length; i++)
                    {
                        renderer.GetPropertyBlock(unit.TintBlock, i);
                        unit.TintBlock.SetColor("_Color", unit.WeaponMaterials[i].color * color);
                        renderer.SetPropertyBlock(unit.TintBlock, i);
                    }
                    continue;
                }
                renderer.GetPropertyBlock(unit.TintBlock);
                unit.TintBlock.SetColor("_Color", color);
                unit.TintBlock.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(unit.TintBlock);
            }
        }
    }
}
