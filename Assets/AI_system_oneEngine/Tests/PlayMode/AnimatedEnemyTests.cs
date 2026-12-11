using System.Collections;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace OneEngine.HybridAI.Tests
{
    public class AnimatedEnemyTests
    {
        const string BotPrefab = "Assets/AI_system_oneEngine/Demo/Prefabs/EnemyBot.prefab";
        GameObject floor, enemy, target;

        [TearDown]
        public void TearDown()
        {
            foreach (var go in new[] { floor, enemy, target }) if (go != null) Object.Destroy(go);
            NavMesh.RemoveAllNavMeshData();
        }

        [UnityTest]
        public IEnumerator BotModel_ShootsWithUpperBody_AndPlaysDeathInsteadOfTippingOver()
        {
#if UNITY_EDITOR
            var model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefab);
#else
            GameObject model = null;
#endif
            if (model == null) Assert.Ignore("demo bot prefab not available");

            BuildFloor();
            enemy = HybridEnemyFactory.Create(new Vector3(0f, 0f, -4f), null, null, model); // faces +Z
            var animator = enemy.GetComponentInChildren<Animator>();
            Assert.IsNotNull(enemy.GetComponent<EnemyAnimator>(), "factory did not add EnemyAnimator");
            Assert.IsNull(enemy.transform.Find("AimPivot/Weapon"), "model enemy still has the primitive weapon");

            target = new GameObject("Target");
            target.transform.position = new Vector3(0f, 0f, 4f);
            var col = target.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            target.AddComponent<Health>().SetMax(1e9f);
            target.AddComponent<TestTarget>();

            bool shot = false;
            for (float end = Time.time + 10f; Time.time < end && !shot; )
            {
                yield return null;
                shot = animator.GetCurrentAnimatorStateInfo(1).IsName("Shoot");
            }
            Assert.IsTrue(shot, "upper body never played Shoot");

            enemy.GetComponent<Health>().ApplyDamage(new DamageInfo { Amount = 1e6f, Direction = Vector3.forward });
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Death"), "base layer is not playing Death");
            Assert.Greater(Vector3.Dot(enemy.transform.up, Vector3.up), 0.99f, "body was tipped over on top of the death animation");
        }

        [UnityTest]
        public IEnumerator HeavyHit_KnocksBotBack_WithKnockbackAnimation()
        {
#if UNITY_EDITOR
            var model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefab);
#else
            GameObject model = null;
#endif
            if (model == null) Assert.Ignore("demo bot prefab not available");
            BuildFloor();
            enemy = HybridEnemyFactory.Create(Vector3.zero, null, null, model);
            enemy.AddComponent<HitReactions>();
            var animator = enemy.GetComponentInChildren<Animator>();
            yield return null;

            Vector3 start = enemy.transform.position;
            enemy.GetComponent<Health>().ApplyDamage(new DamageInfo { Amount = 40f, Direction = Vector3.back }); // 40% of 100
            Assert.IsTrue(enemy.GetComponent<NavMeshAIController>().IsDashing, "heavy hit did not start a knockback");
            yield return new WaitForSeconds(0.2f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Knockback"), "base layer is not playing Knockback");
            yield return new WaitForSeconds(0.6f);
            Assert.Less(enemy.transform.position.z, start.z - 1f, "body was not pushed back along the hit");
        }

        [UnityTest]
        public IEnumerator Grenade_HurtsExposedTarget_ButNotTargetBehindWall()
        {
            BuildFloor();
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(floor.transform, true);
            wall.transform.position = new Vector3(2f, 1f, 0f);
            wall.transform.localScale = new Vector3(0.4f, 2f, 4f);
            var exposed = Dummy(new Vector3(-2.5f, 0f, 0f));
            var hidden = Dummy(new Vector3(3.5f, 0f, 0f));
            target = exposed.gameObject;

            Grenade.Spawn(new Vector3(0f, 0.1f, 0f), Vector3.zero, 0.1f, 60f, 5f, null);
            yield return new WaitForSeconds(0.3f);
            Assert.Less(exposed.Current, 100f, "exposed target took no blast damage");
            Assert.AreEqual(100f, hidden.Current, "wall did not block the blast");
            Object.Destroy(hidden.gameObject);
        }

        void BuildFloor()
        {
            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            var surface = floor.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();
        }

        static Health Dummy(Vector3 at)
        {
            var go = new GameObject("Dummy");
            go.transform.position = at;
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            return go.AddComponent<Health>();
        }
    }
}
