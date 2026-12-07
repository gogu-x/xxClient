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
        private const int MaxDownloads = 4;
        private readonly List<(Pack pack, UnityWebRequest request)> pending = new();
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
            RealmMapArt.Button(design, "Back", "返回", 330, 140, 195, 72, active.Cancel, true);
            active.StartDownload();
            return true;
        }

        private void StartDownload() { retry.gameObject.SetActive(false); StartCoroutine(Download()); }

        private IEnumerator Download()
        {
            var packs = Array.FindAll(catalog.packs, p => p.group == group && !loaded.Contains(p.file));
            int next = 0;
            int completed = 0;
            string label = group == "realm" ? "秘境" : "战斗";
            status.text = $"正在加载{label}资源 0/{packs.Length}";
            while (next < packs.Length || pending.Count > 0)
            {
                while (next < packs.Length && pending.Count < MaxDownloads)
                {
                    var pack = packs[next++];
                    var request = UnityWebRequestAssetBundle.GetAssetBundle(catalog.baseUrl + "/" + pack.file,
                        Hash128.Parse(pack.hash), pack.crc);
                    request.timeout = 60;
                    pending.Add((pack, request));
                    request.SendWebRequest();
                }
                yield return null;
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    var (pack, request) = pending[i];
                    if (!request.isDone) continue;
                    var bundle = request.result == UnityWebRequest.Result.Success
                        ? DownloadHandlerAssetBundle.GetContent(request) : null;
                    if (bundle == null)
                    {
                        Debug.LogWarning($"Gameplay bundle {pack.file}: {request.error}");
                        ClearPending();
                        status.text = "资源下载失败，请检查网络后重试";
                        retry.gameObject.SetActive(true);
                        yield break;
                    }
                    foreach (string address in bundle.GetAllAssetNames()) assets[address] = bundle;
                    loaded.Add(pack.file);
                    completed++;
                    status.text = $"正在加载{label}资源 {completed}/{packs.Length}";
                    request.Dispose();
                    pending.RemoveAt(i);
                }
            }
            active = null;
            Destroy(gameObject);
            open();
        }

        private void ClearPending()
        {
            foreach (var item in pending)
            {
                if (!item.request.isDone) item.request.Abort();
                else if (item.request.result == UnityWebRequest.Result.Success)
                    DownloadHandlerAssetBundle.GetContent(item.request)?.Unload(false);
                item.request.Dispose();
            }
            pending.Clear();
        }

        private void Cancel()
        {
            StopAllCoroutines();
            ClearPending();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (active == this) active = null;
            ClearPending();
        }
    }
}
