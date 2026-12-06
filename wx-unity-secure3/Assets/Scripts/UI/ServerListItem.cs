using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Q = XiuXian.Core.QuietInkUI;

namespace XiuXian.Core
{
    /// <summary>Reusable server card; all names and availability come from ServerInfo.</summary>
    public class ServerListItem : MonoBehaviour
    {
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button selectButton;
        private ServerInfo _server;
        private Action<ServerInfo> _onSelected;
        private Image _selectionMark;
        private TMP_Text _stateDot;

        public const float RowStride = 96f;

        public static ServerListItem Create(Transform parent, string name, float y, float width = 768)
        {
            var card = LoginCelestialSkin.Art(parent, "field", 0, y, width, RowStride - 8);
            card.name = name;
            card.raycastTarget = true;
            var item = card.gameObject.AddComponent<ServerListItem>();
            item.selectButton = card.gameObject.AddComponent<Button>();
            item.selectButton.targetGraphic = card;
            item.selectButton.transition = Selectable.Transition.None;
            item.nameText = Q.Text(card.transform, "ServerName", "", 28, 0, width - 294, 88, 34,
                Color.white, TextAlignmentOptions.Left);
            item.nameText.enableWordWrapping = false;
            item.nameText.overflowMode = TextOverflowModes.Ellipsis;
            item.statusText = Q.Text(card.transform, "ServerState", "", width - 206, 0, 130, 88, 24,
                LoginCelestialSkin.Muted, TextAlignmentOptions.Left);
            item._stateDot = Q.Text(card.transform, "StateDot", "●", width - 236, 0, 24, 88, 18, LoginCelestialSkin.Jade);
            item._selectionMark = LoginCelestialSkin.Art(card.transform, "radio_off", width - 62, 26, 36, 36);
            return item;
        }

        public void Setup(ServerInfo server, Action<ServerInfo> onSelected)
        {
            _server = server;
            _onSelected = onSelected;
            if (nameText != null) nameText.text = server?.Name ?? "";
            if (selectButton != null)
            {
                selectButton.interactable = server != null && server.IsOnline;
                selectButton.onClick.RemoveAllListeners();
                selectButton.onClick.AddListener(() => _onSelected?.Invoke(_server));
            }
            SetSelected(false);
        }

        public void SetSelected(bool selected)
        {
            if (_selectionMark != null)
            {
                _selectionMark.sprite = LoginCelestialSkin.SpriteFor(selected ? "radio_on" : "radio_off");
                selectButton.image.sprite = LoginCelestialSkin.SpriteFor(selected ? "row_selected" : "field");
                selectButton.image.color = Color.white;
            }
            if (_server == null) return;
            if (statusText != null)
            {
                statusText.text = !_server.IsOnline ? "维护中" : selected ? "当前选择" :
                    _server.Uid != 0 ? "已有角色" : "可创建角色";
                statusText.color = Color.white;
            }
            if (_stateDot != null) _stateDot.color = _server.IsOnline ? LoginCelestialSkin.Jade : Q.Cinnabar;
        }
    }
}
