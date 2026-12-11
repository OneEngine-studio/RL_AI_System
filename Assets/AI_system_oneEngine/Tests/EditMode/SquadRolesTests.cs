using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace OneEngine.HybridAI.Tests
{
    public class SquadRolesTests
    {
        static readonly RoleAffinity Grunt = new RoleAffinity { Rusher = 0.5f, Suppressor = 0.6f, Flanker = 0.5f, Sniper = 0.2f };
        static readonly RoleAffinity Marksman = new RoleAffinity { Rusher = 0.1f, Suppressor = 0.4f, Flanker = 0.2f, Sniper = 0.9f };

        static SquadRole[] Assign(params RoleCandidate[] c)
        {
            var result = new SquadRole[c.Length];
            SquadRoles.Assign(c, result);
            return result;
        }

        static RoleCandidate C(RoleAffinity a, float health = 1f, SquadRole current = SquadRole.None) =>
            new RoleCandidate { Affinity = a, Health01 = health, Current = current };

        static int Count(SquadRole[] roles, SquadRole r) => roles.Count(x => x == r);

        [Test]
        public void Alone_HasNoRole() => Assert.AreEqual(SquadRole.None, Assign(C(Grunt))[0]);

        [Test]
        public void FourGrunts_GetSuppressorFlankerRusher_NoSniper()
        {
            var roles = Assign(C(Grunt), C(Grunt), C(Grunt), C(Grunt));
            Assert.AreEqual(1, Count(roles, SquadRole.Suppressor));
            Assert.AreEqual(1, Count(roles, SquadRole.Flanker));
            Assert.AreEqual(1, Count(roles, SquadRole.Rusher));
            Assert.AreEqual(0, Count(roles, SquadRole.Sniper), "grunt sniper affinity is below the minimum");
        }

        [Test]
        public void AtMostOneSniper_AndItIsTheMarksman()
        {
            var roles = Assign(C(Grunt), C(Marksman), C(Marksman), C(Grunt), C(Grunt), C(Grunt));
            Assert.AreEqual(1, Count(roles, SquadRole.Sniper));
            Assert.AreEqual(2, Count(roles, SquadRole.Flanker), "six members get two flankers");
            Assert.IsTrue(roles[1] == SquadRole.Sniper || roles[2] == SquadRole.Sniper);
        }

        [Test]
        public void WoundedMember_IsNotSentToRush()
        {
            var roles = Assign(C(Grunt, 0.2f), C(Grunt), C(Grunt), C(Grunt));
            Assert.AreNotEqual(SquadRole.Rusher, roles[0]);
            Assert.AreNotEqual(SquadRole.Flanker, roles[0]);
        }

        [Test]
        public void SmallHealthDifference_DoesNotSwapRoles()
        {
            var roles = Assign(C(Grunt, 0.9f, SquadRole.Flanker), C(Grunt, 1f), C(Grunt, 1f, SquadRole.Suppressor), C(Grunt, 1f, SquadRole.Rusher));
            Assert.AreEqual(SquadRole.Flanker, roles[0]);
            Assert.AreEqual(SquadRole.Suppressor, roles[2]);
            Assert.AreEqual(SquadRole.Rusher, roles[3]);
            // ...but a badly wounded flanker hands the role over.
            Assert.AreNotEqual(SquadRole.Flanker, Assign(C(Grunt, 0.2f, SquadRole.Flanker), C(Grunt), C(Grunt), C(Grunt))[0]);
        }

        [Test]
        public void Crowding_LowersPositionScore()
        {
            var q = new PositionQuery();
            var free = new CandidateFacts { TargetDistance = 12f, LineOfSight = true };
            var crowded = free;
            crowded.Crowding = 1f;
            Assert.Less(EnvironmentQuery.Score(q, crowded), EnvironmentQuery.Score(q, free));
        }
    }
}
