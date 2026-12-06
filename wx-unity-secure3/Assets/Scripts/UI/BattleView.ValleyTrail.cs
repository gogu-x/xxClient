using System;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Config;
using XiuXian.RealmMap;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private const int MapGrid = 5;
        private static System.Collections.Generic.IReadOnlyList<XiuXian.Config.Rows.TrailBossCfgRow> Bosses => GameConfig.TrailBossCfg.Rows;
        private bool _onTrail;
        private int _trailSite = -1, _encounterSlot = -1;
        private bool[] _trailCleared = Array.Empty<bool>();
        private RealmMapNode _realmNode;
        private EncounterMapScroll _trailScroll;
        private RectTransform[] _trailMarkers;
        private Vector2 _mapViewport;
        private bool _fromRealmMap;

        private static Color BossTint(int i)
        {
            ColorUtility.TryParseHtmlString(Bosses[i].Tint, out var color);
            return color;
        }

        private static Sprite LoadTrailBackdrop(string name)
        {
            var texture = XiuXian.RealmMap.GameplayContent.Load<Texture2D>("BattleScenes/" + name);
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f,
                100f, 0, SpriteMeshType.FullRect);
        }

        private void OpenValleyTrail()
        {
            RemoveTrailActors();
            _onTrail = true;
            _trailCleared = new bool[MapGrid * MapGrid];
            ContinueValleyTrail();
        }

        private void ContinueValleyTrail()
        {
            if (Array.TrueForAll(_trailCleared, defeated => defeated))
                Array.Clear(_trailCleared, 0, _trailCleared.Length);
            _trailSite = _encounterSlot = -1;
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
            if (_trailScroll == null) BuildEncounterMap();
            _trailScroll.gameObject.SetActive(true);
            for (int i = 0; i < _trailMarkers.Length; i++)
                _trailMarkers[i].gameObject.SetActive(!_trailCleared[i]);
            _logPlate.gameObject.SetActive(false);
            LayoutEncounterMap();
        }

        private void BuildEncounterMap()
        {
            var viewport = Q.Rect(transform, "EncounterMap", 0, 0, 0, 0);
            viewport.SetSiblingIndex(_referenceDesign.GetSiblingIndex());
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            viewport.gameObject.AddComponent<RectMask2D>();
            _trailScroll = viewport.gameObject.AddComponent<EncounterMapScroll>();
            _trailScroll.viewport = viewport;
            _trailScroll.movementType = ScrollRect.MovementType.Clamped;
            _trailScroll.decelerationRate = .09f;
            var terrain = Q.Rect(viewport, "Terrain", 0, 0, 1, 1);
            terrain.anchorMin = terrain.anchorMax = terrain.pivot = Vector2.one * .5f;
            _trailScroll.content = terrain;
            var art = terrain.gameObject.AddComponent<RawImage>();
            terrain.gameObject.AddComponent<EncounterMapPointer>().Map = _trailScroll;
            art.texture = XiuXian.RealmMap.GameplayContent.Load<Texture2D>("BattleScenes/RealmExpanse");
            const float span = .62f;
            float x = _realmNode?.x ?? .46f, y = _realmNode?.y ?? .46f;
            // The world-map entrances occupy the central portion of its artwork.
            // Map that extent to the corresponding biome of the illustrated terrain.
            art.uvRect = new Rect(Mathf.InverseLerp(.23f, .78f, x) * (1f - span),
                (1f - Mathf.InverseLerp(.28f, .78f, y)) * (1f - span), span, span);
            int seed = RealmSeed();
            var random = new System.Random(seed);
            _trailMarkers = new RectTransform[_trailCleared.Length];
            for (int i = 0; i < _trailMarkers.Length; i++)
            {
                int slot = i;
                var boss = Bosses[EncounterType(slot)];
                var hit = Q.Rect(terrain, "Encounter-" + slot, 0, 0, 1, 1);
                hit.pivot = Vector2.one * .5f;
                hit.anchorMin = hit.anchorMax = new Vector2(
                    (i % MapGrid + .3f + (float)random.NextDouble() * .4f) / MapGrid,
                    (i / MapGrid + .3f + (float)random.NextDouble() * .4f) / MapGrid);
                hit.anchoredPosition = Vector2.zero;
                var target = hit.gameObject.AddComponent<Image>();
                target.color = Color.clear;
                var button = hit.gameObject.AddComponent<Button>();
                hit.gameObject.AddComponent<EncounterMapPointer>().Map = _trailScroll;
                button.targetGraphic = target;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => StartMapEncounter(slot));
                var icon = Q.Rect(hit, boss.Name, 0, 0, 0, 0);
                icon.anchorMin = Vector2.one * .14f;
                icon.anchorMax = Vector2.one * .86f;
                icon.offsetMin = icon.offsetMax = Vector2.zero;
                var rim = icon.gameObject.AddComponent<Image>();
                rim.sprite = HudArt("RelicMount");
                rim.color = new Color(1f, 1f, 1f, .90f);
                rim.raycastTarget = false;
                var monster = Q.Rect(icon, "Monster", 0, 0, 0, 0);
                monster.anchorMin = Vector2.one * .08f;
                monster.anchorMax = Vector2.one * .92f;
                monster.offsetMin = monster.offsetMax = Vector2.zero;
                var image = monster.gameObject.AddComponent<Image>();
                image.sprite = HudArt("CloudGate/Enemies/" + boss.WxModel);
                image.preserveAspect = true;
                image.raycastTarget = false;
                var outline = monster.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.98f, .94f, .81f, .75f);
                outline.effectDistance = new Vector2(1.2f, -1.2f);
                _trailMarkers[i] = hit;
            }
            _mapViewport = Vector2.zero;
        }

        private int RealmSeed()
        {
            int seed = 17;
            foreach (char c in _realmNode?.id ?? "qingyun") seed = unchecked(seed * 31 + c);
            return seed & int.MaxValue;
        }

        private int EncounterType(int slot) => (RealmSeed() % Bosses.Count + slot) % Bosses.Count;

        private void LayoutEncounterMap()
        {
            if (_trailScroll == null || !_trailScroll.gameObject.activeSelf) return;
            Vector2 size = _trailScroll.viewport.rect.size;
            if (size == _mapViewport || size.x <= 0 || size.y <= 0) return;
            var center = _mapViewport == Vector2.zero ? Vector2.one * .5f : _trailScroll.normalizedPosition;
            _mapViewport = size;
            float shorter = Mathf.Min(size.x, size.y);
            float side = Mathf.Max(shorter * 3.5f, Mathf.Max(size.x, size.y) * 1.9f);
            _trailScroll.SetBaseSide(side);
            foreach (var marker in _trailMarkers) marker.sizeDelta = Vector2.one * (shorter * .098f);
            _trailScroll.StopMovement();
            _trailScroll.normalizedPosition = center;
        }

        private bool SelectMapEncounter(int slot)
        {
            if (!_onTrail || _trailSite >= 0 || !_canBeginBattle || slot < 0 ||
                slot >= _trailCleared.Length || _trailCleared[slot]) return false;
            _encounterSlot = slot;
            _trailSite = EncounterType(slot);
            _trailScroll.StopMovement();
            _trailScroll.gameObject.SetActive(false);
            return true;
        }

        private void StartMapEncounter(int slot)
        {
            if (SelectMapEncounter(slot)) BeginBattle();
        }

        private void RemoveTrailActors()
        {
            if (_trailScroll == null) return;
            _trailScroll.gameObject.SetActive(false);
            Destroy(_trailScroll.gameObject);
            _trailScroll = null;
            _trailMarkers = null;
        }
    }
}
