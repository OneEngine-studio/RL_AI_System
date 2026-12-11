using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Squad blackboard: shares target knowledge between members, assigns roles, decides when to push,
    /// and raises callouts. Enemies under this GameObject join automatically; others can call Join.
    /// Cover nodes are claimed through CoverRegistry, so members never share a node.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("OneEngine/Hybrid AI/Squad Coordinator")]
    public class SquadCoordinator : MonoBehaviour
    {
        [SerializeField] CalloutSet callouts;
        [SerializeField, Min(0.1f)] float roleInterval = 1f;
        [Tooltip("Seconds before the same callout type can repeat in this squad.")]
        [SerializeField, Min(0f)] float calloutCooldown = 4f;
        [Tooltip("Minimum seconds between any two callouts in this squad.")]
        [SerializeField, Min(0f)] float calloutGap = 1.2f;
        [Tooltip("The squad pushes when the target's health drops below this.")]
        [SerializeField, Range(0f, 1f)] float pushBelowTargetHealth = 0.4f;

        /// <summary>Raised for every callout: speaker, type, final subtitle text.</summary>
        public static event Action<AIBrain, CalloutType, string> CalloutRaised;

        readonly List<AIBrain> members = new List<AIBrain>();
        readonly List<RoleCandidate> roleCandidates = new List<RoleCandidate>();
        readonly Dictionary<CalloutType, float> lastByType = new Dictionary<CalloutType, float>();
        SquadRole[] roleBuffer = new SquadRole[8];
        float nextRoleTime, nextShareTime, lastCalloutTime = float.NegativeInfinity;
        bool anyDetected;
        ITargetable currentTarget;

        public IReadOnlyList<AIBrain> Members => members;
        public bool PushActive { get; private set; }

        public void Join(AIBrain brain)
        {
            if (brain == null || members.Contains(brain)) return;
            if (brain.Squad != null && brain.Squad != this) brain.Squad.Leave(brain);
            members.Add(brain);
            brain.Squad = this;
            brain.TacticChanged += OnTacticChanged;
            brain.ReloadStarted += OnReloadStarted;
            nextRoleTime = 0f;
        }

        public void Leave(AIBrain brain)
        {
            if (!members.Remove(brain)) return;
            brain.TacticChanged -= OnTacticChanged;
            brain.ReloadStarted -= OnReloadStarted;
            if (brain.Squad == this) brain.Squad = null;
            brain.Role = SquadRole.None;
            nextRoleTime = 0f;
        }

        internal void OnMemberDied(AIBrain brain)
        {
            Vector3 at = brain.Position;
            Leave(brain);
            AIBrain nearest = null;
            float best = float.MaxValue;
            foreach (var m in members)
            {
                float d = (m.Position - at).sqrMagnitude;
                if (d < best) { best = d; nearest = m; }
            }
            if (nearest != null) Callout(nearest, CalloutType.ManDown);
        }

        void OnDisable()
        {
            for (int i = members.Count - 1; i >= 0; i--) Leave(members[i]);
        }

        void Update()
        {
            float now = Time.time;
            if (now >= nextShareTime)
            {
                nextShareTime = now + 0.25f;
                ShareKnowledge();
            }
            if (now >= nextRoleTime)
            {
                nextRoleTime = now + roleInterval;
                AssignRoles();
                UpdatePush();
            }
        }

        /// <summary>The member with the freshest sighting tells everyone else.</summary>
        void ShareKnowledge()
        {
            AIBrain freshest = null;
            foreach (var m in members)
            {
                var bb = m.Blackboard;
                if (!bb.TargetDetected || !PerceptionSystem.IsAlive(bb.Target)) continue;
                if (freshest == null || bb.LastSeenTime > freshest.Blackboard.LastSeenTime) freshest = m;
            }

            bool detected = freshest != null;
            if (detected && !anyDetected) Callout(freshest, CalloutType.Contact);
            else if (!detected && anyDetected && members.Count > 0) Callout(members[0], CalloutType.TargetLost);
            anyDetected = detected;
            currentTarget = detected ? freshest.Blackboard.Target : null;
            if (!detected) return;

            var src = freshest.Blackboard;
            foreach (var m in members)
            {
                if (m == freshest) continue;
                var bb = m.Blackboard;
                if (bb.TargetDetected && bb.LastSeenTime >= src.LastSeenTime) continue;
                m.Perceiver.ShareKnowledge(src.Target, src.LastKnownPosition, src.LastSeenTime);
            }
        }

        void AssignRoles()
        {
            roleCandidates.Clear();
            foreach (var m in members)
                roleCandidates.Add(new RoleCandidate { Affinity = m.Archetype.RoleAffinity, Health01 = m.Health?.Health01 ?? 1f, Current = m.Role });
            if (roleBuffer.Length < members.Count) roleBuffer = new SquadRole[members.Count * 2];
            SquadRoles.Assign(roleCandidates, roleBuffer);
            for (int i = 0; i < members.Count; i++) members[i].Role = roleBuffer[i];
        }

        void UpdatePush()
        {
            var dmg = currentTarget?.Damageable;
            bool push = members.Count >= 2 && anyDetected && dmg != null && dmg.Health01 < pushBelowTargetHealth;
            if (push && !PushActive && members.Count > 0) Callout(members[0], CalloutType.Pushing);
            PushActive = push;
        }

        void OnTacticChanged(AIBrain brain, TacticType tactic)
        {
            if (tactic == TacticType.Suppress) Callout(brain, CalloutType.Suppressing);
            else if (tactic == TacticType.Retreat) Callout(brain, CalloutType.Retreating);
            else if (tactic == TacticType.Flank) Callout(brain, CalloutType.Flanking, FlankSide(brain));
        }

        /// <summary>Which side of the target, as the target faces, the agent is going round.</summary>
        static string FlankSide(AIBrain brain)
        {
            var bb = brain.Blackboard;
            Vector3 look = bb.Target != null ? bb.Target.LookDirection : Vector3.forward;
            Vector3 toAgent = brain.Position - bb.LastKnownPosition;
            return Vector3.Cross(look, toAgent).y < 0f ? "left" : "right";
        }

        void OnReloadStarted(AIBrain brain)
        {
            if (AIBrain.IsCombat(brain.Blackboard.Tactic)) Callout(brain, CalloutType.Reloading);
        }

        /// <summary>Raise a callout from <paramref name="speaker"/>, subject to the squad's cooldowns. Returns false if suppressed.</summary>
        public bool Callout(AIBrain speaker, CalloutType type, string side = null)
        {
            float now = Time.time;
            if (now - lastCalloutTime < calloutGap) return false;
            if (lastByType.TryGetValue(type, out var last) && now - last < calloutCooldown) return false;
            lastCalloutTime = now;
            lastByType[type] = now;

            CalloutSet.Pick(callouts, type, out var line, out var clip);
            line = line.Replace("{side}", side ?? "");
            if (clip != null) AudioSource.PlayClipAtPoint(clip, speaker.EyePosition);
            speaker.LastCallout = line;
            speaker.LastCalloutTime = now;
            CalloutRaised?.Invoke(speaker, type, line);
            return true;
        }
    }
}
