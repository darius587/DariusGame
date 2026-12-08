using System;
using UnityEngine;

namespace Zhuzbai.Platformer
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class BulletProjectile : MonoBehaviour
    {
        [SerializeField] private PlayerStats stats = null;
        private float speed => stats.bulletProjectile_speed;
        private float lifetime => stats.bulletProjectile_lifetime;
        public int Damage => stats.bulletProjectile_damage;
        private bool spent;
        private bool recordedBossHit;
        private float expiresAt;
        private Collider2D[] ownerColliders;
        private Action<BulletProjectile> release;
        private Rigidbody2D body;
        private CircleCollider2D shape;
        private SpriteRenderer sprite;
        internal float Lifetime => lifetime;
        public float CollisionRadius => GetComponent<CircleCollider2D>().radius *
            Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            shape = GetComponent<CircleCollider2D>();
            sprite = GetComponent<SpriteRenderer>();
            expiresAt = Time.time + lifetime;
        }

        public void Launch(int direction, GameObject owner) =>
            Launch(transform.position, direction, owner.GetComponentsInChildren<Collider2D>(true), null);

        internal void Launch(Vector2 position, int direction, Collider2D[] owner, Action<BulletProjectile> returnToPool)
        {
            spent = false;
            recordedBossHit = false;
            release = returnToPool;
            ownerColliders = owner;
            transform.SetPositionAndRotation(position, Quaternion.identity);
            gameObject.SetActive(true);
            body.position = position;
            body.rotation = 0;
            body.angularVelocity = 0;
            foreach (var ownerCollider in ownerColliders)
                if (ownerCollider != null && ownerCollider.enabled && ownerCollider.gameObject.activeInHierarchy)
                    Physics2D.IgnoreCollision(shape, ownerCollider);
            body.linearVelocity = Vector2.right * (direction < 0 ? -speed : speed);
            if (sprite != null) sprite.flipX = direction < 0;
            expiresAt = Time.time + lifetime;
        }

        internal bool TryRecordBossHit()
        {
            if (recordedBossHit) return false;
            recordedBossHit = true;
            return true;
        }

        private void Update()
        {
            if (!spent && Time.time >= expiresAt)
            {
                spent = true;
                Finish();
            }
        }

        private void Finish()
        {
            if (ownerColliders != null)
                foreach (var ownerCollider in ownerColliders)
                    if (ownerCollider != null && ownerCollider.enabled && ownerCollider.gameObject.activeInHierarchy)
                        Physics2D.IgnoreCollision(shape, ownerCollider, false);
            ownerColliders = null;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0;
            var returnToPool = release;
            release = null;
            if (returnToPool != null) returnToPool(this);
            else Destroy(gameObject);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (spent) return;
            spent = true;
            AudioManager.Instance?.Play(GameSound.BulletImpact);
            var boss = collision.collider.GetComponentInParent<ShadowKingHealth>();
            var patrol = collision.collider.GetComponentInParent<PatrolEnemy>();
            bool accepted = boss != null ? boss.TryTakeBulletHit(this) :
                patrol != null ? patrol.TakeHit(Damage) :
                collision.collider.GetComponentInParent<EnemyHealth>()?.TakeDamage(Damage) == true;
            if (accepted && GameFeelDirector.Active != null)
            {
                var contact = collision.contactCount > 0 ? collision.GetContact(0) : default;
                Vector2 position = collision.contactCount > 0 ? contact.point : transform.position;
                GameFeelDirector.Active.Emit(GameplayEffect.BulletImpact, position, contact.normal);
            }
            Finish();
        }
    }
}
