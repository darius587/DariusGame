using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zhuzbai.Platformer
{
    [DisallowMultipleComponent]
    public sealed class ShadowKingHealth : MonoBehaviour, IEnemyStatsReceiver
    {
        [SerializeField] private EnemyStats stats = null;
        public void ApplyStats(EnemyStats data) { if (data != null) stats = data; CurrentHealth = MaximumHealth; }
        public int MaximumHealth => stats.bossMaximumHealth;
        private readonly HashSet<EntityId> hits = new HashSet<EntityId>();
        private HitFlash hitFlash;
        public int CurrentHealth { get; private set; }
        private void Awake()
        {
            CurrentHealth = MaximumHealth;
            hitFlash = GetComponent<HitFlash>();
        }
        public bool IsDead => CurrentHealth == 0;
        public int Phase => CurrentHealth >= stats.bossPhaseThreshold ? 1 : 2;
        public event Action Changed;
        public event Action Damaged;
        public event Action Defeated;
        public bool TryTakeBulletHit(BulletProjectile bullet)
        {
            if (bullet == null || IsDead || GameMenuController.IsGameplayBlocked || !hits.Add(bullet.GetEntityId())) return false;
            int previousPhase = Phase;
            CurrentHealth = Mathf.Max(0, CurrentHealth - bullet.Damage);
            Changed?.Invoke();
            var feedback = GameFeelDirector.Active;
            if (IsDead)
            {
                feedback?.Emit(GameplayEffect.BossDefeat, transform.position);
                feedback?.Impact(true);
                Defeated?.Invoke();
            }
            else
            {
                feedback?.Flash(hitFlash);
                if (Phase != previousPhase) feedback?.Impact();
                Damaged?.Invoke();
            }
            return true;
        }
    }
}
