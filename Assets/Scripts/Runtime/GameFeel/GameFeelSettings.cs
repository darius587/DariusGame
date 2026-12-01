using UnityEngine;

namespace Zhuzbai.Platformer
{
    public enum GameplayEffect
    {
        BulletImpact, EnemyDeath, PlayerDamage, CoinPickup, JumpDust, LandDust, BossDefeat, LevelComplete,
        RockImpact, BombExplosion
    }

    public sealed class GameFeelSettings : ScriptableObject
    {
        [SerializeField] private ParticleSystem[] particles = new ParticleSystem[(int)GameplayEffect.BombExplosion + 1];
        [SerializeField, Min(1)] private int activeBurstLimit = 12;
        [SerializeField, Min(0.01f)] private float flashSeconds = 0.08f;
        [SerializeField, Min(0)] private float hitStopSeconds = 0.05f;
        [SerializeField, Min(0)] private float bossHitStopSeconds = 0.065f;
        [SerializeField, Min(0.01f)] private float shakeSeconds = 0.18f;
        [SerializeField, Min(0)] private float shakeAmplitude = 0.07f;
        [SerializeField, Min(0.01f)] private float rockShakeSeconds = 0.15f;
        [SerializeField, Min(0)] private float rockShakeAmplitude = 0.045f;
        [SerializeField, Min(0.01f)] private float bossShakeSeconds = 0.26f;
        [SerializeField, Min(0)] private float bossShakeAmplitude = 0.16f;
        [SerializeField, Min(0)] private float completionPresentationSeconds = 0.5f;

        public int ActiveBurstLimit => Mathf.Max(1, activeBurstLimit);
        public float FlashSeconds => flashSeconds;
        public float HitStopSeconds => hitStopSeconds;
        public float BossHitStopSeconds => bossHitStopSeconds;
        public float ShakeSeconds => shakeSeconds;
        public float ShakeAmplitude => shakeAmplitude;
        public float RockShakeSeconds => rockShakeSeconds;
        public float RockShakeAmplitude => rockShakeAmplitude;
        public float BossShakeSeconds => bossShakeSeconds;
        public float BossShakeAmplitude => bossShakeAmplitude;
        public float CompletionPresentationSeconds => completionPresentationSeconds;

        public ParticleSystem GetParticles(GameplayEffect effect)
        {
            int index = (int)effect;
            return particles != null && index >= 0 && index < particles.Length ? particles[index] : null;
        }
    }
}
