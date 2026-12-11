using System;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>Anything that takes damage: players, enemies, destructibles.</summary>
    public interface IDamageable
    {
        float Health01 { get; }
        bool IsDead { get; }
        void ApplyDamage(in DamageInfo info);
        event Action<DamageInfo> Damaged;
    }

    /// <summary>Locomotion and aiming for an AI body. Implemented by NavMeshAIController or a character-controller adapter.</summary>
    public interface IAIController
    {
        Vector3 Velocity { get; }
        /// <summary>Path to a world position (long range, NavMesh).</summary>
        void MoveTo(Vector3 worldPos, float speed);
        /// <summary>Direct local-space steering (short range, micro layer). x = right, y = forward.</summary>
        void SetLocalMove(Vector2 local, float speed);
        void AimAt(Vector3 point, float maxDegreesPerSecond);
        void SetCrouch(bool crouch);
        void Stop();
    }

    public interface IWeaponHandler
    {
        int Ammo { get; }
        int MagSize { get; }
        bool IsReloading { get; }
        /// <summary>Metres per second; 0 or less means hitscan.</summary>
        float ProjectileSpeed { get; }
        bool TryFire(FireMode mode);
        void Reload();
        event Action<ShotInfo> Fired;
    }

    /// <summary>Raises sound stimuli (footsteps, reloads, gunshots) that AI hearing can pick up.</summary>
    public interface ISoundEmitter
    {
        event Action<Stimulus> Emitted;
    }

    /// <summary>Something AI can see, track and aim at (usually the player).</summary>
    public interface ITargetable
    {
        /// <summary>Centre-mass point used for line of sight and aiming.</summary>
        Vector3 AimPoint { get; }
        Vector3 Velocity { get; }
        Vector3 LookDirection { get; }
        bool IsCrouched { get; }
        IDamageable Damageable { get; }
    }
}
