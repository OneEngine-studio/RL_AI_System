using System;
using UnityEngine;

namespace OneEngine.HybridAI
{
    public enum PlayerStat
    {
        /// <summary>Share of combat time the player moved faster than the sprint threshold.</summary>
        SprintFraction,
        /// <summary>Share of combat time the player was crouched (a stand-in for cover use).</summary>
        CrouchFraction,
        /// <summary>Average distance to the nearest fighting enemy, divided by 40 m.</summary>
        EngagementDistance,
    }

    /// <summary>
    /// How the player fights, averaged per encounter and blended across encounters (exponential moving average).
    /// Samples only build the current encounter; the blended stats change in <see cref="CommitEncounter"/>, never mid-fight.
    /// </summary>
    [Serializable]
    public class PlayerTacticsTracker
    {
        public const float DistanceScale = 40f;

        [Tooltip("Weight of the newest encounter in the blend. Higher adapts faster.")]
        [Range(0.05f, 1f)] public float Smoothing = 0.35f;

        [SerializeField] float sprintFraction, crouchFraction, engagementDistance;
        [SerializeField] int encounters;

        float time, sprintTime, crouchTime, distanceSum;
        int distanceSamples;

        public int Encounters => encounters;

        public float Get(PlayerStat stat) => stat switch
        {
            PlayerStat.SprintFraction => sprintFraction,
            PlayerStat.CrouchFraction => crouchFraction,
            _ => engagementDistance,
        };

        /// <summary>One frame of an encounter. Pass a negative distance when no enemy is fighting the player.</summary>
        public void Sample(float dt, bool sprinting, bool crouched, float distanceToNearestEnemy)
        {
            if (dt <= 0f) return;
            time += dt;
            if (sprinting) sprintTime += dt;
            if (crouched) crouchTime += dt;
            if (distanceToNearestEnemy >= 0f) { distanceSum += Mathf.Clamp01(distanceToNearestEnemy / DistanceScale); distanceSamples++; }
        }

        /// <summary>Folds the finished encounter into the blended stats. Returns false (and changes nothing) if it was empty.</summary>
        public bool CommitEncounter()
        {
            if (time <= 0f) return false;
            float sprint = sprintTime / time, crouch = crouchTime / time;
            float dist = distanceSamples > 0 ? distanceSum / distanceSamples : engagementDistance;
            float a = encounters == 0 ? 1f : Smoothing; // the first encounter sets the baseline
            sprintFraction = Mathf.Lerp(sprintFraction, sprint, a);
            crouchFraction = Mathf.Lerp(crouchFraction, crouch, a);
            engagementDistance = Mathf.Lerp(engagementDistance, dist, a);
            encounters++;
            time = sprintTime = crouchTime = distanceSum = 0f;
            distanceSamples = 0;
            return true;
        }
    }
}
