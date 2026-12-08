using System;
using UnityEngine;

namespace Zhuzbai.Platformer
{
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField] private PlayerStats stats = null;
        private int maximumHealth => stats.playerHealth_maximumHealth;
        private float invulnerabilitySeconds => stats.playerHealth_invulnerabilitySeconds;
        private Vector3 spawnPoint;
        private float nextDamageTime;
        private int lastAbyssFrame = -1;
        private SpriteRenderer[] visuals;
        private Color[] originalColors;
        public int CurrentHealth { get; private set; }
        public int MaximumHealth => maximumHealth;
        public bool IsDead => CurrentHealth <= 0;
        public event Action<int> Changed;
        public event Action Died;
        public event Action Damaged;

        private void Awake()
        {
            spawnPoint = transform.position;
            CurrentHealth = maximumHealth;
            visuals = GetComponentsInChildren<SpriteRenderer>();
            originalColors = new Color[visuals.Length];
            for (int i = 0; i < visuals.Length; i++) originalColors[i] = visuals[i].color;
        }

        private void Update()
        {
            bool blink = !IsDead && Time.time < nextDamageTime && ((int)(Time.time * 12) % 2 == 0);
            for (int i = 0; i < visuals.Length; i++)
                if (visuals[i] != null) visuals[i].color = blink ? new Color(originalColors[i].r, originalColors[i].g, originalColors[i].b, 0.35f) : originalColors[i];
        }

        public void SetSpawnPoint(Vector3 position) => spawnPoint = position;

        public void TakeDamage(int amount)
        {
            ApplyDamage(amount, false, true);
        }

        internal bool TryTakeHazardDamage(int amount) => ApplyDamage(amount, false, true, useStandardImpact: false);

        private bool ApplyDamage(int amount, bool bypassInvulnerability, bool damageSound, bool useStandardImpact = true)
        {
            if (IsDead || amount <= 0 || (!bypassInvulnerability && (GameMenuController.IsGameplayBlocked || Time.time < nextDamageTime))) return false;
            nextDamageTime = Time.time + invulnerabilitySeconds;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            if (damageSound)
            {
                var feedback = GameFeelDirector.Active;
                feedback?.Emit(GameplayEffect.PlayerDamage, transform.position, outcome: IsDead);
                if (!IsDead && useStandardImpact) feedback?.Impact();
                Damaged?.Invoke();
            }
            Changed?.Invoke(CurrentHealth);
            if (CurrentHealth == 0)
            {
                AudioManager.Instance?.Play(GameSound.PlayerDeath, true);
                Died?.Invoke();
                var body = GetComponent<Rigidbody2D>();
                if (body != null) { body.linearVelocity = Vector2.zero; body.angularVelocity = 0; }
                GetComponent<PlayerFoundation>()?.SetGameplayInputBlocked(true);
            }
            return true;
        }

        public bool HandleAbyssFall(Action<PlayerHealth> acceptedFall = null)
        {
            if (IsDead || GameMenuController.IsGameplayBlocked || lastAbyssFrame == Time.frameCount) return false;
            lastAbyssFrame = Time.frameCount;
            acceptedFall?.Invoke(this); // Existing fall audio plays before a fatal fall pauses SFX.
            ApplyDamage(stats.playerHealth_abyssDamage, true, false);
            if (!IsDead) Respawn();
            return true;
        }

        public void Respawn()
        {
            if (IsDead) return;
            var body = GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0;
                body.position = spawnPoint;
            }
            transform.position = spawnPoint;
            nextDamageTime = Time.time + invulnerabilitySeconds;
            GetComponent<PlayerFoundation>()?.ResetAfterRespawn();
            Physics2D.SyncTransforms();
        }

        internal bool Revive()
        {
            if (!IsDead || MaximumHealth <= 0) return false;
            CurrentHealth = 1;
            lastAbyssFrame = -1;
            Respawn();
            Changed?.Invoke(CurrentHealth);
            return true;
        }
    }
}
