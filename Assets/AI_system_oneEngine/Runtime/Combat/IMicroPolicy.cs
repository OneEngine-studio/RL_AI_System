using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>The micro combat layer: an RL policy or the scripted fallback. Called at the archetype's decision rate while engaging.</summary>
    public interface IMicroPolicy
    {
        MicroCommand Decide(in MicroContext ctx);
    }

    public readonly struct MicroContext
    {
        public readonly Blackboard Blackboard;
        public readonly Vector3 Position;
        public readonly Vector3 Forward;
        public readonly float Health01;
        public readonly IWeaponHandler Weapon;
        public readonly EnemyArchetype Archetype;
        public readonly float Time;

        public MicroContext(Blackboard blackboard, Vector3 position, Vector3 forward, float health01,
                            IWeaponHandler weapon, EnemyArchetype archetype, float time)
        {
            Blackboard = blackboard;
            Position = position;
            Forward = forward;
            Health01 = health01;
            Weapon = weapon;
            Archetype = archetype;
            Time = time;
        }
    }
}
