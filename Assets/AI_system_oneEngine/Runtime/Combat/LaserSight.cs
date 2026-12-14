using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Laser from the enemy's weapon to whatever it points at, shown while the enemy can see its target:
    /// a readable "you are being aimed at" warning (snipers). Follows the real weapon direction, so it shows true aim and spread.
    /// Added automatically by <see cref="HybridEnemyFactory"/> when the archetype has LaserSight on.
    /// </summary>
    [RequireComponent(typeof(AIBrain))]
    [AddComponentMenu("OneEngine/Hybrid AI/Laser Sight")]
    public class LaserSight : MonoBehaviour
    {
        [Tooltip("Empty = an unlit Sprites/Default material in this colour (values above 1 glow with bloom).")]
        [SerializeField] Material material;
        [SerializeField, ColorUsage(true, true)] Color color = new Color(3f, 0.12f, 0.06f, 0.85f);
        [SerializeField, Min(0.001f)] float width = 0.022f;
        [Tooltip("Diameter of the glowing dot where the laser lands (0 = none).")]
        [SerializeField, Min(0f)] float dotSize = 0.07f;
        [SerializeField, Min(1f)] float range = 150f;
        [SerializeField] LayerMask blockers = Physics.DefaultRaycastLayers;

        AIBrain brain;
        Transform muzzle;
        LineRenderer line;
        Transform dot;

        void Awake()
        {
            brain = GetComponent<AIBrain>();
            var weapon = GetComponentInChildren<HitscanWeapon>();
            muzzle = weapon != null ? weapon.transform : transform;

            var go = new GameObject("Laser");
            go.transform.SetParent(muzzle, false);
            line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = width;
            line.endWidth = width * 0.6f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            if (material == null)
            {
                var shader = Shader.Find("Sprites/Default"); // always included in player builds
                if (shader != null) material = new Material(shader) { color = color };
            }
            line.sharedMaterial = material;
            line.enabled = false;

            if (dotSize <= 0f) return;
            var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            d.name = "Laser Dot";
            Destroy(d.GetComponent<Collider>()); // must not block shots or sight
            d.transform.SetParent(go.transform, false);
            d.transform.localScale = Vector3.one * dotSize;
            var r = d.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dot = d.transform;
            d.SetActive(false);
        }

        void LateUpdate() // after the controller has turned the aim pivot this frame
        {
            bool on = brain.enabled && brain.Blackboard.TargetVisible; // the brain disables itself on death
            line.enabled = on;
            if (dot != null) dot.gameObject.SetActive(on);
            if (!on) return;
            Vector3 origin = muzzle.position, dir = muzzle.forward;
            Vector3 end = Physics.Raycast(origin, dir, out var hit, range, blockers, QueryTriggerInteraction.Ignore) ? hit.point : origin + dir * range;
            line.SetPosition(0, origin);
            line.SetPosition(1, end);
            if (dot != null) dot.position = end - dir * (dotSize * 0.3f); // just in front of the surface
        }
    }
}
