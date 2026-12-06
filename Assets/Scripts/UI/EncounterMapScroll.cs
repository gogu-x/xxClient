using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace XiuXian.Core
{
    public sealed class EncounterMapScroll : ScrollRect
    {
        private readonly Dictionary<int, Vector2> _points = new();
        private bool _hadPinch, _restartPan;
        private float _baseSide, _zoom = 1f;

        public void SetBaseSide(float side)
        {
            _baseSide = side;
            SetZoom(_zoom, Vector2.zero, Vector2.zero);
        }

        private Vector2 LocalPoint(PointerEventData pointer)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, pointer.position,
                pointer.pressEventCamera ?? pointer.enterEventCamera, out var point);
            return point - viewport.rect.center;
        }

        private void SetZoom(float zoom, Vector2 previousFocus, Vector2 focus)
        {
            if (_baseSide <= 0f) return;
            Vector2 size = viewport.rect.size;
            _zoom = Mathf.Clamp(zoom, Mathf.Max(size.x, size.y) / _baseSide, 2f);
            float side = _baseSide * _zoom;
            float ratio = side / Mathf.Max(1f, content.rect.width);
            Vector2 position = focus - (previousFocus - content.anchoredPosition) * ratio;
            content.sizeDelta = Vector2.one * side;
            Vector2 limit = Vector2.Max(Vector2.zero, (content.sizeDelta - size) * .5f);
            content.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -limit.x, limit.x),
                Mathf.Clamp(position.y, -limit.y, limit.y));
            StopMovement();
        }

        internal void Press(PointerEventData pointer)
        {
            if (pointer.button != PointerEventData.InputButton.Left) return;
            _points[pointer.pointerId] = LocalPoint(pointer);
            if (_points.Count < 2) return;
            _hadPinch = true;
            base.OnEndDrag(pointer);
            StopMovement();
        }

        internal void Release(PointerEventData pointer)
        {
            if (!_points.ContainsKey(pointer.pointerId)) return;
            if (_hadPinch) pointer.eligibleForClick = false;
            // uGUI also sends PointerUp to a pressed marker when its parent takes over a drag.
            // EndDrag releases that finger when it actually lifts.
            if (!pointer.dragging) ForgetPointer(pointer.pointerId);
        }

        private void ForgetPointer(int id)
        {
            if (!_points.Remove(id)) return;
            _restartPan = _hadPinch && _points.Count == 1;
            if (_points.Count == 0) _hadPinch = false;
        }

        public override void OnBeginDrag(PointerEventData pointer)
        {
            if (_points.Count == 1) base.OnBeginDrag(pointer);
        }

        public override void OnDrag(PointerEventData pointer)
        {
            if (!_points.TryGetValue(pointer.pointerId, out var previous)) return;
            Vector2 next = LocalPoint(pointer);
            _points[pointer.pointerId] = next;
            if (_points.Count == 2)
            {
                foreach (var other in _points)
                {
                    if (other.Key == pointer.pointerId) continue;
                    float oldDistance = Vector2.Distance(previous, other.Value);
                    if (oldDistance > .01f)
                        SetZoom(_zoom * Vector2.Distance(next, other.Value) / oldDistance,
                            (previous + other.Value) * .5f, (next + other.Value) * .5f);
                    break;
                }
            }
            else if (_points.Count == 1)
            {
                if (_restartPan) { base.OnBeginDrag(pointer); _restartPan = false; }
                base.OnDrag(pointer);
            }
        }

        public override void OnEndDrag(PointerEventData pointer)
        {
            base.OnEndDrag(pointer);
            ForgetPointer(pointer.pointerId);
        }

        public override void OnScroll(PointerEventData pointer)
        {
            var focus = LocalPoint(pointer);
            SetZoom(_zoom * Mathf.Pow(1.2f, pointer.scrollDelta.y), focus, focus);
            _restartPan = _points.Count == 1;
        }

        private void ClearPointers()
        {
            _points.Clear();
            _hadPinch = _restartPan = false;
        }

        private void OnApplicationFocus(bool focused) { if (!focused) ClearPointers(); }

        protected override void OnDisable()
        {
            ClearPointers();
            base.OnDisable();
        }
    }
}
