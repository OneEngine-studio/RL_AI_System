using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>None = no squad role: the agent fights with its generic tactics.</summary>
    public enum SquadRole { None, Rusher, Suppressor, Flanker, Sniper }

    /// <summary>How suited an archetype is to each squad role, 0..1. 0 = never.</summary>
    [Serializable]
    public struct RoleAffinity
    {
        [Range(0f, 1f)] public float Rusher;
        [Range(0f, 1f)] public float Suppressor;
        [Range(0f, 1f)] public float Flanker;
        [Range(0f, 1f)] public float Sniper;

        public float Get(SquadRole role)
        {
            switch (role)
            {
                case SquadRole.Rusher: return Rusher;
                case SquadRole.Suppressor: return Suppressor;
                case SquadRole.Flanker: return Flanker;
                case SquadRole.Sniper: return Sniper;
                default: return 0f;
            }
        }
    }

    public struct RoleCandidate
    {
        public RoleAffinity Affinity;
        public float Health01;
        /// <summary>Role held since the last assignment; keeping it is favoured so roles don't flip on small changes.</summary>
        public SquadRole Current;
    }

    public static class SquadRoles
    {
        public const float SniperMinAffinity = 0.5f;
        public const float KeepRoleBonus = 0.25f;

        /// <summary>
        /// Greedy role assignment. Slots in priority order: 1 Suppressor (3+ members), 1 Flanker (2 at 6+),
        /// at most 1 Sniper (affinity &gt;= 0.5), 1 Rusher (4+); everyone else None. Aggressive roles favour healthy members.
        /// </summary>
        public static void Assign(IReadOnlyList<RoleCandidate> candidates, SquadRole[] result)
        {
            int n = candidates.Count;
            for (int i = 0; i < n; i++) result[i] = SquadRole.None;
            if (n < 2) return;

            Fill(SquadRole.Suppressor, n >= 3 ? 1 : 0, 0f);
            Fill(SquadRole.Flanker, n >= 6 ? 2 : 1, 0f);
            Fill(SquadRole.Sniper, 1, SniperMinAffinity - 1e-4f);
            Fill(SquadRole.Rusher, n >= 4 ? 1 : 0, 0f);

            void Fill(SquadRole role, int count, float minScore)
            {
                bool aggressive = role == SquadRole.Rusher || role == SquadRole.Flanker;
                for (int k = 0; k < count; k++)
                {
                    int best = -1;
                    float bestScore = minScore;
                    for (int i = 0; i < n; i++)
                    {
                        if (result[i] != SquadRole.None) continue;
                        float affinity = candidates[i].Affinity.Get(role);
                        if (affinity <= 0f) continue;
                        float s = affinity * (aggressive ? candidates[i].Health01 : 1f) + (candidates[i].Current == role ? KeepRoleBonus : 0f);
                        if (s > bestScore) { bestScore = s; best = i; }
                    }
                    if (best < 0) return;
                    result[best] = role;
                }
            }
        }
    }
}
