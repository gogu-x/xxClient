using System;
using System.Collections.Generic;
using System.Reflection;
using Google.Protobuf;
using UnityEditor;
using UnityEngine;
using XiuXian.Core;
using XiuXian.Network;

namespace XiuXian.Editor
{
    /// <summary>In-memory protocol integration checks. Never contacts a server or modifies inventories.</summary>
    public static class ImmortalV3IntegrationCheck
    {
        internal sealed class Socket : IWebSocketTransport
        {
            public bool IsOpen {get;private set;}=true;
            public event Action OnOpen;public event Action<string> OnClose;public event Action<string> OnError;public event Action<byte[]> OnMessage;
            public readonly List<string> Sent=new List<string>();
            public void Connect(){IsOpen=true;OnOpen?.Invoke();}
            public byte[] LastBody;
            public void Send(byte[] bytes){string type;byte[] body;if(!FrameCodec.TryDecode(bytes,out type,out body))throw new Exception("Invalid outgoing frame");Sent.Add(type);LastBody=body;}
            public void Close(){IsOpen=false;OnClose?.Invoke("test closed");}
            public void DispatchMessageQueue(){}
        }
        private static NetworkManager net;private static ImmortalGameService service;private static IWebSocketTransport previous;private static Socket socket;
        private static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        private static void Check(bool value,string message){if(!value)throw new Exception(message);}
        private static void Reply(IMessage message){typeof(NetworkManager).GetMethod("HandleMessage",Flags).Invoke(net,new object[]{FrameCodec.Encode(message.Descriptor.Name,message.ToByteArray())});}
        public static string VerifyProtocolLogs()
        {
            var root = new GameObject("ProtocolLogValidation");
            root.SetActive(false);
            var client = root.AddComponent<NetworkManager>();
            typeof(NetworkManager).GetField("_transport", Flags).SetValue(client, new Socket());
            var receive = typeof(NetworkManager).GetMethod("HandleMessage", Flags);
            var lines = new List<string>();
            void Capture(string text, string stack, LogType type)
            {
                if (text.Contains("[Proto]")) lines.Add(text);
            }
            void Receive(IMessage message) => receive.Invoke(client, new object[] {
                FrameCodec.Encode(message.Descriptor.Name, message.ToByteArray()) });
            Application.logMessageReceived += Capture;
            try
            {
                client.SendProto(new BattleInputReq { SkillId = "3" });
                bool delivered = false;
                client.RegisterProtoHandler("BattleInputAck", BattleInputAck.Parser, ack => delivered = ack.Sequence == 12);
                Receive(new BattleInputAck { Sequence = 12 });
                Receive(new BattleActionNtf { Event = new BattleEvent { SkillId = "3" } });
                client.RegisterHandler("ServerListAck", bytes => { });
                Receive(new ServerListAck());
                client.Send("LoginReq", new LoginReq { Password = "protocol-test-secret" }.ToByteArray());
                Check(delivered && lines.Count == 5, "Every frame must log once and a typed reply must still dispatch.");
                Check(lines[0].Contains("=> BattleInputReq") && lines[0].Contains("\"skillId\": \"3\"") &&
                    lines[1].Contains("<= BattleInputAck") && lines[1].Contains("\"code\"") &&
                    lines[2].Contains("<= BattleActionNtf") && lines[2].Contains("\"skillId\": \"3\"") &&
                    lines[3].Contains("<= ServerListAck") && lines[4].Contains("=> LoginReq") &&
                    lines[4].Contains("***") && !lines[4].Contains("protocol-test-secret"),
                    "Logs must show directions, payloads, default fields and redacted credentials.");
                return "PASS: 5 frames logged once, including battle traffic, raw messages and an unhandled notification.";
            }
            finally
            {
                Application.logMessageReceived -= Capture;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        public static string Run()
        {
            if(socket!=null)throw new Exception("Finish previous test first");
            var ui=ImmortalUIArtPreview.OpenLive();service=ui.GetComponent<ImmortalGameService>();net=NetworkManager.Instance;
            var field=typeof(NetworkManager).GetField("_transport",Flags);previous=(IWebSocketTransport)field.GetValue(net);socket=new Socket();field.SetValue(net,socket);
            try
            {
                service.QueryServers("ui_integration_fixture");Reply(new ServerListAck{Code=ErrCode.Ok,Accounts={new ServerAccount{ServerId=1,Uid=99}}});Check(service.Accounts.Count==1,"Server list");
                service.Login("ui_integration_fixture","test-only",false);Reply(new LoginAck{Code=ErrCode.Ok});Check(service.Authenticated,"Login failed");
                var data=new RoleEquipmentData{RoleId="fixture",RoleLevel=30,Buffs={new BuffValue{BuffId=101,Value=1200},new BuffValue{BuffId=201,Value=280},new BuffValue{BuffId=301,Value=96},new BuffValue{BuffId=401,Value=12}}};
                foreach (var row in XiuXian.Config.GameConfig.BattleEquipCfg.Rows)
                    data.Items.Add(new EquipmentItem { InstanceId = "fixture-" + row.CfgID, ConfigId = row.CfgID, Level = 30 });
                void EquipmentReply() => Reply(new GetRoleEquipmentAck { Code = ErrCode.Ok, Data = data,
                    RequestId = GetRoleEquipmentReq.Parser.ParseFrom(socket.LastBody).RequestId });
                EquipmentReply();
                Check(service.Equipment.Items.Count == data.Items.Count && data.Items.Count > 0, "Equipment load");
                service.Equip(data.Items[0], false);
                int before = socket.Sent.Count;
                service.Equip(data.Items[0], false);
                Check(socket.Sent.Count == before, "Duplicate mutation sent while pending");
                Reply(new ChangeRoleEquipmentAck { Code = ErrCode.InvalidEquipment,
                    RequestId = ChangeRoleEquipmentReq.Parser.ParseFrom(socket.LastBody).RequestId });
                Check(!service.Busy && service.Status == LoadoutErrors.ToUserMessage(ErrCode.InvalidEquipment), "Error response");
                service.LoadEquipment();
                EquipmentReply();
                service.Equip(data.Items[0], false);
                Reply(new ChangeRoleEquipmentAck { Code = ErrCode.Ok, Data = data,
                    RequestId = ChangeRoleEquipmentReq.Parser.ParseFrom(socket.LastBody).RequestId });
                Check(!service.Busy, "Equipment mutation completion");
                var activities = ActivityService.Instance;
                var lottery = System.Linq.Enumerable.First(XiuXian.Config.GameConfig.ActvOnlineCfg.Rows, row => row.Type == 7002);
                var info = new global::ActvInfo { Id = 101, CfgId = lottery.ID };
                activities.Reload();
                Reply(new global::GetActvListAck { Actvs = { info } });
                Check(activities.Loaded && activities.Activities.Count == 1, "Activity list");
                activities.Select(info);
                Reply(new global::GetTaskLotteryAck { Data = new global::TaskLotteryState { ActvId = info.Id, NextSequence = 1 } });
                Check(activities.Lottery != null && activities.Lottery.ActvId == info.Id, "Activity progress");
                activities.Claim(1);
                before = socket.Sent.Count;
                activities.Claim(1);
                Check(activities.Busy && before == socket.Sent.Count, "Duplicate reward claim");
                Reply(new global::ActvOperationAck { Sequence = 1, Data = activities.Lottery });
                var guild=new GuildInfo{GuildId=77,Name="青云仙宗 · 测试数据",Notice="此处为隔离集成测试回包",Members={new GuildMember{Uid=99,Name="测试角色",Level=30}}};
                service.LoadGuild(77);Reply(new GetGuildAck{Code=ErrCode.Ok,Guild=guild});Check(service.Guild.GuildId==77,"Guild load");
                service.JoinGuild(77);Reply(new JoinGuildAck{Code=ErrCode.Ok});Reply(new GetGuildAck{Code=ErrCode.Ok,Guild=guild});
                service.LeaveGuild();Reply(new LeaveGuildAck{Code=ErrCode.Ok});Check(service.Guild==null,"Guild leave acknowledgement mapping");
                service.CreateGuild("fixture");Reply(new CreateGuildAck{Code=ErrCode.Ok,Guild=guild});Check(service.Guild!=null,"Guild create");
                for(int i=0;i<17;i++){ui.ShowPage(i);Check(ui.CurrentPage==i,"Page route "+i);Canvas.ForceUpdateCanvases();}
                ui.ShowPage(1);
                return "PASS: login/server-list/equipment/error/duplicate-request/activity/progress/reward/guild, all 17 live page builders. Isolated test transport remains installed for screenshots; call Finish.";
            }
            catch {Finish();throw;}
        }
        public static string Finish()
        {
            if(socket==null)return "No active fixture";
            try
            {
                service.LoadEquipment();typeof(ImmortalGameService).GetField("_deadline",Flags).SetValue(service,-1f);
                typeof(ImmortalGameService).GetMethod("Update",Flags).Invoke(service,null);
                Check(!service.Authenticated&&!service.Busy&&service.Equipment==null,"Timeout must clear session and data");
                Reply(new GetRoleEquipmentAck{Data=new RoleEquipmentData{RoleId="late"}});Check(service.Equipment==null,"Late response accepted after timeout");
                return "PASS: timeout clears session; late response ignored. Original transport restored.";
            }
            finally
            {
                typeof(NetworkManager).GetField("_transport",Flags).SetValue(net,previous);socket=null;previous=null;
                var ui=UnityEngine.Object.FindObjectOfType<ImmortalUIArtPreview>();if(ui!=null)ui.ShowPage(0);
            }
        }
    }
}
