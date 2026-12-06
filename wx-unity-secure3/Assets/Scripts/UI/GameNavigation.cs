using UnityEngine;
using UnityEngine.Events;

namespace XiuXian.Core
{
    /// <summary>Stable destination IDs for game navigation.</summary>
    public static class GameNavigation
    {
        public const int Character = 0, Cultivation = 1, Realm = 2, Sect = 3, Inventory = 4, SoulJade = 5;

        public static void Navigate(int destination, UnityAction close = null)
        {
            if (destination < Character || destination > SoulJade) return;
            close?.Invoke();
            var manager = UIManager.Instance;
            if (manager == null) return;
            if (destination == Character || destination == SoulJade)
            {
                manager.Show(UIScreen.Character);
                if (destination == SoulJade) Object.FindAnyObjectByType<CharacterPanel>()?.OpenSoulJade();
                return;
            }
            if (destination == Realm)
            {
                RealmMapScreen.Show();
                return;
            }
            manager.Show(UIScreen.Main);
            var main = Object.FindAnyObjectByType<MainPanel>(FindObjectsInactive.Include);
            if (main == null) return;
            var feature = destination == Cultivation ? LobbyFeaturePanel.Feature.Cultivation :
                destination == Sect ? LobbyFeaturePanel.Feature.Sect : LobbyFeaturePanel.Feature.Inventory;
            (main.GetComponent<LobbyFeaturePanel>() ?? main.gameObject.AddComponent<LobbyFeaturePanel>()).Open(feature);
        }
    }
}
