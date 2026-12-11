using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>Hidden driver for AIManager. Added automatically.</summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(-50)]
    public sealed class AIManagerRunner : MonoBehaviour
    {
        void Update() => AIManager.Tick();
    }
}
