using System;
using System.Collections.Generic;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace XiuXian.Network
{
    /// <summary>
    /// 复现后端 gogs/codec.ProtoCodec 的消息 ID 算法：
    ///   msgID = uint16(FNV32a(GoPkgPath + "." + MessageName))
    /// 见 gogs/codec/proto.go 中的 msgID() 函数。
    ///
    /// 前后端必须对同一个消息类型算出相同的 ID，因此这里需要维护
    /// 一份「消息名 -> 完整 Go 包路径」的映射，与 protocol/*.proto 的
    /// go_package 保持一致。
    /// </summary>
    public static class MsgIdRegistry
    {
        // Go 包路径必须与当前 protocol/cspb/*.proto 的 option go_package 完全一致。
        private const string PkgGateway = "github.com/gogu-x/gogs/pb/cspb/pb_gateway";
        private const string PkgChat = "github.com/gogu-x/gogs/pb/cspb/pb_chat";
        private const string PkgActivity = "github.com/gogu-x/gogs/pb/cspb/pb_activity";
        private const string PkgActv = "github.com/gogu-x/gogs/pb/cspb/pb_actv";
        private const string PkgGuild = "github.com/gogu-x/gogs/pb/cspb/pb_guild";
        private const string PkgBattle = "github.com/gogu-x/gogs/pb/cspb/pb_battle";
        private const string PkgCommon = "github.com/gogu-x/gogs/pb/cspb/pb_common";
        private const string PkgEquipment = "github.com/gogu-x/gogs/pb/cspb/pb_equipment";
        private const string PkgSoulJade = "github.com/gogu-x/gogs/pb/cspb/pb_souljade";
        private const string PkgJourney = "github.com/gogu-x/gogs/pb/cspb/pb_journey";
        private const string PkgTalent = "github.com/gogu-x/gogs/pb/cspb/pb_talent";

        // 每个线协议绑定自己的生成描述符和 Go 包名，未注册业务回调时也能解码。
        private static readonly Dictionary<MessageDescriptor, string> Messages = new()
        {
            { JourneyReq.Descriptor, PkgJourney },
            { JourneyAck.Descriptor, PkgJourney },
            // gateway
            { global::HeartbeatReq.Descriptor, PkgGateway },
            { global::HeartbeatAck.Descriptor, PkgGateway },
            { global::LoginReq.Descriptor, PkgGateway },
            { global::RegisterReq.Descriptor, PkgGateway },
            { global::LogoutReq.Descriptor, PkgGateway },
            { global::LoginAck.Descriptor, PkgGateway },
            { global::RegisterAck.Descriptor, PkgGateway },
            { global::GetServerListReq.Descriptor, PkgGateway },
            { global::ServerListAck.Descriptor, PkgGateway },

            // chat
            { global::ChatReq.Descriptor, PkgChat },
            { global::ChatAck.Descriptor, PkgChat },

            // activity
            { global::GetActivityListReq.Descriptor, PkgActivity },
            { global::GetActivityListAck.Descriptor, PkgActivity },
            { global::JoinActivityReq.Descriptor, PkgActivity },
            { global::JoinActivityAck.Descriptor, PkgActivity },
            { global::GetProgressReq.Descriptor, PkgActivity },
            { global::GetProgressAck.Descriptor, PkgActivity },
            { global::ClaimRewardReq.Descriptor, PkgActivity },
            { global::ClaimRewardAck.Descriptor, PkgActivity },
            { Actv.GetActvListReq.Descriptor, PkgActv },
            { Actv.GetActvListAck.Descriptor, PkgActv },
            { Actv.GetSevenDayLoginReq.Descriptor, PkgActv },
            { Actv.GetSevenDayLoginAck.Descriptor, PkgActv },
            { Actv.SevenDayLoginNtf.Descriptor, PkgActv },
            { Actv.GetTaskLotteryReq.Descriptor, PkgActv },
            { Actv.GetTaskLotteryAck.Descriptor, PkgActv },
            { Actv.ClaimActvTaskReq.Descriptor, PkgActv },
            { Actv.DrawActvReq.Descriptor, PkgActv },
            { Actv.ActvOperationAck.Descriptor, PkgActv },
            { Actv.TaskLotteryNtf.Descriptor, PkgActv },
            { Actv.ActvTasksNtf.Descriptor, PkgActv },
            { Actv.GetActvShopReq.Descriptor, PkgActv },
            { Actv.GetActvShopAck.Descriptor, PkgActv },
            { Actv.BuyActvShopReq.Descriptor, PkgActv },
            { Actv.BuyActvShopAck.Descriptor, PkgActv },
            { Actv.ActvShopNtf.Descriptor, PkgActv },
            { Actv.RefreshActvShopReq.Descriptor, PkgActv },
            { Actv.RefreshActvShopAck.Descriptor, PkgActv },

            // guild
            { global::CreateGuildReq.Descriptor, PkgGuild },
            { global::CreateGuildAck.Descriptor, PkgGuild },
            { global::JoinGuildReq.Descriptor, PkgGuild },
            { global::JoinGuildAck.Descriptor, PkgGuild },
            { global::LeaveGuildReq.Descriptor, PkgGuild },
            { global::LeaveGuildAck.Descriptor, PkgGuild },
            { global::GetGuildReq.Descriptor, PkgGuild },
            { global::GetGuildAck.Descriptor, PkgGuild },

            // battle
            { global::StartBattleReq.Descriptor, PkgBattle },
            { global::StartBattleAck.Descriptor, PkgBattle },
            { global::BattleCreatedNtf.Descriptor, PkgBattle },
            { global::BattleActionNtf.Descriptor, PkgBattle },
            { global::BattleInputReq.Descriptor, PkgBattle },
            { global::BattleInputAck.Descriptor, PkgBattle },
            { global::BattleAdmissionFailedNtf.Descriptor, PkgBattle },
            { global::ClaimBattleGrantReq.Descriptor, PkgBattle },
            { global::ClaimBattleGrantAck.Descriptor, PkgBattle },
            { global::BattleResultConfirmedNtf.Descriptor, PkgBattle },
            { global::BattleFinishedNtf.Descriptor, PkgBattle },

            // authoritative role combat stats
            { global::GetRoleCombatStatsReq.Descriptor, PkgCommon },
            { global::GetRoleCombatStatsAck.Descriptor, PkgCommon },

            // equipment
            { global::GetRoleEquipmentReq.Descriptor, PkgEquipment },
            { global::GetRoleEquipmentAck.Descriptor, PkgEquipment },
            { global::ChangeRoleEquipmentReq.Descriptor, PkgEquipment },
            { global::ChangeRoleEquipmentAck.Descriptor, PkgEquipment },

            // 魂玉
            { global::GetRoleSoulJadeReq.Descriptor, PkgSoulJade },
            { global::GetRoleSoulJadeAck.Descriptor, PkgSoulJade },
            { global::ChangeRoleSoulJadeReq.Descriptor, PkgSoulJade },
            { global::ChangeRoleSoulJadeAck.Descriptor, PkgSoulJade },
            { global::UpgradeRoleSoulJadeReq.Descriptor, PkgSoulJade },
            { global::UpgradeRoleSoulJadeAck.Descriptor, PkgSoulJade },
            { global::RefineRoleSoulJadeReq.Descriptor, PkgSoulJade },
            { global::RefineRoleSoulJadeAck.Descriptor, PkgSoulJade },

            // 天赋
            { global::GetRoleTalentReq.Descriptor, PkgTalent },
            { global::GetRoleTalentAck.Descriptor, PkgTalent },
            { global::LearnRoleTalentReq.Descriptor, PkgTalent },
            { global::LearnRoleTalentAck.Descriptor, PkgTalent },
            { global::ResetRoleTalentReq.Descriptor, PkgTalent },
            { global::ResetRoleTalentAck.Descriptor, PkgTalent },
        };

        private static readonly Dictionary<ushort, string> IdToMsgType = new();
        private static readonly Dictionary<string, (ushort Id, MessageParser Parser)> MessagesByName = new();

        static MsgIdRegistry()
        {
            foreach (var kv in Messages)
            {
                var msgType = kv.Key.Name;
                var pkg = kv.Value;
                var id = Fnv32a.HashUint16(pkg + "." + msgType);
                if (IdToMsgType.TryGetValue(id, out var existing))
                    throw new InvalidOperationException($"消息 ID 冲突：{existing} / {msgType} ({id})");
                MessagesByName.Add(msgType, (id, kv.Key.Parser));
                IdToMsgType[id] = msgType;
            }
        }

        public static bool TryGetId(string msgType, out ushort id)
        {
            bool found = MessagesByName.TryGetValue(msgType, out var message);
            id = message.Id;
            return found;
        }

        internal static MessageParser ParserFor(string msgType) => MessagesByName[msgType].Parser;

        public static bool TryGetMsgType(ushort id, out string msgType) => IdToMsgType.TryGetValue(id, out msgType);
    }
}
