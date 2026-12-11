using System.IO;
using Unity.MLAgents.Policies;
using UnityEngine;

namespace OneEngine.HybridAI.ML.Training
{
    /// <summary>
    /// Tallies finished arena episodes and, after <see cref="episodes"/>, logs win rate, accuracy and damage taken
    /// and appends one CSV row. Run once with a model and once without (scripted heuristic) to compare.
    /// </summary>
    [AddComponentMenu("OneEngine/Hybrid AI/Training/Training Evaluator")]
    public class TrainingEvaluator : MonoBehaviour
    {
        [SerializeField, Min(1)] int episodes = 200;
        [Tooltip("Relative to the project folder (editor) or the player's working directory.")]
        [SerializeField] string csvPath = "results/evaluation.csv";
        [SerializeField, Min(0.1f)] float timeScale = 5f;

        int count, won, died, timedOut, shots, hits;
        float damageTaken;
        bool done;

        public bool Done => done;

        void OnEnable()
        {
            TrainingArena.EpisodeFinished += OnEpisode;
            Time.timeScale = timeScale;
        }

        void OnDisable()
        {
            TrainingArena.EpisodeFinished -= OnEpisode;
            Time.timeScale = 1f;
        }

        void OnEpisode(TrainingArena arena, TrainingArena.EpisodeResult r)
        {
            if (done) return;
            count++;
            if (r.Won) won++;
            else if (r.Died) died++;
            else timedOut++;
            shots += r.ShotsFired;
            hits += r.ShotsHit;
            damageTaken += r.DamageTaken;
            if (count >= episodes) Report(arena);
        }

        void Report(TrainingArena arena)
        {
            done = true;
            var bp = arena.Agent.GetComponent<BehaviorParameters>();
            string policy = bp.Model != null ? bp.Model.name : "scripted";
            float acc = shots > 0 ? (float)hits / shots : 0f;
            string row = $"{System.DateTime.Now:yyyy-MM-dd HH:mm},{policy},{count},{(float)won / count:0.000},{(float)died / count:0.000},{(float)timedOut / count:0.000},{acc:0.000},{damageTaken / count:0.000}";
            Debug.Log($"[Evaluation] {policy}: {count} episodes, win {(float)won / count:P0}, death {(float)died / count:P0}, timeout {(float)timedOut / count:P0}, accuracy {acc:P0}, damage taken {damageTaken / count:P0} per episode");
            string dir = Path.GetDirectoryName(csvPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (!File.Exists(csvPath)) File.WriteAllText(csvPath, "time,policy,episodes,win_rate,death_rate,timeout_rate,accuracy,damage_taken\n");
            File.AppendAllText(csvPath, row + "\n");
        }
    }
}
