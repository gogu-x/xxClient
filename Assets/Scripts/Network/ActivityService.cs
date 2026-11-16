using System;
using System.Collections.Generic;
using Google.Protobuf;
using UnityEngine;
using A = XiuXian.Actv;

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
        public readonly List<A.ActvInfo> Activities = new List<A.ActvInfo>();
        public A.SevenDayLoginData SevenDay { get; private set; }
        public A.TaskLotteryState Lottery { get; private set; }
        public A.ActvShopState Shop { get; private set; }
        public string Status { get; private set; } = "正在同步活动";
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
            net.RegisterProtoHandler("GetActvListAck", A.GetActvListAck.Parser, ListAck);
            net.RegisterProtoHandler("GetSevenDayLoginAck", A.GetSevenDayLoginAck.Parser, SevenAck);
            net.RegisterProtoHandler("SevenDayLoginNtf", A.SevenDayLoginNtf.Parser, a => { if (a.Data != null && a.Data.ActvId == selected) { SevenDay = a.Data; Notify(); } });
            net.RegisterProtoHandler("GetTaskLotteryAck", A.GetTaskLotteryAck.Parser, LotteryAck);
            net.RegisterProtoHandler("TaskLotteryNtf", A.TaskLotteryNtf.Parser, a => { if (a.Data != null && a.Data.ActvId == selected) { Lottery = a.Data; Notify(); } });
            net.RegisterProtoHandler("GetActvShopAck", A.GetActvShopAck.Parser, ShopAck);
            net.RegisterProtoHandler("RefreshActvShopAck", A.RefreshActvShopAck.Parser, RefreshAck);
            net.RegisterProtoHandler("ActvShopNtf", A.ActvShopNtf.Parser, a => { if (a.Data != null && a.Data.ActvId == selected) { Shop = a.Data; Notify(); } });
            net.RegisterProtoHandler("ActvOperationAck", A.ActvOperationAck.Parser, OperationAck);
            net.RegisterProtoHandler("BuyActvShopAck", A.BuyActvShopAck.Parser, BuyAck);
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
            pending = response; deadline = Time.unscaledTime + 12; Status = status; net.SendProto(request); Notify(); return true;
        }
        private bool Finish(string response) { if (pending != response) return false; pending = null; return true; }
        private void Result(A.ErrCode code, string success) { Status = (int)code == 0 ? success : LoadoutErrors.ToUserMessage((int)code); Notify(); }
        public void Reload() => Send(new A.GetActvListReq(), "GetActvListAck", "正在同步活动…");
        public void Select(A.ActvInfo info)
        {
            if (Busy || info == null) return;
            selected = info.Id; SevenDay = null; Lottery = null; Shop = null;
            if (info.TemplateType == 7001) Send(new A.GetSevenDayLoginReq { ActvId = selected }, "GetSevenDayLoginAck", "正在同步登录进度…");
            else if (info.TemplateType == 7002) Send(new A.GetTaskLotteryReq { ActvId = selected }, "GetTaskLotteryAck", "正在同步任务…");
            else if (info.TemplateType == 7003) Send(new A.GetActvShopReq { ActvId = selected }, "GetActvShopAck", "正在同步商店…");
            else { Status = "该活动暂无可用玩法"; Notify(); }
        }
        public void RefreshShop() { if (Shop != null) Send(new A.RefreshActvShopReq { ActvId = Shop.ActvId }, "RefreshActvShopAck", "正在刷新商店…"); }
        public void Buy(int goodsId) { if (Shop == null || Shop.Pending || Busy) return; sequence = Shop.NextSequence; Send(new A.BuyActvShopReq { ActvId = Shop.ActvId, GoodsId = goodsId, Count = 1, Sequence = sequence }, "BuyActvShopAck", "正在兑换…"); }
        public void Claim(int taskId) { if (Lottery == null || Lottery.PendingRewards > 0 || Busy) return; sequence = Lottery.NextSequence; Send(new A.ClaimActvTaskReq { ActvId = Lottery.ActvId, TaskId = taskId, Sequence = sequence }, "ActvOperationAck", "正在领取…"); }
        public void Draw(int count) { if (Lottery == null || Lottery.PendingRewards > 0 || Busy) return; sequence = Lottery.NextSequence; Send(new A.DrawActvReq { ActvId = Lottery.ActvId, Count = count, Sequence = sequence }, "ActvOperationAck", "正在抽奖…"); }
        private void ListAck(A.GetActvListAck a) { if (!Finish("GetActvListAck")) return; Activities.Clear(); Loaded = (int)a.Code == 0; if (Loaded) Activities.AddRange(a.Actvs); Result(a.Code, Activities.Count == 0 ? "暂无开放活动" : "请选择活动"); }
        private void SevenAck(A.GetSevenDayLoginAck a) { if (!Finish("GetSevenDayLoginAck")) return; SevenDay = (int)a.Code == 0 && a.Data != null && a.Data.ActvId == selected ? a.Data : null; Result(a.Code, "登录进度已同步"); }
        private void LotteryAck(A.GetTaskLotteryAck a) { if (!Finish("GetTaskLotteryAck")) return; Lottery = (int)a.Code == 0 && a.Data != null && a.Data.ActvId == selected ? a.Data : null; Result(a.Code, "任务已同步"); }
        private void ShopAck(A.GetActvShopAck a) { if (!Finish("GetActvShopAck")) return; Shop = (int)a.Code == 0 && a.Data != null && a.Data.ActvId == selected ? a.Data : null; Result(a.Code, "商店已同步"); }
        private void RefreshAck(A.RefreshActvShopAck a) { if (!Finish("RefreshActvShopAck")) return; Shop = (int)a.Code == 0 && a.Data != null && a.Data.ActvId == selected ? a.Data : null; Result(a.Code, "商店已刷新"); }
        private void OperationAck(A.ActvOperationAck a) { if (pending != "ActvOperationAck" || a.Sequence != sequence) return; if (a.Pending) { Status = "交易处理中…"; deadline = Time.unscaledTime + 12; Notify(); return; } Finish("ActvOperationAck"); if (a.Data != null && a.Data.ActvId == selected) Lottery = a.Data; Result(a.Code, Rewards(a.Rewards)); }
        private void BuyAck(A.BuyActvShopAck a) { if (pending != "BuyActvShopAck" || a.Sequence != sequence) return; if (a.Pending) { Status = "交易处理中…"; deadline = Time.unscaledTime + 12; Notify(); return; } Finish("BuyActvShopAck"); if (a.Data != null && a.Data.ActvId == selected) Shop = a.Data; Result(a.Code, Rewards(a.Rewards)); }
        private static string Rewards(IEnumerable<A.ActvRewardItem> rewards) { var parts = new List<string>(); foreach (var r in rewards) parts.Add((r.RewardType == 2 ? "装备" : "道具") + "#" + r.RewardId + " ×" + r.Count); return parts.Count == 0 ? "操作完成" : "获得 " + string.Join("、", parts); }
    }
}
