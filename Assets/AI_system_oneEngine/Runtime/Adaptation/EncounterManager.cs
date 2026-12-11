using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Watches the player between fights and adapts the enemies. An encounter starts when any enemy fights the player and
    /// ends after <see cref="endDelay"/> seconds with none fighting; only then are the rules re-evaluated, so behaviour
    /// never shifts mid-fight. Put one in the scene and point it at the player.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("OneEngine/Hybrid AI/Encounter Manager")]
    public class EncounterManager : MonoBehaviour
    {
        [Tooltip("The player: any component implementing ITargetable (e.g. the Starter Assets adapter).")]
        [SerializeField] Component player;
        [SerializeField] List<AdaptationRule> rules = new List<AdaptationRule>();
        [SerializeField] PlayerTacticsTracker tracker = new PlayerTacticsTracker();
        [Tooltip("Player speed (m/s) that counts as sprinting.")]
        [SerializeField, Min(0f)] float sprintSpeed = 5f;
        [SerializeField, Min(0f)] float endDelay = 4f;

        static float[] multipliers;
        ITargetable target;
        bool inEncounter;
        float lastCombatTime;

        /// <summary>Score multiplier per TacticType from the active rules, or null when no manager is running.</summary>
        public static float[] Multipliers => multipliers;
        public PlayerTacticsTracker Tracker => tracker;
        public bool InEncounter => inEncounter;
        public event System.Action<EncounterManager> EncounterEnded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => multipliers = null;

        void OnEnable()
        {
            target = player as ITargetable;
            if (player != null && target == null) target = player.GetComponentInParent<ITargetable>();
            if (target == null) Debug.LogWarning($"{name}: EncounterManager needs a player that implements ITargetable.", this);
            multipliers = new float[AdaptationRule.TacticCount];
            AdaptationRule.Combine(rules, tracker, multipliers);
        }

        void OnDisable() => multipliers = null;

        public void SetPlayer(ITargetable playerTarget) => target = playerTarget;

        void Update()
        {
            if (target == null) return;
            float nearest = NearestFightingEnemy();
            if (nearest >= 0f)
            {
                inEncounter = true;
                lastCombatTime = Time.time;
            }
            if (!inEncounter) return;

            tracker.Sample(Time.deltaTime, target.Velocity.magnitude > sprintSpeed, target.IsCrouched, nearest);
            if (Time.time - lastCombatTime >= endDelay) EndEncounter();
        }

        /// <summary>Closes the current encounter now: folds it into the tracker and re-evaluates the rules.</summary>
        public void EndEncounter()
        {
            inEncounter = false;
            if (!tracker.CommitEncounter()) return;
            AdaptationRule.Combine(rules, tracker, multipliers);
            EncounterEnded?.Invoke(this);
        }

        float NearestFightingEnemy()
        {
            float best = -1f;
            foreach (var b in AIManager.Brains)
            {
                var bb = b.Blackboard;
                if (!AIBrain.IsCombat(bb.Tactic) || !ReferenceEquals(bb.Target, target)) continue;
                float d = Vector3.Distance(b.Position, target.AimPoint);
                if (best < 0f || d < best) best = d;
            }
            return best;
        }
    }
}
