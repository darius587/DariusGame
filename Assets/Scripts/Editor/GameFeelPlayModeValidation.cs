using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Zhuzbai.Platformer.Editor
{
    [InitializeOnLoad]
    public static class GameFeelPlayModeValidation
    {
        private const string SaveKey = "GameFeelPlayModeValidation.SavePath";
        private static readonly int FlashAmount = Shader.PropertyToID("_FlashAmount");
        private static IEnumerator<object> steps;
        private static object pending;
        private static double deadline;
        private static double runDeadline;
        private static int frame = -1;
        private static bool passed;

        static GameFeelPlayModeValidation()
        {
            string path = SessionState.GetString(SaveKey, "");
            if (path.Length == 0) return;
            SaveSystem.TestSavePath = path;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (EditorApplication.isPlaying) EditorApplication.delayCall += StartChecks;
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run the gameplay smoke check in Unity batch mode.");
            GameFeelSetup.Validate();
            const string folder = "Logs/GameFeelPlayMode";
            Directory.CreateDirectory(folder);
            string path = Path.GetFullPath(Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json"));
            var data = new SaveData();
            data.unlockedLevels.AddRange(new[] { "Level2", "Level3", "Level4" });
            File.WriteAllText(path, JsonUtility.ToJson(data));
            SessionState.SetString(SaveKey, path);
            SaveSystem.TestSavePath = path;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.OpenScene("Assets/Scenes/EnemyAI.unity");
            EditorApplication.EnterPlaymode();
        }

        public static void RunProjectChecks()
        {
            var checks = new Action[]
            {
                GameFeelSetup.Validate, CampaignLevelSetup.Validate, MapBoundarySetup.ValidateAll,
                GameMenuSetup.Validate, MultiDeviceControlsSetup.Validate, EnemyArenaSetup.Validate,
                ShadowKingSetup.Validate, GameBrandingSetup.Validate, GameAudioSetup.Validate,
                GameAudioSetup.TestChannelInitialization, DariusManSetup.Validate,
                UiInputActionSetup.TestReferenceRepair, GameDataValidator.VerifyOptionalCampaignCoins,
                GameDataValidator.VerifySaves, ReleaseLocalizationValidation.Validate,
                () => GameEditorUtility.EditScene(GameEditorUtility.Level, _ =>
                {
                    PlayerMovementShootingSetup.Validate();
                    PixelHudSetup.Validate();
                }, false)
            };
            var failed = new List<Exception>();
            foreach (var check in checks)
            {
                try { check(); }
                catch (Exception ex)
                {
                    failed.Add(ex);
                    Debug.LogException(ex);
                }
            }
            if (failed.Count > 0) throw new AggregateException("Existing project validation reported failures.", failed);
            Debug.Log("DARIUS PROJECT VALIDATION PASSED");
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) StartChecks();
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                int result = SessionState.GetInt(SaveKey + ".Result", 1);
                SessionState.EraseString(SaveKey);
                SessionState.EraseInt(SaveKey + ".Result");
                SaveSystem.TestSavePath = null;
                EditorApplication.Exit(result);
            }
        }

        private static void StartChecks()
        {
            if (steps != null || !EditorApplication.isPlaying) return;
            Application.targetFrameRate = 60;
            steps = CheckGameplay().GetEnumerator();
            runDeadline = EditorApplication.timeSinceStartup + 60;
            Debug.Log("Game feel Play Mode: starting scoped validation.");
            Application.logMessageReceived += OnRuntimeLog;
            EditorApplication.update += Tick;
        }

        private static void OnRuntimeLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            SessionState.SetInt(SaveKey + ".Result", 1);
            EditorApplication.delayCall += EditorApplication.ExitPlaymode;
        }

        private static void Tick()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < runDeadline, "The gameplay check exceeded its time limit.");
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;
                if (pending is Func<bool> ready && !ready())
                {
                    Require(EditorApplication.timeSinceStartup < deadline, "Timed out waiting for a gameplay event.");
                    return;
                }
                if (pending is float && EditorApplication.timeSinceStartup < deadline) return;

                if (!steps.MoveNext())
                {
                    Require(passed, "Gameplay check ended early.");
                    SessionState.SetInt(SaveKey + ".Result", 0);
                    Debug.Log("GAME FEEL PLAY MODE VALIDATION PASSED");
                    EditorApplication.ExitPlaymode();
                    return;
                }
                pending = steps.Current;
                deadline = EditorApplication.timeSinceStartup + (pending is float seconds ? seconds : 6);
            }
            catch (Exception ex)
            {
                SessionState.SetInt(SaveKey + ".Result", 1);
                Debug.LogException(ex);
                EditorApplication.ExitPlaymode();
            }
        }

        private static IEnumerable<object> CheckGameplay()
        {
            yield return (Func<bool>)(() => GameFeelDirector.Active != null && Object.FindAnyObjectByType<LevelSession>().Definition != null);
            var feedback = GameFeelDirector.Active;
            var menu = Object.FindAnyObjectByType<GameMenuController>();
            var camera = feedback.GetComponent<CameraFollow2D>();
            var cameraData = feedback.GetComponent<UniversalAdditionalCameraData>();
            var volume = Ref<Volume>(feedback, "gameplayVolume");
            var hud = Object.FindAnyObjectByType<GameplayEffectsHud>();
            var toggle = Ref<Button>(hud, "toggle");
            var player = Object.FindAnyObjectByType<PlayerFoundation>();
            var health = player.GetComponent<PlayerHealth>();
            var session = Object.FindAnyObjectByType<LevelSession>();
            var audio = AudioManager.Instance;
            var pausedAudio = typeof(AudioManager).GetField("gameplayPaused", BindingFlags.Instance | BindingFlags.NonPublic);
            Vector3 volumes = new Vector3(audio.MasterVolume, audio.MusicVolume, audio.SfxVolume);
            Require(SaveSystem.SavePath.StartsWith(Path.GetFullPath("Logs/GameFeelPlayMode"), StringComparison.OrdinalIgnoreCase),
                "The save path must be isolated before running gameplay.");
            Require(cameraData.renderPostProcessing && volume.enabled && GameFeelDirector.EffectsEnabled, "Feedback must start ON.");
            var spriteFlash = Object.FindAnyObjectByType<EnemyHealth>().GetComponent<HitFlash>();
            VerifyRenderedFlash(Ref<SpriteRenderer>(spriteFlash, "visual").sharedMaterial);

            yield return (Func<bool>)(() => player.IsGrounded);
            bool jumped = false, landed = false;
            player.Jumped += () => jumped = HasBurst("JumpDust");
            player.Landed += () => landed = HasBurst("LandingDust");
            typeof(PlayerFoundation).GetField("jumpRequested", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(player, true);
            yield return (Func<bool>)(() => jumped && landed);
            Debug.Log("Game feel Play Mode: jump and landing dust.");

            var coin = Object.FindAnyObjectByType<CoinCollectible>();
            MovePlayer(player, coin.transform.position);
            yield return (Func<bool>)(() => session.Coins > 0 && HasBurst("CoinPickupSparkles"));
            Require(Time.timeScale == 1, "Coin pickup froze the game.");
            yield return (Func<bool>)(() => Object.FindObjectsByType<ParticleSystem>()
                .Any(burst => burst.name == "CoinPickupSparkles(Clone)" && burst.particleCount > 0));
            Debug.Log("Game feel Play Mode: coin trigger and sparks.");

            var enemies = Object.FindObjectsByType<EnemyHealth>().Where(enemy => enemy.CurrentHealth >= 2)
                .OrderBy(enemy => enemy.transform.position.x).ToArray();
            Require(enemies.Length >= 2, "Need two living arena enemies to check independent flash state.");
            var enemy = enemies[0];
            var ownFlash = Ref<SpriteRenderer>(enemy.GetComponent<HitFlash>(), "visual");
            var otherFlash = Ref<SpriteRenderer>(enemies[1].GetComponent<HitFlash>(), "visual");
            var bulletPrefab = Ref<BulletProjectile>(player, "bulletPrefab");
            var bounds = enemy.GetComponent<Collider2D>().bounds;
            var bullet = Object.Instantiate(bulletPrefab, new Vector2(bounds.min.x - 0.32f, bounds.center.y), Quaternion.identity);
            int enemyHealth = enemy.CurrentHealth;
            bullet.Launch(1, player.gameObject);
            yield return (Func<bool>)(() => enemy.CurrentHealth < enemyHealth && HasBurst("BulletImpactSparks"));
            Require(Flash(ownFlash) > 0 && Flash(otherFlash) == 0, "Flash must affect only the struck enemy.");
            Require(enemy.TakeDamage(enemy.CurrentHealth), "Enemy kill was rejected.");
            Require(HasBurst("EnemyDeathBurst"), "Enemy death did not emit its burst.");
            Require(Time.timeScale == 0 && !GameMenuController.IsGameplayBlocked,
                $"Enemy death did not start a gameplay-only hit stop (scale {Time.timeScale}, blocked {GameMenuController.IsGameplayBlocked}).");
            Require(!(bool)pausedAudio.GetValue(audio), "Hit stop invoked the menu audio pause.");
            yield return (Func<bool>)(() => Time.timeScale == 1);
            yield return (Func<bool>)(() => Vector3.Distance(camera.transform.position, FollowPosition(camera)) > 0.001f);
            yield return 0.55f;
            Require(!HasBurst("EnemyDeathBurst") && Flash(otherFlash) == 0 &&
                camera.transform.position == FollowPosition(camera), "Burst cleanup or camera shake restoration failed.");
            Debug.Log("Game feel Play Mode: physics bullet collision, independent flash, enemy death and camera restoration.");

            GameMenuController.RequestHitStop(0.2f);
            GameMenuController.RequestHitStop(0.01f);
            menu.Execute(MenuCommand.Pause);
            yield return 0.3f;
            Require(GameMenuController.IsGameplayBlocked && Time.timeScale == 0, "Hit stop overrode the pause state.");
            Require((bool)pausedAudio.GetValue(audio), "The pause menu did not engage the audio snapshot.");
            menu.Execute(MenuCommand.Resume);
            Require(Time.timeScale == 1 && !GameMenuController.IsGameplayBlocked && !(bool)pausedAudio.GetValue(audio),
                "Resume failed to restore gameplay and audio after hit stop.");
            GameMenuController.RequestHitStop(0.3f);
            menu.enabled = false;
            Require(Time.timeScale == 1, "Disabling the time controller left the game frozen.");
            menu.enabled = true;

            health.TakeDamage(1);
            Require(health.CurrentHealth == health.MaximumHealth - 1 && HasBurst("PlayerDamageSparks") &&
                Time.timeScale == 0 && !GameMenuController.IsGameplayBlocked, "Player damage feedback failed.");
            ClickHudToggle(toggle);
            Require(!GameFeelDirector.EffectsEnabled && !cameraData.renderPostProcessing && !volume.enabled && Time.timeScale == 1 &&
                camera.transform.position == FollowPosition(camera), "Juice OFF did not restore gameplay immediately.");
            yield return 0.1f;
            Require(!HasBurst("PlayerDamageSparks"), "Juice OFF did not clear active particles.");
            feedback.Emit(GameplayEffect.CoinPickup, player.transform.position);
            Require(!HasBurst("CoinPickupSparkles") && Ref<Text>(hud, "effectsLabel").text == "JUICE OFF", "Juice OFF did not suppress new effects.");
            ClickHudToggle(toggle);
            Require(GameFeelDirector.EffectsEnabled && cameraData.renderPostProcessing && volume.enabled, "Juice ON did not restore post-processing.");
            Require(volumes == new Vector3(audio.MasterVolume, audio.MusicVolume, audio.SfxVolume),
                "The comparison toggle changed the audio settings.");
            yield return (Func<bool>)(() => char.IsDigit(Ref<Text>(hud, "fpsLabel").text[0]));
            Debug.Log("Game feel Play Mode: pause, resume, disable recovery, damage, comparison button and FPS label.");

            foreach (var remaining in Object.FindObjectsByType<CoinCollectible>())
            {
                MovePlayer(player, remaining.transform.position);
                yield return (Func<bool>)(() => !remaining.gameObject.activeSelf);
            }
            MovePlayer(player, Object.FindAnyObjectByType<ExitGate>().transform.position);
            yield return (Func<bool>)(() => session.Completed);
            foreach (var step in CheckCompletionPresentation(session, menu, health, verifyPixels: true)) yield return step;
            Require(SaveManager.Instance.Data.completedLevels.Contains("EnemyAI"), "Level progression saving failed.");
            menu.Execute(MenuCommand.Retry);
            yield return (Func<bool>)(() => GameFeelDirector.Active != null && GameFeelDirector.Active != feedback && Time.timeScale == 1);
            Require(!Object.FindAnyObjectByType<LevelSession>().Completed, "Retry retained the previous result.");
            menu = Object.FindAnyObjectByType<GameMenuController>();
            health = Object.FindAnyObjectByType<PlayerHealth>();
            health.TakeDamage(health.MaximumHealth);
            Require(health.IsDead && menu.HasOutcome && Time.timeScale == 0 && HasBurst("PlayerDamageSparks"),
                "Fatal damage did not preserve the game-over state and its effects.");
            Debug.Log("Game feel Play Mode: gate, scoped save, outcome particles and retry.");

            foreach (var step in CheckCampaignCompletion()) yield return step;
            foreach (var step in CheckFallingHazards()) yield return step;

            SceneManager.LoadScene("Level4");
            yield return (Func<bool>)(() => SceneManager.GetActiveScene().name == "Level4" && Object.FindAnyObjectByType<ShadowKingHealth>() != null);
            var boss = Object.FindAnyObjectByType<ShadowKingHealth>();
            player = Object.FindAnyObjectByType<PlayerFoundation>();
            var pool = typeof(PlayerFoundation).GetField("bullets", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic)?.GetValue(player);
            Require(pool != null, "The boss scene did not initialize the player projectile pool.");
            var fire = pool.GetType().GetMethod("Fire");
            var bossCollider = boss.GetComponent<Collider2D>();
            BulletProjectile reused = null;
            while (!boss.IsDead)
            {
                Bounds bossBounds = bossCollider.bounds;
                int previousHealth = boss.CurrentHealth;
                var firingPosition = new Vector2(bossBounds.min.x - 0.4f, bossBounds.center.y);
                bullet = (BulletProjectile)fire.Invoke(pool, new object[] { firingPosition, 1 });
                if (reused != null) Require(reused == bullet, "The previous player bullet was not reused.");
                yield return (Func<bool>)(() => !bullet.gameObject.activeSelf);
                Require(boss.CurrentHealth == previousHealth - bullet.Damage,
                    "A pooled physics collision did not deal exactly one hit to the boss.");
                Require(!boss.TryTakeBulletHit(bullet), "One projectile launch dealt damage twice.");
                reused = bullet;
            }
            Require(HasBurst("ShadowKingDefeatBurst") && Time.timeScale == 0, "Boss defeat burst or hit stop did not start.");
            session = Object.FindAnyObjectByType<LevelSession>();
            Require(!session.Completed, "Boss victory skipped the existing death animation.");
            yield return (Func<bool>)(() => session.Completed);
            menu = Object.FindAnyObjectByType<GameMenuController>();
            foreach (var step in CheckCompletionPresentation(session, menu, player.GetComponent<PlayerHealth>())) yield return step;
            menu.Execute(MenuCommand.MainMenu);
            yield return (Func<bool>)(() => SceneManager.GetActiveScene().name == "MainMenu" && Time.timeScale == 1);
            Require(GameFeelDirector.Active == null, "Gameplay director leaked into the main menu.");
            Debug.Log("Game feel Play Mode: boss defeat, victory transition and main menu recovery.");
            passed = true;
        }

        private static IEnumerable<object> CheckCampaignCompletion()
        {
            foreach (string scene in new[] { "MainLevel", "Level2", "Level3" })
            {
                SceneManager.LoadScene(scene);
                yield return (Func<bool>)(() => SceneManager.GetActiveScene().name == scene &&
                    Object.FindAnyObjectByType<LevelSession>()?.Definition != null && Time.timeScale == 1);

                var session = Object.FindAnyObjectByType<LevelSession>();
                var menu = Object.FindAnyObjectByType<GameMenuController>();
                var player = Object.FindAnyObjectByType<PlayerFoundation>();
                session.CollectCoin();
                var save = SaveManager.Instance;
                int startingCoins = save.Data.totalCoins;
                int saveChanges = 0;
                void OnSaveChanged() => saveChanges++;
                save.Changed += OnSaveChanged;
                MovePlayer(player, Object.FindAnyObjectByType<ExitGate>().transform.position);
                yield return (Func<bool>)(() => session.Completed);
                foreach (var step in CheckCompletionPresentation(session, menu, player.GetComponent<PlayerHealth>())) yield return step;
                save.Changed -= OnSaveChanged;
                Require(saveChanges == 1 && save.Data.totalCoins == startingCoins + 1 &&
                    save.Data.completedLevels.Contains(scene) && save.IsUnlocked(session.Definition.NextScene),
                    "The gate must save progression and award coins once.");
                Debug.Log("Game feel Play Mode: foreground completion and one progression save in " + scene);
            }

            GameFeelDirector.SetEffectsEnabled(false);
            SceneManager.LoadScene("MainLevel");
            yield return (Func<bool>)(() => SceneManager.GetActiveScene().name == "MainLevel" &&
                Object.FindAnyObjectByType<LevelSession>()?.Definition != null && Time.timeScale == 1);
            MovePlayer(Object.FindAnyObjectByType<PlayerFoundation>(), Object.FindAnyObjectByType<ExitGate>().transform.position);
            yield return (Func<bool>)(() => Object.FindAnyObjectByType<LevelSession>().Completed);
            Require(Ref<GameObject>(Object.FindAnyObjectByType<GameMenuController>(), "levelCompletePanel").activeInHierarchy &&
                !HasBurst("LevelCompleteConfetti") && Time.timeScale == 0, "Juice OFF must open the outcome immediately without particles.");
            GameFeelDirector.SetEffectsEnabled(true);
        }

        private static IEnumerable<object> CheckCompletionPresentation(LevelSession session, GameMenuController menu,
            PlayerHealth health, bool verifyPixels = false)
        {
            string panelField = string.IsNullOrEmpty(session.Definition.NextScene) ? "victoryPanel" : "levelCompletePanel";
            var panel = Ref<GameObject>(menu, panelField);
            var shade = Ref<GameObject>(menu, "modalShade");
            var burst = Object.FindObjectsByType<ParticleSystem>().Single(system => system.name == "LevelCompleteConfetti(Clone)");
            var camera = GameFeelDirector.Active.GetComponent<Camera>();
            var viewport = camera.WorldToViewportPoint(burst.transform.position);
            Require(menu.HasOutcome && GameMenuController.IsGameplayBlocked && Time.timeScale == 0 &&
                !panel.activeInHierarchy && !shade.activeInHierarchy && burst.main.useUnscaledTime && burst.particleCount > 0,
                "Completion must freeze gameplay with visible particles and no result overlay.");
            Require(viewport.x >= 0.099f && viewport.x <= 0.901f && viewport.y >= 0.119f && viewport.y <= 0.821f &&
                burst.GetComponent<ParticleSystemRenderer>().sortingOrder > 10, "Completion particles must be in the visible foreground.");

            int initialHealth = health.CurrentHealth;
            health.TakeDamage(initialHealth);
            Require(!health.HandleAbyssFall() && health.CurrentHealth == initialHealth, "Player damage must be suppressed during completion.");
            session.Complete(session.CompletionPosition);
            menu.Execute(MenuCommand.Pause);
            yield return 0.18f;
            Require(!panel.activeInHierarchy && !shade.activeInHierarchy && burst != null && burst.particleCount > 0 &&
                CountBursts("LevelCompleteConfetti") == 1, "The panel interrupted or duplicated the completion burst.");
            if (verifyPixels) VerifyCompletionPixels(camera, burst.GetComponent<ParticleSystemRenderer>());
            yield return (Func<bool>)(() => panel.activeInHierarchy && shade.activeInHierarchy);
            Require(Time.timeScale == 0, "The outcome must retain the gameplay freeze.");
            yield return (Func<bool>)(() => !HasBurst("LevelCompleteConfetti"));
        }

        private static void VerifyCompletionPixels(Camera camera, ParticleSystemRenderer renderer)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            int width = 480;
            int height = Mathf.RoundToInt(width / camera.aspect);
            var target = new RenderTexture(width, height, 24);
            var readback = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var previousActive = RenderTexture.active;
            try
            {
                Color32[] Render(bool show)
                {
                    renderer.enabled = show;
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    RenderTexture.active = target;
                    readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    return readback.GetPixels32();
                }

                var without = Render(false);
                var with = Render(true);
                int goldenPixels = 0;
                for (int i = 0; i < with.Length; i++)
                    if (with[i].r > with[i].b + 20 && with[i].g > with[i].b + 10 &&
                        with[i].r > without[i].r + 15 && with[i].g > without[i].g + 8) goldenPixels++;
                Require(goldenPixels >= 10, "The gameplay camera did not visibly render golden completion particles.");
                Debug.Log($"Game feel Play Mode: verified {goldenPixels} visible golden completion pixels.");
            }
            finally
            {
                renderer.enabled = true;
                RenderTexture.active = previousActive;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(readback);
            }
        }

        private static IEnumerable<object> CheckFallingHazards()
        {
            const string rock = "RockImpactBurst";
            const string bomb = "BombExplosionBurst";
            var rockPrefab = AssetDatabase.LoadAssetAtPath<FallingProjectile>("Assets/Prefabs/Phase5/Rock.prefab");
            var bombPrefab = AssetDatabase.LoadAssetAtPath<FallingProjectile>("Assets/Prefabs/Phase5/Bomb.prefab");
            Vector2 padPosition = new Vector2(80, 1);

            SceneManager.LoadScene("Level2");
            yield return (Func<bool>)(() => SceneManager.GetActiveScene().name == "Level2" && Time.timeScale == 1);
            var player = PrepareHazardTestPad(padPosition);
            var health = player.GetComponent<PlayerHealth>();
            int startingHealth = health.CurrentHealth;
            Object.Instantiate(rockPrefab, padPosition + new Vector2(5, 3), Quaternion.identity);
            yield return (Func<bool>)(() => HasBurst(rock));
            Require(CountBursts(rock) == 1 && health.CurrentHealth == startingHealth && Time.timeScale == 1,
                "A rock hitting the floor must produce one burst without damaging the player or stopping time.");
            yield return (Func<bool>)(() => !HasBurst(rock));
            Object.Instantiate(rockPrefab, padPosition + Vector2.up * 3, Quaternion.identity);
            yield return (Func<bool>)(() => health.CurrentHealth < startingHealth && HasBurst(rock));
            var camera = GameFeelDirector.Active.GetComponent<CameraFollow2D>();
            var shakeRemaining = typeof(CameraFollow2D).GetField("shakeRemaining", BindingFlags.NonPublic | BindingFlags.Instance);
            Require(health.CurrentHealth == startingHealth - 1 && CountBursts(rock) == 1 &&
                Time.timeScale == 1 && (float)shakeRemaining.GetValue(camera) > 0 && HasBurst("PlayerDamageSparks"),
                "A damaging rock must shake the camera once without starting hit stop.");
            yield return (Func<bool>)(() => !HasBurst(rock));
            Require(camera.transform.position == FollowPosition(camera), "Rock shake displaced the camera after the effect expired.");

            SceneManager.LoadScene("Level3");
            yield return (Func<bool>)(() => SceneManager.GetActiveScene().name == "Level3" && Time.timeScale == 1);
            player = PrepareHazardTestPad(padPosition);
            health = player.GetComponent<PlayerHealth>();
            startingHealth = health.CurrentHealth;
            Object.Instantiate(bombPrefab, padPosition + new Vector2(5, 3), Quaternion.identity);
            yield return (Func<bool>)(() => HasBurst(bomb));
            Require(CountBursts(bomb) == 1 && health.CurrentHealth == startingHealth && Time.timeScale == 1,
                "A bomb outside damage range must present one explosion without freezing gameplay.");
            yield return (Func<bool>)(() => !HasBurst(bomb));
            Object.Instantiate(bombPrefab, padPosition + new Vector2(1.05f, 3), Quaternion.identity);
            yield return (Func<bool>)(() => health.CurrentHealth < startingHealth && HasBurst(bomb));
            camera = GameFeelDirector.Active.GetComponent<CameraFollow2D>();
            Require(health.CurrentHealth == startingHealth - 2 && CountBursts(bomb) == 1 &&
                Time.timeScale == 0 && (float)shakeRemaining.GetValue(camera) > 0 && !GameMenuController.IsGameplayBlocked,
                "A damaging bomb must apply damage once and start a brief gameplay-only hit stop and shake.");
            var blast = Object.FindObjectsByType<ParticleSystem>().Single(system => system.name == bomb + "(Clone)");
            Require(blast.particleCount == 20 && blast.GetComponentsInChildren<ParticleSystem>()
                .Any(layer => layer.name == "Explosion Flash" && layer.particleCount == 1),
                "The sparks and flash must appear on the detonation frame, including during hit stop.");
            yield return (Func<bool>)(() => Time.timeScale == 1);
            GameFeelDirector.SetEffectsEnabled(false);
            yield return 0.1f;
            Require(!HasBurst(bomb) && !Object.FindObjectsByType<ParticleSystem>().Any(system =>
                system.name == "Explosion Smoke" || system.name == "Explosion Flash"), "Juice OFF left an explosion layer active.");

            var previous = GameFeelDirector.Active;
            Object.FindAnyObjectByType<GameMenuController>().Execute(MenuCommand.Retry);
            yield return (Func<bool>)(() => GameFeelDirector.Active != null && GameFeelDirector.Active != previous && Time.timeScale == 1);
            player = PrepareHazardTestPad(padPosition);
            health = player.GetComponent<PlayerHealth>();
            startingHealth = health.CurrentHealth;
            Object.Instantiate(bombPrefab, padPosition + new Vector2(1.05f, 3), Quaternion.identity);
            yield return (Func<bool>)(() => health.CurrentHealth < startingHealth);
            Require(health.CurrentHealth == startingHealth - 2 && Time.timeScale == 1 &&
                !HasBurst(bomb) && !HasBurst("PlayerDamageSparks"), "Juice OFF altered bomb damage or allowed feedback to play.");
            GameFeelDirector.SetEffectsEnabled(true);
            Debug.Log("Game feel Play Mode: actual rock contacts and bomb fuses, damage, shake, hit stop, cleanup, and Juice OFF.");
        }

        private static PlayerFoundation PrepareHazardTestPad(Vector2 position)
        {
            var pad = new GameObject("Hazard Verification Platform");
            pad.transform.position = position - Vector2.up;
            pad.AddComponent<BoxCollider2D>().size = new Vector2(14, 0.5f);
            var player = Object.FindAnyObjectByType<PlayerFoundation>();
            MovePlayer(player, position);
            return player;
        }

        private static void VerifyRenderedFlash(Material material)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Debug.LogWarning("Game feel Play Mode: a graphics device is required for the shader pixel check.");
                return;
            }

            var cameraObject = new GameObject("Shader Validation Camera");
            var spriteObject = new GameObject("Shader Validation Sprite");
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var target = new RenderTexture(96, 96, 24);
            var readback = new Texture2D(96, 96, TextureFormat.RGBA32, false);
            texture.SetPixels(new[] { Color.red, Color.clear, Color.green, Color.blue });
            texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 1);
            var previousActive = RenderTexture.active;
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.orthographic = true;
                camera.orthographicSize = 1;
                camera.aspect = 1;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << 31;
                spriteObject.layer = 31;
                var renderer = spriteObject.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.color = new Color(0.55f, 0.9f, 1);
                renderer.sharedMaterial = material;

                var block = new MaterialPropertyBlock();
                (Color solid, Color hole) Render(float amount)
                {
                    block.SetFloat(FlashAmount, amount);
                    renderer.SetPropertyBlock(block);
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    RenderTexture.active = target;
                    readback.ReadPixels(new Rect(0, 0, 96, 96), 0, 0);
                    return (readback.GetPixel(24, 24), readback.GetPixel(72, 24));
                }
                var normal = Render(0);
                var flash = Render(1);
                Require(normal.solid.r > 0.2f && normal.solid.r < 0.9f && normal.solid.g < 0.05f &&
                    flash.solid.r > 0.9f && flash.solid.g > 0.9f && flash.solid.b > 0.9f &&
                    normal.hole.maxColorComponent < 0.05f && flash.hole.maxColorComponent < 0.05f,
                    $"Shader pixels differ from the expected tint, white flash and transparent hole. Normal {normal}; flash {flash}.");
                Debug.Log("Game feel Play Mode: URP rendered tinted sprite pixels, white flash and preserved transparency.");
            }
            finally
            {
                RenderTexture.active = previousActive;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(readback);
                Object.Destroy(sprite);
                Object.Destroy(texture);
                Object.Destroy(cameraObject);
                Object.Destroy(spriteObject);
            }
        }

        private static void MovePlayer(PlayerFoundation player, Vector2 position)
        {
            player.Body.position = position;
            player.Body.linearVelocity = Vector2.zero;
            player.transform.position = position;
            Physics2D.SyncTransforms();
        }

        private static void ClickHudToggle(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var system = EventSystem.current;
            var pointer = new PointerEventData(system)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            system.RaycastAll(pointer, hits);
            Require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject,
                "The comparison button did not receive the top safe-area raycast.");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static bool HasBurst(string name) => CountBursts(name) > 0;
        private static int CountBursts(string name) => Object.FindObjectsByType<ParticleSystem>().Count(particle => particle.name == name + "(Clone)");
        private static Vector3 FollowPosition(CameraFollow2D camera) =>
            (Vector3)typeof(CameraFollow2D).GetField("followPosition", BindingFlags.NonPublic |
                BindingFlags.Instance).GetValue(camera);

        private static float Flash(SpriteRenderer visual)
        {
            var block = new MaterialPropertyBlock();
            visual.GetPropertyBlock(block);
            return block.GetFloat(FlashAmount);
        }

        private static T Ref<T>(Object owner, string field) where T : Object =>
            (T)new SerializedObject(owner).FindProperty(field).objectReferenceValue;

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
