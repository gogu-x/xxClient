using XiuXian.Config;
using XiuXian.Config.Rows;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using XiuXian.Network;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public sealed partial class RoleSoulJadePanel : MonoBehaviour
    {
        private const string ArtRoot = "UI/SoulJade/DesignElements/";
        private const string SoulJadeIconAtlas = "UI/QuietInkV3/SoulJade/icons";
        private static readonly Dictionary<string, Sprite> SoulJadeIcons = new Dictionary<string, Sprite>();
        private static Color Gold => Q.Gold;
        private static Color Jade => Q.Jade;
        private static Color Ivory => Q.Ink;
        private static Color Muted => Q.Muted;


        [Serializable]
        private sealed class JadeAffix
        {
            public int Key;
            public float Value;
        }

        [Serializable]
        private sealed class OwnedJade
        {
            public string InstanceId;
            public string Name;
            public string Rarity;
            public string IconKey;
            public int ConfigId;
            public int Level = 1;
            public int MaxLevel;
            public long UpgradeCost;
            public List<int> RefineAttributes = new List<int>();
            public List<JadeAffix> Affixes = new List<JadeAffix>();
        }

        private static string FormatAffix(JadeAffix affix)
        {
            var effect = GameConfig.SoulJadeEffectAffixCfg.Find(affix.Key);
            if (effect != null) return effect.Name;
            return GameConfig.BattleAttributeDisplayCfg.Get(affix.Key).Name + "  +" + affix.Value.ToString("0.#") + "%";
        }
        private readonly List<OwnedJade> ownedJades = new List<OwnedJade>();
        private int[] equipped;
        private int[] visibleSlotIds;
        private readonly List<Button> itemButtons = new List<Button>();
        private readonly List<Image> itemIcons = new List<Image>();
        private readonly List<GameObject> equippedMarkers = new List<GameObject>();
        private ScrollRect inventoryScroll;
        private GridLayoutGroup inventoryGrid;
        private TMP_Text ownedCountLabel;
        private Button equipButton;
        private Button removeButton;
        private TMP_Text serverStatusLabel;
        private SoulJadeService soulService;
        private bool serviceBound;

        private GameObject page;
        [NonSerialized] private bool pageBound;
        private GameObject toast;
        private TMP_Text detailName;
        private TMP_Text detailRarity;
        private TMP_Text detailEffect;
        private TMP_Text detailLore;
        private TMP_Text equipLabel;
        private int slotSelected;
        private int itemSelected = -1;
        private Coroutine toastRoutine;

        private void Awake()
        {
            Build();
        }

        public void Open()
        {
            Build();
            BindService();
            GetComponent<CharacterPanel>()?.HideAttributes();
            page.SetActive(true);
            page.transform.SetAsLastSibling();
            ApplyServerState();
            soulService.Reload();
        }

        public void Close()
        {
            bool wasOpen = page != null && page.activeSelf;
            ResetReforge();
            CloseJadePopup();
            if (operationView != null) operationView.SetActive(false);
            if (page != null) page.SetActive(false);
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = null;
            if (toast != null) { toast.SetActive(false); Destroy(toast); }
            toast = null;
            if (wasOpen && isActiveAndEnabled) GetComponent<CharacterPanel>()?.ShowAttributes();
        }

        private void OnDisable()
        {
            UnbindService();
            Close();
        }

        private void RefreshSlots()
        {
            int filled = 0, available = 0;
            for (int i = 0; i < sockets.Length; i++)
            {
                bool open = visibleSlotIds[i] >= 0;
                sockets[i].gameObject.SetActive(open);
                if (!open) continue;
                available++;
                if (equipped[i] >= 0) filled++;
                bool selected = i == slotSelected;
                int shown = equipped[i];
                SetJadeIcon(insetIcons[i], shown >= 0 ? OwnedIcon(ownedJades[shown]) : null);
                socketPluses[i].SetActive(shown < 0);
                var rim = sockets[i].image;
                StyleJadeSocket(rim, shown >= 0 ? ownedJades[shown] : null, selected);
            }
            socketCount.text = available > 0 ? $"{filled} / {available}" : "";
        }

        private void RefreshInventory()
        {
            while (inventoryScroll != null && itemButtons.Count < ownedJades.Count) AddInventoryCard(itemButtons.Count);
            bool hasItems = ownedJades.Count > 0;
            inventoryEmpty.text = !hasItems && soulService != null && soulService.IsSynchronized ? "尚未获得魂玉" : "";
            ownedCountLabel.text = hasItems || (soulService != null && soulService.IsSynchronized) ? ownedJades.Count + " 枚" : "";
            for (int i=0;i<itemButtons.Count;i++)
            {
                bool valid = i < ownedJades.Count;
                itemButtons[i].gameObject.SetActive(valid);
                if (!valid) continue;
                OwnedJade owned = ownedJades[i];
                SetJadeIcon(itemIcons[i], OwnedIcon(owned));
                equippedMarkers[i].SetActive(Array.IndexOf(equipped, i) >= 0);
                StyleJadeSocket(itemButtons[i].image, owned, i == itemSelected);
            }
        }

        private void RefreshDetail()
        {
            if (detailName == null) return;
            bool ready = soulService != null && soulService.CanMutate;
            bool hasSlots = visibleSlotIds[0] >= 0;
            int currentJade = equipped[slotSelected];
            bool preview = itemSelected >= 0 && itemSelected != currentJade;
            selectedSocketLabel.text = hasSlots ? "玉位 " + visibleSlotIds[slotSelected] +
                (preview ? "  ·  待镶嵌" : currentJade >= 0 ? "  ·  已镶嵌" : "  ·  空位") : "";
            serverStatusLabel.text = soulService != null &&
                (soulService.IsBusy || !soulService.IsSynchronized || soulService.LastErrorCode.HasValue) ? soulService.Status : "";
            SetActionAvailable(removeButton, ready && visibleSlotIds[slotSelected] >= 0 && equipped[slotSelected] >= 0);
            int index = itemSelected >= 0 ? itemSelected : equipped[slotSelected];
            equipButton.gameObject.SetActive(preview && hasSlots);
            removeButton.gameObject.SetActive(!preview && hasSlots && currentJade >= 0);
            if (index < 0 || index >= ownedJades.Count)
            {
                CloseJadePopup();
                detailName.text = hasSlots ? "从列表选择魂玉" : "等待玉位信息";
                detailRarity.text = "";
                SetAffixText("");
                equipLabel.text = "镶嵌";
                SetActionAvailable(equipButton, false, true);
                return;
            }

            OwnedJade owned = ownedJades[index];
            SetJadeIcon(popupIcon, OwnedIcon(owned));
            detailName.text = owned.Name;
            detailRarity.text = string.IsNullOrEmpty(owned.Rarity) ? "Lv." + owned.Level : owned.Rarity + "  ·  Lv." + owned.Level;
            var lines = new List<string>();
            for (int i=0;i<owned.Affixes.Count;i++)
            {
                JadeAffix affix = owned.Affixes[i];
                lines.Add(FormatAffix(affix));
            }
            SetAffixText(string.Join("\n", lines));
            equipLabel.text = currentJade >= 0 ? "确认替换" : "确认镶嵌";
            SetActionAvailable(equipButton, ready && visibleSlotIds[slotSelected] >= 0 && equipped[slotSelected] != index, true);
        }

        private static void SetActionAvailable(Button button, bool available, bool primary = false)
        {
            if (button == null) return;
            button.interactable = available;
            var label = button.GetComponentInChildren<TMP_Text>();
            label.color = available ? (primary ? Q.Paper : Q.Ink) : new Color32(63, 76, 73, 255);
        }

        private void SelectSlot(int index)
        {
            slotSelected = index;
            itemSelected = equipped[index];
            if (itemSelected >= 0) ShowJadePopup();
            RefreshInventory();
            RefreshSlots();
            RefreshDetail();
        }

        private void SelectLibraryJade(int index)
        {
            if (index < 0 || index >= ownedJades.Count) return;
            int mountedSlot = Array.IndexOf(equipped, index);
            if (mountedSlot >= 0) slotSelected = mountedSlot;
            itemSelected = index;
            ShowJadePopup();
            RefreshSlots();
            RefreshInventory();
            RefreshDetail();
        }

        private void EquipSelected()
        {
            OwnedJade selected = GetSelectedOwned();
            if (selected == null) { Toast("请先选择一枚魂玉"); return; }
            BindService();
            if (!soulService.Equip(visibleSlotIds[slotSelected], selected.InstanceId)) Toast(soulService.Status);
        }

        private void ShowUpgradeView()
        {
            BuildOperationView(true);
        }

        private void ShowRefineView()
        {
            BuildOperationView(false);
        }
        private OwnedJade GetSelectedOwned()
        {
            int index=itemSelected>=0?itemSelected:equipped[slotSelected];
            return index>=0 && index<ownedJades.Count ? ownedJades[index] : null;
        }

        private void RemoveSelected()
        {
            if (equipped[slotSelected] < 0) return;
            BindService();
            if (!soulService.Equip(visibleSlotIds[slotSelected], string.Empty)) Toast(soulService.Status);
        }

        private void Toast(string message)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            if (toast != null) Destroy(toast);
            var panel = Panel(page.transform, "SoulJadeToast",
                new Vector2(0.5f, 0.5f), new Vector2(0f, -540f),
                new Vector2(760f, 122f), new Vector2(0.5f, 0.5f),
                Q.Paper);
            toast = panel.gameObject;
            Text(toast.transform, "Message", message, 34,
                Vector2.zero, new Vector2(720f, 110f), new Vector2(0.5f, 0.5f),
                Ivory, TextAlignmentOptions.Center, true);
            toastRoutine = StartCoroutine(HideToast());
        }

        private IEnumerator HideToast()
        {
            yield return new WaitForSeconds(1.7f);
            if (toast != null) Destroy(toast);
            toast = null;
            toastRoutine = null;
        }

        private static void StyleJadeSocket(Image frame, OwnedJade item, bool selected)
        {
            frame.sprite = Q.Sprite(selected ? "jade-hex-active" : "jade-hex-socket");
            if (item == null)
            {
                frame.color = new Color32(174, 181, 174, 255);
                return;
            }

            // The palette stores dark text tints. Preserve their hue on the shaded metal.
            Color.RGBToHSV(Rarity(item.Rarity), out float hue, out float saturation, out _);
            frame.color = Color.HSVToRGB(hue, saturation * .84f, 1f);
        }

        private static Color Rarity(string rarity)
        {
            foreach (var row in GameConfig.RarityDisplayCfg.Rows)
                if (row.Name == rarity && ColorUtility.TryParseHtmlString(row.Tint, out var tint)) return tint;
            return Q.Jade;
        }

        private static Sprite LoadIcon(string name) => Resources.Load<Sprite>(ArtRoot + name);

        private static void SetJadeIcon(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.preserveAspect = true;
            image.enabled = sprite != null;
            image.color = sprite != null ? Color.white : Color.clear;
        }

        private static Image Art(Transform parent, string name, string asset,
            Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivotOverride = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivotOverride ?? (anchor.x > 0.5f && anchor.y >= 1f ? new Vector2(0.5f, 1f) : anchor);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = LoadIcon(asset);
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static Image StretchArt(Transform parent, string name, string asset, Color color)
        {
            var viewport = new GameObject(name + "AspectViewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(parent, false);
            RectTransform viewportRect = viewport.GetComponent<RectTransform>();
            Stretch(viewportRect);
            viewport.transform.SetAsFirstSibling();

            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(viewport.transform, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            Sprite sprite = LoadIcon(asset);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.color = color;
            image.raycastTarget = false;
            image.maskable = true;

            if (sprite != null)
            {
                var fitter = go.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
            }
            return image;
        }
        private static Button SpriteButton(Transform parent, string name, string asset,
            Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot, UnityAction action)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.sprite = LoadIcon(asset);
            image.preserveAspect = true;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(action);
            return button;
        }

        private static Button HitTarget(Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 size, UnityAction action)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.001f);
            image.raycastTarget = true;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (action != null) button.onClick.AddListener(action);
            return button;
        }

        private static Button ColorButton(Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 size, Color color, UnityAction action)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (action != null) button.onClick.AddListener(action);
            return button;
        }

        private static RectTransform Panel(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static RectTransform Panel(Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static TMP_Text Text(Transform parent, string name, string value, int size,
            Vector2 position, Vector2 box, Vector2 anchor, Color color,
            TextAlignmentOptions alignment, bool bold, Vector2? pivotOverride = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivotOverride ?? anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = box;
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}










