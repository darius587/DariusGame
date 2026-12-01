using UnityEngine;

namespace Zhuzbai.Platformer
{
    [DisallowMultipleComponent]
    public sealed class EnemyHealth : MonoBehaviour, IEnemyStatsReceiver
    {
        [SerializeField] private EnemyStats stats = null;
        public void ApplyStats(EnemyStats data) { if (data != null) stats = data; CurrentHealth = Mathf.Max(1, maximumHealth); }
        private int maximumHealth => stats.enemyHealth_maximumHealth;

        public int CurrentHealth { get; private set; }
        public bool IsDead => CurrentHealth <= 0;

        [SerializeField] private Color deathBurstColor = new Color(0.66f, 0.77f, 0.96f);
        private HitFlash hitFlash;

        private void Awake()
        {
            CurrentHealth = Mathf.Max(1, maximumHealth);
            hitFlash = GetComponent<HitFlash>();
        }

        public bool TakeDamage(int amount)
        {
            if (IsDead || amount <= 0 || GameMenuController.IsGameplayBlocked) return false;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            AudioManager.Instance?.Play(IsDead ? GameSound.EnemyDeath : GameSound.Damage);
            var feedback = GameFeelDirector.Active;
            if (!IsDead)
            {
                feedback?.Flash(hitFlash);
                return true;
            }

            feedback?.Emit(GameplayEffect.EnemyDeath, transform.position, tint: deathBurstColor);
            feedback?.Impact();
            // Stop movement and collisions immediately, even before Destroy runs.
            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }
    }
}
