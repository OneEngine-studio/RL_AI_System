using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>Turns sight and sound into blackboard knowledge for one agent. Driven by PerceptionSystem and SoundStimulusBus.</summary>
    public sealed class Perceiver
    {
        readonly AIBrain brain;
        float lastTickTime = -1f;

        public Perceiver(AIBrain brain) { this.brain = brain; }

        Blackboard Bb => brain.Blackboard;
        PerceptionSettings Settings => brain.Archetype.Perception;

        /// <summary>One vision update. <paramref name="rate"/> is the meter gain while <paramref name="visible"/>.</summary>
        public void Integrate(ITargetable target, bool visible, float rate, float now)
        {
            float dt = lastTickTime < 0f ? 0f : now - lastTickTime;
            lastTickTime = now;
            var bb = Bb;
            var s = Settings;
            if (target != null) bb.Target = target;

            if (visible && target != null)
            {
                bb.Awareness = Mathf.Min(1f, bb.Awareness + rate * dt);
                if (bb.Awareness >= 1f) bb.TargetDetected = true;
                if (bb.TargetDetected)
                {
                    bb.LastKnownPosition = target.AimPoint;
                    bb.LastKnownVelocity = target.Velocity;
                    bb.LastSeenTime = now;
                    bb.HasInvestigatePoint = false;
                }
                else if (bb.Awareness >= s.SuspicionThreshold)
                {
                    bb.HasInvestigatePoint = true; // glimpsed something: go and look
                    bb.InvestigatePoint = target.AimPoint;
                }
                bb.TargetVisible = bb.TargetDetected;
                return;
            }

            bb.TargetVisible = false;
            if (!bb.TargetDetected)
            {
                bb.Awareness = Mathf.Max(0f, bb.Awareness - s.DecayRate * dt);
            }
            else if (now - bb.LastSeenTime > brain.Archetype.MemorySeconds)
            {
                // Lost them: drop back to suspicion and search the last known position.
                bb.TargetDetected = false;
                bb.Awareness = s.SuspicionThreshold;
                bb.HasInvestigatePoint = true;
                bb.InvestigatePoint = bb.LastKnownPosition;
            }
        }

        public void Hear(in Stimulus stimulus)
        {
            var bb = Bb;
            bool fromTarget = bb.Target is Component tc && tc != null && stimulus.Source != null
                              && stimulus.Source.transform.root == tc.transform.root;
            if (bb.TargetDetected)
            {
                if (fromTarget) bb.LastKnownPosition = stimulus.Position; // tracking by ear
                return;
            }
            float bump = stimulus.Type == StimulusType.Gunshot ? 0.2f : 0f;
            bb.Awareness = Mathf.Max(bb.Awareness, Mathf.Min(0.99f, Settings.SuspicionThreshold + bump));
            bb.HasInvestigatePoint = true;
            bb.InvestigatePoint = stimulus.Position;
        }

        /// <summary>Instant full detection, e.g. when shot by the target.</summary>
        public void ForceDetect(ITargetable target, Vector3 position, float now)
        {
            var bb = Bb;
            bb.Target = target;
            bb.Awareness = 1f;
            bb.TargetDetected = true;
            bb.LastKnownPosition = position;
            bb.LastSeenTime = now;
            bb.HasInvestigatePoint = false;
        }

        /// <summary>A squadmate's sighting: detected, but line of sight stays this agent's own.</summary>
        public void ShareKnowledge(ITargetable target, Vector3 position, float seenTime)
        {
            var bb = Bb;
            bb.Target = target;
            bb.Awareness = 1f;
            bb.TargetDetected = true;
            bb.LastKnownPosition = position;
            bb.LastSeenTime = Mathf.Max(bb.LastSeenTime, seenTime);
            bb.HasInvestigatePoint = false;
        }

        public void Forget()
        {
            var bb = Bb;
            bb.Target = null;
            bb.TargetDetected = false;
            bb.TargetVisible = false;
            bb.Awareness = 0f;
        }
    }
}
