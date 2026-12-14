using System.Collections.Generic;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using UnityEngine;

namespace OneEngine.HybridAI.ML
{
    /// <summary>
    /// On-screen view of the RL combat policy (demo / teaching). Left side: the trained network for the enemy nearest the camera,
    /// showing its real inputs, hidden-neuron activations and action outputs. Edges are weight x activation
    /// (green = pushes up, red = pushes down). Below it: a game log of AI events.
    /// Optionally gives every enemy in the scene the RL policy, so scripted demo scenes run the model.
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Policy Network View (RL demo)")]
    public class PolicyNetworkView : MonoBehaviour
    {
        // Tensor indices in an ML-Agents 4 PPO export (2 hidden layers): normalised input, hidden 1/2 after Swish,
        // deterministic continuous actions, and the three discrete heads' softmax.
        const int NormIn = 20, Hidden1 = 44, Hidden2 = 50, ContOut = 91, Fire = 97, Crouch = 99, Reload = 101;
        const int W1 = 39, W2 = 45, WCont = 51, WFire = 55, WCrouch = 59, WReload = 63;
        const int Shown = 16, LogLines = 10;

        [Tooltip("The trained .onnx (e.g. Demo/Models/CombatMicro_v2_1M).")]
        [SerializeField] ModelAsset model;
        [Tooltip("Add the RL agent with this model to every enemy that has none.")]
        [SerializeField] bool useModelOnAllEnemies = true;
        [SerializeField] bool showNetwork = true, showLog = true;
        [Tooltip("Unlit vertex-colour material for the lines (e.g. shader Hidden/Internal-Colored). Assign it so player builds include the shader.")]
        [SerializeField] Material lineMaterial;

        static readonly string[] OutputNames =
            { "move X", "move Z", "lead", "aim yaw", "aim pitch", "no fire", "tap", "burst", "stand", "crouch", "no reload", "reload" };
        static readonly (int first, string name)[] InputGroups =
            { (0, "self"), (7, "target"), (17, "aim"), (19, "tactic"), (29, "danger"), (33, "walls") };

        Worker worker;
        Tensor<float> input, masks;
        float[] w1, w2, wCont, wFire, wCrouch, wReload;
        int obsSize, hiddenSize;
        readonly float[] stacked = new float[CombatMicroAgent.ObservationSize * CombatMicroAgent.StackedObservations];
        float[] normIn, h1, h2, cont, fire, crouch, reload;
        bool hasActivations;

        CombatMicroAgent watched;
        float nextPick;
        readonly List<(float time, string text)> log = new List<(float, string)>();
        readonly HashSet<AIBrain> hooked = new HashSet<AIBrain>();
        Material lineMat;
        GUIStyle small, title;

        void Start()
        {
            Log("Game started");
            if (model == null) { Log("No model assigned: network view off, enemies stay scripted"); return; }
            var m = ModelLoader.Load(model);
            foreach (var c in m.constants)
            {
                if (c.index == W1) { w1 = c.weights.ToArray<float>(c.shape.length); obsSize = c.shape[0]; hiddenSize = c.shape[1]; }
                else if (c.index == W2) w2 = c.weights.ToArray<float>(c.shape.length);
                else if (c.index == WCont) wCont = c.weights.ToArray<float>(c.shape.length);
                else if (c.index == WFire) wFire = c.weights.ToArray<float>(c.shape.length);
                else if (c.index == WCrouch) wCrouch = c.weights.ToArray<float>(c.shape.length);
                else if (c.index == WReload) wReload = c.weights.ToArray<float>(c.shape.length);
            }
            if (w1 == null || w2 == null || wCont == null || wFire == null || wCrouch == null || wReload == null)
            { Log("Model layout not recognised (needs 2 hidden layers, ML-Agents 4 export): view off"); model = null; return; }
            if (obsSize != stacked.Length) { Log($"Model expects {obsSize} inputs, agent sends {stacked.Length}: view off"); model = null; return; }
            m.AddOutput("norm_in", NormIn); m.AddOutput("h1", Hidden1); m.AddOutput("h2", Hidden2);
            m.AddOutput("fire_p", Fire); m.AddOutput("crouch_p", Crouch); m.AddOutput("reload_p", Reload);
            worker = new Worker(m, BackendType.CPU);
            input = new Tensor<float>(new TensorShape(1, obsSize));
            int maskSize = 0;
            foreach (int b in MicroActionCodec.BranchSizes) maskSize += b;
            var ones = new float[maskSize];
            for (int i = 0; i < maskSize; i++) ones[i] = 1f; // view shows the network's raw preference, before action masks
            masks = new Tensor<float>(new TensorShape(1, maskSize), ones);
            Log($"Loaded RL model '{model.name}': {obsSize} inputs -> {hiddenSize} -> {hiddenSize} -> 5 continuous + 3 discrete actions (CPU)");
        }

        void OnDestroy()
        {
            Watch(null);
            foreach (var b in hooked) if (b != null) Unhook(b);
            worker?.Dispose(); input?.Dispose(); masks?.Dispose();
            if (lineMat != null) Destroy(lineMat);
        }

        void OnEnable() => SquadCoordinator.CalloutRaised += OnCallout;
        void OnDisable() => SquadCoordinator.CalloutRaised -= OnCallout;

        void Update()
        {
            if (Time.time < nextPick) return;
            nextPick = Time.time + 1f;
            var brains = AIManager.Brains;
            for (int i = 0; i < brains.Count; i++)
            {
                var b = brains[i];
                if (hooked.Add(b)) Hook(b);
                if (useModelOnAllEnemies && model != null && b.GetComponent<CombatMicroAgent>() == null)
                {
                    CombatMicroAgent.AddTo(b.gameObject, CombatMicroAgent.DefaultBehaviorName, model, BehaviorType.InferenceOnly);
                    Log($"{b.name}: RL policy on");
                }
            }
            hooked.RemoveWhere(b => b == null);
            if (worker != null) Watch(Nearest());
        }

        CombatMicroAgent Nearest()
        {
            var cam = Camera.main;
            Vector3 from = cam != null ? cam.transform.position : Vector3.zero;
            CombatMicroAgent best = null;
            float bestD = float.MaxValue;
            var brains = AIManager.Brains;
            for (int i = 0; i < brains.Count; i++)
            {
                var b = brains[i];
                if (b.Health != null && b.Health.IsDead) continue;
                var a = b.GetComponent<CombatMicroAgent>();
                if (a == null || !a.isActiveAndEnabled) continue;
                float d = (b.Position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = a; }
            }
            return best;
        }

        void Watch(CombatMicroAgent a)
        {
            if (a == watched) return;
            if (watched != null) watched.ObservationsCollected -= OnObservations;
            watched = a;
            hasActivations = false;
            System.Array.Clear(stacked, 0, stacked.Length);
            if (a == null) return;
            a.ObservationsCollected += OnObservations;
            Log($"Network view: watching {a.name}");
        }

        void OnObservations(CombatMicroAgent a)
        {
            // Rebuild ML-Agents' stacked input: oldest frame first, newest last.
            int n = CombatMicroAgent.ObservationSize;
            System.Array.Copy(stacked, n, stacked, 0, stacked.Length - n);
            var o = a.Observations;
            for (int i = 0; i < n; i++) stacked[stacked.Length - n + i] = o[i];

            input.Upload(stacked);
            worker.SetInput("obs_0", input);
            worker.SetInput("action_masks", masks);
            worker.Schedule();
            // shortcut: synchronous readback allocates a few small arrays per decision (10 Hz, one enemy); fine for a debug view
            normIn = Read("norm_in"); h1 = Read("h1"); h2 = Read("h2");
            cont = Read("deterministic_continuous_actions");
            fire = Read("fire_p"); crouch = Read("crouch_p"); reload = Read("reload_p");
            hasActivations = true;
        }

        float[] Read(string name) => (worker.PeekOutput(name) as Tensor<float>).DownloadToArray();

        // ---- game log ----

        void Hook(AIBrain b)
        {
            b.TacticChanged += OnTactic;
            if (b.TryGetComponent<Health>(out var h)) h.Died += () => Log($"{b.name} was killed");
        }

        void Unhook(AIBrain b) => b.TacticChanged -= OnTactic; // Died lambdas die with the enemy's Health

        void OnTactic(AIBrain b, TacticType t) => Log($"{b.name}: tactic -> {t}");
        void OnCallout(AIBrain b, CalloutType type, string text) => Log($"{b.name} (squad): \"{text}\"");

        void Log(string text)
        {
            log.Add((Time.time, text));
            if (log.Count > LogLines) log.RemoveAt(0);
        }

        // ---- drawing ----

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float s = Screen.height / 1080f;
            if (small == null)
            {
                small = new GUIStyle(GUI.skin.label) { richText = false, wordWrap = false };
                title = new GUIStyle(small) { fontStyle = FontStyle.Bold };
            }
            small.fontSize = Mathf.RoundToInt(13 * s);
            title.fontSize = Mathf.RoundToInt(15 * s);
            float y = 16f * s;
            if (showNetwork && worker != null) { var r = new Rect(16f * s, y, 530f * s, 600f * s); DrawNetwork(r, s); y = r.yMax + 8f * s; }
            if (showLog) DrawLog(new Rect(16f * s, y, 530f * s, (LogLines + 1) * 19f * s + 12f * s), s);
        }

        void DrawLog(Rect r, float s)
        {
            Box(r);
            GUI.Label(new Rect(r.x + 10f * s, r.y + 6f * s, r.width, 20f * s), "AI log", title);
            for (int i = 0; i < log.Count; i++)
                GUI.Label(new Rect(r.x + 10f * s, r.y + (26f + i * 19f) * s, r.width - 20f * s, 19f * s), $"[{log[i].time,6:0.0}s] {log[i].text}", small);
        }

        void DrawNetwork(Rect r, float s)
        {
            Box(r);
            string who = watched != null ? watched.name : "no RL enemy alive";
            GUI.Label(new Rect(r.x + 10f * s, r.y + 6f * s, r.width, 20f * s), $"RL policy network: {who}", title);
            GUI.Label(new Rect(r.x + 10f * s, r.y + 26f * s, r.width, 18f * s),
                $"{CombatMicroAgent.ObservationSize} inputs (newest frame)  |  {Shown} of {hiddenSize} neurons per layer  |  12 outputs", small);
            if (!hasActivations) return;

            float top = r.y + 58f * s, bottom = r.yMax - 14f * s;
            float xIn = r.x + 70f * s, xH1 = r.x + 195f * s, xH2 = r.x + 310f * s, xOut = r.x + 385f * s;
            int nIn = CombatMicroAgent.ObservationSize, off = obsSize - nIn, nOut = OutputNames.Length, stride = hiddenSize / Shown;

            // Node values for display (0..1 brightness)
            var vIn = new float[nIn];
            for (int i = 0; i < nIn; i++) vIn[i] = 0.5f + 0.5f * Mathf.Clamp(stacked[off + i], -1f, 1f);
            float m1 = MaxAbs(h1, stride), m2 = MaxAbs(h2, stride);
            var vOut = new float[nOut];
            for (int k = 0; k < 5; k++) vOut[k] = 0.5f + 0.5f * Mathf.Clamp(cont[k], -1f, 1f);
            for (int k = 0; k < 3; k++) vOut[5 + k] = fire[k];
            for (int k = 0; k < 2; k++) { vOut[8 + k] = crouch[k]; vOut[10 + k] = reload[k]; }

            if (!BeginGL()) return;
            GL.Begin(GL.LINES);
            // input -> hidden 1 (contribution = weight x normalised input)
            float c1 = 1e-6f, c2 = 1e-6f, c3 = 1e-6f;
            for (int i = 0; i < nIn; i++) for (int j = 0; j < Shown; j++) c1 = Mathf.Max(c1, Mathf.Abs(w1[(off + i) * hiddenSize + j * stride] * normIn[off + i]));
            for (int i = 0; i < Shown; i++) for (int j = 0; j < Shown; j++) c2 = Mathf.Max(c2, Mathf.Abs(w2[i * stride * hiddenSize + j * stride] * h1[i * stride]));
            for (int i = 0; i < Shown; i++) for (int k = 0; k < nOut; k++) c3 = Mathf.Max(c3, Mathf.Abs(OutWeight(i * stride, k) * h2[i * stride]));
            for (int i = 0; i < nIn; i++) for (int j = 0; j < Shown; j++)
                Edge(xIn, Y(i, nIn, top, bottom), xH1, Y(j, Shown, top, bottom), w1[(off + i) * hiddenSize + j * stride] * normIn[off + i] / c1);
            for (int i = 0; i < Shown; i++) for (int j = 0; j < Shown; j++)
                Edge(xH1, Y(i, Shown, top, bottom), xH2, Y(j, Shown, top, bottom), w2[i * stride * hiddenSize + j * stride] * h1[i * stride] / c2);
            for (int i = 0; i < Shown; i++) for (int k = 0; k < nOut; k++)
                Edge(xH2, Y(i, Shown, top, bottom), xOut, Y(k, nOut, top, bottom), OutWeight(i * stride, k) * h2[i * stride] / c3);
            GL.End();

            GL.Begin(GL.TRIANGLES);
            float rIn = 4.5f * s, rH = 7f * s, rOut = 7f * s;
            for (int i = 0; i < nIn; i++) Node(xIn, Y(i, nIn, top, bottom), rIn, vIn[i]);
            for (int j = 0; j < Shown; j++) Node(xH1, Y(j, Shown, top, bottom), rH, Mathf.Clamp01(h1[j * stride] / m1 * 0.5f + 0.5f));
            for (int j = 0; j < Shown; j++) Node(xH2, Y(j, Shown, top, bottom), rH, Mathf.Clamp01(h2[j * stride] / m2 * 0.5f + 0.5f));
            for (int k = 0; k < nOut; k++) Node(xOut, Y(k, nOut, top, bottom), rOut, vOut[k]);
            GL.End();
            GL.PopMatrix();

            foreach (var g in InputGroups)
                GUI.Label(new Rect(r.x + 10f * s, Y(g.first, nIn, top, bottom) - 8f * s, 55f * s, 18f * s), g.name, small);
            for (int k = 0; k < nOut; k++)
                GUI.Label(new Rect(xOut + 11f * s, Y(k, nOut, top, bottom) - 9f * s, 125f * s, 18f * s), $"{OutputNames[k]} {OutValue(k)}", small);
            GUI.Label(new Rect(xH1 - 30f * s, bottom - 2f * s, 80f * s, 18f * s), "hidden 1", small);
            GUI.Label(new Rect(xH2 - 30f * s, bottom - 2f * s, 80f * s, 18f * s), "hidden 2", small);
        }

        string OutValue(int k) => k < 5 ? cont[k].ToString("+0.00;-0.00") : $"{100f * (k < 8 ? fire[k - 5] : k < 10 ? crouch[k - 8] : reload[k - 10]):0}%";

        float OutWeight(int h, int k)
        {
            if (k < 5) return wCont[h * 5 + k];
            if (k < 8) return wFire[h * 3 + k - 5];
            if (k < 10) return wCrouch[h * 2 + k - 8];
            return wReload[h * 2 + k - 10];
        }

        static float MaxAbs(float[] a, int stride)
        {
            float m = 1e-6f;
            for (int i = 0; i < a.Length; i += stride) m = Mathf.Max(m, Mathf.Abs(a[i]));
            return m;
        }

        static float Y(int i, int n, float top, float bottom) => top + (bottom - top) * (i + 0.5f) / n;

        static void Edge(float x0, float y0, float x1, float y1, float strength)
        {
            float a = Mathf.Clamp01(Mathf.Abs(strength));
            if (a < 0.04f) return; // skip near-zero contributions: keeps the view readable
            GL.Color(strength > 0f ? new Color(0.15f, 1f, 0.55f, a) : new Color(1f, 0.3f, 0.3f, a));
            GL.Vertex3(x0, y0, 0f);
            GL.Vertex3(x1, y1, 0f);
        }

        static void Node(float x, float y, float radius, float value)
        {
            Disc(x, y, radius + 1.5f, Color.white);
            float g = Mathf.Lerp(0.12f, 0.95f, value);
            Disc(x, y, radius, new Color(g, g, g, 1f));
        }

        static void Disc(float x, float y, float radius, Color c)
        {
            const int Segments = 14;
            GL.Color(c);
            for (int i = 0; i < Segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / Segments, a1 = (i + 1) * Mathf.PI * 2f / Segments;
                GL.Vertex3(x, y, 0f);
                GL.Vertex3(x + Mathf.Cos(a0) * radius, y + Mathf.Sin(a0) * radius, 0f);
                GL.Vertex3(x + Mathf.Cos(a1) * radius, y + Mathf.Sin(a1) * radius, 0f);
            }
        }

        void Box(Rect r)
        {
            if (!BeginGL()) return;
            GL.Begin(GL.QUADS);
            GL.Color(new Color(0.08f, 0.08f, 0.09f, 0.82f));
            GL.Vertex3(r.xMin, r.yMin, 0f); GL.Vertex3(r.xMax, r.yMin, 0f); GL.Vertex3(r.xMax, r.yMax, 0f); GL.Vertex3(r.xMin, r.yMax, 0f);
            GL.End();
            GL.PopMatrix();
        }

        bool BeginGL()
        {
            if (lineMat == null)
            {
                var shader = lineMaterial != null ? lineMaterial.shader : Shader.Find("Hidden/Internal-Colored");
                if (shader == null) { showNetwork = showLog = false; Debug.LogWarning("PolicyNetworkView: assign Line Material (shader missing in this build)."); return false; }
                lineMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                lineMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                lineMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                lineMat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                lineMat.SetInt("_ZWrite", 0);
                lineMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
            lineMat.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f); // GUI coordinates: y down
            return true;
        }
    }
}
