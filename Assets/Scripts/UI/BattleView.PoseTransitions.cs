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
            // 交接下一段攻击时只捕获基础动作，正在衰减的受击层随后再叠加。
            ClearAppliedHitPose(unit);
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

        private static void ClearAppliedHitPose(UnitVisual unit)
        {
            if (!unit.RecoilBonesPosed) return;
            unit.RecoilBonesPosed = false;
            if (unit.Chest != null) unit.Chest.localRotation = unit.ChestBeforeRecoil;
            if (unit.HeadTop != null && unit.HeadTop.parent != null)
                unit.HeadTop.parent.localRotation = unit.HeadBeforeRecoil;
        }

        private static void ApplyHitPose(UnitVisual unit)
        {
            if (unit.DeathStarted || unit.Chest == null || !unit.AttackGraph.IsValid() ||
                !unit.Sphere.gameObject.activeInHierarchy ||
                (unit.RecoilTorsoAngles.sqrMagnitude < .0001f && unit.RecoilHeadAngles.sqrMagnitude < .0001f)) return;
            var head = unit.HeadTop != null ? unit.HeadTop.parent : null;
            unit.ChestBeforeRecoil = unit.Chest.localRotation;
            if (head != null) unit.HeadBeforeRecoil = head.localRotation;
            unit.RecoilBonesPosed = true;
            // 来力按战场的左右、纵深定义；两副模型的朝向和骨骼局部轴都不同。
            var frame = unit.ReactionRoot.parent.rotation;
            var inverse = Quaternion.Inverse(frame);
            unit.Chest.rotation = frame * Quaternion.Euler(unit.RecoilTorsoAngles) * inverse * unit.Chest.rotation;
            if (head != null)
                head.rotation = frame * Quaternion.Euler(unit.RecoilHeadAngles) * inverse * head.rotation;
        }

        private static float SamplePoseTime(float from, float to, float fromTangent, float toTangent, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * from + (t3 - 2f * t2 + t) * fromTangent +
                (-2f * t3 + 3f * t2) * to + (t3 - t2) * toTangent;
        }

    }
}
