using System;
using UnityEngine;
using XiuXian.Network;

namespace XiuXian.Core
{
    /// <summary>修炼数据与请求的唯一拥有者：查询、服丹、突破，丹药数量由公共资源推送。</summary>
    public sealed class CultivationProgress : MonoBehaviour
    {
        private const string GetAck = "GetCultivationAck";
        private const string PillAck = "UseCultivationPillAck";
        private const string BreakthroughAck = "CultivationBreakthroughAck";
        private static CultivationProgress instance;
        private NetworkManager network;
        private ulong pending;
        private string pendingAck;
        private float deadline;
        public static CultivationData State { get; private set; }
        public static bool Busy => instance != null && instance.pending != 0;
        public static string Status { get; private set; }
        public static event Action Changed;

        public static void ClearSession()
        {
            if (instance != null) instance.pending = 0;
            State = null;
            Status = "";
            Changed?.Invoke();
        }

        /// <summary>同步修炼数据，服务端先结算离线修为；请求进行中时忽略。</summary>
        public static void Query()
        {
            var service = Ensure();
            if (service == null || Busy) return;
            ulong id = NewRequestId();
            service.Send(new GetCultivationReq { RequestId = id }, id, GetAck);
        }

        /// <summary>服用一枚指定丹药，需已同步修炼数据。</summary>
        public static void UsePill(int pillId)
        {
            var service = Ensure();
            if (service == null || Busy || State == null) return;
            ulong id = NewRequestId();
            service.Send(new UseCultivationPillReq { RequestId = id, PillId = pillId }, id, PillAck);
        }

        /// <summary>突破到下一境界，需已同步修炼数据。</summary>
        public static void Breakthrough()
        {
            var service = Ensure();
            if (service == null || Busy || State == null) return;
            ulong id = NewRequestId();
            service.Send(new CultivationBreakthroughReq { RequestId = id }, id, BreakthroughAck);
        }

        private static CultivationProgress Ensure()
        {
            var net = NetworkManager.Instance;
            if (net == null || !net.IsConnected) { ClearSession(); return null; }
            if (instance == null) instance = net.GetComponent<CultivationProgress>() ?? net.gameObject.AddComponent<CultivationProgress>();
            return instance;
        }

        private static ulong NewRequestId() => BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0) | 1UL;

        private void Send(Google.Protobuf.IMessage message, ulong id, string ack)
        {
            pending = id;
            pendingAck = ack;
            deadline = Time.unscaledTime + XiuXian.Config.GameConfig.ClientRuntimeCfg.Get(1).RequestTimeout;
            try
            {
                network.SendProto(message);
            }
            catch (Exception)
            {
                Disconnected("请求发送失败");
            }
        }

        private void Awake()
        {
            instance = this;
            network = GetComponent<NetworkManager>();
            network.RegisterProtoHandler(GetAck, GetCultivationAck.Parser, ack => Receive(GetAck, ack.RequestId, ack.Code, ack.Data, ""));
            network.RegisterProtoHandler(PillAck, UseCultivationPillAck.Parser,
                ack => Receive(PillAck, ack.RequestId, ack.Code, ack.Data, QuietInkUI.Labels.PillUsed));
            network.RegisterProtoHandler(BreakthroughAck, CultivationBreakthroughAck.Parser,
                ack => Receive(BreakthroughAck, ack.RequestId, ack.Code, ack.Data, QuietInkUI.Labels.BreakSuccess));
            network.OnDisconnected += Disconnected;
            network.OnError += Disconnected;
            AssetService.Instance.Changed += OnAssetsChanged;
        }

        // 丹药数量变化时刷新修炼界面。
        private void OnAssetsChanged() => Changed?.Invoke();

        private void OnDestroy()
        {
            network.OnDisconnected -= Disconnected;
            network.OnError -= Disconnected;
            network.UnregisterHandler(GetAck);
            network.UnregisterHandler(PillAck);
            network.UnregisterHandler(BreakthroughAck);
            AssetService.Instance.Changed -= OnAssetsChanged;
            instance = null;
            ClearSession();
        }

        private void Disconnected(string reason)
        {
            pending = 0;
            State = null;
            Status = reason;
            Changed?.Invoke();
        }

        private void Update()
        {
            if (pending != 0 && Time.unscaledTime >= deadline) Disconnected("同步超时，请重新打开页面");
        }

        // 失败回包只带错误码，保留当前修炼数据；成功时更新数据并显示操作提示。
        private void Receive(string ack, ulong requestId, ErrCode code, CultivationData data, string success)
        {
            if (pending == 0 || requestId != pending || ack != pendingAck) return;
            pending = 0;
            if (code == ErrCode.Ok) State = data;
            Status = code != ErrCode.Ok ? LoadoutErrors.ToUserMessage(code) : success;
            Changed?.Invoke();
        }
    }
}
