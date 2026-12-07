using System;
using System.Collections.Generic;
using UnityEngine;

namespace XiuXian.Network
{
    /// <summary>公共资源余额的唯一持有者；登录后收到全量 AssetsNtf，之后每次变化收到变化部分，按资源编号覆盖。</summary>
    public sealed class AssetService : MonoBehaviour
    {
        private static AssetService instance;
        private readonly Dictionary<ulong, long> balances = new();
        private NetworkManager net;

        /// <summary>返回已有实例，没有时创建；需在登录前创建，才能收到登录后下发的全量资源。</summary>
        public static AssetService Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("AssetService");
                return go.AddComponent<AssetService>();
            }
        }

        /// <summary>资源余额发生变化时触发。</summary>
        public event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() { instance = null; }

        /// <summary>登录或切换账号前清除旧余额；不会为了清理而创建服务对象。</summary>
        public static void ClearSession()
        {
            if (instance != null) instance.ResetSession();
        }

        /// <summary>返回指定资源的余额，未收到过该资源时为 0。</summary>
        public long Get(ulong id) => balances.TryGetValue(id, out var count) ? count : 0;

        /// <summary>返回指定资源的余额，资源编号对应 ItemCfg.id。</summary>
        public long Get(int id) => id > 0 ? Get((ulong)id) : 0;

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
            net = NetworkManager.Instance;
            net.OnDisconnected += OnDisconnected;
            net.RegisterProtoHandler("AssetsNtf", AssetsNtf.Parser, OnAssets);
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            if (net != null)
            {
                net.OnDisconnected -= OnDisconnected;
                net.UnregisterHandler("AssetsNtf");
            }
            instance = null;
        }

        private void OnAssets(AssetsNtf ntf)
        {
            foreach (var asset in ntf.Assets) balances[asset.Id] = asset.Count;
            Changed?.Invoke();
        }

        private void OnDisconnected(string reason) => ResetSession();

        private void ResetSession()
        {
            balances.Clear();
            Changed?.Invoke();
        }
    }
}
