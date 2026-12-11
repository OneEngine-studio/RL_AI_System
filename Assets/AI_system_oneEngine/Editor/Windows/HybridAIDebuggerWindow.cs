using UnityEditor;
using UnityEngine;

namespace OneEngine.HybridAI.Editor
{
    /// <summary>Live view of the selected enemy: tactic, role, utility scores per tactic entry, blackboard and squad.</summary>
    class HybridAIDebuggerWindow : EditorWindow
    {
        Vector2 scroll;

        [MenuItem("Tools/OneEngine/Hybrid AI/Debugger")]
        static void Open() => GetWindow<HybridAIDebuggerWindow>("Hybrid AI Debugger");

        void OnSelectionChange() => Repaint();
        void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }

        void OnGUI()
        {
            if (Application.isPlaying)
            {
                EditorGUILayout.LabelField("AI tick", $"{AIManager.LastTickMilliseconds:0.000} ms, {AIManager.Brains.Count} agents, {AIManager.LastTickAllocatedBytes} B allocated");
                var m = EncounterManager.Multipliers;
                if (m != null)
                {
                    var parts = new System.Collections.Generic.List<string>();
                    for (int i = 0; i < m.Length; i++) if (!Mathf.Approximately(m[i], 1f)) parts.Add($"{(TacticType)i} x{m[i]:0.##}");
                    EditorGUILayout.LabelField("Adaptation", parts.Count > 0 ? string.Join(", ", parts) : "none active");
                }
                EditorGUILayout.Space();
            }
            var brain = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<AIBrain>() : null;
            if (brain == null)
            {
                EditorGUILayout.HelpBox("Select an enemy with an AI Brain.", MessageType.Info);
                return;
            }
            var bb = brain.Blackboard;
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField(brain.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Tactic", bb.Tactic.ToString());
            EditorGUILayout.LabelField("Squad", brain.Squad != null ? $"{brain.Squad.name} ({brain.Squad.Members.Count}){(brain.Squad.PushActive ? ", pushing" : "")}" : "none");
            EditorGUILayout.LabelField("Role", brain.Role.ToString());
            if (!string.IsNullOrEmpty(brain.LastCallout)) EditorGUILayout.LabelField("Last callout", brain.LastCallout);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Utility", EditorStyles.boldLabel);
            var tactics = brain.Archetype.Tactics;
            var scores = brain.TacticScores;
            float max = 0.01f;
            foreach (var s in scores) max = Mathf.Max(max, s);
            for (int i = 0; i < tactics.Count && i < scores.Length; i++)
            {
                var r = EditorGUILayout.GetControlRect();
                bool active = tactics[i].Tactic == bb.Tactic && scores[i] >= max - 1e-4f;
                EditorGUI.ProgressBar(r, scores[i] / max, $"{(active ? "▶ " : "")}{i}: {tactics[i].Tactic}  {scores[i]:0.00}");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Blackboard", EditorStyles.boldLabel);
            Row("Awareness", bb.Awareness.ToString("P0"));
            Row("Detected / visible", $"{bb.TargetDetected} / {bb.TargetVisible}");
            Row("Seen", Application.isPlaying ? $"{bb.TimeSinceSeen(Time.time):0.0} s ago" : "-");
            Row("Last known", bb.LastKnownPosition.ToString("0.0"));
            Row("Move goal", bb.MoveGoal.ToString("0.0"));
            Row("Fire allowed / suppress", $"{bb.FireAllowed} / {bb.SuppressFire}");
            Row("Hold / crouch", $"{bb.HoldPosition} / {bb.WantsCrouch}");
            Row("Cover", bb.InCover ? $"in cover (node {bb.CoverIndex})" : bb.CoverIndex >= 0 ? $"moving to node {bb.CoverIndex}" : "none");
            Row("Suppression", bb.Suppression.ToString("0.00"));
            Row("Health", (brain.Health?.Health01 ?? 1f).ToString("P0"));
            if (brain.Weapon != null) Row("Ammo", $"{brain.Weapon.Ammo}/{brain.Weapon.MagSize}{(brain.Weapon.IsReloading ? " (reloading)" : "")}");
            var cmd = brain.LastCommand;
            Row("Micro", $"move {cmd.LocalMove:0.0}, fire {cmd.Fire}, crouch {cmd.Crouch}");

            EditorGUILayout.EndScrollView();
        }

        static void Row(string label, string value) => EditorGUILayout.LabelField(label, value);
    }
}
