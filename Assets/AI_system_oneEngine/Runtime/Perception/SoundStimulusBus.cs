using System;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>Delivers sound stimuli to every agent in earshot. A wall between source and listener halves the radius.</summary>
    public static class SoundStimulusBus
    {
        /// <summary>Raised for every emitted stimulus (debug views, analytics).</summary>
        public static event Action<Stimulus> Emitted;

        public static void Register(ISoundEmitter emitter) => emitter.Emitted += Emit;
        public static void Unregister(ISoundEmitter emitter) => emitter.Emitted -= Emit;

        public static void Emit(Stimulus s)
        {
            Emitted?.Invoke(s);
            var sourceRoot = s.Source != null ? s.Source.transform.root : null;
            var brains = AIManager.Brains;
            for (int i = 0; i < brains.Count; i++)
            {
                var brain = brains[i];
                if (sourceRoot != null && brain.transform.root == sourceRoot) continue; // own sounds
                var settings = brain.Archetype.Perception;
                float radius = s.Radius * settings.HearingMultiplier;
                Vector3 ear = brain.EyePosition;
                float d = Vector3.Distance(ear, s.Position);
                if (d > radius) continue;
                // Cast from the ear (inside our own collider, so it is ignored) and ignore the source's own colliders.
                if (Physics.Linecast(ear, s.Position, out var hit, settings.SightBlockers, QueryTriggerInteraction.Ignore)
                    && (sourceRoot == null || hit.collider.transform.root != sourceRoot))
                    radius *= 0.5f;
                if (d <= radius) brain.Perceiver.Hear(s);
            }
        }
    }
}
