using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace XiuXian.RealmMap
{
    // The WeChat exporter embeds the catalog only in players with external gameplay assets.
    public sealed class GameplayContent : MonoBehaviour
    {
        [Serializable] private sealed class Pack { public string group, file, hash; public uint crc; }
        [Serializable] private sealed class Catalog { public string baseUrl; public Pack[] packs; }
        private static Catalog catalog;
        private static bool checkedCatalog;
        private static readonly HashSet<string> loaded = new();
        private static readonly Dictionary<string, AssetBundle> assets = new(StringComparer.OrdinalIgnoreCase);
        private static GameplayContent active;
        private Action open;
        private string group;
        private TMP_Text status;
        private Button retry;
        private UnityWebRequest request;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern string GetWeChatGameplayBaseUrl();
#endif

        public static T Load<T>(string path) where T : UnityEngine.Object =>
            path != null && assets.TryGetValue(path, out var bundle) ? bundle.LoadAsset<T>(path) : Resources.Load<T>(path);

        public static T[] LoadAll<T>(string path) where T : UnityEngine.Object =>
            path != null && assets.TryGetValue(path, out var bundle) ? bundle.LoadAssetWithSubAssets<T>(path) : Resources.LoadAll<T>(path);

        public static bool WaitFor(Canvas canvas, string group, Action open)
        {
            if (!checkedCatalog)
            {
                var asset = Resources.Load<TextAsset>("WeChatGameplayCatalog");
                if (asset != null) catalog = JsonUtility.FromJson<Catalog>(asset.text);
#if UNITY_WEBGL && !UNITY_EDITOR
                if (catalog != null)
                {
                    string baseUrl = GetWeChatGameplayBaseUrl();
                    if (!string.IsNullOrEmpty(baseUrl)) catalog.baseUrl = baseUrl;
                }
#endif
                checkedCatalog = true;
            }
            if (catalog == null || Array.TrueForAll(catalog.packs, p => p.group != group || loaded.Contains(p.file)))
                return false;
            if (active != null) return true;
            var layer = new GameObject("GameplayDownload", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)layer.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.offsetMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMax = Vector2.zero;
            layer.GetComponent<Image>().color = new Color(0, 0, 0, .85f);
            active = layer.AddComponent<GameplayContent>();
            active.group = group;
            active.open = open;
            var design = RealmMapArt.Rect(rect, "DownloadControls", 0, 0, 600, 260);
            design.anchorMin = design.anchorMax = design.pivot = new Vector2(.5f, .5f);
            active.status = RealmMapArt.Text(design, "Status", "", 0, 0, 600, 100, 32, Color.white);
            active.retry = RealmMapArt.Button(design, "Retry", "重试", 75, 140, 195, 72, active.StartDownload, true);
            var gate = active;
            RealmMapArt.Button(design, "Back", "返回", 330, 140, 195, 72, () => Destroy(gate.gameObject), true);
            active.StartDownload();
            return true;
        }

        private void StartDownload() { retry.gameObject.SetActive(false); StartCoroutine(Download()); }

        private IEnumerator Download()
        {
            var packs = Array.FindAll(catalog.packs, p => p.group == group);
            for (int i = 0; i < packs.Length; i++)
            {
                var pack = packs[i];
                if (loaded.Contains(pack.file)) continue;
                status.text = $"正在加载{(group == "realm" ? "秘境" : "战斗")}资源 {i + 1}/{packs.Length}";
                request = UnityWebRequestAssetBundle.GetAssetBundle(catalog.baseUrl + "/" + pack.file,
                    Hash128.Parse(pack.hash), pack.crc);
                request.timeout = 60;
                yield return request.SendWebRequest();
                var bundle = request.result == UnityWebRequest.Result.Success ? DownloadHandlerAssetBundle.GetContent(request) : null;
                if (bundle == null) Debug.LogWarning($"Gameplay bundle {pack.file}: {request.error}");
                request.Dispose();
                request = null;
                if (bundle == null)
                {
                    status.text = "资源下载失败，请检查网络后重试";
                    retry.gameObject.SetActive(true);
                    yield break;
                }
                foreach (string address in bundle.GetAllAssetNames()) assets[address] = bundle;
                loaded.Add(pack.file);
            }
            active = null;
            Destroy(gameObject);
            open();
        }

        private void OnDestroy()
        {
            if (active == this) active = null;
            if (request != null) { request.Abort(); request.Dispose(); request = null; }
        }
    }
}
