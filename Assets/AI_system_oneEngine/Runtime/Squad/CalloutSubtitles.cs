using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>Minimal on-screen subtitles for squad callouts (demo / debugging). Replace with your own UI in a game.</summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Callout Subtitles")]
    public class CalloutSubtitles : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] float showSeconds = 3f;
        [SerializeField, Range(1, 10)] int maxLines = 4;

        readonly List<(float time, string text)> lines = new List<(float, string)>();
        GUIStyle style;

        void OnEnable() => SquadCoordinator.CalloutRaised += OnCallout;
        void OnDisable() => SquadCoordinator.CalloutRaised -= OnCallout;

        void OnCallout(AIBrain speaker, CalloutType type, string text)
        {
            lines.Add((Time.time, $"{speaker.name}: {text}"));
            if (lines.Count > maxLines) lines.RemoveAt(0);
        }

        void OnGUI()
        {
            lines.RemoveAll(l => Time.time - l.time > showSeconds);
            if (lines.Count == 0) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 18, richText = false };
            float h = 26f;
            for (int i = 0; i < lines.Count; i++)
            {
                var r = new Rect(0f, Screen.height - 80f - (lines.Count - i) * h, Screen.width, h);
                GUI.color = Color.black;
                GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), lines[i].text, style);
                GUI.color = Color.white;
                GUI.Label(r, lines[i].text, style);
            }
        }
    }
}
