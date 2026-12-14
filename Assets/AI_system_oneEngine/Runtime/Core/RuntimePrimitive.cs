using UnityEngine;
using UnityEngine.Rendering;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// GameObject.CreatePrimitive that also draws in player builds under a render pipeline. A runtime primitive gets the
    /// built-in default material, which URP cannot draw in a player (pink); the editor hides this by swapping in URP's
    /// editor-only default. Under a pipeline this assigns Resources/OneEngineHybridAI/RuntimeLit instead.
    /// </summary>
    public static class RuntimePrimitive
    {
        public static GameObject Create(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            if (GraphicsSettings.currentRenderPipeline == null) return go; // built-in pipeline: the default works
            // shortcut: RuntimeLit is a URP Lit material; HDRP projects should pass their own materials.
            var material = Resources.Load<Material>("OneEngineHybridAI/RuntimeLit");
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }
    }
}
