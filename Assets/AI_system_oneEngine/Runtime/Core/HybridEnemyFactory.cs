using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Builds a ready-to-run enemy (NavMesh body, health, hitscan weapon, brain). The body is a capsule,
    /// or an instance of <c>model</c> (a character with an Animator) driven by <see cref="EnemyAnimator"/>.
    /// </summary>
    public static class HybridEnemyFactory
    {
        public static GameObject Create(Vector3 position, EnemyArchetype archetype = null, Material material = null, GameObject model = null)
        {
            var root = new GameObject("Hybrid Enemy");
            root.SetActive(false); // configure fully before Awake runs
            root.transform.position = position;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f;
            agent.height = 1.8f;
            agent.acceleration = 20f;
            agent.angularSpeed = 360f;
            agent.stoppingDistance = 0.3f;

            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f;
            capsule.radius = 0.4f;
            capsule.center = new Vector3(0f, 0.9f, 0f);

            var body = model != null ? Model(model, root.transform, material)
                : Primitive(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.9f, 0.8f), material);
            var pivot = new GameObject("AimPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 1.5f, 0f);
            if (model == null) // a model carries its own weapon visual
                Primitive(PrimitiveType.Cube, "Weapon", pivot, new Vector3(0.2f, -0.15f, 0.45f), new Vector3(0.08f, 0.12f, 0.5f), material);
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(pivot, false);
            muzzle.transform.localPosition = new Vector3(0.2f, -0.15f, 0.72f);
            muzzle.AddComponent<HitscanWeapon>();

            root.AddComponent<Health>();
            root.AddComponent<NavMeshAIController>().Configure(pivot, model != null ? null : body); // a model crouches by animation
            root.AddComponent<AIBrain>().Configure(archetype, pivot);
            if (model != null) root.AddComponent<EnemyAnimator>();
            if (archetype != null && archetype.LaserSight) root.AddComponent<LaserSight>();

            root.SetActive(true);
            return root;
        }

        static Transform Model(GameObject model, Transform parent, Material material)
        {
            var go = Object.Instantiate(model, parent, false);
            go.name = "Model";
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c); // the root capsule is the hitbox
            if (material != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = material;
                    r.sharedMaterials = mats;
                }
            return go.transform;
        }

        static Transform Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>()); // the root capsule is the hitbox
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }
    }
}
