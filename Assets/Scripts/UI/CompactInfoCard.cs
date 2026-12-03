using UnityEngine;
using UnityEngine.UI;

namespace XiuXian.Core
{
    /// <summary>A borderless paper surface shared by live information panels.</summary>
    public static class CompactInfoCard
    {
        public static Image Create(Transform parent, string name, float x, float y, float width, float height)
        {
            return QuietInkUI.Panel(parent, name, x, y, width, height);
        }
    }
}
