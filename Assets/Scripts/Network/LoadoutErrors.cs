using System;
using UnityEngine;

namespace XiuXian.Network
{
    /// <summary>Localizes the shared protocol enum. Server responses never supply UI error text.</summary>
    public static class LoadoutErrors
    {
        public static string UnknownCodeMessage => XiuXian.Config.GameConfig.ErrorMessageCfg.Get(int.MinValue).Message;

        public static bool IsKnown(int code) => code != int.MinValue && XiuXian.Config.GameConfig.ErrorMessageCfg.Find(code) != null;

        public static string ToUserMessage(int code) => XiuXian.Config.GameConfig.ErrorMessageCfg.Find(code)?.Message ?? UnknownCodeMessage;
    }
}
