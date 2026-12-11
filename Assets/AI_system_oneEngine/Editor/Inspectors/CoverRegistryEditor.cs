using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OneEngine.HybridAI.Editor
{
    [CustomEditor(typeof(CoverRegistry))]
    class CoverRegistryEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var registry = (CoverRegistry)target;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox($"{registry.Nodes.Count} cover nodes. Bake after changing level geometry or the NavMesh.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Bake Cover")) Bake(registry);
                if (GUILayout.Button("Clear"))
                {
                    Undo.RecordObject(registry, "Clear Cover");
                    registry.Clear();
                    MarkDirty(registry);
                }
            }
        }

        internal static void Bake(CoverRegistry registry)
        {
            Undo.RecordObject(registry, "Bake Cover");
            int count = registry.Bake();
            MarkDirty(registry);
            if (count == 0) Debug.LogWarning("Cover bake found no nodes. Is there a baked NavMesh with obstacles next to it?", registry);
            else Debug.Log($"Baked {count} cover nodes.", registry);
        }

        static void MarkDirty(CoverRegistry registry)
        {
            EditorUtility.SetDirty(registry);
            if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(registry.gameObject.scene);
            SceneView.RepaintAll();
        }

        [MenuItem("Tools/OneEngine/Hybrid AI/Bake Cover In Scene")]
        static void BakeInScene()
        {
            var registry = Object.FindAnyObjectByType<CoverRegistry>();
            if (registry == null)
            {
                registry = new GameObject("Cover Registry").AddComponent<CoverRegistry>();
                Undo.RegisterCreatedObjectUndo(registry.gameObject, "Create Cover Registry");
            }
            Bake(registry);
            Selection.activeObject = registry;
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        static void DrawNodes(CoverRegistry registry, GizmoType type)
        {
            bool selected = (type & GizmoType.Selected) != 0;
            var nodes = registry.Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                bool reserved = Application.isPlaying && registry.ReservedBy(i) != null;
                Color c = reserved ? Color.red : n.Height == CoverHeight.High ? new Color(1f, 0.5f, 0f) : Color.yellow;
                c.a = selected || reserved ? 1f : 0.45f;
                Handles.color = c;
                Vector3 p = n.Position + Vector3.up * 0.05f;
                Handles.DrawWireDisc(p, Vector3.up, 0.25f);
                Handles.DrawLine(p, p + n.Facing * 0.5f);
                if (!selected) continue;
                if (n.CanPeekLeft) Handles.DrawDottedLine(p, n.PeekPosition(true) + Vector3.up * 0.05f, 2f);
                if (n.CanPeekRight) Handles.DrawDottedLine(p, n.PeekPosition(false) + Vector3.up * 0.05f, 2f);
            }
        }
    }
}
