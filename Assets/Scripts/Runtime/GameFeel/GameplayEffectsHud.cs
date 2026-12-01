using UnityEngine;
using UnityEngine.UI;

namespace Zhuzbai.Platformer
{
    [DisallowMultipleComponent]
    public sealed class GameplayEffectsHud : MonoBehaviour
    {
        [SerializeField] private Button toggle;
        [SerializeField] private Text effectsLabel;
        [SerializeField] private Text fpsLabel;

        private int frames;
        private float elapsed;
        private bool displayedEffects;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ConfigureMobileFrameRate()
        {
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
        }

        private void OnEnable()
        {
            if (toggle != null) toggle.onClick.AddListener(GameFeelDirector.ToggleEffects);
            RefreshEffectLabel();
        }

        private void OnDisable()
        {
            if (toggle != null) toggle.onClick.RemoveListener(GameFeelDirector.ToggleEffects);
        }

        private void Update()
        {
            if (displayedEffects != GameFeelDirector.EffectsEnabled) RefreshEffectLabel();
            elapsed += Time.unscaledDeltaTime;
            frames++;
            if (elapsed < 0.5f) return;
            if (fpsLabel != null) fpsLabel.text = $"{Mathf.RoundToInt(frames / elapsed)} FPS";
            elapsed = 0;
            frames = 0;
        }

        private void RefreshEffectLabel()
        {
            displayedEffects = GameFeelDirector.EffectsEnabled;
            if (effectsLabel != null) effectsLabel.text = displayedEffects ? "JUICE ON" : "JUICE OFF";
        }
    }
}
