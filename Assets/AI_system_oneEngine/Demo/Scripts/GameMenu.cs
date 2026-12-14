using UnityEngine;
using UnityEngine.SceneManagement;

namespace OneEngine.HybridAI.Demo
{
    /// <summary>
    /// Start menu (Play / Quit) and pause menu on Esc (Resume / Restart / Quit). Pauses time and audio while open.
    /// The demo player and spawner ignore input while a menu is open.
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Demo/Game Menu")]
    public class GameMenu : MonoBehaviour
    {
        [SerializeField] string title = "TACTICA";
        [SerializeField] string subtitle = "Hybrid enemy AI with a reinforcement-learning combat brain";
        [SerializeField] bool showStartMenu = true;

        enum State { Start, Playing, Paused }

        const string Controls =
            "WASD move    Mouse look    Shift sprint    Ctrl crouch    Space jump\n" +
            "Left click fire    R reload    V first / third person\n" +
            "E press a spawn button    1-4 spawn    K clear spawned    F RL / scripted\n" +
            "Esc pause";

        static bool skipStartOnce; // Restart goes straight back into the game
        public static GameMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.state != State.Playing;

        State state = State.Playing;
        GUIStyle titleStyle, textStyle, button;
        Texture2D dim, panel, red, redHover, redDown;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            foreach (var t in new[] { dim, panel, red, redHover, redDown }) if (t != null) Destroy(t);
        }

        void Start() // after the player's OnEnable, which locks the cursor
        {
            if (showStartMenu && !skipStartOnce) Open(State.Start);
            else Close();
            skipStartOnce = false;
        }

        void Update()
        {
            if (!DemoInput.Pressed(KeyCode.Escape)) return;
            if (state == State.Playing) Open(State.Paused);
            else if (state == State.Paused) Close();
        }

        void Open(State s)
        {
            state = s;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Close()
        {
            state = State.Playing;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Restart()
        {
            skipStartOnce = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            // In the editor the scene need not be in Build Settings.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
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
            if (state == State.Playing) return;
            GUI.depth = -100; // above the HUD and debug overlays
            float s = Screen.height / 1080f;
            if (button == null) MakeStyles();
            titleStyle.fontSize = Mathf.RoundToInt(72f * s);
            textStyle.fontSize = Mathf.RoundToInt(18f * s);
            button.fontSize = Mathf.RoundToInt(24f * s);

            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), dim);
            float w = 760f * s, h = (state == State.Start ? 560f : 600f) * s;
            var r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.DrawTexture(r, panel);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 6f * s), red);

            float y = r.y + 30f * s;
            GUI.Label(new Rect(r.x, y, w, 90f * s), state == State.Start ? title : "PAUSED", titleStyle);
            y += 92f * s;
            if (state == State.Start) GUI.Label(new Rect(r.x, y, w, 30f * s), subtitle, textStyle);
            y += 50f * s;

            float bw = 320f * s, bh = 56f * s, bx = r.x + (w - bw) * 0.5f;
            if (state == State.Start)
            {
                if (GUI.Button(new Rect(bx, y, bw, bh), "PLAY", button)) Close();
                y += bh + 14f * s;
            }
            else
            {
                if (GUI.Button(new Rect(bx, y, bw, bh), "RESUME", button)) Close();
                y += bh + 14f * s;
                if (GUI.Button(new Rect(bx, y, bw, bh), "RESTART", button)) Restart();
                y += bh + 14f * s;
            }
            if (GUI.Button(new Rect(bx, y, bw, bh), "QUIT", button)) Quit();
            y += bh + 30f * s;
            GUI.Label(new Rect(r.x + 20f * s, y, w - 40f * s, r.yMax - y - 16f * s), Controls, textStyle);
        }

        void MakeStyles()
        {
            dim = Solid(new Color(0f, 0f, 0f, 0.55f));
            panel = Solid(new Color(0.07f, 0.07f, 0.08f, 0.94f));
            red = Solid(new Color(0.72f, 0.1f, 0.1f));
            redHover = Solid(new Color(0.88f, 0.18f, 0.16f));
            redDown = Solid(new Color(0.5f, 0.05f, 0.05f));
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = Color.white;
            textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = true };
            textStyle.normal.textColor = new Color(0.85f, 0.85f, 0.88f);
            button = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            button.normal.background = red; button.hover.background = redHover; button.active.background = redDown;
            button.normal.textColor = button.hover.textColor = button.active.textColor = Color.white;
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
