using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    // Append only: values are serialized in archetype assets.
    public enum TacticType { Patrol = 0, Investigate = 1, Engage = 2, HoldCover = 3, Suppress = 4, Flank = 5, Retreat = 6, SquadPush = 7 }

    public enum ConsiderationInput
    {
        Constant,
        Awareness,
        TargetDetected,
        TargetVisible,
        /// <summary>Time since the target was last seen, divided by the archetype's memory time.</summary>
        TimeSinceSeen,
        HasInvestigatePoint,
        Health,
        AmmoFraction,
        /// <summary>Distance to the target's last known position, divided by sight range.</summary>
        TargetDistance,
        /// <summary>1 if the scene has cover within the archetype's cover search radius.</summary>
        CoverAvailable,
        /// <summary>Time since the last flank, divided by the archetype's flank cooldown.</summary>
        FlankCooldown,
        /// <summary>Incoming-fire pressure, 0..1.</summary>
        Suppression,
        InCover,
        /// <summary>1 if the squad assigned this role (see SquadCoordinator).</summary>
        RoleRusher,
        RoleSuppressor,
        RoleFlanker,
        RoleSniper,
        /// <summary>1 while the squad is pushing a weakened target.</summary>
        SquadPush,
    }

    /// <summary>Supplies consideration inputs, each normalised to 0..1.</summary>
    public interface IUtilityContext
    {
        float ReadInput(ConsiderationInput input);
    }

    [Serializable]
    public class Consideration
    {
        public ConsiderationInput Input;
        [Tooltip("Maps the normalised input (0..1) to a score (0..1).")]
        public AnimationCurve Curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        public Consideration() { }
        public Consideration(ConsiderationInput input, AnimationCurve curve) { Input = input; Curve = curve; }
    }

    [Serializable]
    public class TacticDefinition
    {
        public TacticType Tactic;
        [Min(0f)] public float Weight = 1f;
        [Tooltip("Scores are multiplied together; any zero vetoes the tactic. No considerations = Weight.")]
        public List<Consideration> Considerations = new List<Consideration>();
    }

    public static class UtilityScoring
    {
        /// <summary>Product of consideration scores with Dave Mark's compensation factor, times the weight.</summary>
        public static float Score(TacticDefinition def, IUtilityContext ctx)
        {
            int n = def.Considerations.Count;
            if (n == 0) return def.Weight;
            float score = 1f, modification = 1f - 1f / n;
            for (int i = 0; i < n; i++)
            {
                var c = def.Considerations[i];
                float v = Mathf.Clamp01(c.Curve.Evaluate(Mathf.Clamp01(ctx.ReadInput(c.Input))));
                v += (1f - v) * modification * v; // compensation: stops tactics with many considerations sinking
                score *= v;
                if (score <= 0f) return 0f;
            }
            return score * def.Weight;
        }

        /// <summary>
        /// Index of the best-scoring tactic. The current one is multiplied by <paramref name="inertia"/> so near-ties
        /// do not flip-flop. <paramref name="multipliers"/> (indexed by TacticType, e.g. EncounterManager.Multipliers) scale
        /// each score. Scores before inertia are written to <paramref name="scoresOut"/> when given.
        /// </summary>
        public static int Pick(List<TacticDefinition> defs, IUtilityContext ctx, int currentIndex, float inertia, float[] scoresOut = null,
            float[] multipliers = null)
        {
            int best = -1;
            float bestScore = 0f;
            for (int i = 0; i < defs.Count; i++)
            {
                float s = Score(defs[i], ctx);
                if (multipliers != null) s *= multipliers[(int)defs[i].Tactic];
                if (scoresOut != null && i < scoresOut.Length) scoresOut[i] = s;
                if (i == currentIndex) s *= inertia;
                if (s > bestScore) { bestScore = s; best = i; }
            }
            return best < 0 ? currentIndex : best;
        }
    }
}
