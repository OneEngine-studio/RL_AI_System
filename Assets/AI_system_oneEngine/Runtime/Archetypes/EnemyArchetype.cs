using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>Everything that makes one kind of enemy behave differently: senses, movement, combat skill and tactic scoring.</summary>
    [CreateAssetMenu(fileName = "EnemyArchetype", menuName = "OneEngine/Hybrid AI/Enemy Archetype")]
    public class EnemyArchetype : ScriptableObject
    {
        [Header("Movement")]
        [Min(0f)] public float WalkSpeed = 1.8f;
        [Min(0f)] public float RunSpeed = 4.5f;
        [Min(0f)] public float StrafeSpeed = 2.5f;
        [Tooltip("Degrees per second the body and aim can turn.")]
        [Min(1f)] public float TurnRate = 360f;
        [Min(0f)] public float PatrolPause = 2f;

        [Header("Combat")]
        [Min(0f)] public float PreferredRange = 12f;
        [Min(0f)] public float MaxEngageRange = 40f;
        [Tooltip("Random aim error at close range; grows with distance.")]
        [Min(0f)] public float AimErrorDegrees = 2f;
        [Tooltip("Only fire when the weapon points within this many degrees of the aim point.")]
        [Min(0f)] public float FireConeDegrees = 6f;
        [Tooltip("Radius around the tactic's move goal inside which the micro layer strafes freely.")]
        [Min(0.5f)] public float LeashRadius = 2f;

        [Header("Awareness")]
        public PerceptionSettings Perception = new PerceptionSettings();
        [Tooltip("Seconds without sight before a detected target is forgotten.")]
        [Min(0f)] public float MemorySeconds = 8f;

        [Header("Decision making")]
        [Min(0.02f)] public float UtilityInterval = 0.25f;
        [Min(0.02f)] public float DecisionInterval = 0.1f;
        [Tooltip("Score multiplier for the current tactic, to avoid flip-flopping.")]
        [Min(1f)] public float TacticInertia = 1.1f;
        [Min(0f)] public float MinCommitTime = 0.75f;
        public List<TacticDefinition> Tactics = DefaultTactics();

        public static List<TacticDefinition> DefaultTactics()
        {
            var yesNo = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            // Full score until 60% of memory time has passed, then fades to 0.
            var recent = new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(0.6f, 1f, 0f, 0f), new Keyframe(1f, 0f, 0f, 0f));
            return new List<TacticDefinition>
            {
                new TacticDefinition { Tactic = TacticType.Patrol, Weight = 0.2f }, // baseline when nothing else scores
                new TacticDefinition
                {
                    Tactic = TacticType.Investigate, Weight = 0.6f,
                    Considerations = { new Consideration(ConsiderationInput.HasInvestigatePoint, yesNo) },
                },
                new TacticDefinition
                {
                    Tactic = TacticType.Engage, Weight = 1f,
                    Considerations =
                    {
                        new Consideration(ConsiderationInput.TargetDetected, yesNo),
                        new Consideration(ConsiderationInput.TimeSinceSeen, recent),
                    },
                },
            };
        }
    }
}
