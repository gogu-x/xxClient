using System;
using UnityEngine;
using XiuXian.Network;

namespace XiuXian.Core
{
    public sealed class CultivationProgress : MonoBehaviour
    {
        private static CultivationProgress instance;
        private NetworkManager network;
        private ulong pending;
        private float deadline;
        private JourneyAction pendingAction;
        private bool visitAfterQuery;
        public static JourneyAck State { get; private set; }
        public static bool Busy => instance != null && instance.pending != 0;
        public static string Status { get; private set; }
        public static event Action Changed;

        public static void ClearSession()
        {
            if (instance != null) { instance.pending = 0; instance.visitAfterQuery = false; }
            State = null;
            Status = "";
            Changed?.Invoke();
        }

        public static void Request(JourneyAction action, int target = 0)
        {
            var net = NetworkManager.Instance;
            if (net == null || !net.IsConnected) { ClearSession(); return; }
            if (instance == null) instance = net.GetComponent<CultivationProgress>() ?? net.gameObject.AddComponent<CultivationProgress>();
            if (Busy)
            {
                if (action == JourneyAction.JourneyVisitCultivation && instance.pendingAction != action) instance.visitAfterQuery = true;
                return;
            }
            if (State == null && action != JourneyAction.JourneyQuery && action != JourneyAction.JourneyVisitCultivation) return;
            instance.pending = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0) | 1UL;
            instance.pendingAction = action;
            instance.deadline = Time.unscaledTime + XiuXian.Config.GameConfig.ClientRuntimeCfg.Get(1).RequestTimeout;
            try
            {
                net.SendProto(new JourneyReq { RequestId = instance.pending, ExpectedRevision = State?.Revision ?? 0, Action = action, Target = target });
            }
            catch (Exception)
            {
                instance.Disconnected("请求发送失败");
            }
        }

        private void Awake()
        {
            instance = this;
            network = GetComponent<NetworkManager>();
            network.RegisterProtoHandler("JourneyAck", JourneyAck.Parser, Receive);
            network.OnDisconnected += Disconnected;
            network.OnError += Disconnected;
        }

        private void OnDestroy()
        {
            network.OnDisconnected -= Disconnected;
            network.OnError -= Disconnected;
            network.UnregisterHandler("JourneyAck");
            instance = null;
            ClearSession();
        }

        private void Disconnected(string reason)
        {
            pending = 0;
            visitAfterQuery = false;
            State = null;
            Status = reason;
            Changed?.Invoke();
        }

        private void Update()
        {
            if (pending != 0 && Time.unscaledTime >= deadline) Disconnected("同步超时，请重新打开页面");
        }

        private void Receive(JourneyAck ack)
        {
            if (pending == 0 || ack.RequestId != pending) return;
            pending = 0;
            State = ack.Revision > 0 ? ack : null;
            Status = ack.Code != 0 ? LoadoutErrors.ToUserMessage((int)ack.Code) : pendingAction switch
            {
                JourneyAction.JourneyUsePill => QuietInkUI.Labels.PillUsed,
                JourneyAction.JourneyBreakthrough => QuietInkUI.Labels.BreakSuccess,
                JourneyAction.JourneyClaimTask => QuietInkUI.Labels.RewardReceived,
                _ => ""
            };
            bool visit = visitAfterQuery;
            visitAfterQuery = false;
            Changed?.Invoke();
            if (visit && State != null) Request(JourneyAction.JourneyVisitCultivation);
        }
    }
}
