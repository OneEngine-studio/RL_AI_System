using System;
using UnityEngine;

namespace OneEngine.HybridAI
{
    [Serializable]
    public class PerceptionSettings
    {
        [Header("Vision")]
        [Min(0f)] public float SightRange = 30f;
        [Range(1f, 90f)] public float CentralHalfAngle = 30f;
        [Range(1f, 180f)] public float PeripheralHalfAngle = 70f;
        [Tooltip("Detection meter gain per second for a target in the central cone at point-blank range.")]
        [Min(0f)] public float CentralRate = 2.5f;
        [Tooltip("Detection meter gain per second for a target in the peripheral cone at point-blank range.")]
        [Min(0f)] public float PeripheralRate = 0.6f;
        [Tooltip("Gain multiplier over normalised distance (0 = point blank, 1 = sight range).")]
        public AnimationCurve DistanceFalloff = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f));
        [Min(0f)] public float CrouchMultiplier = 0.5f;
        [Min(0f)] public float MovingMultiplier = 1.5f;
        [Tooltip("Meter loss per second while an undetected target is out of sight.")]
        [Min(0f)] public float DecayRate = 0.25f;
        [Tooltip("Meter level at which the agent goes to investigate what it glimpsed or heard.")]
        [Range(0f, 1f)] public float SuspicionThreshold = 0.5f;
        public float EyeHeight = 1.6f;
        public LayerMask SightBlockers = Physics.DefaultRaycastLayers;

        [Header("Hearing")]
        [Tooltip("Scales every stimulus radius for this agent.")]
        [Min(0f)] public float HearingMultiplier = 1f;
    }

    public static class DetectionMath
    {
        /// <summary>Detection meter gain per second for a target at the given view angle and distance, or 0 if unseen.</summary>
        public static float GainRate(PerceptionSettings s, float angleDegrees, float distance, bool crouched, bool moving)
        {
            if (distance > s.SightRange || angleDegrees > s.PeripheralHalfAngle) return 0f;
            float zone = angleDegrees <= s.CentralHalfAngle ? s.CentralRate : s.PeripheralRate;
            float falloff = s.DistanceFalloff.Evaluate(s.SightRange > 0f ? distance / s.SightRange : 0f);
            return Mathf.Max(0f, zone * falloff * (crouched ? s.CrouchMultiplier : 1f) * (moving ? s.MovingMultiplier : 1f));
        }
    }
}
