using UnityEngine;

namespace OneEngine.HybridAI
{
    public static class AimSolver
    {
        /// <summary>
        /// Time for a projectile at <paramref name="speed"/> to meet a target at <paramref name="relativePosition"/>
        /// moving at <paramref name="targetVelocity"/>. 0 for hitscan (speed &lt;= 0).
        /// </summary>
        public static float InterceptTime(Vector3 relativePosition, Vector3 targetVelocity, float speed)
        {
            if (speed <= 0f) return 0f;
            float fallback = relativePosition.magnitude / speed; // target outruns the projectile: aim on current distance
            float a = Vector3.Dot(targetVelocity, targetVelocity) - speed * speed;
            float b = 2f * Vector3.Dot(relativePosition, targetVelocity);
            float c = Vector3.Dot(relativePosition, relativePosition);
            if (Mathf.Abs(a) < 1e-6f) return b < 0f ? -c / b : fallback;
            float disc = b * b - 4f * a * c;
            if (disc < 0f) return fallback;
            float sq = Mathf.Sqrt(disc);
            float t1 = (-b - sq) / (2f * a), t2 = (-b + sq) / (2f * a);
            float t = Mathf.Min(t1, t2);
            if (t <= 0f) t = Mathf.Max(t1, t2);
            return t > 0f ? t : fallback;
        }

        /// <summary>Where to aim: target position advanced by projectile travel time plus <paramref name="extraLead"/> seconds.</summary>
        public static Vector3 PredictAimPoint(Vector3 shooter, Vector3 targetPosition, Vector3 targetVelocity, float projectileSpeed, float extraLead)
        {
            float t = InterceptTime(targetPosition - shooter, targetVelocity, projectileSpeed) + extraLead;
            return targetPosition + targetVelocity * t;
        }

        /// <summary>Rotates the aim point around <paramref name="origin"/> by (yaw, pitch) degrees in the shooter's view frame.</summary>
        public static Vector3 ApplyOffset(Vector3 origin, Vector3 point, Vector2 yawPitchDegrees)
        {
            Vector3 dir = point - origin;
            if (yawPitchDegrees == Vector2.zero || dir.sqrMagnitude < 1e-6f) return point;
            var rotated = Quaternion.LookRotation(dir) * Quaternion.Euler(-yawPitchDegrees.y, yawPitchDegrees.x, 0f) * Vector3.forward;
            return origin + rotated * dir.magnitude;
        }
    }
}
