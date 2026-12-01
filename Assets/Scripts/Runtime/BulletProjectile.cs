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
        public float CollisionRadius => GetComponent<CircleCollider2D>().radius *
            Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));

        private void Awake() => Destroy(gameObject, lifetime);

        public void Launch(int direction, GameObject owner)
        {
            var shape = GetComponent<Collider2D>();
            foreach (var ownerCollider in owner.GetComponentsInChildren<Collider2D>(true))
                Physics2D.IgnoreCollision(shape, ownerCollider);
            GetComponent<Rigidbody2D>().linearVelocity = Vector2.right * (direction < 0 ? -speed : speed);
            var sprite = GetComponent<SpriteRenderer>();
            if (sprite != null) sprite.flipX = direction < 0;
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
            Destroy(gameObject);
        }
    }
}
