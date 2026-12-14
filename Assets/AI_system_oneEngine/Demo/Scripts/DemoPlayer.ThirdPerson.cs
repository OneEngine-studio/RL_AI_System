using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OneEngine.HybridAI.Demo
{
    /// <summary>
    /// Optional third-person view (V toggles): over-the-shoulder camera with wall collision and an animated body.
    /// Shots still go where the crosshair points: the gun is moved onto the camera ray, just past the player.
    /// The body uses the same Animator parameters as the enemies (Speed, MoveX/MoveZ, AimPitch, Crouch, Reload, Fire, Hit, Dead).
    /// </summary>
    public partial class DemoPlayer
    {
        [Header("Third person (V toggles)")]
        [SerializeField] bool thirdPerson;
        [Tooltip("Visible body with an Animator; shown in third person, shadow-only in first person.")]
        [SerializeField] Animator body;
        [SerializeField] Vector3 shoulderOffset = new Vector3(0.5f, 0.2f, -2.6f);
        [SerializeField] float cameraRadius = 0.2f;

        static readonly int SpeedId = Animator.StringToHash("Speed"), MoveXId = Animator.StringToHash("MoveX"),
            MoveZId = Animator.StringToHash("MoveZ"), AimPitchId = Animator.StringToHash("AimPitch"),
            MotionSpeedId = Animator.StringToHash("MotionSpeed"), GroundedId = Animator.StringToHash("Grounded"),
            CrouchId = Animator.StringToHash("Crouch"), ReloadId = Animator.StringToHash("Reload"),
            FireId = Animator.StringToHash("Fire"), HitId = Animator.StringToHash("Hit"), DeadId = Animator.StringToHash("Dead");

        readonly HashSet<int> bodyParams = new HashSet<int>();
        Renderer[] bodyRenderers;
        Vector3 gunLocalPosition;
        bool shownThirdPerson;

        void AwakeThirdPerson()
        {
            if (weapon != null) gunLocalPosition = weapon.transform.localPosition;
            if (body == null) return;
            body.applyRootMotion = false; // the CharacterController owns movement
            bodyRenderers = body.GetComponentsInChildren<Renderer>();
            foreach (var p in body.parameters) bodyParams.Add(p.nameHash);
            if (bodyParams.Contains(MotionSpeedId)) body.SetFloat(MotionSpeedId, 1f);
            if (bodyParams.Contains(GroundedId)) body.SetBool(GroundedId, true);
            ApplyView(thirdPerson);
        }

        void ApplyView(bool showBody)
        {
            shownThirdPerson = showBody;
            if (bodyRenderers != null)
                foreach (var r in bodyRenderers) r.shadowCastingMode = showBody ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            if (!showBody && weapon != null) weapon.transform.localPosition = gunLocalPosition;
        }

        void BodyFired(ShotInfo _) => SetBodyTrigger(FireId);
        void BodyDamaged(DamageInfo _)
        {
            if (health.IsDead) { if (bodyParams.Contains(DeadId)) body.SetBool(DeadId, true); }
            else SetBodyTrigger(HitId);
        }
        void BodyRespawned()
        {
            if (body == null) return;
            body.Rebind(); // leave the death clip: the controller has no way back from it
            if (bodyParams.Contains(MotionSpeedId)) body.SetFloat(MotionSpeedId, 1f);
            if (bodyParams.Contains(GroundedId)) body.SetBool(GroundedId, true);
            body.Update(0f);
        }

        void SetBodyTrigger(int id) { if (body != null && bodyParams.Contains(id)) body.SetTrigger(id); }

        void LateUpdate()
        {
            if (DemoInput.Pressed(KeyCode.V)) thirdPerson = !thirdPerson;
            bool showBody = thirdPerson || health.IsDead; // first person also cuts to the death camera
            if (showBody != shownThirdPerson) ApplyView(showBody);
            AnimateBody();
            if (cameraPivot == null) return;
            if (health.IsDead) { DeathCamera(); return; }

            Vector3 headLocal = new Vector3(0f, cc.height - 0.15f, 0f);
            if (!thirdPerson) { cameraPivot.localPosition = headLocal; return; }

            // Over the shoulder, pulled in when a wall is in the way.
            Vector3 head = transform.TransformPoint(headLocal);
            Vector3 wanted = transform.TransformPoint(headLocal + Quaternion.Euler(pitch, 0f, 0f) * shoulderOffset);
            Vector3 toCam = wanted - head;
            float dist = toCam.magnitude;
            if (Physics.SphereCast(head, cameraRadius, toCam / dist, out var hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                dist = hit.distance;
            cameraPivot.position = head + toCam.normalized * dist;

            // Gun onto the camera ray just in front of the player, so shots match the crosshair and never hit our own capsule.
            if (weapon != null)
            {
                Vector3 fwd = cameraPivot.forward;
                float along = Vector3.Dot(head - cameraPivot.position, fwd) + cc.radius + 0.3f;
                weapon.transform.position = cameraPivot.position + fwd * Mathf.Max(0.1f, along);
            }
        }

        // Slow pull-back above and behind the body while the death clip plays.
        void DeathCamera()
        {
            Vector3 focus = transform.position + Vector3.up * 0.5f;
            Vector3 toCam = transform.rotation * new Vector3(1.4f, 3f, -3.8f);
            float dist = toCam.magnitude;
            if (Physics.SphereCast(focus, cameraRadius, toCam / dist, out var hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                dist = hit.distance;
            Vector3 wanted = focus + toCam.normalized * dist;
            float k = 1f - Mathf.Exp(-2.5f * Time.deltaTime);
            cameraPivot.position = Vector3.Lerp(cameraPivot.position, wanted, k);
            cameraPivot.rotation = Quaternion.Slerp(cameraPivot.rotation, Quaternion.LookRotation(focus - cameraPivot.position), k * 2f);
        }

        void AnimateBody()
        {
            if (body == null || !body.enabled) return;
            Vector3 v = cc.velocity;
            v.y = 0f;
            float dt = Time.deltaTime;
            if (bodyParams.Contains(SpeedId)) body.SetFloat(SpeedId, v.magnitude, 0.1f, dt);
            if (bodyParams.Contains(MoveXId))
            {
                Vector3 local = transform.InverseTransformDirection(v);
                body.SetFloat(MoveXId, local.x, 0.1f, dt);
                body.SetFloat(MoveZId, local.z, 0.1f, dt);
            }
            if (bodyParams.Contains(CrouchId)) body.SetBool(CrouchId, crouched);
            if (bodyParams.Contains(AimPitchId)) body.SetFloat(AimPitchId, -pitch, 0.1f, dt);
            if (bodyParams.Contains(ReloadId) && weapon != null) body.SetBool(ReloadId, weapon.IsReloading);
        }
    }
}
