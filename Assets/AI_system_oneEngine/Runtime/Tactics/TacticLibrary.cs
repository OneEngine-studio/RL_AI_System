using System.Collections.Generic;
using OneEngine.HybridAI.BehaviorTree;
using UnityEngine;

namespace OneEngine.HybridAI
{
    /// <summary>
    /// Builds the behaviour tree that runs each tactic. Trees set movement and blackboard intent
    /// (MoveGoal, HoldPosition, FireAllowed, WantsCrouch); aiming and trigger pulls run in AIBrain's micro layer.
    /// </summary>
    public static class TacticLibrary
    {
        public static Dictionary<TacticType, BTNode> Build(AIBrain brain) => new Dictionary<TacticType, BTNode>
        {
            { TacticType.Patrol, Patrol(brain) },
            { TacticType.Investigate, Investigate(brain) },
            { TacticType.Engage, Engage(brain) },
            { TacticType.HoldCover, CoverOrEngage(brain) },
            { TacticType.Suppress, Suppress(brain) },
            { TacticType.Flank, Flank(brain) },
            { TacticType.Retreat, Retreat(brain) },
            { TacticType.SquadPush, SquadPush(brain) },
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
                bb.HoldPosition = false;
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

        /// <summary>Claim the best cover node, run to it, then alternate hidden (crouched / behind) and exposed (standing / peeking) phases.</summary>
        static BTNode HoldCover(AIBrain b)
        {
            var bb = b.Blackboard;
            bool claimed = false, exposed = false;
            float phaseUntil = 0f;
            return new Sequence(
                ClaimPosition(b, () => b.Archetype.CoverQuery, requireCover: true, () => claimed, v => claimed = v),
                MoveToClaim(b),
                new Do(() =>
                {
                    var registry = CoverRegistry.Active;
                    if (registry == null || bb.CoverIndex < 0 || bb.CoverIndex >= registry.Nodes.Count) return BTStatus.Failure;
                    var node = registry.Nodes[bb.CoverIndex];
                    if (node.ProtectionFrom(bb.LastKnownPosition) < 0.15f) return BTStatus.Failure; // flanked: find new cover

                    bb.InCover = true;
                    bool reloading = b.Weapon != null && b.Weapon.IsReloading;
                    if (Time.time >= phaseUntil)
                    {
                        exposed = !exposed && !reloading && bb.Suppression < 0.6f;
                        phaseUntil = Time.time + (exposed ? Random.Range(1.5f, 3f) : Random.Range(0.8f, 1.8f));
                    }
                    if (reloading) exposed = false;

                    bb.MoveGoal = exposed ? node.FirePosition : node.Position;
                    bb.WantsCrouch = node.Height == CoverHeight.Low && !exposed;
                    bb.FireAllowed = exposed;
                    bb.SuppressFire = exposed && bb.TimeSinceSeen(Time.time) < 3f; // keep their head down from cover
                    return BTStatus.Running;
                }, () => { exposed = false; phaseUntil = 0f; }));
        }

        /// <summary>HoldCover, falling back to open Engage for a couple of seconds whenever no usable cover is found.</summary>
        static BTNode CoverOrEngage(AIBrain b)
        {
            var cover = HoldCover(b);
            var engage = Engage(b);
            float retryAt = 0f;
            return new Do(() =>
            {
                if (Time.time >= retryAt)
                {
                    var status = cover.Tick();
                    if (status != BTStatus.Failure) return status;
                    retryAt = Time.time + 2f; // don't re-run the query every frame
                    engage.Reset();
                }
                return engage.Tick();
            }, () => { cover.Reset(); engage.Reset(); retryAt = 0f; });
        }

        /// <summary>Hold the current spot and fire at the last known position to pin the target.</summary>
        static BTNode Suppress(AIBrain b)
        {
            var bb = b.Blackboard;
            bool anchored = false;
            return new Do(() =>
            {
                if (!anchored) { bb.MoveGoal = b.Position; anchored = true; }
                bb.HoldPosition = true;
                bb.FireAllowed = true;
                bb.SuppressFire = true;
                return BTStatus.Running;
            }, () => anchored = false);
        }

        /// <summary>Run, holding fire, to a position off the target's facing; then hold until utility moves on.</summary>
        static BTNode Flank(AIBrain b)
        {
            var bb = b.Blackboard;
            bool claimed = false;
            return new Sequence(
                ClaimPosition(b, () => b.Archetype.FlankQuery, requireCover: false, () => claimed, v => claimed = v,
                              onFail: () => bb.LastFlankTime = Time.time),
                MoveToClaim(b),
                new Do(() =>
                {
                    bb.LastFlankTime = Time.time;
                    bb.FireAllowed = true;
                    return BTStatus.Running;
                }));
        }

        /// <summary>Fall back to protected cover far from the target, crouch, and only return fire.</summary>
        static BTNode Retreat(AIBrain b)
        {
            var bb = b.Blackboard;
            bool claimed = false;
            return new Sequence(
                ClaimPosition(b, () => b.Archetype.RetreatQuery, requireCover: false, () => claimed, v => claimed = v,
                              fallback: () =>
                              {
                                  // No retreat position found: just back away from the threat.
                                  Vector3 away = b.Position - bb.LastKnownPosition;
                                  away.y = 0f;
                                  Vector3 p = b.Position + away.normalized * 8f;
                                  return UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : b.Position;
                              }),
                MoveToClaim(b),
                new Do(() =>
                {
                    bb.InCover = bb.CoverIndex >= 0;
                    bb.WantsCrouch = true;
                    bb.FireAllowed = bb.TargetVisible;
                    return BTStatus.Running;
                }));
        }

        /// <summary>Close the distance at a run, firing whenever the target is in sight; strafe once close.</summary>
        static BTNode SquadPush(AIBrain b)
        {
            const float closeEnough = 5f;
            var bb = b.Blackboard;
            return new Do(() =>
            {
                bb.FireAllowed = true;
                bb.HoldPosition = false;
                bb.LeashRadius = b.Archetype.LeashRadius;
                bb.MoveGoal = Vector3.Distance(b.Position, bb.LastKnownPosition) > closeEnough ? bb.LastKnownPosition : b.Position;
                return BTStatus.Running;
            }, () => bb.FireAllowed = false);
        }

        /// <summary>Runs a position query once and stores the result in MoveGoal (and claims the cover node).</summary>
        static BTNode ClaimPosition(AIBrain b, System.Func<PositionQuery> query, bool requireCover,
                                    System.Func<bool> isClaimed, System.Action<bool> setClaimed, System.Action onFail = null,
                                    System.Func<Vector3> fallback = null)
        {
            var bb = b.Blackboard;
            return new Do(() =>
            {
                if (isClaimed()) return BTStatus.Success;
                if (!b.FindPosition(query(), out var best) || (requireCover && best.CoverIndex < 0))
                {
                    if (fallback == null)
                    {
                        onFail?.Invoke();
                        return BTStatus.Failure;
                    }
                    best = new QueryCandidate { Position = fallback(), CoverIndex = -1 };
                }
                bb.MoveGoal = best.Position;
                bb.CoverIndex = best.CoverIndex;
                if (best.CoverIndex >= 0) CoverRegistry.Active.Reserve(best.CoverIndex, b);
                setClaimed(true);
                return BTStatus.Success;
            }, () =>
            {
                setClaimed(false);
                bb.CoverIndex = -1;
                bb.InCover = false;
                if (CoverRegistry.Active != null) CoverRegistry.Active.Release(b);
            });
        }

        static BTNode MoveToClaim(AIBrain b)
        {
            var bb = b.Blackboard;
            float started = 0f;
            return new Do(() =>
            {
                if (started <= 0f) started = Time.time;
                bb.HoldPosition = true;
                bb.FireAllowed = bb.TargetVisible; // shoot on the move only if we can see them
                if (b.Arrived(bb.MoveGoal, 0.5f)) return BTStatus.Success;
                return Time.time - started < GiveUpSeconds ? BTStatus.Running : BTStatus.Failure;
            }, () => started = 0f);
        }
    }
}
