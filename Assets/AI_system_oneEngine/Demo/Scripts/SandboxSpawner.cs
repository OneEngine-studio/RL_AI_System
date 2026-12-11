using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI.Demo
{
    /// <summary>
    /// Sandbox controls: 1-4 spawn the matching archetype where the camera points (into one squad), K removes them all,
    /// F toggles AIManager.ForceScripted (RL micro policy vs scripted).
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Demo/Sandbox Spawner")]
    public class SandboxSpawner : MonoBehaviour
    {
        [SerializeField] EnemyArchetype[] archetypes = new EnemyArchetype[4];
        [SerializeField] Material[] materials = new Material[4];
        [Tooltip("Optional character model (with Animator). Empty = capsule.")]
        [SerializeField] GameObject model;
        [SerializeField] SquadCoordinator squad;
        [SerializeField] float maxSpawnDistance = 40f;
        [SerializeField, Min(1)] int maxEnemies = 30;

        readonly List<GameObject> spawned = new List<GameObject>();

        void Update()
        {
            for (int i = 0; i < archetypes.Length && i < 4; i++)
                if (DemoInput.Pressed(KeyCode.Alpha1 + i)) Spawn(i);
            if (DemoInput.Pressed(KeyCode.K)) Clear();
            if (DemoInput.Pressed(KeyCode.F)) AIManager.ForceScripted = !AIManager.ForceScripted;
        }

        /// <summary>Spawns archetypes[index] where the main camera points. Returns the enemy, or null if nothing valid was hit.</summary>
        public GameObject Spawn(int index)
        {
            spawned.RemoveAll(go => go == null);
            var cam = Camera.main;
            if (cam == null || spawned.Count >= maxEnemies || archetypes[index] == null) return null;
            if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, maxSpawnDistance)) return null;
            if (!UnityEngine.AI.NavMesh.SamplePosition(hit.point, out var nav, 2f, UnityEngine.AI.NavMesh.AllAreas)) return null;

            var enemy = HybridEnemyFactory.Create(nav.position, archetypes[index], index < materials.Length ? materials[index] : null, model);
            enemy.name = archetypes[index].name;
            if (model != null) // the animated bot also rolls, staggers and throws grenades
            {
                enemy.AddComponent<HitReactions>();
                enemy.AddComponent<GrenadeThrower>();
            }
            if (squad != null)
            {
                enemy.transform.SetParent(squad.transform, true);
                squad.Join(enemy.GetComponent<AIBrain>());
            }
            spawned.Add(enemy);
            return enemy;
        }

        void Clear()
        {
            foreach (var go in spawned) if (go != null) Destroy(go);
            spawned.Clear();
        }

        void OnGUI()
        {
            spawned.RemoveAll(go => go == null);
            GUI.Label(new Rect(16f, 16f, 560f, 24f),
                $"1-4 spawn {Names()}   K clear   F micro: {(AIManager.ForceScripted ? "scripted" : "RL/default")}   enemies {spawned.Count}/{maxEnemies}");
        }

        string Names()
        {
            var parts = new List<string>();
            for (int i = 0; i < archetypes.Length && i < 4; i++) parts.Add(archetypes[i] != null ? archetypes[i].name : "-");
            return string.Join("/", parts);
        }
    }
}
