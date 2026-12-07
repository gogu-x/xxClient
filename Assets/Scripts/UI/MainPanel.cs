using System.Linq;
using XiuXian.Config;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Core
{
    /// <summary>
    /// 大厅交互入口：角色、修炼、秘境、宗门、背包。
    /// LobbyReferenceView 负责生成画面，本组件只连接现有功能。
    /// </summary>
    public class MainPanel : MonoBehaviour
    {
        [Header("底部导航")]
        [SerializeField] private Button skillButton;
        [SerializeField] private Button battleButton;
        [SerializeField] private Button secretButton;
        [SerializeField] private Button inventoryButton;
        [SerializeField] private Button sectButton;
        [SerializeField] private Button moreButton;

        [Header("快捷入口")]
        [SerializeField] private Button characterSideButton;
        [SerializeField] private Button inventorySideButton;
        [SerializeField] private Button taskSideButton;
        [SerializeField] private Button sectSideButton;
        [SerializeField] private Button activitySideButton;
        [SerializeField] private Button welfareSideButton;
        [SerializeField] private Button questGuideButton;
        [SerializeField] private Button questBannerButton;
        
        private LobbyFeaturePanel featurePanel;

private void OnEnable()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.GetComponent<MobileAdaptiveCanvasScaler>() == null)
            {
                canvas.gameObject.AddComponent<MobileAdaptiveCanvasScaler>();
            }
            EnsureReferenceLobby();
            var lobbyRoot = (RectTransform)transform.Find(LobbyReferenceView.MarkerName);
            LobbyReferenceView.RefreshCharacterSelection(lobbyRoot);
            CultivationProgress.Changed += RefreshRealm;
            RefreshRealm();
            CultivationProgress.Query();
            var title = lobbyRoot.Find("QuestTitle")?.GetComponent<TMP_Text>();
            if (title != null) title.text = GameConfig.FeatureMenuCfg.Get((int)LobbyFeaturePanel.Feature.Task).Name;
            TaskProgress.Changed += RefreshGuide;
            RefreshGuide();
            TaskProgress.Refresh();

            var battleBubble = GetComponent<LobbyBattleBubble>();
            if (battleBubble == null) battleBubble = gameObject.AddComponent<LobbyBattleBubble>();
            battleBubble.Attach(lobbyRoot);

            BindButton(lobbyRoot?.Find("AvatarGroup")?.GetComponent<Button>(), OnCharacterClicked);
            BindButton(skillButton, OnSkillClicked);
            BindButton(battleButton, OnAutoBattleClicked);
            BindButton(secretButton, OnSecretClicked);
            BindButton(inventoryButton, OnInventoryClicked);
            BindButton(sectButton, OnSectClicked);
            BindButton(moreButton, OnMoreClicked);

            BindButton(characterSideButton, OnCharacterClicked);
            BindButton(inventorySideButton, OnInventoryClicked);
            BindButton(taskSideButton, OnTaskClicked);
            BindButton(sectSideButton, OnSectClicked);
            BindButton(activitySideButton, OnActivityClicked);
            BindButton(welfareSideButton, OnWelfareClicked);
            BindButton(questGuideButton, OnTaskClicked);
            BindButton(questBannerButton, () => featurePanel.ActionForRoute(TaskProgress.CurrentMain()?.Route)?.Invoke());

            featurePanel = GetComponent<LobbyFeaturePanel>() ?? gameObject.AddComponent<LobbyFeaturePanel>();
        }

        private void OnDisable()
        {
            CultivationProgress.Changed -= RefreshRealm;
            TaskProgress.Changed -= RefreshGuide;
        }

        // 大厅任务引导显示当前主线任务名，主线全部完成时为空。
        private void RefreshGuide()
        {
            var hint = transform.Find(LobbyReferenceView.MarkerName + "/QuestHint")?.GetComponent<TMP_Text>();
            if (hint != null) hint.text = TaskProgress.CurrentMain()?.Name ?? "";
        }

        private void RefreshRealm()
        {
            var text = transform.Find(LobbyReferenceView.MarkerName + "/ProfileArtwork/RealmValue")?.GetComponent<TMP_Text>();
            var state = CultivationProgress.State;
            if (text != null) text.text = state == null ? "—" : GameConfig.CultivationRealmCfg.Get(state.RealmId).Name;
        }

        private void EnsureReferenceLobby()
        {
            var lobbyRoot = transform.Find(LobbyReferenceView.MarkerName) as RectTransform;
            var layout = lobbyRoot != null ? lobbyRoot.GetComponent<LobbyPortraitLayout>() : null;
            var background = transform.Find("lobby-background")?.GetComponent<Image>();
            if (lobbyRoot != null && layout != null && layout.FullHeight && background != null &&
                lobbyRoot.Find("ProfileArtwork/gate-seal") != null && lobbyRoot.Find("MagicArtifact") == null)
            {
                layout.TopPadding = LobbyReferenceView.TopPadding;
                layout.ApplyLayout();
                ApplyBindings(LobbyReferenceView.GetBindings(lobbyRoot));
                return;
            }

            // Saved scenes may still contain the centered, fixed-height composition.
            // Destroy is deferred in Play Mode; retire its lookup name before rebuilding
            // so the rest of OnEnable immediately binds to the new root in this frame.
            if (lobbyRoot != null) lobbyRoot.name = LobbyReferenceView.MarkerName + "-Replaced";
            ApplyBindings(LobbyReferenceView.Build((RectTransform)transform));
        }

private void ApplyBindings(LobbyReferenceView.Bindings bindings)
        {
            skillButton = bindings.Cultivation;
            battleButton = bindings.Battle;
            secretButton = bindings.Secret;
            inventoryButton = bindings.Inventory;
            sectButton = bindings.Sect;
            moreButton = bindings.More;
            characterSideButton = bindings.CharacterSide;
            inventorySideButton = bindings.InventorySide;
            taskSideButton = bindings.TaskSide;
            sectSideButton = bindings.SectSide;
            activitySideButton = bindings.ActivitySide;
            welfareSideButton = bindings.WelfareSide;
            questGuideButton = bindings.QuestGuide;
            questBannerButton = bindings.QuestBanner;
        }

        private static void BindButton(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        private static void OnCharacterClicked() => UIManager.Instance.Show(UIScreen.Character);

private void OnSkillClicked()
        {
            featurePanel?.Open(LobbyFeaturePanel.Feature.Cultivation);
        }

        private void OnAutoBattleClicked()
        {
            BattleView.Show(transform.root);
        }

private void OnSectClicked()
        {
            featurePanel?.Open(LobbyFeaturePanel.Feature.Sect);
        }

        private static void OnPartnerClicked()
        {
            Debug.Log("[MainPanel] 打开伙伴面板（占位）");
        }

        private static void OnRankClicked()
        {
            Debug.Log("[MainPanel] 打开排行面板（占位）");
        }

private void OnTaskClicked()
        {
            featurePanel?.Open(LobbyFeaturePanel.Feature.Task);
        }
    

private void OnSecretClicked()
        {
            RealmMapScreen.Show(transform);
        }

private void OnInventoryClicked()
        {
            featurePanel?.Open(LobbyFeaturePanel.Feature.Inventory);
        }

private void OnMoreClicked()
        {
            featurePanel?.Open(LobbyFeaturePanel.Feature.More);
        }

private void OnActivityClicked()
        {
            featurePanel?.Open(LobbyFeaturePanel.Feature.Activity);
        }

private void OnWelfareClicked()
        {
            featurePanel?.Open(LobbyFeaturePanel.Feature.Welfare);
        }
}
}


