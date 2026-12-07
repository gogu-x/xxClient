using System;
using UnityEngine;

namespace XiuXian.Network
{
    /// <summary>Localizes the shared protocol enum. Server responses never supply UI error text.</summary>
    public static class LoadoutErrors
    {
        public static string UnknownCodeMessage => XiuXian.Config.GameConfig.ErrorMessageCfg.Get(int.MinValue).Message;

        public static bool IsKnown(int code) => code != int.MinValue && XiuXian.Config.GameConfig.ErrorMessageCfg.Find(code) != null;

        /// <summary>判断协议错误码是否有对应的提示文案。</summary>
        public static bool IsKnown(ErrCode code) => IsKnown((int)code);

        public static string ToUserMessage(int code) => XiuXian.Config.GameConfig.ErrorMessageCfg.Find(code)?.Message ?? UnknownCodeMessage;

        /// <summary>返回协议错误码对应的提示文案，未配置时返回通用提示。</summary>
        public static string ToUserMessage(ErrCode code) => ToUserMessage((int)code);
    }
}
