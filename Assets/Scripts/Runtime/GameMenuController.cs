using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Zhuzbai.Platformer
{
    public enum MenuCommand { Play, Settings, Controls, Quit, Resume, MainMenu, Back, Pause, HowToPlay, Retry, NextLevel, Replay, EnemyChallenge, CampaignStage, EnemyAIStage }
    public enum MenuScreen { Game, Main, Pause, Settings, Controls, HowToPlay, GameOver, Complete, Victory, StageSelection, CompletionPresentation }

    public sealed class GameMenuController : MonoBehaviour
    {
        [SerializeField] private bool gameplayScene = false;
        [SerializeField] private GameObject mainPanel = null;
        [SerializeField] private GameObject stageSelectionPanel = null;
        [SerializeField] private GameObject pausePanel = null;
        [SerializeField] private GameObject settingsPanel = null;
        [SerializeField] private GameObject controlsPanel = null;
        [SerializeField] private GameObject modalShade = null;
        [SerializeField] private GameObject topButtons = null;
        [SerializeField] private PlayerFoundation player = null;
        [SerializeField] private PlayerInput playerInput = null;
        [SerializeField] private GameObject howToPlayPanel = null;
        [SerializeField] private GameObject gameOverPanel = null;
        [SerializeField] private GameObject levelCompletePanel = null;
        [SerializeField] private GameObject victoryPanel = null;
        [SerializeField] private UnityEngine.UI.Text completedCoins = null;
        [SerializeField] private string replayScene = "MainLevel";
        private ProgressionMenu progressionMenu;
        private LevelSession session;
        private PlayerHealth health;
        private MenuScreen? outcome;
        public bool HasOutcome => outcome.HasValue;
        public static bool IsGameplayBlocked { get; private set; }
        private static GameMenuController active;
        private readonly Stack<MenuScreen> history = new Stack<MenuScreen>();
        private InputAction pauseAction;
        private InputActionMap playerMap;
        private bool mapWasEnabled;
        private bool paused;
        private double hitStopUntil;
        private double completionUntil;
        private const double NoHitStop = 0;
        private MenuScreen screen;
        private Button reviveButton;
        private Text reviveLabel;
        private Button privacyOptions;
        private bool revived;
        private bool fullScreenRequest;
        private bool sceneLoadRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { active = null; IsGameplayBlocked = false; }
        private void Start()
        {
            progressionMenu = gameObject.AddComponent<ProgressionMenu>();
            progressionMenu.Build(stageSelectionPanel, settingsPanel, this);
            AddReleaseControls();
            ReleaseLanguage.BindScene(gameObject.scene);
            playerMap = playerInput != null ? playerInput.actions.FindActionMap("Player", true) : null;
            Show(gameplayScene ? MenuScreen.Game : MenuScreen.Main, false);
        }
        private void OnEnable()
        {
            active = this;
            IsGameplayBlocked = !gameplayScene || paused;
            if (progressionMenu != null && playerInput != null)
                playerMap = playerInput.actions.FindActionMap("Player", true);
            if (gameplayScene && player != null)
            {
                health = player.GetComponent<PlayerHealth>();
                session = FindAnyObjectByType<LevelSession>();
                if (health != null) health.Died += OnDied;
                if (session != null) session.Changed += OnSessionChanged;
            }
            pauseAction = new InputAction("MenuBack", InputActionType.Button, "<Keyboard>/escape");
            pauseAction.AddBinding("<Gamepad>/start");
            pauseAction.performed += OnPauseAction;
            pauseAction.Enable();
        }
        private void OnDisable()
        {
            pauseAction?.Dispose();
            pauseAction = null;
            if (health != null) health.Died -= OnDied;
            if (session != null) session.Changed -= OnSessionChanged;
            if (active == this)
            {
                AdService.Instance?.SetBannerAllowed(false);
                CancelHitStop();
            }
        }
        private void OnDestroy()
        {
            if (active != this) return;
            ResetForSceneLoad();
            active = null;
            AudioManager.Instance?.SetGameplayPaused(false);
        }
        public static void RequestHitStop(float seconds)
        {
            if (active == null || !active.isActiveAndEnabled || IsGameplayBlocked || seconds <= 0) return;
            active.hitStopUntil = System.Math.Max(active.hitStopUntil, Time.realtimeSinceStartupAsDouble + seconds);
            active.ApplyTimeScale();
        }

        public static void CancelHitStop()
        {
            if (active == null || active.hitStopUntil == NoHitStop) return;
            active.hitStopUntil = NoHitStop;
            active.ApplyTimeScale();
        }

        public static void ResetForSceneLoad()
        {
            if (active != null)
            {
                active.paused = false;
                active.hitStopUntil = NoHitStop;
                active.completionUntil = 0;
                active.ApplyTimeScale();
            }
            IsGameplayBlocked = false;
        }

        private void Update()
        {
            if (active != this) return;
            var ads = AdService.Instance;
            if (reviveButton != null)
            {
                bool available = !revived && ads != null && (ads.RewardAvailable || fullScreenRequest);
                if (reviveButton.gameObject.activeSelf == revived) reviveButton.gameObject.SetActive(!revived);
                if (reviveButton.interactable != (available && !fullScreenRequest))
                    reviveButton.interactable = available && !fullScreenRequest;
                string offer = fullScreenRequest && screen == MenuScreen.GameOver ? "AD IN PROGRESS" :
                    available ? "WATCH AD TO REVIVE" : "REVIVE UNAVAILABLE";
                if (reviveLabel != null && reviveLabel.text != offer) reviveLabel.text = offer;
            }
            if (privacyOptions != null)
            {
                bool required = ads != null && ads.PrivacyOptionsRequired;
                if (privacyOptions.gameObject.activeSelf != required) privacyOptions.gameObject.SetActive(required);
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (hitStopUntil != NoHitStop && now >= hitStopUntil)
                CancelHitStop();
            if (screen == MenuScreen.CompletionPresentation && outcome.HasValue &&
                (now >= completionUntil || !GameFeelDirector.EffectsEnabled || GameFeelDirector.Active == null))
                Show(outcome.Value, false);
        }

        private void ApplyTimeScale() => Time.timeScale = paused || hitStopUntil != NoHitStop ? 0 : 1;
        private void OnPauseAction(InputAction.CallbackContext context)
        {
            if (screen == MenuScreen.CompletionPresentation) return;
            AudioManager.Instance?.Play(GameSound.Click);
            if (screen == MenuScreen.Game && gameplayScene) Execute(MenuCommand.Pause);
            else Execute(MenuCommand.Back);
        }
        public void Execute(MenuCommand command)
        {
            if (screen == MenuScreen.CompletionPresentation || fullScreenRequest || sceneLoadRequested) return;
            if (progressionMenu != null && progressionMenu.ConfirmationOpen)
            {
                if (command == MenuCommand.Back) progressionMenu.CloseConfirmation();
                return;
            }
            switch (command)
            {
                case MenuCommand.Play:
                    if (stageSelectionPanel != null) Show(MenuScreen.StageSelection);
                    else Load("MainLevel");
                    break;
                case MenuCommand.CampaignStage: Load("MainLevel"); break;
                case MenuCommand.EnemyChallenge:
                case MenuCommand.EnemyAIStage: Load("EnemyAI"); break;
                case MenuCommand.MainMenu: Load("MainMenu"); break;
                case MenuCommand.Settings: Show(MenuScreen.Settings); break;
                case MenuCommand.Controls: Show(MenuScreen.Controls); break;
                case MenuCommand.HowToPlay: if (gameplayScene) Show(MenuScreen.HowToPlay); break;
                case MenuCommand.Retry: Load(SceneManager.GetActiveScene().name); break;
                case MenuCommand.Replay: Load(string.IsNullOrEmpty(replayScene) ? "MainLevel" : replayScene); break;
                case MenuCommand.NextLevel:
                    RequestNextLevel();
                    break;
                case MenuCommand.Pause: if (gameplayScene) Show(MenuScreen.Pause); break;
                case MenuCommand.Resume: history.Clear(); Show(outcome ?? MenuScreen.Game, false); break;
                case MenuCommand.Back:
                    Show(history.Count > 0 ? history.Pop() : outcome ?? (gameplayScene ? MenuScreen.Game : MenuScreen.Main), false);
                    break;
                case MenuCommand.Quit:
                    SaveManager.Instance.Save();
#if UNITY_EDITOR
                    Debug.Log("QUIT selected: a standalone build will exit. Unity Editor remains open.");
#else
                    Application.Quit();
#endif
                    break;
            }
        }
        private void OnDied() => Finish(MenuScreen.GameOver);

        private void RequestNextLevel()
        {
            if (screen != MenuScreen.Complete || session == null || !session.Completed || session.Definition == null) return;
            string next = session.Definition.NextScene;
            if (string.IsNullOrEmpty(next) || !SaveManager.Instance.IsUnlocked(next) || !Application.CanStreamedLevelBeLoaded(next)) return;
            SaveManager.Instance.Save();
            fullScreenRequest = true;
            void Continue()
            {
                if (this == null || active != this || !fullScreenRequest) return;
                fullScreenRequest = false;
                Load(next);
            }
            if (AdService.Instance != null) AdService.Instance.ShowInterstitial(Continue);
            else Continue();
        }

        private void RequestRevive()
        {
            if (revived || fullScreenRequest || screen != MenuScreen.GameOver || health == null ||
                !health.IsDead || session == null || session.Completed || AdService.Instance == null) return;
            var death = health;
            var scene = gameObject.scene;
            fullScreenRequest = true;
            if (!AdService.Instance.ShowRewarded(earned =>
            {
                if (this == null || active != this || !fullScreenRequest) return;
                fullScreenRequest = false;
                if (!earned || screen != MenuScreen.GameOver || gameObject.scene != scene || health != death ||
                    !death.IsDead || session.Completed) return;
                if (!death.Revive()) return;
                revived = true;
                if (session.Definition != null && session.Definition.IsBossLevel)
                    FindAnyObjectByType<ShadowKingBoss>()?.PrepareForRevival();
                FindAnyObjectByType<CameraFollow2D>()?.Recenter(death.transform.position);
                AudioManager.Instance?.ResumeAfterGameOver();
                outcome = null;
                history.Clear();
                Show(MenuScreen.Game, false);
            })) fullScreenRequest = false;
        }

        private void AddReleaseControls()
        {
            if (gameOverPanel != null)
            {
                var retry = System.Array.Find(gameOverPanel.GetComponentsInChildren<MenuButtonAction>(true),
                    item => item.Command == MenuCommand.Retry);
                if (retry != null)
                {
                    var rect = (RectTransform)gameOverPanel.transform;
                    rect.sizeDelta = new Vector2(rect.sizeDelta.x, Mathf.Max(rect.sizeDelta.y, 590));
                    var position = ((RectTransform)retry.transform).anchoredPosition;
                    reviveButton = ProgressionMenu.CopyButton(retry.GetComponent<Button>(), rect, "WATCH AD TO REVIVE", position.y - 216, RequestRevive);
                    reviveLabel = reviveButton.GetComponentInChildren<Text>(true);
                    reviveButton.gameObject.SetActive(false);
                }
            }
            if (settingsPanel == null) return;
            var settings = (RectTransform)settingsPanel.transform;
            var back = settings.Find("Back").GetComponent<Button>();
            settings.sizeDelta = new Vector2(settings.sizeDelta.x, 1160);
            ((RectTransform)back.transform).anchoredPosition = new Vector2(0, -1070);
            privacyOptions = ProgressionMenu.CopyButton(back, settings, "PRIVACY OPTIONS", -960, () => AdService.Instance?.ShowPrivacyOptions());
            privacyOptions.gameObject.SetActive(false);
            var policy = ProgressionMenu.CopyButton(back, settings, "PRIVACY POLICY", -850, ReleaseConfiguration.OpenPrivacyPolicy);
            policy.interactable = ReleaseConfiguration.HasPrivacyPolicy;
            ProgressionMenu.CopyButton(back, settings, "LANGUAGE", -740, ReleaseLanguage.SelectNext);
        }
        private void OnSessionChanged()
        {
            if (!session.Completed || (health != null && health.IsDead)) return;
            if (completedCoins != null) completedCoins.text = $"COINS {session.Coins:00}/{session.TotalCoins:00}";
            Finish(session.Definition != null && string.IsNullOrEmpty(session.Definition.NextScene) ? MenuScreen.Victory : MenuScreen.Complete,
                session.CompletionPosition);
        }
        private void Finish(MenuScreen value, Vector2? completionPosition = null)
        {
            if (outcome.HasValue) return;
            outcome = value;
            history.Clear();
            if (gameObject.scene.name == "EnemyAI" && (value == MenuScreen.Victory || value == MenuScreen.GameOver))
                AudioManager.Instance?.PlayArenaOutcome(value == MenuScreen.Victory);
            else if (value == MenuScreen.GameOver) AudioManager.Instance?.PlayGameOver();
            else if (value == MenuScreen.Complete) AudioManager.Instance?.PlayVictory(null);
            if (completionPosition is Vector2 position)
            {
                float seconds = GameFeelDirector.Active?.PresentCompletion(position) ?? 0;
                if (seconds > 0)
                {
                    completionUntil = Time.realtimeSinceStartupAsDouble + seconds;
                    Show(MenuScreen.CompletionPresentation, false);
                    return;
                }
            }
            Show(value, false);
        }
        private void Show(MenuScreen next, bool remember = true)
        {
            if (next == MenuScreen.Game && outcome.HasValue) next = outcome.Value;
            if (remember && next != screen) history.Push(screen);
            screen = next;
            AdService.Instance?.SetBannerAllowed(!gameplayScene && (next == MenuScreen.Main || next == MenuScreen.StageSelection));
            bool presentingCompletion = next == MenuScreen.CompletionPresentation;
            if (mainPanel != null) mainPanel.SetActive(next == MenuScreen.Main);
            if (stageSelectionPanel != null) stageSelectionPanel.SetActive(next == MenuScreen.StageSelection);
            if (pausePanel != null) pausePanel.SetActive(next == MenuScreen.Pause);
            if (settingsPanel != null) settingsPanel.SetActive(next == MenuScreen.Settings);
            if (controlsPanel != null) controlsPanel.SetActive(next == MenuScreen.Controls);
            if (howToPlayPanel != null) howToPlayPanel.SetActive(next == MenuScreen.HowToPlay);
            if (gameOverPanel != null) gameOverPanel.SetActive(next == MenuScreen.GameOver);
            if (levelCompletePanel != null) levelCompletePanel.SetActive(next == MenuScreen.Complete);
            if (victoryPanel != null) victoryPanel.SetActive(next == MenuScreen.Victory);
            if (modalShade != null) modalShade.SetActive(next != MenuScreen.Game && !presentingCompletion);
            if (topButtons != null) topButtons.SetActive(gameplayScene && !presentingCompletion);
            bool block = gameplayScene && next != MenuScreen.Game;
            if (block != paused)
            {
                paused = block;
                player?.SetGameplayInputBlocked(block);
                if (block)
                {
                    mapWasEnabled = playerMap != null && playerMap.enabled;
                    playerMap?.Disable();
                }
                else if (mapWasEnabled) playerMap?.Enable();
                AudioManager.Instance?.SetGameplayPaused(block);
            }
            IsGameplayBlocked = !gameplayScene || block;
            if (outcome.HasValue && !presentingCompletion) GameFeelDirector.Active?.EndGameplay();
            ApplyTimeScale();
            GameObject panel = next switch { MenuScreen.Main => mainPanel, MenuScreen.StageSelection => stageSelectionPanel, MenuScreen.Pause => pausePanel,
                MenuScreen.Settings => settingsPanel, MenuScreen.Controls => controlsPanel, MenuScreen.HowToPlay => howToPlayPanel,
                MenuScreen.GameOver => gameOverPanel, MenuScreen.Complete => levelCompletePanel, MenuScreen.Victory => victoryPanel, _ => null };
            if (EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = next != MenuScreen.Game;
                EventSystem.current.SetSelectedGameObject(null);
                var first = panel != null ? panel.GetComponentInChildren<UnityEngine.UI.Selectable>() : null;
                if (first != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
            }
        }
        public void LoadLevel(string sceneName) => Load(sceneName);
        private void Load(string sceneName)
        {
            if (sceneLoadRequested) return;
            if (!SaveManager.Instance.IsUnlocked(sceneName)) { Debug.LogWarning("Level is locked: " + sceneName); return; }
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"Scene {sceneName} is not in the active Build Profile. Run Apply Main Menu and Game UI.");
                return;
            }
            ResetForSceneLoad();
            AdService.Instance?.SetBannerAllowed(false);
            SaveManager.Instance.Save();
            AudioManager.Instance?.SetGameplayPaused(false);
            sceneLoadRequested = true;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        }
    }
}
