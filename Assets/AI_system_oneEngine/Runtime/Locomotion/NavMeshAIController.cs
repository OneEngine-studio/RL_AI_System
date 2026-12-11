using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Built-in AI body: NavMeshAgent pathing for long moves, direct agent.Move for micro strafing,
    /// body yaw and aim-pivot pitch towards the aim point at a capped turn rate.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [AddComponentMenu("OneEngine/Hybrid AI/NavMesh AI Controller")]
    public class NavMeshAIController : MonoBehaviour, IAIController
    {
        [Tooltip("Turns to face the aim point (head / weapon). The body only yaws.")]
        [SerializeField] Transform aimPivot;
        [Tooltip("Scaled down on Y while crouched.")]
        [SerializeField] Transform crouchVisual;
        [SerializeField, Range(0.3f, 1f)] float crouchHeightScale = 0.65f;
        [SerializeField, Range(0.1f, 1f)] float crouchSpeedMultiplier = 0.5f;

        NavMeshAgent agent;
        Vector3 aimPoint;
        float aimRate;
        int aimFrame = -10;
        Vector2 localMove;
        float localSpeed;
        bool localActive;
        bool crouched;
        Vector3 lastDestination = Vector3.positiveInfinity;
        Vector3 visualBaseScale = Vector3.one, pivotBasePos;
        Vector3 lastPosition, velocity;

        public Vector3 Velocity => velocity;
        public bool IsCrouched => crouched;
        public Transform AimPivot => aimPivot;

        internal void Configure(Transform pivot, Transform visual) { aimPivot = pivot; crouchVisual = visual; }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;
            if (crouchVisual != null) visualBaseScale = crouchVisual.localScale;
            if (aimPivot != null) pivotBasePos = aimPivot.localPosition;
            lastPosition = transform.position;
        }

        float SpeedScale => crouched ? crouchSpeedMultiplier : 1f;

        public void MoveTo(Vector3 worldPos, float speed)
        {
            localActive = false;
            if (!agent.isOnNavMesh) return;
            agent.isStopped = false;
            agent.speed = speed * SpeedScale;
            if ((worldPos - lastDestination).sqrMagnitude > 0.25f)
            {
                agent.SetDestination(worldPos);
                lastDestination = worldPos;
            }
        }

        public void SetLocalMove(Vector2 local, float speed)
        {
            if (agent.isOnNavMesh && agent.hasPath) agent.ResetPath();
            lastDestination = Vector3.positiveInfinity;
            localMove = Vector2.ClampMagnitude(local, 1f);
            localSpeed = speed;
            localActive = true;
        }

        public void AimAt(Vector3 point, float maxDegreesPerSecond)
        {
            aimPoint = point;
            aimRate = maxDegreesPerSecond;
            aimFrame = Time.frameCount;
        }

        public void SetCrouch(bool crouch)
        {
            if (crouch == crouched) return;
            crouched = crouch;
            float s = crouch ? crouchHeightScale : 1f;
            if (crouchVisual != null) crouchVisual.localScale = new Vector3(visualBaseScale.x, visualBaseScale.y * s, visualBaseScale.z);
            if (aimPivot != null) aimPivot.localPosition = new Vector3(pivotBasePos.x, pivotBasePos.y * s, pivotBasePos.z);
        }

        public void Stop()
        {
            localActive = false;
            lastDestination = Vector3.positiveInfinity;
            if (agent.isOnNavMesh) agent.ResetPath();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (localActive && agent.isOnNavMesh && localMove != Vector2.zero)
                agent.Move(transform.TransformDirection(new Vector3(localMove.x, 0f, localMove.y)) * (localSpeed * SpeedScale * dt));

            // Aim requests are refreshed every frame by the brain; without one, face the way we move.
            bool aiming = aimFrame >= Time.frameCount - 1;
            Vector3 look = aiming ? aimPoint - transform.position : agent.desiredVelocity;
            look.y = 0f;
            float rate = aiming ? aimRate : agent.angularSpeed;
            if (look.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), rate * dt);

            if (aimPivot != null)
            {
                Vector3 pivotLook = aiming ? aimPoint - aimPivot.position : transform.forward;
                if (pivotLook.sqrMagnitude > 1e-4f)
                    aimPivot.rotation = Quaternion.RotateTowards(aimPivot.rotation, Quaternion.LookRotation(pivotLook), rate * dt);
            }

            velocity = (transform.position - lastPosition) / dt;
            lastPosition = transform.position;
        }
    }
}
