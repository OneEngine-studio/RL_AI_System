using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Per-agent memory. Perception writes what the agent knows, tactics (macro layer) write intent,
    /// and the micro policy reads both.
    /// </summary>
    public sealed class Blackboard
    {
        // What the agent knows about its target.
        public ITargetable Target;
        /// <summary>True only while a detected target is in line of sight.</summary>
        public bool TargetVisible;
        /// <summary>Detection meter reached 1 and the target has not been forgotten yet.</summary>
        public bool TargetDetected;
        /// <summary>Detection meter, 0..1.</summary>
        public float Awareness;
        public Vector3 LastKnownPosition;
        public Vector3 LastKnownVelocity;
        public float LastSeenTime = float.NegativeInfinity;
        public bool HasInvestigatePoint;
        public Vector3 InvestigatePoint;

        // Intent written by the active tactic.
        public TacticType Tactic;
        public Vector3 MoveGoal;
        /// <summary>Inside this radius around MoveGoal the micro layer owns movement; outside it NavMesh pathing does.</summary>
        public float LeashRadius;
        public bool FireAllowed;
        /// <summary>Fire at the last known position even without line of sight.</summary>
        public bool SuppressFire;
        /// <summary>Stay on MoveGoal exactly (cover, peeking, flank run): the micro layer does not strafe.</summary>
        public bool HoldPosition;
        public bool WantsCrouch;
        public bool InCover;
        /// <summary>Index into CoverRegistry.Nodes of the claimed node, or -1.</summary>
        public int CoverIndex = -1;
        public float LastFlankTime = float.NegativeInfinity;

        /// <summary>Incoming-fire pressure, 0..1. Raised by near misses and hits, decays over time.</summary>
        public float Suppression;

        // Damage.
        public float LastDamagedTime = float.NegativeInfinity;
        /// <summary>World direction from this agent towards whoever last hit it.</summary>
        public Vector3 LastHitDirection;

        public float TimeSinceSeen(float now) => now - LastSeenTime;

        /// <summary>Back to a freshly spawned agent's state.</summary>
        public void Clear()
        {
            Target = null;
            TargetVisible = TargetDetected = HasInvestigatePoint = false;
            Awareness = 0f;
            LastKnownPosition = LastKnownVelocity = InvestigatePoint = MoveGoal = LastHitDirection = Vector3.zero;
            LastSeenTime = LastFlankTime = LastDamagedTime = float.NegativeInfinity;
            Tactic = TacticType.Patrol;
            LeashRadius = 0f;
            FireAllowed = SuppressFire = HoldPosition = WantsCrouch = InCover = false;
            CoverIndex = -1;
            Suppression = 0f;
        }
    }
}
