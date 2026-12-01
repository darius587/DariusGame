using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Zhuzbai.Platformer
{
    [RequireComponent(typeof(CameraFollow2D)), DisallowMultipleComponent]
    public sealed class GameFeelDirector : MonoBehaviour
    {
        [SerializeField] private GameFeelSettings settings;
        [SerializeField] private Volume gameplayVolume;
        [SerializeField] private PlayerFoundation player;

        private readonly List<ParticleSystem> bursts = new List<ParticleSystem>(12);
        private CameraFollow2D follow;
        private UniversalAdditionalCameraData cameraData;

        public static GameFeelDirector Active { get; private set; }
        public static bool EffectsEnabled { get; private set; } = true;
        public static event Action EffectsCleared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = null;
            EffectsEnabled = true;
            EffectsCleared = null;
        }

        private void Awake()
        {
            follow = GetComponent<CameraFollow2D>();
            cameraData = GetComponent<UniversalAdditionalCameraData>();
        }

        private void OnEnable()
        {
            Active = this;
            if (player != null)
            {
                player.Jumped += OnJump;
                player.Landed += OnLand;
            }
            ApplyPostProcessing();
        }

        private void OnDisable()
        {
            if (player != null)
            {
                player.Jumped -= OnJump;
                player.Landed -= OnLand;
            }
            ClearEffects(true);
            if (gameplayVolume != null) gameplayVolume.enabled = false;
            if (cameraData != null) cameraData.renderPostProcessing = false;
            if (Active == this) Active = null;
        }

        public static void ToggleEffects() => SetEffectsEnabled(!EffectsEnabled);

        public static void SetEffectsEnabled(bool enabled)
        {
            if (EffectsEnabled == enabled) return;
            EffectsEnabled = enabled;
            if (Active == null) return;
            if (!enabled) Active.ClearEffects(true);
            Active.ApplyPostProcessing();
        }

        private void ApplyPostProcessing()
        {
            if (gameplayVolume != null) gameplayVolume.enabled = EffectsEnabled;
            if (cameraData != null && gameplayVolume != null)
                cameraData.renderPostProcessing = EffectsEnabled;
        }

        public void EndGameplay() => ClearEffects(false);

        public float PresentCompletion(Vector2 position)
        {
            if (!EffectsEnabled || settings == null || settings.CompletionPresentationSeconds <= 0 ||
                settings.GetParticles(GameplayEffect.LevelComplete) == null) return 0;

            EndGameplay();
            Emit(GameplayEffect.LevelComplete, follow.FrameCompletion(position + Vector2.up * 0.45f), outcome: true);
            return settings.CompletionPresentationSeconds;
        }

        private void ClearEffects(bool includeCelebration)
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var burst = bursts[i];
                if (burst != null && !includeCelebration && burst.main.useUnscaledTime) continue;
                if (burst != null)
                {
                    burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    Destroy(burst.gameObject);
                }
                bursts.RemoveAt(i);
            }

            follow?.ClearShake();
            GameMenuController.CancelHitStop();
            EffectsCleared?.Invoke();
        }

        public void Emit(GameplayEffect effect, Vector2 position, Vector2 direction = default, Color? tint = null, bool outcome = false)
        {
            if (!EffectsEnabled || settings == null) return;
            var prefab = settings.GetParticles(effect);
            if (prefab == null) return;

            bursts.RemoveAll(burst => burst == null);
            if (bursts.Count >= settings.ActiveBurstLimit)
            {
                var oldest = bursts[0];
                oldest.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                Destroy(oldest.gameObject);
                bursts.RemoveAt(0);
            }

            if (direction.sqrMagnitude < 0.001f) direction = Vector2.up;
            // Particle cones point along local +Z. Keep emission and gravity in the 2D plane.
            var rotation = Quaternion.LookRotation(direction, Vector3.forward);
            var burst = Instantiate(prefab, new Vector3(position.x, position.y, 0), rotation);
            var main = burst.main;
            if (tint.HasValue) main.startColor = tint.Value;
            // Result screens freeze the world immediately. Their presentation can finish behind the overlay.
            if (outcome)
            {
                foreach (var system in burst.GetComponentsInChildren<ParticleSystem>())
                {
                    var simulation = system.main;
                    simulation.useUnscaledTime = true;
                }
            }
            // Show the burst on the audio frame before the outcome or hit stop freezes gameplay.
            if (effect is GameplayEffect.BombExplosion or GameplayEffect.LevelComplete)
                burst.Simulate(0.001f, withChildren: true, restart: true, fixedTimeStep: false);
            burst.Play();
            bursts.Add(burst);
        }

        public void Flash(HitFlash target)
        {
            if (EffectsEnabled && settings != null && target != null) target.Play(settings.FlashSeconds);
        }

        public void Impact(bool bossDefeat = false)
        {
            if (!EffectsEnabled || settings == null || GameMenuController.IsGameplayBlocked) return;
            follow.Shake(bossDefeat ? settings.BossShakeAmplitude : settings.ShakeAmplitude,
                bossDefeat ? settings.BossShakeSeconds : settings.ShakeSeconds);
            GameMenuController.RequestHitStop(bossDefeat ? settings.BossHitStopSeconds : settings.HitStopSeconds);
        }

        public void ShakeForRockDamage()
        {
            if (!EffectsEnabled || settings == null || GameMenuController.IsGameplayBlocked) return;
            follow.Shake(settings.RockShakeAmplitude, settings.RockShakeSeconds);
        }

        private void OnJump() => Emit(GameplayEffect.JumpDust, player.FeetPosition);
        private void OnLand() => Emit(GameplayEffect.LandDust, player.FeetPosition);
    }
}
