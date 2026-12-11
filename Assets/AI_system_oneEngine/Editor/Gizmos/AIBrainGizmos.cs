using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OneEngine.HybridAI.Editor
{
    /// <summary>Scene-view debug drawing: vision cones, awareness, tactic label, move goal and leash, aim line, recent sounds.</summary>
    [InitializeOnLoad]
    static class AIBrainGizmos
    {
        const float SoundShowSeconds = 1.2f;
        static readonly List<(Stimulus stimulus, double time)> recentSounds = new List<(Stimulus, double)>();

        static AIBrainGizmos()
        {
            SoundStimulusBus.Emitted += s => recentSounds.Add((s, EditorApplication.timeSinceStartup));
            SceneView.duringSceneGui += _ => DrawSounds();
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        static void Draw(AIBrain brain, GizmoType type)
        {
            bool selected = (type & GizmoType.Selected) != 0;
            bool playing = Application.isPlaying && brain.enabled;
            var bb = brain.Blackboard;
            var p = brain.Archetype.Perception;

            Color state = !playing ? Color.green
                : bb.TargetDetected ? Color.red
                : bb.Awareness >= p.SuspicionThreshold ? new Color(1f, 0.6f, 0f)
                : Color.green;

            Vector3 eye = brain.EyePosition;
            Vector3 fwd = Vector3.ProjectOnPlane(brain.EyeForward, Vector3.up).normalized;
            if (fwd == Vector3.zero) fwd = brain.transform.forward;
            Vector3 periFrom = Quaternion.Euler(0f, -p.PeripheralHalfAngle, 0f) * fwd;
            Vector3 centFrom = Quaternion.Euler(0f, -p.CentralHalfAngle, 0f) * fwd;

            if (selected)
            {
                Handles.color = new Color(state.r, state.g, state.b, 0.06f);
                Handles.DrawSolidArc(eye, Vector3.up, periFrom, p.PeripheralHalfAngle * 2f, p.SightRange);
                Handles.color = new Color(state.r, state.g, state.b, 0.14f);
                Handles.DrawSolidArc(eye, Vector3.up, centFrom, p.CentralHalfAngle * 2f, p.SightRange);
            }
            Handles.color = new Color(state.r, state.g, state.b, selected ? 0.9f : 0.35f);
            Handles.DrawWireArc(eye, Vector3.up, periFrom, p.PeripheralHalfAngle * 2f, p.SightRange);
            Handles.DrawLine(eye, eye + periFrom * p.SightRange);
            Handles.DrawLine(eye, eye + Quaternion.Euler(0f, p.PeripheralHalfAngle, 0f) * fwd * p.SightRange);
            Handles.DrawDottedLine(eye, eye + centFrom * p.SightRange, 3f);
            Handles.DrawDottedLine(eye, eye + Quaternion.Euler(0f, p.CentralHalfAngle, 0f) * fwd * p.SightRange, 3f);

            if (!playing) return;

            Handles.Label(brain.Position + Vector3.up * 2.4f, $"{bb.Tactic}{(brain.Role != SquadRole.None ? $" [{brain.Role}]" : "")}\nAwareness {bb.Awareness:P0}"
                + (Time.time - brain.LastCalloutTime < 2.5f ? $"\n\"{brain.LastCallout}\"" : ""), EditorStyles.whiteBoldLabel);

            if (bb.TargetDetected)
            {
                Handles.color = Color.red;
                Handles.DrawDottedLine(eye, bb.LastKnownPosition, 4f);
                Handles.DrawWireDisc(bb.LastKnownPosition, Vector3.up, 0.3f);
            }
            if (bb.HasInvestigatePoint)
            {
                Handles.color = Color.yellow;
                Handles.DrawWireDisc(bb.InvestigatePoint, Vector3.up, 0.5f);
                Handles.DrawDottedLine(brain.Position, bb.InvestigatePoint, 4f);
            }
            if (selected) DrawQueryHeatmap(brain);
            if (bb.InCover)
            {
                Handles.color = Color.green;
                Handles.DrawWireDisc(brain.Position + Vector3.up * 0.05f, Vector3.up, 0.6f);
            }
            if (AIBrain.IsCombat(bb.Tactic))
            {
                Handles.color = Color.cyan;
                Handles.DrawWireDisc(bb.MoveGoal, Vector3.up, bb.LeashRadius);
                Handles.color = new Color(1f, 0.3f, 0.3f);
                Handles.DrawLine(eye, brain.LastAimPoint);
                Handles.SphereHandleCap(0, brain.LastAimPoint, Quaternion.identity, 0.15f, EventType.Repaint);
            }
        }

        /// <summary>Last position query: red (bad) to green (good) per candidate, the winner ringed in white.</summary>
        static void DrawQueryHeatmap(AIBrain brain)
        {
            var q = brain.LastQuery;
            for (int i = 0; i < q.Count; i++)
            {
                var c = q[i];
                Handles.color = c.Score < 0f ? new Color(0.3f, 0.3f, 0.3f, 0.6f) : Color.Lerp(Color.red, Color.green, c.Score);
                Handles.SphereHandleCap(0, c.Position + Vector3.up * 0.1f, Quaternion.identity, 0.25f, EventType.Repaint);
            }
            if (q.Count == 0) return;
            Handles.color = Color.white;
            Handles.DrawWireDisc(q[0].Position + Vector3.up * 0.1f, Vector3.up, 0.4f);
            Handles.Label(q[0].Position + Vector3.up * 0.6f, q[0].Score.ToString("0.00"));
        }

        static void DrawSounds()
        {
            if (Event.current.type != EventType.Repaint) return;
            double now = EditorApplication.timeSinceStartup;
            recentSounds.RemoveAll(s => now - s.time > SoundShowSeconds);
            foreach (var (s, time) in recentSounds)
            {
                float t = (float)((now - time) / SoundShowSeconds);
                Handles.color = new Color(0.4f, 0.8f, 1f, 1f - t);
                Handles.DrawWireDisc(s.Position, Vector3.up, s.Radius * t);
            }
            if (recentSounds.Count > 0) SceneView.RepaintAll();
        }
    }
}
