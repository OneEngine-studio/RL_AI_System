using System;

namespace OneEngine.HybridAI.BehaviorTree
{
    public enum BTStatus { Running, Success, Failure }

    /// <summary>Minimal code-built behaviour tree node. Composites remember the running child between ticks.</summary>
    public abstract class BTNode
    {
        public abstract BTStatus Tick();
        /// <summary>Called when the tree is abandoned or restarted.</summary>
        public virtual void Reset() { }
    }

    /// <summary>Runs children in order; fails on the first failure.</summary>
    public sealed class Sequence : BTNode
    {
        readonly BTNode[] children;
        int current;

        public Sequence(params BTNode[] children) { this.children = children; }

        public override BTStatus Tick()
        {
            while (current < children.Length)
            {
                var status = children[current].Tick();
                if (status == BTStatus.Running) return status;
                if (status == BTStatus.Failure) { Reset(); return status; }
                current++;
            }
            Reset();
            return BTStatus.Success;
        }

        public override void Reset()
        {
            current = 0;
            foreach (var c in children) c.Reset();
        }
    }

    /// <summary>Runs children in order; succeeds on the first success.</summary>
    public sealed class Selector : BTNode
    {
        readonly BTNode[] children;
        int current;

        public Selector(params BTNode[] children) { this.children = children; }

        public override BTStatus Tick()
        {
            while (current < children.Length)
            {
                var status = children[current].Tick();
                if (status == BTStatus.Running) return status;
                if (status == BTStatus.Success) { Reset(); return status; }
                current++;
            }
            Reset();
            return BTStatus.Failure;
        }

        public override void Reset()
        {
            current = 0;
            foreach (var c in children) c.Reset();
        }
    }

    public sealed class Condition : BTNode
    {
        readonly Func<bool> predicate;
        public Condition(Func<bool> predicate) { this.predicate = predicate; }
        public override BTStatus Tick() => predicate() ? BTStatus.Success : BTStatus.Failure;
    }

    /// <summary>Leaf that runs a delegate each tick. <paramref name="onReset"/> clears any state the delegate keeps.</summary>
    public sealed class Do : BTNode
    {
        readonly Func<BTStatus> action;
        readonly Action onReset;

        public Do(Func<BTStatus> action, Action onReset = null) { this.action = action; this.onReset = onReset; }
        public override BTStatus Tick() => action();
        public override void Reset() => onReset?.Invoke();
    }

    public sealed class Wait : BTNode
    {
        readonly float seconds;
        readonly Func<float> clock;
        float until = -1f;

        public Wait(float seconds, Func<float> clock) { this.seconds = seconds; this.clock = clock; }

        public override BTStatus Tick()
        {
            float now = clock();
            if (until < 0f) until = now + seconds;
            if (now < until) return BTStatus.Running;
            until = -1f;
            return BTStatus.Success;
        }

        public override void Reset() => until = -1f;
    }
}
