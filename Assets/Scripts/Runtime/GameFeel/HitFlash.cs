using UnityEngine;

namespace Zhuzbai.Platformer
{
    [DisallowMultipleComponent]
    public sealed class HitFlash : MonoBehaviour
    {
        private static readonly int FlashAmount = Shader.PropertyToID("_FlashAmount");

        [SerializeField] private SpriteRenderer visual;
        private MaterialPropertyBlock properties;
        private float duration;
        private float remaining;

        public void Play(float seconds)
        {
            if (visual == null || !gameObject.activeInHierarchy || seconds <= 0) return;
            duration = remaining = seconds;
            enabled = true;
            Apply(1);
        }

        private void Awake() => enabled = false;
        private void OnEnable() => GameFeelDirector.EffectsCleared += ResetFlash;

        private void Update()
        {
            remaining -= Time.deltaTime;
            if (remaining <= 0) ResetFlash();
            else Apply(Mathf.SmoothStep(0, 1, remaining / duration));
        }

        private void ResetFlash() => enabled = false;

        private void OnDisable()
        {
            GameFeelDirector.EffectsCleared -= ResetFlash;
            remaining = 0;
            if (properties != null) Apply(0);
        }

        private void Apply(float amount)
        {
            if (visual == null) return;
            properties ??= new MaterialPropertyBlock();
            visual.GetPropertyBlock(properties);
            properties.SetFloat(FlashAmount, amount);
            visual.SetPropertyBlock(properties);
        }
    }
}
