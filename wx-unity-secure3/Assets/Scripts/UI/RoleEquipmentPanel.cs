using XiuXian.Config;
using XiuXian.Config.Rows;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XiuXian.Network;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    /// <summary>Server-authoritative equipment view hosted inside the character screen.</summary>
    public sealed class RoleEquipmentPanel : MonoBehaviour
    {
        private const string PageName = "RoleEquipmentV4";
        private GameObject _picker;
        private RectTransform _pickerSurface;
        private RectTransform _pickerViewport;
        private Button _closePickerButton;
        private int _pickerItemCount;
        private float _pickerAvailableHeight;
        private readonly TMP_Text[] _detailStats = new TMP_Text[4];
        private TMP_Text _detailName;
        private TMP_Text _detailLevel;
        private Image _detailIcon;
        private int[] _displayedSlotIds = Array.Empty<int>();

        private static Color Gold => Q.Gold;
        private static Color Ice => Q.Blue;
        private static readonly Color Panel = new(0.018f, 0.065f, 0.09f, 0.96f);

        private TMP_FontAsset _font;
        private GameObject _page;
        private TMP_Text _attributeText;
        private TMP_Text _inventoryStatus;
        private GameObject _equippedDetails;
        private TMP_Text _loadoutHeading;
        private TMP_Text _statusText;
        private RectTransform _inventoryContent;
        private Button _unequipButton;
        private Button _changeButton;
        private Button _resyncButton;
        private Button[] _slotButtons = Array.Empty<Button>();
        private TMP_Text[] _slotLabels;
        private Image[] _slotIcons;
        private Image[] _slotFrames;
        private readonly List<Button> _itemButtons = new();
        private RoleEquipmentData _data;
        private NetworkManager _handlerConnection;
        private int _selectedSlot;
        private bool _requestPending;
        private bool _isSynchronized;
        private bool _pendingIsChange;
        private ulong _pendingRequestId;
        private float _requestDeadline;
        private static ulong _nextRequestId = (ulong)DateTime.UtcNow.Ticks;
        private static float RequestTimeoutSeconds => GameConfig.ClientRuntimeCfg.Get(1).RequestTimeout;

        /// <summary>登录会话切换时清除装备快照，不创建新的网络或页面对象。</summary>
        public static void ClearSession()
        {
            foreach (var panel in FindObjectsByType<RoleEquipmentPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                panel.ResetSession();
        }

        private void ResetSession()
        {
            _data = null;
            _isSynchronized = false;
            _requestPending = false;
            _pendingRequestId = 0;
            if (_picker != null) _picker.SetActive(false);
            ShowUnavailableView();
            RefreshArtDetail();
            SetControlsInteractable(false);
        }

        private void OnDisconnected(string reason)
        {
            ResetSession();
            ShowSyncFailure("连接已断开，请连接服务器后重新同步");
        }

        private void Update()
        {
            if (!_requestPending || Time.unscaledTime < _requestDeadline) return;
            _requestPending = false;
            _pendingRequestId = 0;
            ShowSyncFailure("同步超时，请重新同步确认装备状态");
        }

        private void LateUpdate()
        {
            if (_picker == null || !_picker.activeInHierarchy || _pickerSurface == null) return;
            var parent = _pickerSurface.parent as RectTransform;
            if (parent != null && Mathf.Abs(parent.rect.height - _pickerAvailableHeight) > .5f)
                ResizePicker(_pickerItemCount);
        }

        private void Awake()
        {
            _font = TMP_Settings.defaultFontAsset;
            BuildPage();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
                return;

            _handlerConnection = NetworkManager.Instance;
            if (_handlerConnection == null)
                return;
            _handlerConnection.RegisterProtoHandler("GetRoleEquipmentAck", GetRoleEquipmentAck.Parser, OnLoadoutReceived);
            _handlerConnection.RegisterProtoHandler("ChangeRoleEquipmentAck", ChangeRoleEquipmentAck.Parser, OnChangeReceived);
            _handlerConnection.OnDisconnected += OnDisconnected;
        }

        private void OnDisable()
        {
            Close();
            _requestPending = false;
            _pendingRequestId = 0;
            _isSynchronized = false;
            if (_handlerConnection != null)
            {
                _handlerConnection.UnregisterHandler("GetRoleEquipmentAck");
                _handlerConnection.UnregisterHandler("ChangeRoleEquipmentAck");
                _handlerConnection.OnDisconnected -= OnDisconnected;
            }
            _handlerConnection = null;
        }

        public void OpenSlot(int slot)
        {
            _selectedSlot = slot;
            Open();
        }

        public void Open()
        {
            if (_page == null)
                BuildPage();
            var character = GetComponent<CharacterPanel>();
            if (character != null) character.HideAttributes();
            _page.SetActive(true);
            _page.transform.SetAsLastSibling();
            if (_data == null) ShowUnavailableView();
            else RefreshView();
            SetStatus(_data == null ? "" : "正在同步角色装备…", Ice);
            RequestLoadout();
            RefreshArtDetail();
        }

        private void Close()
        {
            bool wasOpen = _page != null && _page.activeSelf;
            if (_picker != null) _picker.SetActive(false);
            if (_page != null)
                _page.SetActive(false);
            if (wasOpen && isActiveAndEnabled)
            {
                var character = GetComponent<CharacterPanel>();
                if (character != null) character.ShowAttributes();
            }
        }

        private void RequestLoadout()
        {
            if (_requestPending) return;
            var net = NetworkManager.Instance;
            if (net == null || !net.IsConnected)
            {
                ShowSyncFailure("连接服务器后可查看装备");
                return;
            }

            BeginRequest(false);
            SetStatus(_data == null ? "" : "正在同步角色装备…", Ice);
            net.SendProto(new GetRoleEquipmentReq { RequestId = _pendingRequestId });
        }

        private void BeginRequest(bool isChange)
        {
            _requestPending = true;
            _pendingIsChange = isChange;
            _isSynchronized = false;
            _pendingRequestId = ++_nextRequestId;
            _requestDeadline = Time.unscaledTime + RequestTimeoutSeconds;
            SetControlsInteractable(false);
            if (_resyncButton != null) _resyncButton.gameObject.SetActive(false);
        }

        private bool CompleteRequest(ulong requestId, bool isChange)
        {
            if (!_requestPending || _pendingRequestId != requestId || _pendingIsChange != isChange) return false;
            _requestPending = false;
            _pendingRequestId = 0;
            return true;
        }

        private void ShowSyncFailure(string message)
        {
            _isSynchronized = false;
            SetControlsInteractable(false);
            SetStatus(message, Q.Cinnabar);
            if (_resyncButton != null) _resyncButton.gameObject.SetActive(true);
        }

        private void ApplySnapshot(RoleEquipmentData data, string status)
        {
            _data = data;
            _isSynchronized = true;
            RefreshView();
            SetControlsInteractable(true);
            if (_resyncButton != null) _resyncButton.gameObject.SetActive(false);
            SetStatus(GameConfig.EquipmentSlotCfg.Rows.Count > 0 || data.Items.Count > 0 ? status : "", Q.Jade);
        }

        private void ShowUnavailableView()
        {
            RefreshSlotDirectory();
            if (_loadoutHeading != null) _loadoutHeading.gameObject.SetActive(false);
            if (_attributeText != null) _attributeText.gameObject.SetActive(false);
            foreach (var button in _slotButtons)
                if (button != null) button.gameObject.SetActive(false);
            if (_changeButton != null) _changeButton.gameObject.SetActive(false);
            if (_unequipButton != null) _unequipButton.gameObject.SetActive(false);
            if (_equippedDetails != null) _equippedDetails.SetActive(false);
            ResizePicker(0);
        }


        private void OnLoadoutReceived(GetRoleEquipmentAck ack)
        {
            if (!CompleteRequest(ack.RequestId, false)) return;
            if (ack.Code != ErrCode.Ok || ack.Data == null)
            {
                ShowSyncFailure(ack.Code != ErrCode.Ok ? LoadoutErrors.ToUserMessage(ack.Code) : "装备数据暂不可用");
                return;
            }

            ApplySnapshot(ack.Data, "装备已与道庭同步");
        }

        private void OnChangeReceived(ChangeRoleEquipmentAck ack)
        {
            if (!CompleteRequest(ack.RequestId, true)) return;
            if (ack.Code != ErrCode.Ok || ack.Data == null)
            {
                ShowSyncFailure(ack.Code != ErrCode.Ok ? LoadoutErrors.ToUserMessage(ack.Code) : "装备操作失败");
                return;
            }

            ApplySnapshot(ack.Data, "装备已更新 · 后续战斗使用新属性");
            CombatStatsService.Invalidate();
        }

private void SelectSlot(int slot)
        {
            if (_data != null && FindSlotDefinition(slot) == null) return;
            _selectedSlot = slot;
            RefreshArtDetail();
            if (_data == null)
            {
                ShowUnavailableView();
                return;
            }
            RefreshView();
        }

        private void ChangeEquipment(string instanceId)
        {
            if (_requestPending || !_isSynchronized || _data == null)
                return;
            var net = NetworkManager.Instance;
            if (net == null || !net.IsConnected)
            {
                ShowSyncFailure("连接服务器后可更换装备");
                return;
            }

            BeginRequest(true);
            SetStatus("正在更新装备…", Ice);
            net.SendProto(new ChangeRoleEquipmentReq
            {
                Slot = (EquipSlot)_selectedSlot,
                EquipmentId = instanceId ?? string.Empty,
                RequestId = _pendingRequestId,
            });
        }

        private void RefreshView()
        {
            if (_data == null)
                return;
            RefreshSlotDirectory();
            bool hasSlots = GameConfig.EquipmentSlotCfg.Rows.Count > 0;
            _loadoutHeading.gameObject.SetActive(hasSlots);
            _attributeText.gameObject.SetActive(_data.Items.Count > 0);
            _changeButton.gameObject.SetActive(hasSlots);
            if (FindSlotDefinition(_selectedSlot) == null)
                _selectedSlot = _displayedSlotIds.Length > 0 ? _displayedSlotIds[0] : -1;

            if (_attributeText != null)
            {
                _attributeText.text = $"装备加成 · 生命 +{BuffValues.Flat(_data.Buffs, BuffValues.Hp):N0}   攻击 +{BuffValues.Flat(_data.Buffs, BuffValues.Attack):N0}   防御 +{BuffValues.Flat(_data.Buffs, BuffValues.Defense):N0}   速度 +{BuffValues.Flat(_data.Buffs, BuffValues.Speed):N0}";
            }

            for (int index = 0; index < _displayedSlotIds.Length; index++)
            {
                int slot = _displayedSlotIds[index];
                _slotButtons[index].gameObject.SetActive(slot >= 0);
                var equipped = FindEquipped(slot);
                _slotLabels[index].text = SlotName(slot) + (equipped == null ? "" : " Lv." + equipped.Level);

                RefreshSlotArt(index, equipped != null);
            }

            if (_inventoryStatus != null)
                _inventoryStatus.text = $"{SlotName(_selectedSlot)} · 可用灵器";
            if (_unequipButton != null)
                _unequipButton.interactable = _isSynchronized && !_requestPending && FindEquipped(_selectedSlot) != null;
            RebuildItemList();
            RefreshArtDetail();
        }

        private void RefreshSlotArt(int index, bool equipped)
        {
            int slot = _displayedSlotIds[index];
            bool selected = slot >= 0 && slot == _selectedSlot;
            if (_slotFrames[index] != null)
                _slotFrames[index].sprite = Q.Sprite(selected ? "equipment_slot_selected" : "equipment_slot");
            if (_slotIcons[index] != null)
            {
                _slotIcons[index].sprite = EquipmentIcon(FindEquipped(slot), FindSlotDefinition(slot));
                _slotIcons[index].enabled = _slotIcons[index].sprite != null;
                _slotIcons[index].color = equipped ? Color.white : new Color(1, 1, 1, .78f);
            }
            if (_slotLabels[index] != null)
                _slotLabels[index].color = selected ? Q.Jade : Q.Ink;
        }

        private void RefreshSlotDirectory()
        {
            for (int i = 0; i < _displayedSlotIds.Length; i++) _displayedSlotIds[i] = -1;
            if (_data == null) return;
            var slots = GameConfig.EquipmentSlotCfg.Rows;
            for (int i = 0; i < slots.Count; i++) _displayedSlotIds[i] = slots[i].CfgID;
        }

        private EquipmentSlotCfgRow FindSlotDefinition(int slot) => GameConfig.EquipmentSlotCfg.Find(slot);

        private string SlotName(int slot)
        {
            var definition = FindSlotDefinition(slot);
            if (definition != null && !string.IsNullOrEmpty(definition.Name)) return definition.Name;
            return slot > 0 ? "槽位 " + slot : "未开放";
        }

        private static Sprite EquipmentIcon(EquipmentItem item, EquipmentSlotCfgRow slot)
        {
            var definition = item == null ? null : GameConfig.ItemCfg.Find(item.ConfigId);
            if (definition != null && !string.IsNullOrEmpty(definition.IconKey))
            {
                var icon = Q.Sprite(definition.IconKey);
                if (icon != null) return icon;
            }
            return slot == null || string.IsNullOrEmpty(slot.IconKey) ? null : Q.Sprite(slot.IconKey);
        }

        private EquipmentItem FindEquipped(int slot)
        {
            if (_data == null)
                return null;
            foreach (var item in _data.Items)
            {
                if (GameConfig.BattleEquipCfg.Get(item.ConfigId).Slot == slot && item.Equipped)
                    return item;
            }
            return null;
        }

private void RebuildItemList()
        {
            foreach (var button in _itemButtons)
            {
                if (button != null)
                {
                    if (Application.isPlaying) Destroy(button.gameObject);
                    else DestroyImmediate(button.gameObject);
                }
            }
            _itemButtons.Clear();

            int count = 0;
            foreach (var item in _data.Items)
            {
                if (GameConfig.BattleEquipCfg.Get(item.ConfigId).Slot != _selectedSlot)
                    continue;
                count++;
                var button = CreateItemButton(item);
                _itemButtons.Add(button);
            }
            ResizePicker(count);
        }

        private Button CreateItemButton(EquipmentItem item)
        {
            bool equipped = item.Equipped;
            string value = $"{DisplayName(item)} · Lv.{item.Level}\n"
                + $"生命 +{BuffValues.Flat(item.Buffs, BuffValues.Hp):N0}    攻击 +{BuffValues.Flat(item.Buffs, BuffValues.Attack):N0}\n"
                + $"防御 +{BuffValues.Flat(item.Buffs, BuffValues.Defense):N0}    速度 +{BuffValues.Flat(item.Buffs, BuffValues.Speed):N0}\n"
                + (equipped ? "正在穿戴" : "点击穿戴");
            var button = Q.Button(_inventoryContent, $"Gear_{item.InstanceId}", value, 0, 0, 745, 158,
                () => ChangeEquipment(item.InstanceId), null, 25);
            button.GetComponent<Image>().color = equipped
                ? new Color32(226, 238, 226, 242) : new Color32(242, 239, 228, 235);
            var layout = button.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = 158;
            layout.flexibleWidth = 1;
            var label = button.GetComponentInChildren<TMP_Text>();
            label.alignment = TextAlignmentOptions.Left;
            label.enableAutoSizing = false;
            label.enableWordWrapping = true;
            label.lineSpacing = 3;
            label.color = equipped ? Q.Jade : Q.Ink;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(24, 10);
            label.rectTransform.offsetMax = new Vector2(-24, -10);
            button.interactable = _isSynchronized && !_requestPending && !equipped;
            return button;
        }

        private string DisplayName(EquipmentItem item)
        {
            string name = GameConfig.ItemCfg.Get(item.ConfigId).Name;
            string rarity = GameConfig.BattleEquipCfg.Get(item.ConfigId).Rarity;
            return string.IsNullOrEmpty(rarity) ? name : rarity + "·" + name;
        }

        private static string AttributeLine(EquipmentItem item) =>
            $"生命 +{BuffValues.Flat(item.Buffs, BuffValues.Hp):N0}   攻击 +{BuffValues.Flat(item.Buffs, BuffValues.Attack):N0}   防御 +{BuffValues.Flat(item.Buffs, BuffValues.Defense):N0}   速度 +{BuffValues.Flat(item.Buffs, BuffValues.Speed):N0}";

        private void SetControlsInteractable(bool interactable)
        {
            interactable = interactable && _isSynchronized && !_requestPending;
            if (_changeButton != null) _changeButton.interactable = interactable && FindSlotDefinition(_selectedSlot) != null;
            for (int i = 0; i < _slotButtons.Length; i++)
            {
                if (_slotButtons[i] != null)
                    _slotButtons[i].interactable = interactable && FindSlotDefinition(_displayedSlotIds[i]) != null;
            }
            foreach (var button in _itemButtons)
            {
                if (button != null)
                    button.interactable = interactable && !button.GetComponentInChildren<TMP_Text>().text.Contains("正在穿戴");
            }
            if (_unequipButton != null)
                _unequipButton.interactable = interactable && _data != null && FindEquipped(_selectedSlot) != null;
        }

        private void SetStatus(string value, Color color)
        {
            if (_statusText == null)
                return;
            _statusText.text = value;
            _statusText.color = color;
        }

private void BuildPage()
        {
            var d = Q.Page(transform, PageName, null, Close, out _page, Q.MistBackground);
            const float detailsHeight = 480f;
            float detailsBottom = Q.BackFooterHeight + 16f;
            int slotCount = GameConfig.EquipmentSlotCfg.Rows.Count;
            _displayedSlotIds = new int[slotCount];
            _slotButtons = new Button[slotCount];
            _slotLabels = new TMP_Text[slotCount];
            _slotIcons = new Image[slotCount];
            _slotFrames = new Image[slotCount];
            var slots = Q.Rect(d, "EquipmentSlots", 0, 84, 941, 572);
            Q.StretchHeight(slots, 84, detailsBottom + detailsHeight + 102);
            for (int i = 0; i < _slotButtons.Length; i++)
            {
                int slot = i + 1;
                int visualIndex = i;
                float x = 74 + (i % 3) * 288;
                var button = Q.Button(slots, "Slot_" + slot, "", x, 0, 216, 226, () => SelectSlot(_displayedSlotIds[visualIndex]), "equipment_slot");
                var slotRect = (RectTransform)button.transform;
                float rowAnchor = 1f - (i / 3) / (float)Mathf.Max(1, (slotCount + 2) / 3 - 1);
                slotRect.anchorMin = slotRect.anchorMax = slotRect.pivot = new Vector2(0, rowAnchor);
                slotRect.anchoredPosition = new Vector2(x, 0);
                _slotButtons[i] = button;
                _slotFrames[i] = button.GetComponent<Image>();
                _slotIcons[i] = Q.Icon(button.transform, "equipment", 37, 18, 142, 142);
                _slotIcons[i].enabled = false;
                _slotLabels[i] = Q.Text(button.transform, "SlotLabel" + slot, "槽位 " + slot, 9, 174, 198, 38, 27);
                _slotLabels[i].enableWordWrapping = false;
                _slotLabels[i].enableAutoSizing = true;
                _slotLabels[i].fontSizeMin = 23;
                _slotLabels[i].fontSizeMax = 28;
            }
            _loadoutHeading = Q.Text(d, "LoadoutHeading", "当前穿戴", 65, 25, 600, 40, 28, Q.Ink, TextAlignmentOptions.Left);
            _attributeText = Q.Text(d, "Attributes", "装备加成 · 等待服务器同步", 65, 744, 811, 46, 24, Q.Muted);
            Q.PinBottom(_attributeText.rectTransform, detailsBottom + detailsHeight + 32);
            _attributeText.enableWordWrapping = false;
            _attributeText.enableAutoSizing = true;
            _attributeText.fontSizeMin = 20;
            _attributeText.fontSizeMax = 24;

            var details = Q.Rect(d, "EquipmentSummary", 0, 0, 941, detailsHeight);
            Q.PinBottom(details, detailsBottom);
            var itemDetails = Q.Rect(details, "EquippedItem", 0, 0, 941, 250);
            _equippedDetails = itemDetails.gameObject;
            _detailIcon = Q.Icon(itemDetails, "equipment", 65, 12, 90, 90);
            _detailIcon.enabled = false;
            _detailName = Q.Text(itemDetails, "SelectedName", "", 180, 8, 696, 46, 32, Q.Ink, TextAlignmentOptions.Left);
            _detailName.enableWordWrapping = false;
            _detailName.enableAutoSizing = true;
            _detailName.fontSizeMin = 27;
            _detailLevel = Q.Text(itemDetails, "SelectedLevel", "", 180, 62, 696, 34, 24, Q.Muted, TextAlignmentOptions.Left);
            Q.Divider(itemDetails, 65, 117, 811);
            string[] stats = { "health", "attack", "defense", "speed" };
            string[] statNames = { "生命", "攻击", "防御", "速度" };
            for (int i = 0; i < stats.Length; i++)
            {
                float x = 65 + (i % 2) * 425, y = 136 + (i / 2) * 56;
                Q.Icon(itemDetails, stats[i], x, y + 5, 28, 28);
                Q.Text(itemDetails, "StatName" + i, statNames[i], x + 42, y, 84, 40, 25, Q.Muted, TextAlignmentOptions.Left);
                _detailStats[i] = Q.Text(itemDetails, "StatValue" + i, "—", x + 140, y, 246, 40, 28, Q.Ink, TextAlignmentOptions.Right);
                _detailStats[i].enableWordWrapping = false;
                _detailStats[i].enableAutoSizing = true;
                _detailStats[i].fontSizeMin = 21;
                _detailStats[i].fontSizeMax = 28;
            }
            _changeButton = Q.Button(details, "Change", "穿戴 / 更换", 65, 261, 487, 80,
                () => { ResizePicker(_pickerItemCount); _picker.SetActive(true); _picker.transform.SetAsLastSibling(); });
            _unequipButton = Q.Button(details, "Unequip", "卸下", 572, 261, 304, 80, () => ChangeEquipment(string.Empty), "button_secondary");
            _statusText = Q.Text(details, "Status", "", 65, 350, 811, 36, 23, Q.Muted);
            _resyncButton = Q.Button(details, "Resync", "重新同步", 300, 398, 341, 78,
                RequestLoadout, "button_secondary");
            _resyncButton.gameObject.SetActive(false);

            var overlay = Q.Rect(_page.transform, "EquipmentPickerOverlay", 0, 0, 0, 0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = new Color(.12f, .18f, .16f, .58f);
            _picker = overlay.gameObject;
            var pickerDesign = Q.Design(overlay, fullHeight: true);
            var picker = CompactInfoCard.Create(pickerDesign, "EquipmentPicker", 45, 210, 851, 1232).rectTransform;
            picker.anchorMin = picker.anchorMax = picker.pivot = new Vector2(0, .5f);
            picker.anchoredPosition = new Vector2(45, 0);
            _pickerSurface = picker;
            _inventoryStatus = Q.Text(picker, "InventoryStatus", "等待同步", 45, 28, 761, 48, 26, Q.Muted);
            BuildInventoryScroll();
            var viewport = (RectTransform)_inventoryContent.parent;
            _pickerViewport = viewport;
            viewport.SetParent(picker, false);
            viewport.anchorMin = viewport.anchorMax = viewport.pivot = new Vector2(0, 1);
            viewport.anchoredPosition = new Vector2(32, -133);
            viewport.sizeDelta = new Vector2(787, 885);
            viewport.GetComponent<Image>().color = new Color(0, 0, 0, .001f);
            _closePickerButton = Q.Button(picker, "ClosePicker", "关闭", 225, 1100, 401, 78, () => _picker.SetActive(false), "button_secondary");
            ResizePicker(0);
            _picker.SetActive(false);
            _page.SetActive(false);
        }

        private void ResizePicker(int itemCount)
        {
            if (_pickerSurface == null || _pickerViewport == null || _closePickerButton == null) return;
            _inventoryStatus.gameObject.SetActive(itemCount > 0);
            _pickerItemCount = itemCount;
            var parent = _pickerSurface.parent as RectTransform;
            _pickerAvailableHeight = parent != null ? parent.rect.height : Q.Height;
            float maxListHeight = Mathf.Max(220, _pickerAvailableHeight - 625);
            float listHeight = Mathf.Clamp(itemCount * 170f + 4, 220, maxListHeight);
            float height = 133 + listHeight + 130;
            _pickerSurface.sizeDelta = new Vector2(851, height);
            _pickerViewport.sizeDelta = new Vector2(787, listHeight);
            ((RectTransform)_closePickerButton.transform).anchoredPosition = new Vector2(225, -(156 + listHeight));
        }

        private void RefreshArtDetail()
        {
            if (_detailName == null) return;
            var item = FindEquipped(_selectedSlot);
            _equippedDetails.SetActive(item != null);
            _unequipButton.gameObject.SetActive(item != null);
            if (item == null) return;
            _detailName.text = DisplayName(item);
            _detailLevel.text = "Lv." + item.Level + " · 当前穿戴";
            _detailStats[0].text = $"+{BuffValues.Flat(item.Buffs, BuffValues.Hp):N0}";
            _detailStats[1].text = $"+{BuffValues.Flat(item.Buffs, BuffValues.Attack):N0}";
            _detailStats[2].text = $"+{BuffValues.Flat(item.Buffs, BuffValues.Defense):N0}";
            _detailStats[3].text = $"+{BuffValues.Flat(item.Buffs, BuffValues.Speed):N0}";
            _detailIcon.sprite = EquipmentIcon(item, FindSlotDefinition(_selectedSlot));
            _detailIcon.enabled = _detailIcon.sprite != null;
        }


private void BuildInventoryScroll()
        {
            var viewport = new GameObject("InventoryViewport", typeof(RectTransform), typeof(Image),
                typeof(RectMask2D), typeof(ScrollRect));
            viewport.transform.SetParent(_page.transform, false);
            var viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = new Vector2(0.525f, 0.15f);
            viewportRect.anchorMax = new Vector2(0.96f, 0.75f);
            viewportRect.offsetMin = viewportRect.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = new Color(0.01f, 0.04f, 0.055f, 0.74f);

            var content = new GameObject("InventoryContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            _inventoryContent = content.GetComponent<RectTransform>();
            _inventoryContent.anchorMin = new Vector2(0f, 1f);
            _inventoryContent.anchorMax = new Vector2(1f, 1f);
            _inventoryContent.pivot = new Vector2(0.5f, 1f);
            _inventoryContent.anchoredPosition = Vector2.zero;
            _inventoryContent.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 12f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            var scrollRect = viewport.GetComponent<ScrollRect>();
            scrollRect.viewport = viewportRect;
            scrollRect.content = _inventoryContent;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 48f;

        }


private Button CreateButton(Transform parent, string name, string label, Vector2 min, Vector2 max,
            Color color, UnityEngine.Events.UnityAction action, TextAlignmentOptions alignment, int fontSize)
        {
            var button = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            button.transform.SetParent(parent, false);
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = button.GetComponent<Image>();
            image.color = color;
            if (name.StartsWith("Slot_"))
            {
                Sprite frame = Resources.Load<Sprite>("UI/SoulJade/DesignElements/12_Item_Detail_Plaque");
                if (frame != null)
                {
                    image.sprite = frame;
                    image.color = Color.white;
                    image.preserveAspect = false;
                }
            }
            var control = button.GetComponent<Button>();
            control.targetGraphic = image;
            control.transition = Selectable.Transition.None;
            if (action != null)
                control.onClick.AddListener(action);
            var outline = button.GetComponent<Outline>();
            outline.effectColor = new Color(0.46f, 0.68f, 0.73f, 0.5f);
            outline.effectDistance = new Vector2(2f, -2f);
            var text = MakeText(button.transform, "Label", label, fontSize,
                new Color(0.91f, 0.95f, 0.95f, 1f), alignment);
            Stretch(text.rectTransform, new Vector2(12f, 6f), new Vector2(-12f, -6f));
            return control;
        }

        private Button CreateButton(Transform parent, string name, string label, Color color,
            UnityEngine.Events.UnityAction action)
        {
            var button = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            button.transform.SetParent(parent, false);
            var image = button.GetComponent<Image>();
            image.color = color;
            var control = button.GetComponent<Button>();
            control.targetGraphic = image;
            control.transition = Selectable.Transition.None;
            if (action != null)
                control.onClick.AddListener(action);
            var outline = button.GetComponent<Outline>();
            outline.effectColor = new Color(0.34f, 0.65f, 0.72f, 0.48f);
            outline.effectDistance = new Vector2(2f, -2f);
            var text = MakeText(button.transform, "Label", label, 23,
                new Color(0.91f, 0.95f, 0.95f, 1f), TextAlignmentOptions.Center);
            Stretch(text.rectTransform, new Vector2(18f, 10f), new Vector2(-18f, -10f));
            return control;
        }

        private TMP_Text MakeText(Transform parent, string name, string value, int size,
            Color color, TextAlignmentOptions alignment, bool bold = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = _font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.extraPadding = true;
            return text;
        }

        private TMP_Text MakeText(Transform parent, string name, string value, int size,
            Vector2 position, Vector2 dimensions, Vector2 anchor, Color color,
            TextAlignmentOptions alignment, bool bold = false)
        {
            var text = MakeText(parent, name, value, size, color, alignment, bold);
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            return text;
        }

        private static void Stretch(RectTransform rect, Vector2? insetMin = null, Vector2? insetMax = null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = insetMin ?? Vector2.zero;
            rect.offsetMax = insetMax ?? Vector2.zero;
        }
    }
}
