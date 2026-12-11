using UnityEngine;
using UnityEngine.AI;

namespace OneEngine.HybridAI
{
    /// <summary>Builds a ready-to-run enemy from primitives (NavMesh body, health, hitscan weapon, brain). Swap the visuals for your model.</summary>
    public static class HybridEnemyFactory
    {
        public static GameObject Create(Vector3 position, EnemyArchetype archetype = null, Material material = null)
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

            var body = Primitive(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.9f, 0.8f), material);
            var pivot = new GameObject("AimPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 1.5f, 0f);
            Primitive(PrimitiveType.Cube, "Weapon", pivot, new Vector3(0.2f, -0.15f, 0.45f), new Vector3(0.08f, 0.12f, 0.5f), material);
            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(pivot, false);
            muzzle.transform.localPosition = new Vector3(0.2f, -0.15f, 0.72f);
            muzzle.AddComponent<HitscanWeapon>();

            root.AddComponent<Health>();
            root.AddComponent<NavMeshAIController>().Configure(pivot, body);
            root.AddComponent<AIBrain>().Configure(archetype, pivot);

            root.SetActive(true);
            return root;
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
