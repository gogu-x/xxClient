using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using XiuXian.Config;
using XiuXian.Network;

namespace XiuXian.Core
{
    /// <summary>任务列表与领奖请求的唯一拥有者；任务变化由服务端 TaskNtf 全量推送，主线只包含当前任务，奖励资源由公共资源推送。</summary>
    public sealed class TaskProgress : MonoBehaviour
    {
        /// <summary>TaskCfg.category：主线。</summary>
        public const int CategoryMain = 1;
        private const string ListAck = "GetTaskListAck";
        private const string ClaimAck = "ClaimTaskAck";
        private const string Ntf = "TaskNtf";
        private static TaskProgress instance;
        private static readonly List<TaskState> tasks = new();
        private NetworkManager network;
        private ulong pending;
        private string pendingAck;
        private float deadline;
        private bool refreshAfterPending;
        public static IReadOnlyList<TaskState> Tasks => tasks;
        public static bool Synced { get; private set; }
        public static bool Busy => instance != null && instance.pending != 0;
        public static string Status { get; private set; }
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime()
        {
            instance = null; tasks.Clear(); Synced = false; Status = ""; Changed = null;
        }

        public static void ClearSession()
        {
            if (instance != null) { instance.pending = 0; instance.refreshAfterPending = false; }
            tasks.Clear();
            Synced = false;
            Status = "";
            Changed?.Invoke();
        }

        /// <summary>按编号查找任务状态，未同步或不在列表中时返回 null。</summary>
        public static TaskState Find(int id) => tasks.FirstOrDefault(task => task.Id == id);

        /// <summary>返回当前主线任务配置；未同步时返回编号最小的主线配置，主线全部完成时返回 null。</summary>
        public static XiuXian.Config.Rows.TaskCfgRow CurrentMain()
        {
            if (!Synced) return GameConfig.TaskCfg.Rows.Where(row => row.Category == CategoryMain).OrderBy(row => row.CfgID).FirstOrDefault();
            return tasks.Select(task => GameConfig.TaskCfg.Find(task.Id)).FirstOrDefault(row => row != null && row.Category == CategoryMain);
        }

        /// <summary>同步全部分类的任务列表；请求进行中时在当前请求完成后再同步一次。</summary>
        public static void Refresh()
        {
            var service = Ensure();
            if (service == null) return;
            if (Busy) { service.refreshAfterPending = true; return; }
            ulong id = NewRequestId();
            service.Send(new GetTaskListReq { RequestId = id, Category = TaskCategory.All }, id, ListAck);
        }

        /// <summary>领取指定任务的奖励，领取后的任务列表由服务端 TaskNtf 推送。</summary>
        public static void Claim(int taskId)
        {
            var service = Ensure();
            if (service == null || Busy || !Synced) return;
            ulong id = NewRequestId();
            service.Send(new ClaimTaskReq { RequestId = id, TaskId = taskId }, id, ClaimAck);
        }

        private static TaskProgress Ensure()
        {
            var net = NetworkManager.Instance;
            if (net == null || !net.IsConnected) { ClearSession(); return null; }
            if (instance == null) instance = net.GetComponent<TaskProgress>() ?? net.gameObject.AddComponent<TaskProgress>();
            return instance;
        }

        private static ulong NewRequestId() => BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0) | 1UL;

        private void Send(Google.Protobuf.IMessage message, ulong id, string ack)
        {
            pending = id;
            pendingAck = ack;
            deadline = Time.unscaledTime + GameConfig.ClientRuntimeCfg.Get(1).RequestTimeout;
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
            network.RegisterProtoHandler(ListAck, GetTaskListAck.Parser, OnList);
            network.RegisterProtoHandler(ClaimAck, ClaimTaskAck.Parser, OnClaim);
            network.RegisterProtoHandler(Ntf, TaskNtf.Parser, OnNtf);
            network.OnDisconnected += Disconnected;
            network.OnError += Disconnected;
        }

        private void OnDestroy()
        {
            network.OnDisconnected -= Disconnected;
            network.OnError -= Disconnected;
            network.UnregisterHandler(ListAck);
            network.UnregisterHandler(ClaimAck);
            network.UnregisterHandler(Ntf);
            instance = null;
            ClearSession();
        }

        private void Disconnected(string reason)
        {
            pending = 0;
            refreshAfterPending = false;
            tasks.Clear();
            Synced = false;
            Status = reason;
            Changed?.Invoke();
        }

        private void Update()
        {
            if (pending != 0 && Time.unscaledTime >= deadline) Disconnected("同步超时，请重新打开页面");
        }

        // 确认回包属于当前在途请求并清除在途标记。
        private bool Accept(string ack, ulong requestId)
        {
            if (pending == 0 || requestId != pending || ack != pendingAck) return false;
            pending = 0;
            return true;
        }

        // 整体替换本地任务列表。
        private static void Replace(Google.Protobuf.Collections.RepeatedField<TaskState> latest)
        {
            tasks.Clear();
            tasks.AddRange(latest);
            Synced = true;
        }

        // 列表失败时保留当前任务数据，只显示错误提示。
        private void OnList(GetTaskListAck ack)
        {
            if (!Accept(ListAck, ack.RequestId)) return;
            if (ack.Code == ErrCode.Ok) Replace(ack.Tasks);
            else Status = LoadoutErrors.ToUserMessage(ack.Code);
            refreshAfterPending = false;
            Changed?.Invoke();
        }

        // 领奖结果只更新提示，任务列表由先到达的 TaskNtf 更新；领奖期间有刷新请求时补发一次。
        private void OnClaim(ClaimTaskAck ack)
        {
            if (!Accept(ClaimAck, ack.RequestId)) return;
            Status = ack.Code == ErrCode.Ok ? QuietInkUI.Labels.RewardReceived : LoadoutErrors.ToUserMessage(ack.Code);
            Changed?.Invoke();
            if (refreshAfterPending) { refreshAfterPending = false; Refresh(); }
        }

        // 服务端在任务进度、完成、领奖、周期刷新或主线切换后推送全量任务列表，不受在途请求影响。
        private void OnNtf(TaskNtf ntf)
        {
            Replace(ntf.Tasks);
            Changed?.Invoke();
        }
    }
}
