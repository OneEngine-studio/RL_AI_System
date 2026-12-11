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

        // Damage.
        public float LastDamagedTime = float.NegativeInfinity;
        /// <summary>World direction from this agent towards whoever last hit it.</summary>
        public Vector3 LastHitDirection;

        public float TimeSinceSeen(float now) => now - LastSeenTime;
    }
}
