using UnityEngine;
using UnityEngine.EventSystems;

namespace XiuXian.Core
{
    // Buttons receive their own press/release events even when the drag belongs to the scroll view.
    public sealed class EncounterMapPointer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        internal EncounterMapScroll Map;
        public void OnPointerDown(PointerEventData pointer) => Map.Press(pointer);
        public void OnPointerUp(PointerEventData pointer) => Map.Release(pointer);
    }
}
