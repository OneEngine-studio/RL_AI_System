using UnityEngine;

namespace OneEngine.HybridAI
{
    public enum FireMode { None, Tap, Burst }
    public enum PeekSide { None, Left, Right }
    public enum StimulusType { Footstep, Gunshot, Reload, Impact, Callout }

    public struct DamageInfo
    {
        public float Amount;
        public Vector3 Point;
        public Vector3 Direction;
        public GameObject Instigator;
        public bool IsHeadshot;
    }

    public struct ShotInfo
    {
        public Vector3 Origin;
        public Vector3 Direction;
        /// <summary>Impact point, or the end of the weapon's range on a miss.</summary>
        public Vector3 End;
        public bool Hit;
        public GameObject HitObject;
    }

    /// <summary>A sound event perceivers can hear. Radius is the audible range in metres before occlusion.</summary>
    public struct Stimulus
    {
        public StimulusType Type;
        public Vector3 Position;
        public float Radius;
        public GameObject Source;
    }

    /// <summary>Output of the micro combat layer (RL policy or scripted fallback) for one decision.</summary>
    public struct MicroCommand
    {
        /// <summary>Strafe input in agent-local space (x = right, y = forward), each -1..1. Applied only inside the macro leash.</summary>
        public Vector2 LocalMove;
        /// <summary>Seconds of target velocity to lead by, on top of projectile travel time.</summary>
        public float LeadTime;
        /// <summary>Yaw/pitch aim offset in degrees from the predicted lead point.</summary>
        public Vector2 AimOffset;
        public FireMode Fire;
        public bool Crouch;
        public PeekSide Peek;
        public bool Reload;
    }
}
