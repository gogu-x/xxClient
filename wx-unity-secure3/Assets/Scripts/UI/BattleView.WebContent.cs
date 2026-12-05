using UnityEngine;
#if XIUXIAN_SPLIT_WEB && UNITY_WEBGL && !UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Networking;
#endif

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
#if XIUXIAN_SPLIT_WEB && UNITY_WEBGL && !UNITY_EDITOR
        [System.Serializable] private class WebMonsterCatalog { public WebMonsterPack[] packs; }
        [System.Serializable] private class WebMonsterPack { public string model, file, hash; public uint crc; }
        private static readonly Dictionary<string, AssetBundle> MonsterBundles = new();
        private const string PackPrefix = "Characters/MixamoMonsters/";
        private Coroutine _loadingMonsterPacks;

        private static AssetBundle MonsterBundle(string path)
        {
            if (!path.StartsWith(PackPrefix, System.StringComparison.Ordinal)) return null;
            int end = path.IndexOf('/', PackPrefix.Length);
            return MonsterBundles[path.Substring(PackPrefix.Length, end - PackPrefix.Length)];
        }

        private IEnumerator OpenWithMonsterPacks()
        {
            // Yield before assigning the coroutine handle, even on a warm cache.
            yield return null;
            var catalog = JsonUtility.FromJson<WebMonsterCatalog>(Resources.Load<TextAsset>("WebMonsterCatalog").text);
            foreach (var pack in catalog.packs)
            {
                if (MonsterBundles.ContainsKey(pack.model)) continue;
                AppendReferenceLog($"正在加载战斗资源 {MonsterBundles.Count + 1}/{catalog.packs.Length}");
                string url = Application.streamingAssetsPath + "/monsters/" + pack.file;
                using var request = UnityWebRequestAssetBundle.GetAssetBundle(url, Hash128.Parse(pack.hash), pack.crc);
                yield return request.SendWebRequest();
                var bundle = request.result == UnityWebRequest.Result.Success
                    ? DownloadHandlerAssetBundle.GetContent(request) : null;
                if (bundle == null)
                {
                    _loadingMonsterPacks = null;
                    Debug.LogWarning("Battle asset download failed: " + pack.file + " " + request.error);
                    AppendReferenceLog("战斗资源下载失败，请返回大厅后重试");
                    yield break;
                }
                MonsterBundles.Add(pack.model, bundle);
            }
            _loadingMonsterPacks = null;
            if (string.IsNullOrEmpty(_joinBattleId)) OpenValleyTrail();
            else BeginBattle();
        }
#endif

        private static T LoadCharacterAsset<T>(string path) where T : Object
        {
#if XIUXIAN_SPLIT_WEB && UNITY_WEBGL && !UNITY_EDITOR
            var bundle = MonsterBundle(path);
            if (bundle != null) return bundle.LoadAsset<T>(path);
#endif
            return Resources.Load<T>(path);
        }

        private static AnimationClip[] LoadCharacterClips(string path)
        {
#if XIUXIAN_SPLIT_WEB && UNITY_WEBGL && !UNITY_EDITOR
            var bundle = MonsterBundle(path);
            if (bundle != null) return bundle.LoadAssetWithSubAssets<AnimationClip>(path);
#endif
            return Resources.LoadAll<AnimationClip>(path);
        }
    }
}
