using System;
using System.Collections.Generic;
using Google.Protobuf;
using UnityEngine;

namespace XiuXian.Network
{
    // Activity responses have no request ID. Serialize requests and invalidate the
    // connection on timeout so a late response cannot be applied to another request.
    public sealed class ActivityService : MonoBehaviour
    {
        private static ActivityService instance;
        public static ActivityService Instance => instance != null ? instance : new GameObject("ActivityService").AddComponent<ActivityService>();
        public static void ClearSession() { if (instance != null) instance.ResetSession(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() { instance = null; }

        public event Action Changed;
        public readonly List<global::ActvInfo> Activities = new List<global::ActvInfo>();
        public global::SevenDayLoginData SevenDay { get; private set; }
        public global::TaskLotteryState Lottery { get; private set; }
        public global::ActvShopState Shop { get; private set; }
        public string Status { get; private set; } = string.Empty;
        public bool Loaded { get; private set; }
        public bool Busy => pending != null;
        private NetworkManager net;
        private string pending;
        private ulong selected, sequence;
        private float deadline;

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this; DontDestroyOnLoad(gameObject); net = NetworkManager.Instance;
            net.OnDisconnected += Disconnected;
            net.RegisterProtoHandler("GetActvListAck", global::GetActvListAck.Parser, ListAck);
            net.RegisterProtoHandler("GetSevenDayLoginAck", global::GetSevenDayLoginAck.Parser, SevenAck);
            net.RegisterProtoHandler("SevenDayLoginNtf", global::SevenDayLoginNtf.Parser, a => { if (a.Data != null && a.Data.ActvId == selected) { SevenDay = a.Data; Notify(); } });
            net.RegisterProtoHandler("GetTaskLotteryAck", global::GetTaskLotteryAck.Parser, LotteryAck);
            net.RegisterProtoHandler("TaskLotteryNtf", global::TaskLotteryNtf.Parser, a => { if (a.Data != null && a.Data.ActvId == selected) { Lottery = a.Data; Notify(); } });
            net.RegisterProtoHandler("GetActvShopAck", global::GetActvShopAck.Parser, ShopAck);
            net.RegisterProtoHandler("RefreshActvShopAck", global::RefreshActvShopAck.Parser, RefreshAck);
            net.RegisterProtoHandler("ActvShopNtf", global::ActvShopNtf.Parser, a => { if (a.Data != null && a.Data.ActvId == selected) { Shop = a.Data; Notify(); } });
            net.RegisterProtoHandler("ActvOperationAck", global::ActvOperationAck.Parser, OperationAck);
            net.RegisterProtoHandler("BuyActvShopAck", global::BuyActvShopAck.Parser, BuyAck);
        }
        private void OnDestroy()
        {
            if (instance != this) return;
            net.OnDisconnected -= Disconnected;
            foreach (var name in new[] { "GetActvListAck", "GetSevenDayLoginAck", "SevenDayLoginNtf", "GetTaskLotteryAck", "TaskLotteryNtf", "GetActvShopAck", "RefreshActvShopAck", "ActvShopNtf", "ActvOperationAck", "BuyActvShopAck" }) net.UnregisterHandler(name);
            instance = null;
        }
        private void Update() { if (Busy && Time.unscaledTime > deadline) { net.Disconnect(); ResetSession(); Status = "请求超时，请重新登录确认结果"; Notify(); } }
        private void Disconnected(string reason) { ResetSession(); Status = "连接已断开，请重新登录"; Notify(); }
        private void ResetSession() { pending = null; selected = sequence = 0; Activities.Clear(); SevenDay = null; Lottery = null; Shop = null; Loaded = false; }
        private void Notify() => Changed?.Invoke();
        private bool Send(IMessage request, string response, string status)
        {
            if (Busy) return false;
            if (!net.IsConnected) { Status = "请先连接并登录"; Notify(); return false; }
            pending = response; deadline = Time.unscaledTime + XiuXian.Config.GameConfig.ClientRuntimeCfg.Get(1).RequestTimeout; Status = status; net.SendProto(request); Notify(); return true;
        }
        private bool Finish(string response) { if (pending != response) return false; pending = null; return true; }
        private void Result(global::ErrCode code, string success) { Status = (int)code == 0 ? success : LoadoutErrors.ToUserMessage((int)code); Notify(); }
        public void Reload() => Send(new global::GetActvListReq(), "GetActvListAck", string.Empty);
        public static int TemplateOf(global::ActvInfo info) =>
            info == null ? 0 : XiuXian.Config.GameConfig.ActvOnlineCfg.Get(info.CfgId).Type;

        public void Select(global::ActvInfo info)
        {
            if (Busy || info == null) return;
            selected = info.Id; SevenDay = null; Lottery = null; Shop = null;
            int template = TemplateOf(info);
            if (template == 7001) Send(new global::GetSevenDayLoginReq { ActvId = selected }, "GetSevenDayLoginAck", string.Empty);
            else if (template == 7002) Send(new global::GetTaskLotteryReq { ActvId = selected }, "GetTaskLotteryAck", string.Empty);
            else if (template == 7003) Send(new global::GetActvShopReq { ActvId = selected }, "GetActvShopAck", string.Empty);
            else { Status = "该活动暂无可用玩法"; Notify(); }
        }
        public void RefreshShop() { if (Shop != null) Send(new global::RefreshActvShopReq { ActvId = Shop.ActvId }, "RefreshActvShopAck", string.Empty); }
        public void Buy(int goodsId, int count) { if (Shop == null || Shop.Pending || Busy) return; sequence = Shop.NextSequence; Send(new global::BuyActvShopReq { ActvId = Shop.ActvId, GoodsId = goodsId, Count = count, Sequence = sequence }, "BuyActvShopAck", "正在兑换…"); }
        public void Claim(int taskId) { if (Lottery == null || Lottery.PendingRewards > 0 || Busy) return; sequence = Lottery.NextSequence; Send(new global::ClaimActvTaskReq { ActvId = Lottery.ActvId, TaskId = taskId, Sequence = sequence }, "ActvOperationAck", "正在领取…"); }
        public void Draw(int count) { if (Lottery == null || Lottery.PendingRewards > 0 || Busy) return; sequence = Lottery.NextSequence; Send(new global::DrawActvReq { ActvId = Lottery.ActvId, Count = count, Sequence = sequence }, "ActvOperationAck", "正在抽奖…"); }
        private void ListAck(global::GetActvListAck a) { if (!Finish("GetActvListAck")) return; Activities.Clear(); Loaded = (int)a.Code == 0; if (Loaded) Activities.AddRange(a.Actvs); Result(a.Code, string.Empty); }
        private void SevenAck(global::GetSevenDayLoginAck a) { if (!Finish("GetSevenDayLoginAck")) return; SevenDay = (int)a.Code == 0 && a.Data != null && a.Data.ActvId == selected ? a.Data : null; Result(a.Code, string.Empty); }
        private void LotteryAck(global::GetTaskLotteryAck a) { if (!Finish("GetTaskLotteryAck")) return; Lottery = (int)a.Code == 0 && a.Data != null && a.Data.ActvId == selected ? a.Data : null; Result(a.Code, string.Empty); }
        private void ShopAck(global::GetActvShopAck a) { if (!Finish("GetActvShopAck")) return; Shop = (int)a.Code == 0 && a.Data != null && a.Data.ActvId == selected ? a.Data : null; Result(a.Code, string.Empty); }
        private void RefreshAck(global::RefreshActvShopAck a) { if (!Finish("RefreshActvShopAck")) return; Shop = (int)a.Code == 0 && a.Data != null && a.Data.ActvId == selected ? a.Data : null; Result(a.Code, string.Empty); }
        private void OperationAck(global::ActvOperationAck a) { if (pending != "ActvOperationAck" || a.Sequence != sequence) return; if (a.Pending) { Status = "交易处理中…"; deadline = Time.unscaledTime + XiuXian.Config.GameConfig.ClientRuntimeCfg.Get(1).RequestTimeout; Notify(); return; } Finish("ActvOperationAck"); if (a.Data != null && a.Data.ActvId == selected) Lottery = a.Data; Result(a.Code, Rewards(a.Rewards)); }
        private void BuyAck(global::BuyActvShopAck a) { if (pending != "BuyActvShopAck" || a.Sequence != sequence) return; if (a.Pending) { Status = "交易处理中…"; deadline = Time.unscaledTime + XiuXian.Config.GameConfig.ClientRuntimeCfg.Get(1).RequestTimeout; Notify(); return; } Finish("BuyActvShopAck"); if (a.Data != null && a.Data.ActvId == selected) Shop = a.Data; Result(a.Code, Rewards(a.Rewards)); }
        private static string Rewards(IEnumerable<global::ActvRewardItem> rewards)
        {
            var parts = new List<string>();
            foreach (var reward in rewards)
            {
                var name = reward.RewardType == 2
                    ? XiuXian.Config.GameConfig.ItemCfg.Get(reward.RewardId).Name
                    : XiuXian.Config.GameConfig.ActvItemCfg.Get(reward.RewardId).Name;
                parts.Add(name + " ×" + reward.Count);
            }
            return parts.Count == 0 ? "操作完成" : "获得 " + string.Join("、", parts);
        }
    }
}
