using NUnit.Framework;
using OneEngine.HybridAI.BehaviorTree;

namespace OneEngine.HybridAI.Tests
{
    public class BehaviorTreeTests
    {
        [Test]
        public void Sequence_ResumesRunningChild_AndSucceedsWhenAllSucceed()
        {
            int firstRuns = 0, secondTicks = 0;
            var seq = new Sequence(
                new Do(() => { firstRuns++; return BTStatus.Success; }),
                new Do(() => ++secondTicks < 2 ? BTStatus.Running : BTStatus.Success));
            Assert.AreEqual(BTStatus.Running, seq.Tick());
            Assert.AreEqual(BTStatus.Success, seq.Tick());
            Assert.AreEqual(1, firstRuns, "first child must not re-run while the second is running");
        }

        [Test]
        public void Selector_FallsThroughFailures()
        {
            var sel = new Selector(new Condition(() => false), new Do(() => BTStatus.Success));
            Assert.AreEqual(BTStatus.Success, sel.Tick());
            Assert.AreEqual(BTStatus.Failure, new Selector(new Condition(() => false)).Tick());
        }

        [Test]
        public void Wait_SucceedsAfterDuration()
        {
            float now = 0f;
            var wait = new Wait(1f, () => now);
            Assert.AreEqual(BTStatus.Running, wait.Tick());
            now = 1.01f;
            Assert.AreEqual(BTStatus.Success, wait.Tick());
        }
    }
}
