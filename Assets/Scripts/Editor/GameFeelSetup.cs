using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using U = Zhuzbai.Platformer.Editor.GameEditorUtility;

namespace Zhuzbai.Platformer.Editor
{
    public static class GameFeelSetup
    {
        private const string Art = "Assets/Art/Effects";
        private const string Prefabs = "Assets/Prefabs/Effects";
        private const string SettingsPath = "Assets/Settings/GameFeelSettings.asset";
        private const string ProfilePath = "Assets/Settings/GameplayVolumeProfile.asset";
        private const string ProfilingProfile = "Assets/Settings/Build Profiles/Android Profiling.asset";

        private static readonly string[] Scenes = { "MainLevel", "Level2", "Level3", "Level4", "EnemyAI" };
        private static readonly string[] EnemyPrefabs =
        {
            "Phase5/PatrolEnemy", "Enemies/Patroller", "Enemies/Shooter", "Enemies/Charger", "Boss/ShadowKing"
        };

        private static readonly (string name, int count, int order, float speed, float size, float angle, Color color)[] Bursts =
        {
            ("BulletImpactSparks", 12, -1, 2.8f, 0.075f, 28, new Color(1, 0.79f, 0.43f)),
            ("EnemyDeathBurst", 18, -1, 2.3f, 0.095f, 60, new Color(0.66f, 0.77f, 0.96f)),
            ("PlayerDamageSparks", 14, -1, 2.1f, 0.105f, 50, new Color(1, 0.34f, 0.41f)),
            ("CoinPickupSparkles", 9, -1, 1.45f, 0.085f, 46, new Color(1, 0.83f, 0.28f)),
            ("JumpDust", 6, -1, 0.85f, 0.1f, 65, new Color(0.79f, 0.73f, 0.62f, 0.64f)),
            ("LandingDust", 9, -1, 1.05f, 0.13f, 75, new Color(0.79f, 0.73f, 0.62f, 0.72f)),
            ("ShadowKingDefeatBurst", 28, -1, 3.4f, 0.16f, 66, new Color(0.9f, 0.4f, 0.93f)),
            ("LevelCompleteConfetti", 24, 15, 2.6f, 0.23f, 64, new Color(1, 0.68f, 0.12f)),
            ("RockImpactBurst", 10, -1, 2.2f, 0.13f, 52, new Color(0.66f, 0.58f, 0.48f)),
            ("BombExplosionBurst", 20, -1, 3.9f, 0.14f, 0, new Color(1, 0.34f, 0.08f))
        };

        [MenuItem("Tools/Zhuzbai/Game Feel/Apply Gameplay Feedback")]
        public static void Apply()
        {
            U.RequireEditMode();
            var shader = ShaderGraph();
            var flash = EnsureMaterial(Art + "/SpriteHitFlash.mat", shader);
            var settings = UpdateParticleLibrary();
            var profile = EnsureVolumeProfile();

            foreach (string relativePath in EnemyPrefabs)
            {
                string path = $"Assets/Prefabs/{relativePath}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    WireEnemies(root.GetComponentsInChildren<MonoBehaviour>(true), flash);
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new IOException("Could not save " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            foreach (string name in Scenes)
                U.EditScene($"Assets/Scenes/{name}.unity", scene => WireScene(scene, settings, profile, flash));
            EnsureProfilingProfile();
            AssetDatabase.SaveAssets();
            Validate();
        }

        [MenuItem("Tools/Zhuzbai/Game Feel/Refresh Particle Library")]
        public static void RefreshParticleLibrary()
        {
            U.RequireEditMode();
            UpdateParticleLibrary();
            AssetDatabase.SaveAssets();
        }

        private static GameFeelSettings UpdateParticleLibrary()
        {
            U.Folder(Prefabs);
            var material = EnsureMaterial(Art + "/PixelBurst.mat", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            if (material.GetFloat("_Surface") != 1)
            {
                material.SetFloat("_Surface", 1);
                BaseShaderGUI.SetupMaterialBlendMode(material);
                EditorUtility.SetDirty(material);
            }
            var settings = AssetDatabase.LoadAssetAtPath<GameFeelSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<GameFeelSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            var prefabs = Enumerable.Range(0, Bursts.Length).Select(index => EnsureBurst(index, material)).ToArray();
            U.References(settings, "particles", prefabs);
            return settings;
        }

        private static Shader ShaderGraph()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Art + "/SpriteHitFlash.shadergraph");
            Require(shader != null && shader.FindPropertyIndex("_MainTex") >= 0 &&
                shader.FindPropertyIndex("_FlashAmount") >= 0, "Sprite Hit Flash Shader Graph did not import with its properties.");
            var limits = shader.GetPropertyRangeLimits(shader.FindPropertyIndex("_FlashAmount"));
            Require(limits == new Vector2(0, 1), "Flash Amount must be a 0–1 slider.");
            var errors = ShaderUtil.GetShaderMessages(shader).Where(message => message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            Require(errors.Length == 0, string.Join("\n", errors.Select(error => error.message)));
            return shader;
        }

        private static Material EnsureMaterial(string path, Shader shader)
        {
            Require(shader != null, "The shader required by " + path + " is missing.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static ParticleSystem EnsureBurst(int index, Material material)
        {
            var preset = Bursts[index];
            string path = $"{Prefabs}/{preset.name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ParticleSystem>(path);
            if (existing != null)
            {
                if (index == (int)GameplayEffect.LevelComplete)
                {
                    var contents = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        ConfigureCompletionBurst(contents.GetComponent<ParticleSystem>());
                        Require(PrefabUtility.SaveAsPrefabAsset(contents, path) != null, "Could not save the level completion burst.");
                    }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                    return AssetDatabase.LoadAssetAtPath<ParticleSystem>(path);
                }
                return existing;
            }
            var root = new GameObject(preset.name);
            try
            {
                var burst = ConfigureBurst(root, material, preset.count, preset.order, preset.speed, preset.size, preset.angle, preset.color);
                var main = burst.main;
                main.stopAction = ParticleSystemStopAction.Destroy;
                var effect = (GameplayEffect)index;
                switch (effect)
                {
                    case GameplayEffect.LevelComplete:
                        ConfigureCompletionBurst(burst);
                        break;
                    case GameplayEffect.BossDefeat:
                        var shape = burst.shape;
                        shape.radius = 0.46f;
                        main.startColor = new ParticleSystem.MinMaxGradient(preset.color, new Color(0.64f, 0.49f, 0.91f));
                        break;
                    case GameplayEffect.RockImpact:
                        main.duration = 0.6f;
                        main.gravityModifier = 0.9f;
                        AddDust(root, material, "Impact Dust", 8, new Color(0.75f, 0.67f, 0.58f, 0.48f));
                        break;
                    case GameplayEffect.BombExplosion:
                        main.duration = 0.6f;
                        main.startColor = new ParticleSystem.MinMaxGradient(preset.color, new Color(1, 0.88f, 0.24f));
                        var radial = burst.shape;
                        radial.shapeType = ParticleSystemShapeType.Circle;
                        radial.rotation = new Vector3(90, 0, 0);
                        radial.scale = Vector3.one;
                        AddDust(root, material, "Explosion Smoke", 7, new Color(0.42f, 0.38f, 0.37f, 0.4f));
                        var flash = ConfigureBurst(ParticleChild(root, "Explosion Flash"), material, 1, -1, 0, 0.34f, 0,
                            new Color(1, 0.86f, 0.55f, 0.8f));
                        var flashMain = flash.main;
                        flashMain.startLifetime = 0.085f;
                        flashMain.startSize = 0.34f;
                        flashMain.gravityModifier = 0;
                        var flashShape = flash.shape;
                        flashShape.enabled = false;
                        break;
                }
                return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<ParticleSystem>();
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void ConfigureCompletionBurst(ParticleSystem burst)
        {
            var preset = Bursts[(int)GameplayEffect.LevelComplete];
            var main = burst.main;
            main.gravityModifier = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.13f, preset.size);
            main.startColor = new ParticleSystem.MinMaxGradient(preset.color, new Color(1, 0.95f, 0.53f));
            var shape = burst.shape;
            shape.radius = 0.32f;
            var renderer = burst.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = preset.order;
            renderer.maxParticleSize = 0.032f;
        }

        private static GameObject ParticleChild(GameObject root, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            return child;
        }

        private static void AddDust(GameObject root, Material material, string name, int count, Color color)
        {
            var dust = ConfigureBurst(ParticleChild(root, name), material, count, -2, 0.9f, 0.18f, 75, color);
            var main = dust.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.27f, 0.52f);
            main.gravityModifier = -0.05f;
            var size = dust.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.55f, 1, 1));
        }

        private static ParticleSystem ConfigureBurst(GameObject root, Material material, int count, int order,
            float speed, float startSize, float angle, Color tint)
        {
            var burst = root.AddComponent<ParticleSystem>();
            var main = burst.main;
            main.playOnAwake = false;
            main.duration = 0.5f;
            main.loop = false;
            main.useUnscaledTime = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 50;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.48f, startSize);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.34f, speed);
            main.startColor = tint;
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            main.gravityModifier = 0.35f;

            var shape = burst.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.14f;
            shape.angle = angle;
            shape.scale = new Vector3(1, 0.2f, 1);

            var emission = burst.emission;
            emission.rateOverTime = 0;
            emission.rateOverDistance = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.88f, 0.28f), new GradientAlphaKey(0, 1) });
            var color = burst.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
            var size = burst.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.18f));

            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerName = "Default";
            renderer.sortingOrder = order;
            renderer.maxParticleSize = 0.024f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return burst;
        }

        private static VolumeProfile EnsureVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.38f);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(3);
            var adjustments = profile.Add<ColorAdjustments>();
            adjustments.contrast.Override(9);
            adjustments.saturation.Override(5);
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(0.17f);
            vignette.smoothness.Override(0.4f);
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void WireEnemies(MonoBehaviour[] components, Material material)
        {
            foreach (var enemy in components)
            {
                if (enemy is not EnemyHealth && enemy is not PatrolEnemy && enemy is not ShadowKingHealth) continue;
                SpriteRenderer visual;
                if (enemy is ShadowKingHealth)
                    visual = (SpriteRenderer)new SerializedObject(enemy.GetComponent<ShadowKingBoss>()).FindProperty("visual").objectReferenceValue;
                else if (enemy.TryGetComponent(out EnemyPerception2D perception))
                    visual = perception.Visual;
                else
                    visual = enemy.GetComponent<SpriteRenderer>();
                Require(visual != null, "Missing enemy body sprite on " + enemy.name);

                if (!enemy.TryGetComponent(out HitFlash flash)) flash = enemy.gameObject.AddComponent<HitFlash>();
                U.Reference(flash, "visual", visual);
                if (visual.sharedMaterial != material)
                {
                    visual.sharedMaterial = material;
                    EditorUtility.SetDirty(visual);
                    if (PrefabUtility.IsPartOfPrefabInstance(visual)) PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
                }

                if (enemy is EnemyHealth && !PrefabUtility.IsPartOfPrefabInstance(enemy))
                {
                    var data = new SerializedObject(enemy);
                    var palette = data.FindProperty("deathBurstColor");
                    palette.colorValue = enemy.GetComponent<ShooterEnemy>() != null ? new Color(0.4f, 0.83f, 0.94f) :
                        enemy.GetComponent<ChargerEnemy>() != null ? new Color(0.92f, 0.48f, 0.44f) : new Color(0.66f, 0.77f, 0.96f);
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static void WireScene(Scene scene, GameFeelSettings settings, VolumeProfile profile, Material flash)
        {
            var follow = U.All<CameraFollow2D>(scene).Single();
            var camera = follow.GetComponent<Camera>();
            camera.allowMSAA = false;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.volumeLayerMask = 1 << LayerMask.NameToLayer("Default");
            if (!follow.TryGetComponent(out GameFeelDirector director)) director = camera.gameObject.AddComponent<GameFeelDirector>();

            var volume = U.All<Volume>(scene).SingleOrDefault(component => component.name == "Gameplay Volume");
            if (volume == null) volume = new GameObject("Gameplay Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            U.Reference(director, "settings", settings);
            U.Reference(director, "gameplayVolume", volume);
            U.Reference(director, "player", U.All<PlayerFoundation>(scene).Single());
            WireEnemies(U.All<MonoBehaviour>(scene), flash);

            var safeArea = U.All<MenuSafeArea>(scene).Single();
            if (safeArea.GetComponentInChildren<GameplayEffectsHud>(true) == null) CreateHud((RectTransform)safeArea.transform);
        }

        private static void CreateHud(RectTransform safeArea)
        {
            var root = CreateRect("Gameplay Effects HUD", safeArea, new Vector2(272, 68), new Vector2(0, 22));
            var background = new Color(0.055f, 0.075f, 0.12f, 0.88f);
            var toggleRect = CreateRect("Effects Toggle", root, new Vector2(150, 68), new Vector2(-61, 0), 0.5f);
            var buttonImage = toggleRect.gameObject.AddComponent<Image>();
            buttonImage.color = background;
            var button = toggleRect.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var toggleLabel = CreateText("Effects Status", toggleRect, "JUICE ON");

            var fpsRect = CreateRect("Frame Rate", root, new Vector2(110, 68), new Vector2(80, 0), 0.5f);
            var fpsBackground = fpsRect.gameObject.AddComponent<Image>();
            fpsBackground.color = background;
            fpsBackground.raycastTarget = false;
            var fpsLabel = CreateText("Frame Rate Value", fpsRect, "– FPS");

            var hud = root.gameObject.AddComponent<GameplayEffectsHud>();
            U.Reference(hud, "toggle", button);
            U.Reference(hud, "effectsLabel", toggleLabel);
            U.Reference(hud, "fpsLabel", fpsLabel);
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 size, Vector2 position, float yAnchor = 0)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, yAnchor);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static Text CreateText(string name, RectTransform parent, string value)
        {
            var rect = CreateRect(name, parent, parent.sizeDelta, Vector2.zero, 0.5f);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 24;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.94f, 0.97f, 1);
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        private static void EnsureProfilingProfile()
        {
            if (!File.Exists(ProfilingProfile))
            {
                string original = Directory.GetFiles("Assets/Settings/Build Profiles", "Android*.asset").Single();
                Require(AssetDatabase.CopyAsset(original.Replace('\\', '/'), ProfilingProfile), "Could not duplicate the Android profile.");
            }
            var profile = AssetDatabase.LoadMainAssetAtPath(ProfilingProfile);
            var data = new SerializedObject(profile);
            var platform = data.FindProperty("m_PlatformBuildProfile");
            platform.FindPropertyRelative("m_Development").boolValue = true;
            platform.FindPropertyRelative("m_ConnectProfiler").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Zhuzbai/Game Feel/Validate Gameplay Feedback")]
        public static void Validate()
        {
            var shader = ShaderGraph();
            var settings = AssetDatabase.LoadAssetAtPath<GameFeelSettings>(SettingsPath);
            Require(settings != null && settings.ActiveBurstLimit > 0, "Missing burst settings.");
            foreach (GameplayEffect effect in Enum.GetValues(typeof(GameplayEffect)))
            {
                var burst = settings.GetParticles(effect);
                Require(burst != null && burst.main.stopAction == ParticleSystemStopAction.Destroy, "Missing self-cleaning burst for " + effect);
                if (effect == GameplayEffect.LevelComplete)
                    Require(burst.GetComponent<ParticleSystemRenderer>().sortingOrder >= 15 && settings.CompletionPresentationSeconds > 0,
                        "The level completion burst must be in front of the player and have time to play.");
                var layers = burst.GetComponentsInChildren<ParticleSystem>();
                int expectedLayers = effect == GameplayEffect.BombExplosion ? 3 : effect == GameplayEffect.RockImpact ? 2 : 1;
                Require(layers.Length == expectedLayers, "Incorrect number of particle layers for " + effect);
                foreach (var layer in layers)
                {
                    var main = layer.main;
                    Require(!main.loop && !main.playOnAwake && !main.useUnscaledTime && main.maxParticles <= 50 &&
                        (layer == burst || main.stopAction == ParticleSystemStopAction.None) &&
                        layer.emission.rateOverTime.constant == 0 && layer.emission.burstCount == 1 &&
                        layer.colorOverLifetime.enabled && layer.sizeOverLifetime.enabled &&
                        layer.GetComponent<ParticleSystemRenderer>().sharedMaterial != null, "Invalid particle layer for " + effect);
                }
            }
            foreach (string name in Scenes)
            {
                U.EditScene($"Assets/Scenes/{name}.unity", scene =>
                {
                    var director = U.All<GameFeelDirector>(scene).Single();
                    var data = new SerializedObject(director);
                    Require(data.FindProperty("settings").objectReferenceValue == settings &&
                        data.FindProperty("player").objectReferenceValue != null, name + " effect references are missing.");
                    var camera = director.GetComponent<UniversalAdditionalCameraData>();
                    var volume = (Volume)data.FindProperty("gameplayVolume").objectReferenceValue;
                    Require(volume != null && volume.isGlobal && camera.renderPostProcessing &&
                        (camera.volumeLayerMask.value & (1 << volume.gameObject.layer)) != 0 &&
                        volume.sharedProfile.TryGet(out Bloom bloom) && bloom.intensity.overrideState &&
                        volume.sharedProfile.TryGet(out ColorAdjustments adjustments) && adjustments.contrast.overrideState &&
                        volume.sharedProfile.TryGet(out Vignette vignette) && vignette.intensity.overrideState, name + " post-processing is incomplete.");
                    var hud = U.All<GameplayEffectsHud>(scene).Single();
                    Require(hud.GetComponentInParent<MenuSafeArea>() != null && hud.GetComponentInParent<GraphicRaycaster>() != null,
                        name + " HUD needs a raycastable safe area.");
                    var enemies = U.All<MonoBehaviour>(scene).Where(component => component is EnemyHealth or PatrolEnemy or ShadowKingHealth);
                    foreach (var enemy in enemies)
                    {
                        var flash = enemy.GetComponents<HitFlash>().Single();
                        var visual = (SpriteRenderer)new SerializedObject(flash).FindProperty("visual").objectReferenceValue;
                        Require(visual != null && visual.sharedMaterial != null && visual.sharedMaterial.shader == shader,
                            enemy.name + " is missing its Sprite Hit Flash material.");
                    }
                }, false);
                Debug.Log("Game feel validated: " + name);
            }
        }

        [MenuItem("Tools/Zhuzbai/Game Feel/Build Android Profiling APK")]
        public static void BuildAndroidProfiling()
        {
            Validate();
            Directory.CreateDirectory("build");
            const string output = "build/DariusGame-Pooled-Profiling.apk";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.ConnectWithProfiler
            });
            Require(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded,
                "Android profiling build failed: " + report.summary.result);
            Debug.Log("Android profiling APK built: " + output);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
