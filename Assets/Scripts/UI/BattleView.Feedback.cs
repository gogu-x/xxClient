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
        private float _nextBattleSound;
        private Shader _characterFadeShader;

        private void WarmupBattleFeedback()
        {
            for (int i = 0; i < _feedbackSounds.Length; i++)
                _feedbackSounds[i] = Resources.Load<AudioClip>("BattleAudio/" + (BattleSound)i);
            _characterFadeShader = Resources.Load<Shader>("BattleVfx/CharacterFade");
        }

        private void PlayBattleSound(BattleSound sound)
        {
            int index = (int)sound;
            if (!CanShowTransientFeedback || AudioListener.pause || AudioListener.volume <= 0f ||
                PresentationTime < _soundReadyAt[index] || PresentationTime < _nextBattleSound ||
                _feedbackSounds[index] == null) return;
            if (_feedbackAudio == null)
            {
                _feedbackAudio = _worldRoot.AddComponent<AudioSource>();
                _feedbackAudio.playOnAwake = false;
                _feedbackAudio.spatialBlend = 0f;
            }
            _soundReadyAt[index] = PresentationTime + (sound == BattleSound.Swing ? .12f : .08f);
            _nextBattleSound = PresentationTime + .025f;
            _feedbackAudio.PlayOneShot(_feedbackSounds[index], sound == BattleSound.Swing ? .16f : .30f);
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

        // 命中反馈由 Damage 事件创建，与血量更新同帧；飞行特效只负责弹道与尾迹。
        private IEnumerator AnimateDamageImpact(UnitVisual target, bool critical, SkillKind kind = SkillKind.Unknown)
        {
            if (!CanShowTransientFeedback) yield break;
            var root = new GameObject(critical ? "CriticalImpact" : "DirectHitImpact");
            root.transform.SetParent(_worldRoot.transform, false);
            root.transform.position = GetBeamTarget(target);
            _transientEffects.Add(root);
            try
            {
                var star = CreateControlFx(root.transform, "HitSpark", false, critical ? .4f : .19f, 119);
                var ring = critical || kind == SkillKind.Area
                    ? CreateControlFx(root.transform, "ImpactRing", true, .28f, 118) : null;
                float start = PresentationTime, duration = critical ? .24f : .13f;
                while (PresentationTime - start < duration && CanShowTransientFeedback)
                {
                    float t = Mathf.Clamp01((PresentationTime - start) / duration);
                    Color tint = critical ? Q.Gold : kind == SkillKind.Unknown
                        ? Color.Lerp(Q.Gold, Color.white, .6f) : SkillKindColor(kind);
                    star.color = new Color(tint.r, tint.g, tint.b, 1f - t);
                    star.transform.localScale = Vector3.one * (critical ? .45f : .22f) * Mathf.Lerp(1f, .35f, t);
                    if (ring != null)
                    {
                        ring.color = new Color(tint.r, tint.g, tint.b, .8f * (1f - t));
                        ring.transform.localScale = Vector3.one * Mathf.Lerp(.28f, .62f, t);
                    }
                    yield return null;
                }
            }
            finally { DestroyTransientEffect(root); }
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
                renderer.GetPropertyBlock(unit.TintBlock);
                unit.TintBlock.SetColor("_Color", color);
                unit.TintBlock.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(unit.TintBlock);
            }
        }
    }
}
