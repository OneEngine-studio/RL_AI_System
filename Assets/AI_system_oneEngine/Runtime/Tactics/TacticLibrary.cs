using System.Collections.Generic;
using OneEngine.HybridAI.BehaviorTree;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>Builds the behaviour tree that runs each tactic. Trees set movement and blackboard intent; combat micro runs in AIBrain.</summary>
    public static class TacticLibrary
    {
        public static Dictionary<TacticType, BTNode> Build(AIBrain brain) => new Dictionary<TacticType, BTNode>
        {
            { TacticType.Patrol, Patrol(brain) },
            { TacticType.Investigate, Investigate(brain) },
            { TacticType.Engage, Engage(brain) },
        };

        const float GiveUpSeconds = 15f; // unreachable destination

        static BTNode Patrol(AIBrain b)
        {
            bool hasDest = false;
            Vector3 dest = default;
            float started = 0f;
            return new Sequence(
                new Do(() =>
                {
                    if (!hasDest) { dest = b.NextPatrolPoint(); hasDest = true; started = Time.time; }
                    b.Controller.MoveTo(dest, b.Archetype.WalkSpeed);
                    if (!b.Arrived(dest, 0.75f) && Time.time - started < GiveUpSeconds) return BTStatus.Running;
                    hasDest = false;
                    return BTStatus.Success;
                }, () => hasDest = false),
                new Wait(b.Archetype.PatrolPause, AIBrain.Clock));
        }

        static BTNode Investigate(AIBrain b)
        {
            var bb = b.Blackboard;
            float started = 0f, lookUntil = -1f;
            Vector3 lookForward = Vector3.forward;
            return new Sequence(
                new Do(() =>
                {
                    if (!bb.HasInvestigatePoint) return BTStatus.Failure;
                    if (started <= 0f) started = Time.time;
                    b.Controller.MoveTo(bb.InvestigatePoint, (b.Archetype.WalkSpeed + b.Archetype.RunSpeed) * 0.5f);
                    if (!b.Arrived(bb.InvestigatePoint, 1.5f) && Time.time - started < GiveUpSeconds) return BTStatus.Running;
                    return BTStatus.Success;
                }, () => started = 0f),
                new Do(() =>
                {
                    if (lookUntil < 0f) { lookUntil = Time.time + 3f; lookForward = b.transform.forward; b.Controller.Stop(); }
                    float sweep = Mathf.Sin((lookUntil - Time.time) * 2f) * 80f; // look left and right
                    b.Controller.AimAt(b.EyePosition + Quaternion.Euler(0f, sweep, 0f) * lookForward * 5f, b.Archetype.TurnRate * 0.5f);
                    return Time.time < lookUntil ? BTStatus.Running : BTStatus.Success;
                }, () => lookUntil = -1f),
                new Do(() => { bb.HasInvestigatePoint = false; return BTStatus.Success; }));
        }

        static BTNode Engage(AIBrain b)
        {
            var bb = b.Blackboard;
            bool anchored = false;
            return new Do(() =>
            {
                bb.FireAllowed = true;
                bb.LeashRadius = b.Archetype.LeashRadius;
                float dist = Vector3.Distance(b.Position, bb.LastKnownPosition);
                if (!bb.TargetVisible || dist > b.Archetype.PreferredRange * 1.3f)
                {
                    bb.MoveGoal = bb.LastKnownPosition; // close in / chase
                    anchored = false;
                }
                else if (!anchored)
                {
                    bb.MoveGoal = b.Position; // in range with sight: hold here and let micro strafe
                    anchored = true;
                }
                return BTStatus.Running;
            }, () => { anchored = false; bb.FireAllowed = false; });
        }
    }
}
