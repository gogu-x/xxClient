using TMPro;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        // Each row is a junction or bend on the same road in the two painted maps.
        private readonly struct TrailNode
        {
            public readonly int Parent;
            public readonly Vector2 Tall, Wide;
            public TrailNode(int parent, float x, float y, float wideX, float wideY)
            { Parent = parent; Tall = new Vector2(x, y); Wide = new Vector2(wideX, wideY); }
        }

        private static readonly TrailNode[] TrailRoad =
        {
            new(-1, .46f,.695f, .47f,.84f), new(0, .38f,.65f, .46f,.78f),
            new(1, .425f,.607f, .47f,.725f), new(2, .425f,.575f, .465f,.70f),
            new(3, .238f,.501f, .35f,.665f), new(16, .151f,.406f, .177f,.562f),
            new(18, .199f,.286f, .186f,.395f), new(3, .530f,.543f, .568f,.649f),
            new(7, .548f,.521f, .593f,.626f), new(8, .638f,.471f, .675f,.604f),
            new(23, .787f,.212f, .835f,.277f), new(9, .674f,.460f, .726f,.621f),
            new(11, .712f,.451f, .760f,.627f), new(12, .754f,.436f, .793f,.595f),
            new(13, .759f,.411f, .830f,.555f),
            new(4, .22f,.483f, .326f,.638f), new(15, .254f,.462f, .287f,.617f),
            new(5, .259f,.348f, .202f,.515f), new(17, .186f,.316f, .150f,.46f),
            new(9, .495f,.394f, .635f,.534f), new(19, .566f,.350f, .67f,.481f),
            new(20, .713f,.304f, .638f,.420f), new(21, .723f,.287f, .739f,.360f),
            new(22, .701f,.255f, .732f,.324f)
        };
        private static readonly int[] BossNodes = { 6, 10, 14 };
        private static readonly string[] TrailBossNames = { "竹林地精", "寄生魔", "石阵蛮王" };
        private static readonly float[] BossHeights = { .75f, .85f, .96f };
        private static readonly Color[] BossColors = { Color.white,
            new Color32(255, 192, 134, 255), new Color32(173, 212, 255, 255) };
        private const float TrailHeroHeight = .68f;
        private const float TrailEngageDistance = .39f;
        private readonly bool[] _trailCleared = new bool[3];
        private readonly UnitVisual[] _trailActors = new UnitVisual[4];
        private readonly RectTransform[] _trailLabels = new RectTransform[3];
        private readonly System.Collections.Generic.List<Material> _trailMaterials = new();
        private bool _onTrail;
        private int _trailSite = -1, _trailFrom, _trailTo, _trailGoal;
        private float _trailFraction;

        private static Sprite LoadTrailBackdrop(string name)
        {
            var texture = Resources.Load<Texture2D>("BattleScenes/" + name);
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f,
                100f, 0, SpriteMeshType.FullRect);
        }

        private void OpenValleyTrail()
        {
            _onTrail = true;
            System.Array.Clear(_trailCleared, 0, _trailCleared.Length);
            StopAtTrailNode(0);
            ContinueValleyTrail();
        }

        private void StopAtTrailNode(int node)
        {
            _trailGoal = _trailFrom = _trailTo = node;
            _trailFraction = 0f;
        }

        private void ContinueValleyTrail()
        {
            if (System.Array.TrueForAll(_trailCleared, defeated => defeated))
            {
                System.Array.Clear(_trailCleared, 0, _trailCleared.Length);
                StopAtTrailNode(0);
            }
            else if (_trailSite >= 0)
            {
                int site = BossNodes[_trailSite];
                StopAtTrailNode(_trailCleared[_trailSite] ? site : TrailRoad[site].Parent);
            }
            _trailSite = -1;
            DismissBattleResult();
            CloseBattleResponseGate();
            StopAllCoroutines();
            _playRoutine = _battleCreateTimeout = null;
            _hasBattleSession = _battleIsFinished = false;
            _battleId = string.Empty;
            _canBeginBattle = true;
            ResetBattleInput();
            ClearBattleRecoveryControl();
            ClearUnitVisuals();
            SelectBattleEnvironment();
            CreateTrailActors();
            AppendReferenceLog("点石路移动，靠近首领开战");
        }

        private Vector3 TrailNodeWorld(int node)
        {
            var uv = _backgroundIsPortrait ? TrailRoad[node].Tall : TrailRoad[node].Wide;
            var size = Vector3.Scale(_battleBackground.sprite.bounds.size, _battleBackground.transform.localScale);
            return ProjectToArenaFloor(DuelViewAngle * new Vector3((uv.x - .5f) * size.x, (.5f - uv.y) * size.y));
        }

        private Vector3 TrailPlayerWorld() => Vector3.Lerp(TrailNodeWorld(_trailFrom), TrailNodeWorld(_trailTo), _trailFraction);

        private void SetTrailDestination(Vector2 screenPoint)
        {
            if (!_onTrail || _trailSite >= 0 || _isBattleMinimized) return;
            int closest = 0;
            float best = float.PositiveInfinity;
            for (int i = 0; i < TrailRoad.Length; i++)
            {
                Vector2 foot = _battleCamera.WorldToScreenPoint(TrailNodeWorld(i));
                float distance = (foot - screenPoint).sqrMagnitude;
                if (distance < best) { best = distance; closest = i; }
            }
            WalkTrailTo(closest);
        }

        private static int NextTrailNode(int from, int goal)
        {
            if (from == goal) return from;
            for (int child = goal; TrailRoad[child].Parent >= 0; child = TrailRoad[child].Parent)
                if (TrailRoad[child].Parent == from) return child;
            return TrailRoad[from].Parent;
        }

        private void WalkTrailTo(int goal)
        {
            if (!_onTrail || _trailSite >= 0) return;
            _trailGoal = goal;
            if (_trailFrom != _trailTo && NextTrailNode(_trailFrom, goal) != _trailTo)
            {
                (_trailFrom, _trailTo) = (_trailTo, _trailFrom);
                _trailFraction = 1f - _trailFraction;
            }
        }

        private void CreateTrailActors()
        {
            for (int i = 0; i < _trailActors.Length; i++)
            {
                bool boss = i < BossNodes.Length;
                if (_trailActors[i] != null || (boss && _trailCleared[i])) continue;
                int materialStart = _battleModelMaterials.Count;
                var actor = CreateInkCharacterVisual(boss ? TrailBossNames[i] : "探索角色", boss, boss ? i : -1, !boss);
                // Map residents survive individual battle resets. Their materials have the same lifetime.
                actor.Sphere.name = boss ? "ValleyBoss-" + i : "ValleyExplorer";
                for (int m = materialStart; m < _battleModelMaterials.Count; m++)
                    _trailMaterials.Add(_battleModelMaterials[m]);
                _battleModelMaterials.RemoveRange(materialStart, _battleModelMaterials.Count - materialStart);
                _trailActors[i] = actor;
                actor.BaseScale = Vector3.one * ((boss ? BossHeights[i] : TrailHeroHeight) / CharacterNormalizedHeight);
                actor.Sphere.localScale = actor.BaseScale;
                actor.Sphere.position = boss ? TrailNodeWorld(BossNodes[i]) : TrailPlayerWorld();
                CreateGroundShadow(actor);
                if (!boss) continue;
                int node = BossNodes[i];
                var plate = Q.Button(_referenceDesign, "TrailBoss-" + i, TrailBossNames[i], 0, 0, 152, 42,
                    () => WalkTrailTo(node), null, 25);
                plate.image.color = new Color32(48, 48, 40, 244);
                plate.GetComponentInChildren<TMP_Text>().color = Ivory;
                _trailLabels[i] = (RectTransform)plate.transform;
                _trailLabels[i].SetSiblingIndex(_hudFrame.GetSiblingIndex());
            }
            PositionTrailActors();
        }

        private void RemoveTrailActors()
        {
            foreach (var material in _trailMaterials) if (material != null) Destroy(material);
            _trailMaterials.Clear();
            for (int i = 0; i < _trailActors.Length; i++)
            {
                var actor = _trailActors[i];
                if (actor != null)
                {
                    if (actor.AttackGraph.IsValid()) actor.AttackGraph.Destroy();
                    actor.Sphere.gameObject.SetActive(false);
                    Destroy(actor.Sphere.gameObject);
                    _trailActors[i] = null;
                }
                if (i >= _trailLabels.Length || _trailLabels[i] == null) continue;
                _trailLabels[i].gameObject.SetActive(false);
                Destroy(_trailLabels[i].gameObject);
                _trailLabels[i] = null;
            }
        }

        private void UpdateTrailActors()
        {
            if (!_onTrail || _isBattleMinimized) return;
            if (_trailSite < 0)
            {
                int reached = AdvanceTrail(Time.unscaledDeltaTime);
                if (reached >= 0)
                {
                    _trailSite = reached;
                    BeginBattle();
                    return;
                }
            }
            PositionTrailActors();
        }

        private int AdvanceTrail(float seconds)
        {
            var hero = _trailActors[BossNodes.Length];
            float delta = Mathf.Clamp(seconds, 0f, .1f);
            if (_trailFrom == _trailTo && _trailTo == _trailGoal)
            {
                if (hero != null) AdvanceStride(hero, 0, TrailHeroHeight, 0, delta);
                return -1;
            }
            if (_trailFrom == _trailTo) _trailTo = NextTrailNode(_trailFrom, _trailGoal);
            var direction = TrailNodeWorld(_trailTo) - TrailNodeWorld(_trailFrom);
            float length = direction.magnitude;
            float alignment = 1f;
            if (hero != null)
            {
                float heading = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
                hero.FacingYaw = Mathf.MoveTowardsAngle(hero.FacingYaw, heading, delta * 540f);
                alignment = Mathf.Clamp01(Mathf.Cos(Mathf.DeltaAngle(hero.FacingYaw, heading) * Mathf.Deg2Rad));
            }
            float previous = _trailFraction;
            _trailFraction = Mathf.Min(1f, previous + delta * (TrailHeroHeight * 1.08f) * alignment / Mathf.Max(.001f, length));
            if (hero != null)
                AdvanceStride(hero, length * (_trailFraction - previous), TrailHeroHeight, alignment, delta);
            if (_trailFraction >= 1f) { _trailFrom = _trailTo; _trailFraction = 0f; }
            Vector3 here = TrailPlayerWorld();
            for (int i = 0; i < BossNodes.Length; i++)
                if (!_trailCleared[i] && Vector3.Distance(here, TrailNodeWorld(BossNodes[i])) <= TrailEngageDistance) return i;
            return -1;
        }

        private void PositionTrailActors()
        {
            for (int i = 0; i < _trailActors.Length; i++)
            {
                var actor = _trailActors[i];
                if (actor == null) continue;
                bool boss = i < BossNodes.Length;
                bool visible = boss ? !_trailCleared[i] && (i != _trailSite || _defenders.Count == 0)
                    : _trailSite < 0 || _attackers.Count == 0;
                if (actor.Sphere.gameObject.activeSelf != visible) actor.Sphere.gameObject.SetActive(visible);
                if (boss) _trailLabels[i].gameObject.SetActive(visible && _trailSite < 0);
                if (!visible) continue;
                actor.Sphere.position = boss ? TrailNodeWorld(BossNodes[i]) : TrailPlayerWorld();
                if (actor.AttackGraph.IsValid())
                {
                    float time = Mathf.Repeat(PresentationTime + i * .17f, actor.IdleClip.GetAnimationClip().length);
                    actor.IdleClip.SetTime(time);
                    if (!boss)
                    {
                        actor.ModelFacing.localRotation = Quaternion.Euler(0, actor.FacingYaw, 0);
                        SetWeaponStowed(actor, true);
                        actor.AttackMixer.SetInputWeight(0, 1f - SampleLocomotion(actor, 1f));
                    }
                    actor.AttackGraph.Evaluate(0);
                    if (!boss && actor.StrideWeight > 0f && actor.LeftToe != null && actor.RightToe != null && actor.Pelvis != null)
                    {
                        float sole = Mathf.Min(ShoeContact(actor, actor.LeftToe).y, ShoeContact(actor, actor.RightToe).y);
                        actor.Pelvis.position += actor.Sphere.TransformVector(Vector3.up * (actor.RestSoleHeight - sole) * actor.StrideWeight);
                    }
                }
                PlaceGroundShadow(actor);
                if (!boss || _trailSite >= 0) continue;
                var label = _trailLabels[i];
                var screen = _battleCamera.WorldToScreenPoint(actor.Sphere.position + Vector3.up * BossHeights[i] * 1.12f);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_referenceDesign, screen, null, out var local);
                label.anchoredPosition = local - new Vector2(_referenceDesign.rect.xMin + label.rect.width * .5f,
                    _referenceDesign.rect.yMax - label.rect.height);
            }
        }
    }
}
