using System;
using Unity.MLAgents;
using UnityEngine;

namespace OneEngine.HybridAI.ML.Training
{
    /// <summary>
    /// Presentation overlay for a training-arena scene: live episode statistics from every arena, a camera that shows
    /// all arenas or follows one (Tab / arrow keys or the buttons), simulation speed and Quit.
    /// Reads keys through IMGUI events, so it works with either input system.
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Training/Training Demo HUD")]
    public class TrainingDemoHud : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [SerializeField] Vector3 followOffset = new Vector3(0f, 17f, -17f);
        [SerializeField, Min(0.1f)] float cameraLerp = 4f;

        static readonly float[] Speeds = { 1f, 2f, 4f, 8f };

        TrainingArena[] arenas;
        int view = -1; // -1 = overview
        int speedIndex;
        Vector3 overviewPos;
        Quaternion overviewRot;
        int episodes, won, died, timedOut, shots, hits;
        float damageDealt, damageTaken;
        GUIStyle text, title, button;
        Texture2D back;

        void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            arenas = FindObjectsByType<TrainingArena>();
            Array.Sort(arenas, (a, b) => string.CompareOrdinal(a.name, b.name));
            if (viewCamera != null) { overviewPos = viewCamera.transform.position; overviewRot = viewCamera.transform.rotation; }
        }

        void OnEnable() => TrainingArena.EpisodeFinished += OnEpisode;
        void OnDisable() => TrainingArena.EpisodeFinished -= OnEpisode;
        void OnDestroy() { Time.timeScale = 1f; if (back != null) Destroy(back); }

        void OnEpisode(TrainingArena arena, TrainingArena.EpisodeResult r)
        {
            episodes++;
            if (r.Won) won++;
            else if (r.Died) died++;
            else if (r.TimedOut) timedOut++;
            shots += r.ShotsFired;
            hits += r.ShotsHit;
            damageDealt += r.DamageDealt;
            damageTaken += r.DamageTaken;
        }

        void LateUpdate()
        {
            if (viewCamera == null) return;
            Vector3 pos = overviewPos;
            Quaternion rot = overviewRot;
            if (view >= 0 && view < arenas.Length && arenas[view] != null)
            {
                Vector3 c = arenas[view].transform.position;
                pos = c + followOffset;
                rot = Quaternion.LookRotation(c - pos);
            }
            float k = 1f - Mathf.Exp(-cameraLerp * Time.unscaledDeltaTime);
            viewCamera.transform.SetPositionAndRotation(Vector3.Lerp(viewCamera.transform.position, pos, k),
                Quaternion.Slerp(viewCamera.transform.rotation, rot, k));
        }

        void Step(int d)
        {
            int n = arenas.Length + 1; // overview + each arena
            view = (view + 1 + d + n) % n - 1;
        }

        void SetSpeed(int i)
        {
            speedIndex = (i + Speeds.Length) % Speeds.Length;
            Time.timeScale = Speeds[speedIndex];
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnGUI()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Tab || e.keyCode == KeyCode.RightArrow) { Step(1); e.Use(); }
                else if (e.keyCode == KeyCode.LeftArrow) { Step(-1); e.Use(); }
                else if (e.keyCode == KeyCode.O) { view = -1; e.Use(); }
                else if (e.keyCode == KeyCode.Space) { SetSpeed(speedIndex + 1); e.Use(); }
                else if (e.keyCode == KeyCode.Escape) { Quit(); e.Use(); }
            }

            float s = Screen.height / 1080f;
            if (text == null)
            {
                back = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                back.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.09f, 0.85f));
                back.Apply();
                text = new GUIStyle(GUI.skin.label) { richText = true };
                title = new GUIStyle(text) { fontStyle = FontStyle.Bold };
                button = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
            }
            text.fontSize = Mathf.RoundToInt(16f * s);
            title.fontSize = Mathf.RoundToInt(20f * s);
            button.fontSize = Mathf.RoundToInt(15f * s);

            float w = 420f * s, x = Screen.width - w - 16f * s, y = 16f * s, line = 22f * s;
            var r = new Rect(x, y, w, 430f * s);
            GUI.DrawTexture(r, back);
            float tx = x + 12f * s, ty = y + 10f * s, tw = w - 24f * s;

            bool live = Academy.IsInitialized && Academy.Instance.IsCommunicatorOn;
            GUI.Label(new Rect(tx, ty, tw, 28f * s), "RL TRAINING ARENA", title); ty += 30f * s;
            GUI.Label(new Rect(tx, ty, tw, line), live ? "<color=#7CFC00>Connected to trainer: learning live (PPO)</color>"
                                                      : "Trained model running (inference, no trainer)", text); ty += line;
            GUI.Label(new Rect(tx, ty, tw, line), $"{arenas.Length} arenas: RL enemy vs scripted opponent, 1v1", text); ty += line * 1.4f;

            float n = Mathf.Max(1, episodes);
            GUI.Label(new Rect(tx, ty, tw, line), $"Episodes finished: <b>{episodes}</b>", text); ty += line;
            GUI.Label(new Rect(tx, ty, tw, line), $"RL wins: <b>{won / n:P0}</b>   deaths: {died / n:P0}   timeouts: {timedOut / n:P0}", text); ty += line;
            GUI.Label(new Rect(tx, ty, tw, line), $"Hit accuracy: <b>{(shots > 0 ? (float)hits / shots : 0f):P0}</b>  ({hits}/{shots} shots)", text); ty += line;
            GUI.Label(new Rect(tx, ty, tw, line), $"Avg damage dealt {damageDealt / n:0.00}   taken {damageTaken / n:0.00} (x max HP)", text); ty += line * 1.4f;

            string where = view < 0 ? "Overview (all arenas)" : arenas[view].name;
            GUI.Label(new Rect(tx, ty, tw, line), $"Camera: <b>{where}</b>     Speed: <b>{Speeds[speedIndex]}x</b>", text); ty += line + 6f * s;

            float bw = (tw - 12f * s) / 3f, bh = 34f * s;
            if (GUI.Button(new Rect(tx, ty, bw, bh), "< Prev", button)) Step(-1);
            if (GUI.Button(new Rect(tx + bw + 6f * s, ty, bw, bh), "Overview", button)) view = -1;
            if (GUI.Button(new Rect(tx + 2f * (bw + 6f * s), ty, bw, bh), "Next >", button)) Step(1);
            ty += bh + 6f * s;
            if (GUI.Button(new Rect(tx, ty, bw, bh), $"Speed {Speeds[speedIndex]}x", button)) SetSpeed(speedIndex + 1);
            if (GUI.Button(new Rect(tx + 2f * (bw + 6f * s), ty, bw, bh), "Quit", button)) Quit();
            ty += bh + 8f * s;
            GUI.Label(new Rect(tx, ty, tw, line * 2f), "Tab / arrows: arenas   O: overview   Space: speed   Esc: quit", text);
        }
    }
}
