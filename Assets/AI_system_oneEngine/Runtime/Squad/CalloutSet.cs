using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneEngine.HybridAI
{
    public enum CalloutType { Contact, Flanking, Suppressing, Reloading, Pushing, Retreating, ManDown, TargetLost, Grenade }

    /// <summary>Voice lines and subtitles per callout. Lines may contain {side} (left/right). Without an asset, built-in subtitles are used.</summary>
    [CreateAssetMenu(fileName = "CalloutSet", menuName = "OneEngine/Hybrid AI/Callout Set")]
    public class CalloutSet : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public CalloutType Type;
            public string[] Lines = Array.Empty<string>();
            public AudioClip[] Clips = Array.Empty<AudioClip>();
        }

        public List<Entry> Entries = new List<Entry>();

        public static string DefaultLine(CalloutType type)
        {
            switch (type)
            {
                case CalloutType.Contact: return "Contact!";
                case CalloutType.Flanking: return "Flanking {side}!";
                case CalloutType.Suppressing: return "Suppressing!";
                case CalloutType.Reloading: return "Reloading, cover me!";
                case CalloutType.Pushing: return "Push, push!";
                case CalloutType.Retreating: return "Falling back!";
                case CalloutType.ManDown: return "Man down!";
                case CalloutType.TargetLost: return "Lost visual!";
                case CalloutType.Grenade: return "Grenade out!";
                default: return type.ToString();
            }
        }

        /// <summary>A random line and clip for the type, falling back to the built-in line.</summary>
        public static void Pick(CalloutSet set, CalloutType type, out string line, out AudioClip clip)
        {
            line = DefaultLine(type);
            clip = null;
            if (set == null) return;
            foreach (var e in set.Entries)
            {
                if (e.Type != type) continue;
                if (e.Lines.Length > 0) line = e.Lines[UnityEngine.Random.Range(0, e.Lines.Length)];
                if (e.Clips.Length > 0) clip = e.Clips[UnityEngine.Random.Range(0, e.Clips.Length)];
                return;
            }
        }
    }
}
