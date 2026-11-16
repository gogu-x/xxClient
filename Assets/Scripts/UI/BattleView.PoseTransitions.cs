using UnityEngine;

namespace XiuXian.Core
{
    public sealed partial class BattleView
    {
        private sealed class PoseTransition
        {
            public readonly Transform[] Bones;
            public readonly Vector3[] Positions;
            public readonly Quaternion[] Rotations;
            public Vector3 CastPosition;
            public Quaternion CastRotation;
            public float StartedAt, Duration;
            public bool Active;

            public PoseTransition(Transform[] bones)
            {
                Bones = bones;
                Positions = new Vector3[bones.Length];
                Rotations = new Quaternion[bones.Length];
            }
        }

        private void CapturePoseTransition(UnitVisual unit, float duration)
        {
            var blend = unit.PoseBlend;
            if (blend == null) return;
            for (int i = 0; i < blend.Bones.Length; i++)
            {
                blend.Positions[i] = blend.Bones[i].localPosition;
                blend.Rotations[i] = blend.Bones[i].localRotation;
            }
            blend.CastPosition = unit.CastRoot != null ? unit.CastRoot.localPosition : Vector3.zero;
            blend.CastRotation = unit.CastRoot != null ? unit.CastRoot.localRotation : Quaternion.identity;
            blend.StartedAt = PresentationTime;
            blend.Duration = duration;
            blend.Active = true;
        }

        private void ApplyPoseTransition(UnitVisual unit)
        {
            var blend = unit.PoseBlend;
            if (blend == null || !blend.Active) return;
            float t = Mathf.Clamp01((PresentationTime - blend.StartedAt) / Mathf.Max(.001f, blend.Duration));
            if (t >= 1f) { blend.Active = false; return; }
            float weight = t * t * (3f - 2f * t);
            for (int i = 0; i < blend.Bones.Length; i++)
            {
                var bone = blend.Bones[i];
                bone.localPosition = Vector3.Lerp(blend.Positions[i], bone.localPosition, weight);
                bone.localRotation = Quaternion.Slerp(blend.Rotations[i], bone.localRotation, weight);
            }
            unit.CastRoot.localPosition = Vector3.Lerp(blend.CastPosition, unit.CastRoot.localPosition, weight);
            unit.CastRoot.localRotation = Quaternion.Slerp(blend.CastRotation, unit.CastRoot.localRotation, weight);
        }

        private static float SamplePoseTime(float from, float to, float fromTangent, float toTangent, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * from + (t3 - 2f * t2 + t) * fromTangent +
                (-2f * t3 + 3f * t2) * to + (t3 - t2) * toTangent;
        }

    }
}
