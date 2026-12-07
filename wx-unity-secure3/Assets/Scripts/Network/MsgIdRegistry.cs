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
    /// 前后端必须对同一个消息类型算出相同的 ID。「消息 -> 完整 Go 包路径」的映射
    /// 由 tools/gen-proto-csharp.py 按 protocol/cspb 的 go_package 自动生成，
    /// 重新生成协议后无需手动维护。
    /// </summary>
    public static partial class MsgIdRegistry
    {
        // 消息到 Go 包路径的映射由 tools/gen-proto-csharp.py 生成到 Proto/Generated/MsgIdRegistry.Generated.cs。
        private static readonly Dictionary<MessageDescriptor, string> Messages = GeneratedMessages();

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
