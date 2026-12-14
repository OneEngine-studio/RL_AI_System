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

        [Header("Stats (0 = keep the Health / HitscanWeapon component's own value)")]
        [Min(0f)] public float MaxHealth;
        [Min(0f)] public float WeaponDamage;
        [Min(0f)] public float RoundsPerSecond;
        [Min(0f)] public float SpreadDegrees;

        [Header("Combat")]
        [Min(0f)] public float PreferredRange = 12f;
        [Min(0f)] public float MaxEngageRange = 40f;
        [Tooltip("Random aim error at close range; grows with distance.")]
        [Min(0f)] public float AimErrorDegrees = 2f;
        [Tooltip("Only fire when the weapon points within this many degrees of the aim point.")]
        [Min(0f)] public float FireConeDegrees = 6f;
        [Tooltip("Radius around the tactic's move goal inside which the micro layer strafes freely.")]
        [Min(0.5f)] public float LeashRadius = 2f;
        [Tooltip("Show a laser from the weapon while the target is in sight (adds a LaserSight; good for snipers).")]
        public bool LaserSight;

        [Header("Positioning (Environment Query)")]
        public PositionQuery CoverQuery = new PositionQuery();
        public PositionQuery FlankQuery = new PositionQuery
        {
            UseCoverNodes = true, UseOpenRing = true, SearchRadius = 20f, RingRadius = 9f,
            Protection = 0.5f, LineOfSight = 1f, TargetDistance = 0.5f, TravelCost = 0.3f, FlankAngle = 2f, Danger = 1f,
            PreferredTargetDistance = 8f, MinTargetDistance = 4f,
        };
        public PositionQuery RetreatQuery = new PositionQuery
        {
            UseCoverNodes = true, SearchRadius = 20f,
            Protection = 2f, LineOfSight = 0f, TargetDistance = 1f, TravelCost = 0.3f, Danger = 1.5f,
            PreferredTargetDistance = 25f, MinTargetDistance = 8f,
        };
        [Min(0f)] public float FlankCooldownSeconds = 12f;

        [Header("Squad")]
        [Tooltip("How suited this enemy is to each squad role. Sniper needs 0.5 or more.")]
        public RoleAffinity RoleAffinity = new RoleAffinity { Rusher = 0.5f, Suppressor = 0.6f, Flanker = 0.5f, Sniper = 0.2f };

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
            var yes = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            var no = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            // Inputs normalised by MemorySeconds (default 8 s), so 0.3 = 2.4 s.
            var recent = Curve((0f, 1f), (0.6f, 1f), (1f, 0f));
            var justLost = Curve((0f, 0f), (0.04f, 1f), (0.3f, 1f), (0.38f, 0f));   // ~0.3-2.4 s after losing sight
            var lostAWhile = Curve((0f, 0f), (0.3f, 0f), (0.36f, 1f), (0.65f, 1f), (0.72f, 0f)); // ~2.9-5.2 s
            var healthy = Curve((0f, 0f), (0.45f, 0f), (0.6f, 1f), (1f, 1f));
            var hurt = Curve((0f, 1f), (0.3f, 1f), (0.45f, 0f), (1f, 0f));
            var ammoOk = Curve((0f, 0f), (0.25f, 0f), (0.35f, 1f), (1f, 1f));

            TacticDefinition Def(TacticType t, float w, params (ConsiderationInput, AnimationCurve)[] cs)
            {
                var d = new TacticDefinition { Tactic = t, Weight = w };
                foreach (var (input, curve) in cs) d.Considerations.Add(new Consideration(input, curve));
                return d;
            }

            return new List<TacticDefinition>
            {
                Def(TacticType.Patrol, 0.2f), // baseline when nothing else scores
                Def(TacticType.Investigate, 0.6f, (ConsiderationInput.HasInvestigatePoint, yes)),
                Def(TacticType.Engage, 1f, (ConsiderationInput.TargetDetected, yes), (ConsiderationInput.TimeSinceSeen, recent)),
                Def(TacticType.HoldCover, 1.1f, (ConsiderationInput.TargetDetected, yes), (ConsiderationInput.TimeSinceSeen, recent),
                    (ConsiderationInput.CoverAvailable, yes)),
                Def(TacticType.Suppress, 1.4f, (ConsiderationInput.TargetDetected, yes), (ConsiderationInput.TargetVisible, no),
                    (ConsiderationInput.TimeSinceSeen, justLost), (ConsiderationInput.AmmoFraction, ammoOk), (ConsiderationInput.InCover, no)),
                Def(TacticType.Flank, 1.5f, (ConsiderationInput.TargetDetected, yes), (ConsiderationInput.TargetVisible, no),
                    (ConsiderationInput.TimeSinceSeen, lostAWhile), (ConsiderationInput.FlankCooldown, yes), (ConsiderationInput.Health, healthy)),
                Def(TacticType.Retreat, 2f, (ConsiderationInput.TargetDetected, yes), (ConsiderationInput.Health, hurt),
                    (ConsiderationInput.TimeSinceSeen, recent)),

                // Squad roles: extra entries that only score for the member holding the role.
                Def(TacticType.Suppress, 1.6f, (ConsiderationInput.RoleSuppressor, yes), (ConsiderationInput.TargetDetected, yes),
                    (ConsiderationInput.TargetVisible, no), (ConsiderationInput.TimeSinceSeen, recent), (ConsiderationInput.AmmoFraction, ammoOk)),
                Def(TacticType.Flank, 1.6f, (ConsiderationInput.RoleFlanker, yes), (ConsiderationInput.TargetDetected, yes),
                    (ConsiderationInput.TimeSinceSeen, recent), (ConsiderationInput.FlankCooldown, yes), (ConsiderationInput.Health, healthy)),
                Def(TacticType.SquadPush, 1.7f, (ConsiderationInput.RoleRusher, yes), (ConsiderationInput.TargetDetected, yes),
                    (ConsiderationInput.TimeSinceSeen, recent), (ConsiderationInput.Health, healthy)),
                Def(TacticType.HoldCover, 1.6f, (ConsiderationInput.RoleSniper, yes), (ConsiderationInput.TargetDetected, yes),
                    (ConsiderationInput.TimeSinceSeen, recent), (ConsiderationInput.CoverAvailable, yes)),
                Def(TacticType.SquadPush, 1.8f, (ConsiderationInput.SquadPush, yes), (ConsiderationInput.TargetDetected, yes),
                    (ConsiderationInput.TimeSinceSeen, recent), (ConsiderationInput.Health, healthy)),
            };
        }

        static AnimationCurve Curve(params (float t, float v)[] keys)
        {
            var c = new AnimationCurve();
            foreach (var (t, v) in keys) c.AddKey(new Keyframe(t, v, 0f, 0f)); // flat tangents: eased steps, no overshoot
            return c;
        }
    }
}
