using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI.Demo
{
    /// <summary>
    /// A push button in the level: look at it from close by and press E. Spawns enemies through a <see cref="SandboxSpawner"/>
    /// at a spawn point (no limit unless the spawner sets one), or removes the spawned ones.
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Demo/Spawn Button (3D)")]
    public class SpawnButton3D : MonoBehaviour
    {
        public enum ButtonAction { Spawn, RemoveSpawned }

        [SerializeField] SandboxSpawner spawner;
        [SerializeField] ButtonAction action = ButtonAction.Spawn;
        [Tooltip("Spawner archetype index; -1 = random each time.")]
        [SerializeField] int archetype = -1;
        [SerializeField, Min(1)] int count = 1;
        [SerializeField] Transform spawnPoint;
        [SerializeField] float spawnRadius = 5f;
        [Tooltip("The part that moves down when pressed.")]
        [SerializeField] Transform cap;
        [SerializeField] string label = "Spawn";
        [SerializeField] AudioClip clickClip;
        [SerializeField] float useDistance = 5f;

        const float AimDot = 0.985f, PressSeconds = 0.15f, PressDepth = 0.03f;
        static readonly List<SpawnButton3D> all = new List<SpawnButton3D>();
        static SpawnButton3D focused;
        static int resolvedFrame = -1;

        Vector3 capRest;
        float pressedTime = -10f;
        GUIStyle prompt;

        void OnEnable() { all.Add(this); if (cap != null) capRest = cap.localPosition; }
        void OnDisable() { all.Remove(this); if (focused == this) focused = null; }

        void Update()
        {
            if (resolvedFrame != Time.frameCount) // one button per frame picks the aimed-at button for all of them
            {
                resolvedFrame = Time.frameCount;
                focused = Aimed();
                if (focused != null && DemoInput.Pressed(KeyCode.E)) focused.Press();
            }
            if (cap != null)
                cap.localPosition = capRest - Vector3.up * (Time.time - pressedTime < PressSeconds ? PressDepth : 0f);
        }

        static SpawnButton3D Aimed()
        {
            var cam = Camera.main;
            if (cam == null || Cursor.lockState != CursorLockMode.Locked) return null;
            Vector3 eye = cam.transform.position, fwd = cam.transform.forward;
            SpawnButton3D best = null;
            float bestDot = AimDot;
            foreach (var b in all)
            {
                Vector3 to = b.transform.position - eye;
                if (to.magnitude > b.useDistance) continue;
                float dot = Vector3.Dot(fwd, to.normalized);
                if (dot > bestDot) { bestDot = dot; best = b; }
            }
            return best;
        }

        /// <summary>Does what the button is for, as if the player pressed it.</summary>
        public void Press()
        {
            pressedTime = Time.time;
            if (clickClip != null) AudioSource.PlayClipAtPoint(clickClip, transform.position, 0.8f);
            if (spawner == null) return;
            if (action == ButtonAction.RemoveSpawned) { spawner.Clear(); return; }
            Vector3 at = spawnPoint != null ? spawnPoint.position : transform.position + transform.forward * 5f;
            for (int i = 0; i < count; i++)
                spawner.SpawnAt(archetype >= 0 ? archetype : Random.Range(0, spawner.ArchetypeCount), at, spawnRadius);
        }

        void OnGUI()
        {
            if (focused != this || Event.current.type != EventType.Repaint) return;
            float s = Screen.height / 1080f;
            if (prompt == null) prompt = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            prompt.fontSize = Mathf.RoundToInt(22f * s);
            string extra = spawner != null && action == ButtonAction.Spawn ? $"   (spawned: {spawner.SpawnedCount})" : "";
            var r = new Rect(0f, Screen.height * 0.5f + 40f * s, Screen.width, 32f * s);
            GUI.color = Color.black;
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), $"[E]  {label}{extra}", prompt);
            GUI.color = Color.white;
            GUI.Label(r, $"[E]  {label}{extra}", prompt);
        }
    }
}
