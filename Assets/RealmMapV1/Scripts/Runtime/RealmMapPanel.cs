using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using RealmArt = XiuXian.RealmMap.RealmMapArt;

namespace XiuXian.RealmMap
{
    /// <summary>
    /// Every entrance, status label and terrain layer is a separate UI object.
    /// No network requests or save writes. The host supplies availability and binds EntryRequested.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class RealmMapPanel : MonoBehaviour
    {
        public event Action<RealmMapNode> EntryRequested;
        public event Action Closed;
        public float Zoom => zoom;
        public int NodeCount => layout?.nodes?.Length ?? 0;
        public RealmMapNode SelectedNode { get; private set; }
        [NonSerialized] private bool callbacksBound;
        private RealmMapLayout layout;
        private RectTransform design, viewport, world;
        private GameObject details;
        private TMP_Text detailName, detailRegion, detailBody, detailState;
        private Button enterButton;
        private TMP_Text enterButtonLabel;
        private float zoom = 1, baseScale = 1, ignoreClickUntil;
        private readonly Dictionary<int, Vector2> pointers = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, PointerEventData> pointerEvents = new Dictionary<int, PointerEventData>();
        private readonly HashSet<int> suppressedPointers = new HashSet<int>();
        private readonly List<RectTransform> nameplates = new List<RectTransform>();
        private readonly Dictionary<string, EntryAvailability> entryAvailability = new Dictionary<string, EntryAvailability>();
        private readonly Dictionary<string, EntryVisual> entryVisuals = new Dictionary<string, EntryVisual>();
        private RealmMapEntranceMotion selectedMotion;
        // Floating controls clear the back button. Terrain fills the area underneath.
        private const float BottomControlClearance = 136f;
        private Vector2 lastViewportSize;

        private sealed class EntryAvailability
        {
            public bool available;
            public string detailMessage;
        }

        private sealed class EntryVisual
        {
            public RealmMapEntranceMotion motion;
            public Image nameplate;
            public TMP_Text name;
            public Image statusBackground;
            public TMP_Text statusText;
        }

        private void Awake() { BuildForPreview(); }
        private void OnEnable() { if (!callbacksBound) BuildForPreview(); }
        private void OnDisable() { ClearPointers(); ResetEntranceMotion(); }
        private void LateUpdate()
        {
            if (design == null || viewport == null || world == null || layout == null) return;
            design.GetComponent<RealmMapPortraitFit>().ApplyLayout();
            if (viewport.rect.size == lastViewportSize) return;
            lastViewportSize = viewport.rect.size;
            // Preserve the explored map center and zoom when the phone changes size.
            Vector2 center = world.anchoredPosition / Mathf.Max(.001f, baseScale * zoom);
            baseScale = Mathf.Max(viewport.rect.width / layout.map_width, viewport.rect.height / layout.map_height);
            world.localScale = Vector3.one * (baseScale * zoom);
            world.anchoredPosition = center * (baseScale * zoom);
            RefreshNameplateScale();
            ClampWorld();
        }
        private void OnApplicationFocus(bool focused)
        {
            if (!focused) { ClearPointers(); ResetEntranceMotion(); }
        }

        private void ClearPointers()
        {
            pointers.Clear(); pointerEvents.Clear(); suppressedPointers.Clear();
        }

        public static RealmMapPanel Show(Transform parent)
        {
            var root = RealmArt.Rect(parent, "RealmMapPreview", 0, 0, 0, 0);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            return root.gameObject.AddComponent<RealmMapPanel>();
        }

        public void Open()
        {
            gameObject.SetActive(true);
            if (design == null) BuildForPreview();
            foreach (var entry in entryVisuals) RefreshNodeStatus(entry.Key);
            if (SelectedNode != null) RefreshEntryState();
            transform.SetAsLastSibling();
        }

        public void Close() { gameObject.SetActive(false); Closed?.Invoke(); }

        /// <summary>Explicitly rebuilds composition; usable by the package's editor prefab builder.</summary>
        public void BuildForPreview()
        {
            callbacksBound = true;
            ResetEntranceMotion();
            foreach (var layerName in new[] { "MapViewport", "RealmMapDesign" })
            {
                var old = transform.Find(layerName);
                if (old == null) continue;
                old.gameObject.SetActive(false);
                old.name += "-Retired";
                if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            }
            viewport = world = null;
            ClearPointers(); nameplates.Clear(); entryVisuals.Clear(); SelectedNode = null;
            var screenBackground = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            screenBackground.color = RealmArt.Paper;
            screenBackground.raycastTarget = true;
            layout = RealmArt.LoadLayout();
            design = RealmArt.Rect(transform, "RealmMapDesign", 0, 0, RealmArt.DesignWidth, RealmArt.DesignHeight);
            design.anchorMin = design.anchorMax = design.pivot = new Vector2(.5f, .5f);
            design.anchoredPosition = Vector2.zero;
            design.gameObject.AddComponent<RealmMapPortraitFit>().ApplyLayout();
            var back = BuildBackButton();
            if (layout == null || layout.map_width <= 0 || layout.map_height <= 0 || RealmArt.Sprite("world-map-base") == null)
            {
                RealmArt.Text(design, "MissingResources", "秘境资源未导入", 100, 700, 741, 140, 38);
                return;
            }
            layout.initial_zoom = layout.initial_zoom > 0 ? layout.initial_zoom : 1.1f;
            // A zoom of one fits the nearest terrain edge to the full viewport.
            layout.min_zoom = Mathf.Clamp(layout.min_zoom, 1f, 1.6f);
            layout.max_zoom = Mathf.Max(layout.min_zoom, layout.max_zoom > 0 ? layout.max_zoom : 1.6f);
            viewport = RealmArt.Rect(transform, "MapViewport", 0, 0, 0, 0);
            viewport.SetAsFirstSibling();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = viewport.offsetMax = Vector2.zero;
            var surface = viewport.gameObject.AddComponent<Image>(); surface.color = RealmArt.Paper;
            viewport.gameObject.AddComponent<RectMask2D>();
            AddGesture(viewport.gameObject);
            world = RealmArt.Rect(viewport, "WorldLayers", 0, 0, layout.map_width, layout.map_height);
            world.anchorMin = world.anchorMax = world.pivot = new Vector2(.5f, .5f);
            world.anchoredPosition = Vector2.zero;
            RealmArt.Art(world, "world-map-base", 0, 0, layout.map_width, layout.map_height, false);
            if (layout.nodes != null)
                foreach (var node in layout.nodes) BuildNode(node);
            RealmArt.Art(design, "gate-profile", 20, 20, 244, 81, false);
            var title = RealmArt.Text(design, "Title", string.IsNullOrEmpty(layout.title) ? "山海秘境" : layout.title,
                49, 14, 192, 66, 32, RealmArt.Paper, TextAlignmentOptions.MidlineLeft);
            title.enableWordWrapping = false;
            title.overflowMode = TextOverflowModes.Overflow;
            RealmArt.Text(design, "Region", layout.region, 50, 64, 171, 29, 20,
                new Color32(179, 216, 202, 255), TextAlignmentOptions.Left);
            ControlButton("ZoomIn", "+", 1425, () => SetZoom(zoom * 1.2f));
            ControlButton("ZoomOut", "−", 1520, () => SetZoom(zoom / 1.2f));
            var locate = ControlButton("Locate", "", 1330, ResetView);
            RealmArt.Art(locate.transform, "map_locate", 17, 14, 50, 50);
            const string gestures = "拖动探索 · 双指缩放";
            var shadow = RealmArt.Text(design, "GestureCaptionShadow", gestures, 242, 0, 461, 50, 26,
                new Color32(12, 32, 41, 240));
            var caption = RealmArt.Text(design, "GestureCaption", gestures, 240, 0, 461, 50, 26,
                new Color32(255, 248, 224, 255));
            caption.outlineColor = new Color32(20, 42, 49, 255);
            caption.outlineWidth = .15f;
            PinBottom(shadow.rectTransform, 45);
            PinBottom(caption.rectTransform, 47);
            BuildDetails();
            ResetView();
            back.transform.SetAsLastSibling();
        }

        private Button BuildBackButton()
        {
            var hit = RealmArt.Fill(design, "Back", 24, 0, 204, 108, Color.clear);
            PinBottom(hit.rectTransform, 18f);
            hit.raycastTarget = true;
            var plate = RealmArt.Art(hit.transform, "gate-map-back", 4, 16, 190, 76);
            var label = RealmArt.Text(plate.transform, "Label", "返回", 70, 6, 96, 61, 35,
                new Color32(247, 242, 219, 255));
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var button = hit.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState { pressedSprite = RealmArt.Sprite("gate-map-back-pressed") };
            button.onClick.AddListener(Close);
            return button;
        }

        private static void PinBottom(RectTransform rect, float bottom)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, bottom);
        }

        private Button ControlButton(string name, string label, float y, UnityAction action)
        {
            var button = RealmArt.Button(design, name, label, 825, y, 84, 84, action, false, 42);
            PinBottom((RectTransform)button.transform, BottomControlClearance + RealmArt.DesignHeight - y - 84f);
            var disc = RealmArt.Rect(button.transform, "ControlDisc", 0, 0, 84, 84).gameObject.AddComponent<RealmMapControlDisc>();
            disc.raycastTarget = false;
            disc.transform.SetAsFirstSibling();
            return button;
        }

        private void BuildNode(RealmMapNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.art)) return;
            float x = layout.normalized ? node.x * layout.map_width : node.x;
            float y = layout.normalized ? node.y * layout.map_height : node.y;
            float w = Mathf.Max(32, node.width), h = Mathf.Max(32, node.height);
            var button = RealmArt.Button(world, "Entrance-" + node.id, "", x, y, w, h, () => SelectNode(node));
            var rect = (RectTransform)button.transform;
            rect.pivot = new Vector2(.5f, 0);
            // node x/y is the ground contact, independent of generated Sprite pivot.
            rect.anchoredPosition = new Vector2(x, -y);
            var art = RealmArt.Art(rect, "gate-" + node.art, 0, 0, w, h);
            // Preserve-aspect artwork must stay grounded when its aspect differs from the hit area.
            art.rectTransform.anchorMin = art.rectTransform.anchorMax = art.rectTransform.pivot = new Vector2(.5f, 0);
            art.rectTransform.anchoredPosition = Vector2.zero;
            var visual = new EntryVisual { motion = art.gameObject.AddComponent<RealmMapEntranceMotion>() };
            entryVisuals[node.id] = visual;
            AddGesture(rect.gameObject);
            if (node.show_label)
            {
                int count = Mathf.Clamp((node.name ?? "").Length, 1, 8);
                float width = count * 26 + 32;
                visual.nameplate = RealmArt.Fill(rect, "EntranceNameplate", 0, 0, width, 40, RealmArt.Paper);
                var plate = visual.nameplate.rectTransform;
                plate.anchorMin = plate.anchorMax = new Vector2(.5f, 0f);
                plate.pivot = new Vector2(.5f, 1f);
                plate.anchoredPosition = new Vector2(0f, -3f);
                nameplates.Add(plate);
                visual.name = RealmArt.Text(plate, "EntranceName", node.name, 3, 0, width - 6, 40, 25);
                visual.name.enableWordWrapping = false;
            }
            var status = RealmArt.Fill(rect, "EntranceStatus", 0, 0, 106, 38, RealmArt.Paper);
            status.rectTransform.anchorMin = status.rectTransform.anchorMax = new Vector2(.5f, 0);
            status.rectTransform.pivot = new Vector2(.5f, 1);
            status.rectTransform.anchoredPosition = new Vector2(0, -8);
            nameplates.Add(status.rectTransform);
            visual.statusBackground = status;
            visual.statusText = RealmArt.Text(status.transform, "StatusText", "", 3, 1, 100, 36, 24);
            RefreshNodeStatus(node.id);
        }

        private void BuildDetails()
        {
            var rect = RealmArt.Rect(design, "EntranceDetails", 34, 1260, 873, 385);
            PinBottom(rect, BottomControlClearance + 14f);
            details = rect.gameObject;
            var paper = details.AddComponent<Image>(); paper.color = new Color(RealmArt.Paper.r, RealmArt.Paper.g, RealmArt.Paper.b, .97f);
            var outline = details.AddComponent<Outline>(); outline.effectColor = RealmArt.Rule; outline.effectDistance = Vector2.one;
            detailName = RealmArt.Text(rect, "Name", "", 28, 20, 680, 64, 38, RealmArt.Ink, TextAlignmentOptions.Left);
            detailRegion = RealmArt.Text(rect, "Region", "", 30, 90, 700, 40, 24, RealmArt.Muted, TextAlignmentOptions.Left);
            detailBody = RealmArt.Text(rect, "Description", "", 30, 145, 810, 74, 26, RealmArt.Ink, TextAlignmentOptions.TopLeft);
            detailState = RealmArt.Text(rect, "EntryState", "", 30, 238, 450, 94, 26, RealmArt.Muted, TextAlignmentOptions.Left);
            RealmArt.Button(rect, "CloseDetails", "×", 780, 20, 65, 65,
                () => { details.SetActive(false); ResetEntranceMotion(); }, false, 36);
            enterButton = RealmArt.Button(rect, "EnterRealm", "进入秘境", 515, 260, 320, 88, RequestSelectedEntry, true, 31);
            enterButtonLabel = enterButton.GetComponentInChildren<TMP_Text>();
            details.SetActive(false);
        }

        public void SelectNode(RealmMapNode node)
        {
            if (node == null || Time.unscaledTime < ignoreClickUntil || details == null) return;
            ResetEntranceMotion();
            SelectedNode = node;
            if (entryVisuals.TryGetValue(node.id, out var visual))
            {
                selectedMotion = visual.motion;
                selectedMotion.Play(14 / Mathf.Max(.001f, baseScale * zoom));
            }
            detailName.text = node.name;
            detailRegion.text = string.IsNullOrEmpty(node.region) ? layout.region : node.region;
            detailBody.text = node.description ?? "";
            RefreshEntryState();
            details.SetActive(true);
        }

        private void RefreshEntryState()
        {
            bool available = SelectedNode != null && IsEntryAvailable(SelectedNode.id);
            bool canEnter = available && EntryRequested != null;
            EntryAvailability state = null;
            if (SelectedNode != null) entryAvailability.TryGetValue(SelectedNode.id, out state);
            if (detailState != null)
            {
                detailState.text = state != null && !string.IsNullOrEmpty(state.detailMessage)
                    ? state.detailMessage : available ? "该秘境已开放" : "该秘境尚未开放";
                detailState.color = available ? RealmArt.Jade : RealmArt.Muted;
            }
            if (enterButton != null) enterButton.interactable = canEnter;
            if (enterButtonLabel != null) enterButtonLabel.text = !available ? "尚未开放" : canEnter ? "进入秘境" : "暂不可进入";
        }

        /// <summary>Host-owned availability. Unspecified entrances remain closed.</summary>
        public void SetEntryAvailability(string id, bool available, string detailMessage)
        {
            if (string.IsNullOrEmpty(id)) return;
            entryAvailability[id] = new EntryAvailability { available = available, detailMessage = detailMessage };
            RefreshNodeStatus(id);
            if (SelectedNode != null && SelectedNode.id == id) RefreshEntryState();
        }

        public bool IsEntryAvailable(string id)
        {
            return !string.IsNullOrEmpty(id) && entryAvailability.TryGetValue(id, out var state) && state.available;
        }

        private void RefreshNodeStatus(string id)
        {
            if (!entryVisuals.TryGetValue(id, out var visual)) return;
            bool available = IsEntryAvailable(id);
            if (visual.nameplate != null)
            {
                visual.nameplate.color = available ? new Color32(22, 61, 69, 250) : new Color32(247, 241, 222, 240);
                visual.name.color = available ? RealmArt.Paper : RealmArt.Ink;
            }
            // A closed entrance reports its status in the detail panel when selected.
            // The map itself keeps only named landmarks and newly open, unnamed gates labeled.
            visual.statusBackground.gameObject.SetActive(available && visual.nameplate == null);
            visual.statusText.text = available ? "开放" : "未开放";
            visual.statusText.color = available ? RealmArt.Jade : new Color32(108, 113, 107, 255);
            visual.statusBackground.color = available
                ? new Color32(229, 240, 226, 239) : new Color32(246, 242, 231, 218);
        }

        private void ResetEntranceMotion()
        {
            if (selectedMotion != null) selectedMotion.Stop();
            selectedMotion = null;
        }

        private void RequestSelectedEntry()
        {
            if (SelectedNode == null) return;
            if (IsEntryAvailable(SelectedNode.id) && EntryRequested != null) EntryRequested(SelectedNode);
            else RefreshEntryState();
        }

        private void AddGesture(GameObject target)
        {
            target.AddComponent<RealmMapGestureSurface>().owner = this;
        }

        public void ResetView()
        {
            if (world == null || viewport == null) return;
            baseScale = Mathf.Max(viewport.rect.width / layout.map_width, viewport.rect.height / layout.map_height);
            lastViewportSize = viewport.rect.size;
            zoom = Mathf.Clamp(layout.initial_zoom, layout.min_zoom, layout.max_zoom);
            float scale = baseScale * zoom;
            world.localScale = Vector3.one * scale;
            world.anchoredPosition = new Vector2((.5f - layout.initial_center_x) * layout.map_width * scale,
                (layout.initial_center_y - .5f) * layout.map_height * scale);
            RefreshNameplateScale();
            ClampWorld();
        }

        public void SetZoom(float value) { ZoomAt(value, Vector2.zero); }
        private void ZoomAt(float value, Vector2 focus)
        {
            if (world == null) return;
            float previous = Mathf.Max(.001f, baseScale * zoom);
            zoom = Mathf.Clamp(value, layout.min_zoom, layout.max_zoom);
            float current = baseScale * zoom;
            Vector2 focusWorld = (focus - world.anchoredPosition) / previous;
            world.localScale = Vector3.one * current;
            world.anchoredPosition = focus - focusWorld * current;
            RefreshNameplateScale();
            ClampWorld();
        }

        private void RefreshNameplateScale()
        {
            // Nameplates live in the full-screen world. Match the safe-area UI's minimum text size.
            float scale = Mathf.Max(1, design.localScale.x / Mathf.Max(.001f, baseScale * zoom));
            foreach (var plate in nameplates)
                if (plate != null) plate.localScale = Vector3.one * scale;
        }
        private void ClampWorld()
        {
            float x = Mathf.Max(0, (layout.map_width * baseScale * zoom - viewport.rect.width) * .5f);
            float y = Mathf.Max(0, (layout.map_height * baseScale * zoom - viewport.rect.height) * .5f);
            Vector2 p = world.anchoredPosition;
            world.anchoredPosition = new Vector2(Mathf.Clamp(p.x, -x, x), Mathf.Clamp(p.y, -y, y));
        }

        private bool Local(PointerEventData e, out Vector2 point)
        {
            point = Vector2.zero;
            if (viewport == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.pressEventCamera, out point)) return false;
            // WorldLayers is anchored at the viewport center; the viewport itself has a top-left pivot.
            point -= viewport.rect.center;
            return true;
        }
        public void PointerDown(PointerEventData e)
        {
            if (!Local(e, out var point)) return;
            pointers[e.pointerId] = point;
            pointerEvents[e.pointerId] = e;
            if (pointers.Count > 1) SuppressGestureClicks();
        }
        public void PointerUp(PointerEventData e)
        {
            if (suppressedPointers.Remove(e.pointerId))
            {
                e.eligibleForClick = false;
                ignoreClickUntil = Time.unscaledTime + .15f;
            }
            pointers.Remove(e.pointerId);
            pointerEvents.Remove(e.pointerId);
        }
        private void SuppressGestureClicks()
        {
            foreach (var pointer in pointerEvents)
            {
                pointer.Value.eligibleForClick = false;
                suppressedPointers.Add(pointer.Key);
            }
            ignoreClickUntil = Time.unscaledTime + .15f;
        }
        public void BeginDrag(PointerEventData e)
        {
            if (!pointers.ContainsKey(e.pointerId)) PointerDown(e);
            SuppressGestureClicks();
        }
        public void Drag(PointerEventData e)
        {
            if (world == null || !Local(e, out var point)) return;
            e.eligibleForClick = false;
            if (!pointers.TryGetValue(e.pointerId, out var previous)) previous = point;
            Vector2 oldCenter; float oldDistance;
            Pair(out oldCenter, out oldDistance);
            pointers[e.pointerId] = point;
            if (pointers.Count == 2 && oldDistance > .01f)
            {
                Vector2 center; float distance;
                Pair(out center, out distance);
                ZoomAt(zoom * distance / oldDistance, oldCenter);
                world.anchoredPosition += center - oldCenter;
            }
            else world.anchoredPosition += point - previous;
            ignoreClickUntil = Time.unscaledTime + .15f;
            ClampWorld();
        }
        private void Pair(out Vector2 center, out float distance)
        {
            center = Vector2.zero; distance = 0;
            if (pointers.Count != 2) return;
            var iterator = pointers.Values.GetEnumerator();
            iterator.MoveNext(); var a = iterator.Current; iterator.MoveNext(); var b = iterator.Current;
            center = (a + b) * .5f; distance = Vector2.Distance(a, b);
        }
        public void Scroll(PointerEventData e)
        {
            if (Local(e, out var point)) ZoomAt(zoom * Mathf.Pow(1.15f, e.scrollDelta.y), point);
        }
    }
}
