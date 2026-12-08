using System;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Zhuzbai.Platformer
{
    internal sealed class PlayerBulletPool : IDisposable
    {
        private readonly GameObject root;
        private readonly Transform inactive;
        private readonly BulletProjectile prefab;
        private readonly Collider2D[] ownerColliders;
        private readonly ObjectPool<BulletProjectile> pool;
        private readonly Action<BulletProjectile> release;

        public PlayerBulletPool(BulletProjectile prefab, GameObject owner, float fireCooldown)
        {
            this.prefab = prefab;
            ownerColliders = owner.GetComponentsInChildren<Collider2D>(true);
            root = new GameObject("Player Projectiles");
            SceneManager.MoveGameObjectToScene(root, owner.scene);
            var reserve = new GameObject("Inactive Projectiles");
            reserve.SetActive(false);
            inactive = reserve.transform;
            inactive.SetParent(root.transform, false);
            int capacity = Mathf.Clamp(Mathf.CeilToInt(prefab.Lifetime / Mathf.Max(0.01f, fireCooldown)) + 2, 4, 64);
            pool = new ObjectPool<BulletProjectile>(Create, null, Deactivate, DestroyBullet, true, capacity, capacity * 2);
            release = pool.Release;
            var prewarm = new BulletProjectile[capacity];
            for (int i = 0; i < prewarm.Length; i++) prewarm[i] = pool.Get();
            foreach (var bullet in prewarm) pool.Release(bullet);
        }

        private BulletProjectile Create()
        {
            var bullet = Object.Instantiate(prefab, inactive);
            bullet.gameObject.SetActive(false);
            bullet.transform.SetParent(root.transform, false);
            return bullet;
        }

        private static void Deactivate(BulletProjectile bullet) => bullet.gameObject.SetActive(false);
        private static void DestroyBullet(BulletProjectile bullet)
        {
            if (bullet != null) Object.Destroy(bullet.gameObject);
        }

        public BulletProjectile Fire(Vector2 position, int direction)
        {
            var bullet = pool.Get();
            bullet.Launch(position, direction, ownerColliders, release);
            return bullet;
        }

        public void Dispose()
        {
            pool.Dispose();
            if (root != null) Object.Destroy(root);
        }
    }
}
