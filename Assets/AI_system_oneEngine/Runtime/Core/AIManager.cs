using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Single update loop for every AIBrain: staggered 10 Hz batched perception, then each brain's utility,
    /// behaviour tree and micro layer. Created on demand; nothing to place in the scene.
    /// </summary>
    public static class AIManager
    {
        public const float PerceptionInterval = 0.1f;

        /// <summary>Every brain uses its scripted micro policy instead of an RL one (low-end setting / debugging).</summary>
        public static bool ForceScripted;

        static readonly List<AIBrain> brains = new List<AIBrain>();
        static readonly List<AIBrain> due = new List<AIBrain>();
        static AIManagerRunner runner;

        public static IReadOnlyList<AIBrain> Brains => brains;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { brains.Clear(); due.Clear(); runner = null; }

        public static void Register(AIBrain brain)
        {
            if (brains.Contains(brain)) return;
            brains.Add(brain);
            // Spread perception ticks so agents do not all raycast on the same frame.
            brain.NextPerceptionTime = Time.time + Random.value * PerceptionInterval;
            if (runner == null)
            {
                var go = new GameObject("[HybridAI Manager]") { hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave };
                Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<AIManagerRunner>();
            }
        }

        public static void Unregister(AIBrain brain) => brains.Remove(brain);

        internal static void Tick()
        {
            float now = Time.time, dt = Time.deltaTime;
            due.Clear();
            foreach (var b in brains)
            {
                if (now < b.NextPerceptionTime) continue;
                b.NextPerceptionTime = now + PerceptionInterval;
                due.Add(b);
            }
            if (due.Count > 0) PerceptionSystem.Run(due, now);

            for (int i = brains.Count - 1; i >= 0; i--) // backwards: a brain may unregister itself on death
                if (i < brains.Count) brains[i].ManagerTick(now, dt);
        }
    }
}
