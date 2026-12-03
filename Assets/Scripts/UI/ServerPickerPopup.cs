using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    public class ServerPickerPopup : MonoBehaviour
    {
        [SerializeField] private Transform listContainer;
        [SerializeField] private ServerListItem itemPrefab;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backgroundMask;
        private readonly List<ServerInfo> servers = new List<ServerInfo>();
        private readonly List<ServerListItem> visibleItems = new List<ServerListItem>();
        private readonly List<ServerInfo> visibleServers = new List<ServerInfo>();
        private Action<ServerInfo> onSelected;
        private ServerInfo selected;
        private GameObject design;
        private Button confirmButton;
        private bool ownedOnly;
        private bool showRequested;

        private void Awake()
        {
            if (!showRequested) gameObject.SetActive(false);
        }

        public void SetServers(IEnumerable<ServerInfo> values)
        {
            int selectedId = selected != null ? selected.ServerId : 0;
            servers.Clear();
            if (values != null)
                foreach (var value in values)
                    if (value != null) servers.Add(value);
            selected = servers.Find(server => server.ServerId == selectedId);
            if (gameObject.activeSelf) Build();
        }

        public void Show(Action<ServerInfo> callback)
        {
            onSelected = callback;
            var current = UIManager.Instance != null ? UIManager.Instance.SelectedServer : null;
            selected = current == null ? null : servers.Find(server => server.ServerId == current.ServerId);
            ownedOnly = false;
            showRequested = true;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Build();
        }

        public void Hide()
        {
            showRequested = false;
            gameObject.SetActive(false);
        }

        private void Build()
        {
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            if (design != null)
            {
                if (Application.isPlaying) Destroy(design);
                else DestroyImmediate(design);
            }
            visibleItems.Clear();
            visibleServers.Clear();
            var rect = transform as RectTransform;
            if (rect != null)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            var mask = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            mask.sprite = null;
            mask.color = new Color(0f, 0f, 0f, .68f);
            mask.raycastTarget = true;
            var d = Q.Design(transform, "ServerPickerQuietInkV2", fullHeight: true);
            design = d.gameObject;
            int count = servers.FindAll(server => !ownedOnly || server.Uid != 0).Count;
            float listHeight = Mathf.Clamp(count, 1, 6) * ServerListItem.RowStride;
            var panel = LoginCelestialSkin.Art(d, "panel", 0, 0, 832, 280 + listHeight).rectTransform;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            LoginCelestialSkin.Text(panel, "Title", "选择服务器", 38, 20, 560, 64, 38).alignment =
                TMPro.TextAlignmentOptions.Left;
            closeButton = Q.Button(panel, "Close", "关闭", 680, 20, 120, 64, Hide, null, 28);
            closeButton.GetComponentInChildren<TMPro.TMP_Text>().color = Color.white;
            LoginCelestialSkin.ServerTab(panel, "Owned", "我的角色", 32, ownedOnly, () => SetFilter(true));
            LoginCelestialSkin.ServerTab(panel, "All", "全部区服", 416, !ownedOnly, () => SetFilter(false));
            var content = Q.Scroll(panel, "Servers", 32, 174, 768, listHeight, count * ServerListItem.RowStride);
            listContainer = content;
            foreach (var server in servers)
            {
                if (ownedOnly && server.Uid == 0) continue;
                var item = ServerListItem.Create(content, "Server_" + server.ServerId, visibleItems.Count * ServerListItem.RowStride);
                item.Setup(server, SelectServer);
                item.SetSelected(selected != null && selected.ServerId == server.ServerId);
                visibleItems.Add(item);
                visibleServers.Add(server);
            }
            if (visibleItems.Count == 0)
                Q.Text(content, "Empty", ownedOnly ? "暂无已创建角色" : "暂无可用服务器",
                    0, 0, 768, listHeight, 30, Color.white);

            confirmButton = LoginCelestialSkin.PrimaryAction(panel, "Confirm", "确认选择", 256, 186 + listHeight, 320, 72,
                ConfirmSelection);
            confirmButton.interactable = selected != null && selected.IsOnline;
        }

        private void SetFilter(bool owned)
        {
            if (ownedOnly == owned) return;
            ownedOnly = owned;
            Build();
        }

        private void SelectServer(ServerInfo value)
        {
            if (value == null || !value.IsOnline) return;
            selected = value;
            for (int i = 0; i < visibleItems.Count; i++)
                visibleItems[i].SetSelected(visibleServers[i].ServerId == value.ServerId);
            if (confirmButton != null) confirmButton.interactable = true;
        }

        private void ConfirmSelection()
        {
            if (selected == null || !selected.IsOnline) return;
            var value = selected;
            Hide();
            onSelected?.Invoke(value);
        }
    }
}
