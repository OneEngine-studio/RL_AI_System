using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI.Demo
{
    /// <summary>
    /// Sandbox controls: a red button panel (top right; Esc frees the mouse) and hotkeys. 1-4 spawn the matching archetype
    /// where the camera points (into one squad), K removes them all, F toggles AIManager.ForceScripted (RL micro policy vs scripted).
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
        [Tooltip("0 = no limit. Each enemy costs AI time: past about 30, watch the frame rate.")]
        [SerializeField, Min(0)] int maxEnemies = 30;
        [SerializeField] bool showPanel = true;

        readonly List<GameObject> spawned = new List<GameObject>();
        static Rect panelRect;
        GUIStyle button, label;
        Texture2D panelBack, red, redHover, redDown;

        /// <summary>True when a screen point (pixels, origin bottom-left) is over the button panel, so a click there is not a game click.</summary>
        public static bool IsOverPanel(Vector2 screenPoint) => panelRect.Contains(new Vector2(screenPoint.x, Screen.height - screenPoint.y));

        void Update()
        {
            if (GameMenu.IsOpen) return;
            for (int i = 0; i < archetypes.Length && i < 4; i++)
                if (DemoInput.Pressed(KeyCode.Alpha1 + i)) Spawn(i);
            if (DemoInput.Pressed(KeyCode.K)) Clear();
            if (DemoInput.Pressed(KeyCode.F)) AIManager.ForceScripted = !AIManager.ForceScripted;
        }

        /// <summary>Spawns archetypes[index] where the main camera points. Returns the enemy, or null if nothing valid was hit.</summary>
        public GameObject Spawn(int index)
        {
            var cam = Camera.main;
            if (cam == null) return null;
            Vector3 o = cam.transform.position, d = cam.transform.forward;
            bool got = Physics.Raycast(o, d, out var hit, maxSpawnDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (got && hit.collider.GetComponentInParent<ITargetable>() != null) // third-person camera: look past the player
                got = Physics.Raycast(hit.point + d * 0.01f, d, out hit, maxSpawnDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return SpawnAt(index, got ? hit.point : o + d * maxSpawnDistance * 0.5f, 1.5f); // aiming at the sky: halfway out
        }

        /// <summary>Spawns archetypes[index] on the NavMesh within <paramref name="radius"/> of a point. Null if full or off the NavMesh.</summary>
        public GameObject SpawnAt(int index, Vector3 point, float radius)
        {
            spawned.RemoveAll(go => go == null);
            if ((maxEnemies > 0 && spawned.Count >= maxEnemies) || index < 0 || index >= archetypes.Length || archetypes[index] == null) return null;
            Vector2 jitter = Random.insideUnitCircle * radius; // several spawns at one spot do not stack
            point += new Vector3(jitter.x, 0f, jitter.y);
            if (!UnityEngine.AI.NavMesh.SamplePosition(point, out var nav, 5f, UnityEngine.AI.NavMesh.AllAreas)) return null;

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

        public int ArchetypeCount => Mathf.Min(4, archetypes.Length);
        public int SpawnedCount { get { spawned.RemoveAll(go => go == null); return spawned.Count; } }

        /// <summary>Removes every enemy this spawner made.</summary>
        public void Clear()
        {
            foreach (var go in spawned) if (go != null) Destroy(go);
            spawned.Clear();
        }

        void OnDestroy()
        {
            foreach (var t in new[] { panelBack, red, redHover, redDown }) if (t != null) Destroy(t);
            panelRect = default;
        }

        void OnGUI()
        {
            spawned.RemoveAll(go => go == null);
            if (!showPanel) { panelRect = default; return; }
            float s = Screen.height / 1080f;
            if (button == null) MakeStyles();
            button.fontSize = Mathf.RoundToInt(17f * s);
            label.fontSize = Mathf.RoundToInt(14f * s);

            float pad = 10f * s, bh = 40f * s, gap = 6f * s, w = 270f * s, bw = w - 2f * pad;
            int buttons = Mathf.Min(4, archetypes.Length) + 3;
            panelRect = new Rect(Screen.width - w - 16f * s, 16f * s, w, pad * 2f + 26f * s + buttons * (bh + gap) + 40f * s);
            GUI.DrawTexture(panelRect, panelBack);
            float x = panelRect.x + pad, y = panelRect.y + pad;
            GUI.Label(new Rect(x, y, bw, 24f * s), "SPAWN ENEMIES", label);
            y += 26f * s;

            for (int i = 0; i < archetypes.Length && i < 4; i++)
            {
                string name = archetypes[i] != null ? archetypes[i].name : "-";
                if (GUI.Button(new Rect(x, y, bw, bh), $"+ {name}   [{i + 1}]", button)) Spawn(i);
                y += bh + gap;
            }
            if (GUI.Button(new Rect(x, y, bw, bh), "+ 5 random", button))
                for (int n = 0; n < 5; n++) Spawn(Random.Range(0, ArchetypeCount));
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), "Remove spawned   [K]", button)) Clear();
            y += bh + gap;
            if (GUI.Button(new Rect(x, y, bw, bh), $"Combat: {(AIManager.ForceScripted ? "scripted" : "RL model")}   [F]", button))
                AIManager.ForceScripted = !AIManager.ForceScripted;
            y += bh + gap;
            string limit = maxEnemies > 0 ? $" / {maxEnemies}" : " (no limit)";
            GUI.Label(new Rect(x, y, bw, 20f * s), $"Spawned: {spawned.Count}{limit}", label);
            GUI.Label(new Rect(x, y + 18f * s, bw, 20f * s), "Esc frees the mouse to click", label);
        }

        void MakeStyles()
        {
            panelBack = Solid(new Color(0.08f, 0.08f, 0.09f, 0.82f));
            red = Solid(new Color(0.72f, 0.1f, 0.1f));
            redHover = Solid(new Color(0.88f, 0.18f, 0.16f));
            redDown = Solid(new Color(0.5f, 0.05f, 0.05f));
            button = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            button.normal.background = red; button.hover.background = redHover; button.active.background = redDown;
            button.normal.textColor = button.hover.textColor = button.active.textColor = Color.white;
            label = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            label.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
