using UnityEditor;
using UnityEngine;

namespace OneEngine.HybridAI.Editor
{
    static class CreateEnemyMenu
    {
        [MenuItem("GameObject/OneEngine/Hybrid Enemy", false, 10)]
        static void Create(MenuCommand command)
        {
            var guids = AssetDatabase.FindAssets("t:" + nameof(EnemyArchetype));
            var archetype = guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<EnemyArchetype>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
            var view = SceneView.lastActiveSceneView;
            var go = HybridEnemyFactory.Create(view != null ? view.pivot : Vector3.zero, archetype);
            GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
            Undo.RegisterCreatedObjectUndo(go, "Create Hybrid Enemy");
            Selection.activeObject = go;
        }
    }
}
