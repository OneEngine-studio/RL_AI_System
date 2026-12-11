using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    [Serializable]
    public struct TacticMultiplier
    {
        public TacticType Tactic;
        [Min(0f)] public float Multiplier;
    }

    /// <summary>"If the player does X, enemies favour Y": scales tactic scores while a player stat is past a threshold.</summary>
    [CreateAssetMenu(fileName = "AdaptationRule", menuName = "OneEngine/Hybrid AI/Adaptation Rule")]
    public class AdaptationRule : ScriptableObject
    {
        public PlayerStat Stat = PlayerStat.SprintFraction;
        [Tooltip("On: the rule applies when the stat is above the threshold. Off: below.")]
        public bool Above = true;
        [Range(0f, 1f)] public float Threshold = 0.4f;
        public List<TacticMultiplier> Multipliers = new List<TacticMultiplier>();

        public bool Matches(PlayerTacticsTracker tracker) =>
            tracker.Encounters > 0 && (Above ? tracker.Get(Stat) > Threshold : tracker.Get(Stat) < Threshold);

        public static readonly int TacticCount = Enum.GetValues(typeof(TacticType)).Length;

        /// <summary>Writes the product of every matching rule's multipliers into <paramref name="into"/>, indexed by TacticType.</summary>
        public static void Combine(IReadOnlyList<AdaptationRule> rules, PlayerTacticsTracker tracker, float[] into)
        {
            for (int i = 0; i < into.Length; i++) into[i] = 1f;
            if (rules == null) return;
            foreach (var rule in rules)
            {
                if (rule == null || !rule.Matches(tracker)) continue;
                foreach (var m in rule.Multipliers) into[(int)m.Tactic] *= m.Multiplier;
            }
        }
    }
}
