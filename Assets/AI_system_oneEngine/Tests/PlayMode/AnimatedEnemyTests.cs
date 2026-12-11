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

            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            var surface = floor.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();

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
    }
}
