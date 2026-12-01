using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine.Audio;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using U = Zhuzbai.Platformer.Editor.GameEditorUtility;

namespace Zhuzbai.Platformer.Editor
{
    public static class GameAudioSetup
    {
        public const string PrefabPath = "Assets/Prefabs/Phase4/AudioManager.prefab";
        private static readonly string[] Scenes = { U.Menu, U.Level, "Assets/Scenes/Level2.unity", "Assets/Scenes/Level3.unity", "Assets/Scenes/Level4.unity", EnemyArenaSetup.ScenePath };
        private static readonly string[] Fields = { "music", "mainMenuMusic", "levelMusic", "bossMusic", "arenaMusic", "gameOver", "win", "footsteps", "coin", "jump", "fall", "shoot", "damage", "click" };
        private static readonly string[,] ImportedClips = {
            { "music", "Assets/Audio/Music/MainMenuMusic.mp3" },
            { "mainMenuMusic", "Assets/Audio/Music/MainMenuMusic.mp3" },
            { "levelMusic", "Assets/Audio/Music/LevelMusic.mp3" },
            { "bossMusic", "Assets/Audio/Music/BossMusic.mp3" },
            { "arenaMusic", "Assets/Audio/Music/ArenaMusic.mp3" },
            { "coin", "Assets/Audio/CoinSound.mp3" },
            { "jump", "Assets/Audio/JumpSound.mp3" },
            { "shoot", "Assets/Audio/ShootSound.mp3" },
            { "damage", "Assets/Audio/DamageSound.mp3" },
            { "fall", "Assets/Audio/DamageSound.mp3" },
            { "gameOver", "Assets/Audio/GameOverSound.mp3" },
            { "win", "Assets/Audio/WinSound.mp3" },
            { "click", "Assets/Audio/SFX/UIClick.mp3" },
            { "footsteps", "Assets/Audio/SFX/Footsteps.mp3" }
        };
        [MenuItem("Tools/Zhuzbai/Setup Game Audio")]
        public static void Apply()
        {
            U.RequireEditMode();
            if (!File.Exists(U.Level)) throw new FileNotFoundException("MainLevel is missing. Audio setup never regenerates the level.");
            ConfigureImporters();
            ConfigureSettings();
            var prefab = EnsurePrefab();
            foreach (string path in Scenes)
                U.EditScene(path, scene => ConnectScene(scene, prefab, scene.name != "MainMenu"));
            AssetDatabase.SaveAssets();
            Debug.Log("Game audio applied: imported MP3s, scene music, and gameplay event references.");
        }
        public static GameObject EnsurePrefab()
        {
            U.Folder("Assets/Audio/Music"); U.Folder("Assets/Audio/SFX"); U.Folder("Assets/Prefabs/Phase4");
            bool existing = File.Exists(PrefabPath);
            var root = existing ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("AudioManager");
            try
            {
                var manager = root.GetComponent<AudioManager>();
                if (existing && manager == null) throw new InvalidOperationException("Existing AudioManager prefab belongs to another system; it will not be overwritten.");
                if (manager == null) manager = root.AddComponent<AudioManager>();
                U.Reference(manager, "mixer", GameAudioMixerSetup.Ensure());
                U.References(manager, "gameplayCues", Enum.GetValues(typeof(GameSound)).Cast<GameSound>()
                    .Where(sound => sound >= GameSound.Landing).Select(sound => LoadCue(sound)).ToArray());
                for (int i = 0; i < ImportedClips.GetLength(0); i++)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ImportedClips[i, 1]);
                    if (clip == null) throw new FileNotFoundException("Imported audio clip is missing", ImportedClips[i, 1]);
                    U.Reference(manager, ImportedClips[i, 0], clip);
                }
                RepairManager(manager);
                var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
                if (!success) throw new IOException("Could not save AudioManager prefab.");
                return saved;
            }
            finally
            {
                if (existing) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
        }
        public static void ConnectScene(Scene scene, GameObject prefab, bool gameplay)
        {
            var managers = U.All<AudioManager>(scene);
            if (managers.Length > 1) throw new InvalidOperationException("Multiple AudioManagers found in " + scene.name + ". Resolve duplicates first.");
            var manager = managers.Length == 0
                ? ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<AudioManager>()
                : managers[0];
            // Apply the imported clips to existing instances as well as the prefab.
            var template = new SerializedObject(prefab.GetComponent<AudioManager>());
            var instance = new SerializedObject(manager);
            foreach (string field in Fields)
                instance.FindProperty(field).objectReferenceValue = template.FindProperty(field).objectReferenceValue;
            instance.FindProperty("mixer").objectReferenceValue = template.FindProperty("mixer").objectReferenceValue;
            instance.ApplyModifiedPropertiesWithoutUndo();
            var clips = template.FindProperty("gameplayCues");
            U.References(manager, "gameplayCues", Enumerable.Range(0, clips.arraySize)
                .Select(i => (AudioClip)clips.GetArrayElementAtIndex(i).objectReferenceValue).ToArray());
            RepairManager(manager);
            if (!gameplay) return;
            var players = U.All<PlayerFoundation>(scene);
            var bridges = U.All<GameplayAudioBridge>(scene);
            if (players.Length != 1 || bridges.Length > 1) throw new InvalidOperationException("Expected one player and at most one audio bridge.");
            var bridge = bridges.Length == 1 ? bridges[0] : new GameObject("Phase4 Audio Events").AddComponent<GameplayAudioBridge>();
            U.Reference(bridge, "player", players[0]);
            U.Reference(bridge, "health", players[0].GetComponent<PlayerHealth>());
            U.References(bridge, "coins", U.All<CoinCollectible>(scene));
            U.References(bridge, "fallZones", U.All<FallHazard>(scene));
        }
        private static void RepairManager(AudioManager manager)
        {
            manager.ConfigureAudioSources();
            EditorUtility.SetDirty(manager);
            if (PrefabUtility.IsPartOfPrefabInstance(manager)) PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
            foreach (var source in manager.GetComponentsInChildren<AudioSource>(true))
            {
                EditorUtility.SetDirty(source);
                if (PrefabUtility.IsPartOfPrefabInstance(source)) PrefabUtility.RecordPrefabInstancePropertyModifications(source);
            }
        }
        [MenuItem("Tools/Zhuzbai/Test Game Audio")]
        public static void TestChannelInitialization()
        {
            U.RequireEditMode();
            // Isolated native-Unity regression check; no scenes/prefabs/WAVs are saved or edited.
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("Audio channel regression test");
                SceneManager.MoveGameObjectToScene(root, preview);
                foreach (string channel in new[] { "music", "effects", "ui", "footsteps" })
                    new GameObject(channel + " Channel").transform.SetParent(root.transform, false);
                var manager = root.AddComponent<AudioManager>();
                manager.ConfigureAudioSources();
                var first = TestSources(manager);
                manager.ConfigureAudioSources();
                if (!first.SequenceEqual(TestSources(manager))) throw new InvalidOperationException("Repeated initialization replaced healthy sources.");

                // Destroyed Unity objects are managed wrappers that compare == null. Both the
                // missing music and missing SFX component must be recreated on their existing GOs.
                UnityEngine.Object.DestroyImmediate(first[0]);
                UnityEngine.Object.DestroyImmediate(first[1]);
                manager.ConfigureAudioSources();
                var repaired = TestSources(manager);
                if (repaired[2] != first[2] || repaired[3] != first[3])
                    throw new InvalidOperationException("Repair replaced an unrelated healthy audio channel.");
                // Also repair accidentally shared serialized channel references without adding sources.
                U.Reference(manager, "effectsSource", repaired[0]);
                manager.ConfigureAudioSources();
                if (!repaired.SequenceEqual(TestSources(manager))) throw new InvalidOperationException("Shared-source repair failed.");
                Debug.Log("Audio channel initialization test passed: empty channels, repeated setup, removed Music/SFX sources, and shared references. Exactly five sources remain.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
        private static AudioSource[] TestSources(AudioManager manager)
        {
            var data = new SerializedObject(manager);
            var sources = new[] { "musicSource", "effectsSource", "uiSource", "footstepsSource", "alternateMusicSource" }
                .Select(field => data.FindProperty(field).objectReferenceValue as AudioSource).ToArray();
            if (sources.Any(source => source == null || !source.enabled || source.playOnAwake || source.spatialBlend != 0) ||
                sources.Distinct().Count() != 5 || manager.GetComponentsInChildren<AudioSource>(true).Length != 5 ||
                !sources[0].loop || sources[1].loop || sources[2].loop || !sources[3].loop || !sources[4].loop)
                throw new InvalidOperationException("Audio channel initialization regression: missing, duplicate, or misconfigured sources.");
            return sources;
        }
        [MenuItem("Tools/Zhuzbai/Validate Game Audio")]
        public static void Validate()
        {
            U.RequireEditMode();
            GameAudioMixerSetup.ValidateConfiguration();
            var laser = LoadCue(GameSound.ShooterLaser);
            var laserImporter = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(laser));
            var laserSettings = laserImporter.defaultSampleSettings;
            if (!laserImporter.forceToMono || laserSettings.loadType != AudioClipLoadType.DecompressOnLoad ||
                laserSettings.compressionFormat != AudioCompressionFormat.ADPCM)
                throw new InvalidOperationException("ShooterLaser must use mono ADPCM with Decompress On Load.");
            foreach (string path in Scenes)
                U.EditScene(path, scene => {
                    var managers = U.All<AudioManager>(scene);
                    if (managers.Length != 1) throw new InvalidOperationException("Expected exactly one AudioManager in " + path);
                    var data = new SerializedObject(managers[0]);
                    foreach (string field in Fields)
                    {
                        var clip = data.FindProperty(field).objectReferenceValue as AudioClip;
                        if (clip == null || clip.length <= 0) throw new InvalidOperationException("Missing/empty audio clip: " + field);
                        for (int i = 0; i < ImportedClips.GetLength(0); i++)
                            if (ImportedClips[i, 0] == field && AssetDatabase.GetAssetPath(clip) != ImportedClips[i, 1])
                                throw new InvalidOperationException("Incorrect imported clip: " + field);
                    }
                    var channels = new[] { "musicSource", "effectsSource", "uiSource", "footstepsSource", "alternateMusicSource" }
                        .Select(field => data.FindProperty(field).objectReferenceValue as AudioSource).ToArray();
                    if (channels.Any(source => source == null || source.playOnAwake || source.spatialBlend != 0) || channels.Distinct().Count() != 5)
                        throw new InvalidOperationException("Audio requires five distinct 2D sources without Play On Awake.");
                    foreach (var source in channels)
                        if (!source.enabled || !source.gameObject.activeInHierarchy || !source.transform.IsChildOf(managers[0].transform) ||
                            source.GetComponents<AudioSource>().Length != 1)
                            throw new InvalidOperationException("Each manager channel needs one enabled, local AudioSource on an active GameObject.");
                    if (!channels[0].loop || channels[1].loop || channels[2].loop || !channels[3].loop ||
                        channels[0].clip != data.FindProperty("music").objectReferenceValue ||
                        channels[3].clip != data.FindProperty("footsteps").objectReferenceValue)
                        throw new InvalidOperationException("Music/footstep loop or clip configuration is incorrect. Run Apply Game Audio.");
                    var mixer = data.FindProperty("mixer").objectReferenceValue as AudioMixer;
                    if (mixer == null || mixer.FindSnapshot("Normal") == null || mixer.FindSnapshot("Paused") == null ||
                        new[] { "MasterVol", "MusicVol", "SFXVol" }.Any(parameter => !mixer.GetFloat(parameter, out _)))
                        throw new InvalidOperationException("Missing mixer, snapshot or exposed parameter.");
                    var routes = new[] { "Tracks", "SFX", "UI", "SFX", "Tracks" };
                    for (int i = 0; i < routes.Length; i++)
                        if (channels[i].outputAudioMixerGroup != mixer.FindMatchingGroups(routes[i]).Single())
                            throw new InvalidOperationException("Incorrect route: " + channels[i].name);
                    var cues = data.FindProperty("gameplayCues");
                    var sounds = Enum.GetValues(typeof(GameSound)).Cast<GameSound>()
                        .Where(sound => sound >= GameSound.Landing).ToArray();
                    if (cues.arraySize != sounds.Length)
                        throw new InvalidOperationException("Gameplay audio cue count differs from the sound list.");
                    for (int i = 0; i < sounds.Length; i++)
                        if (cues.GetArrayElementAtIndex(i).objectReferenceValue != LoadCue(sounds[i]))
                            throw new InvalidOperationException("Incorrect gameplay audio slot: " + sounds[i]);
                    var settings = U.All<AudioSettingsPanel>(scene).Single();
                    var settingsData = new SerializedObject(settings);
                    foreach (string field in new[] { "masterSlider", "masterValue", "musicSlider", "sfxSlider" })
                        if (settingsData.FindProperty(field).objectReferenceValue == null)
                            throw new InvalidOperationException("Unwired settings field: " + field);
                    foreach (var root in scene.GetRootGameObjects())
                        foreach (var child in root.GetComponentsInChildren<Transform>(true))
                            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) != 0)
                                throw new InvalidOperationException("Missing script on " + child.name + " in " + scene.name);
                    if (path != U.Menu)
                    {
                        var bridges = U.All<GameplayAudioBridge>(scene);
                        if (bridges.Length != 1) throw new InvalidOperationException("Missing or duplicated gameplay audio bridge.");
                        var bridge = new SerializedObject(bridges[0]);
                        foreach (string field in new[] { "player", "health" })
                            if (bridge.FindProperty(field).objectReferenceValue == null) throw new InvalidOperationException("Missing audio event reference: " + field);
                        CheckSubscriptions(bridge.FindProperty("coins"), U.All<CoinCollectible>(scene));
                        CheckSubscriptions(bridge.FindProperty("fallZones"), U.All<FallHazard>(scene));
                    }
                }, false);
            Debug.Log("Game audio validated in all six scenes: assigned clips, distinct channels, one manager per scene, and gameplay event references.");
        }
        private static AudioClip LoadCue(GameSound sound)
        {
            string basePath = "Assets/Audio/SFX/" + sound;
            var mp3 = AssetDatabase.LoadAssetAtPath<AudioClip>(basePath + ".mp3");
            var wav = AssetDatabase.LoadAssetAtPath<AudioClip>(basePath + ".wav");
            if (mp3 != null && wav != null)
                throw new InvalidOperationException("Duplicate MP3 and WAV gameplay cue: " + basePath);
            var clip = mp3 != null ? mp3 : wav;
            if (clip == null || clip.length <= 0)
                throw new FileNotFoundException("Missing or empty MP3 or WAV gameplay cue", basePath);
            return clip;
        }

        private static void ConfigureSettings()
        {
            const string path = "Assets/Prefabs/Phase4/SettingsPanel.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                GameMenuSetup.ConfigureMasterVolume(root.GetComponent<AudioSettingsPanel>());
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigureImporters()
        {
            var paths = Directory.EnumerateFiles("Assets/Audio", "*.mp3", SearchOption.AllDirectories)
                .Concat(Directory.EnumerateFiles("Assets/Audio", "*.wav", SearchOption.AllDirectories));
            foreach (string path in paths)
            {
                string assetPath = path.Replace('\\', '/');
                var importer = (AudioImporter)AssetImporter.GetAtPath(assetPath);
                bool music = assetPath.StartsWith("Assets/Audio/Music/", StringComparison.Ordinal);
                bool stinger = assetPath.EndsWith("WinSound.mp3") || assetPath.EndsWith("GameOverSound.mp3");
                var original = importer.defaultSampleSettings;
                var settings = original;
                settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = music || stinger ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                if (music) settings.quality = 0.75f;
                bool mono = !music && !stinger;
                if (settings.Equals(original) && importer.forceToMono == mono) continue;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = mono;
                importer.SaveAndReimport();
            }
        }

        public static void ApplyAndValidate()
        {
            Apply();
            Validate();
            TestChannelInitialization();
        }

        public static void BuildAndroid()
        {
            Validate();
            const string path = "build/DariusGame-Audio.apk";
            Directory.CreateDirectory("build");
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Android build failed: " + report.summary.result);
            Debug.Log("Game audio Android build succeeded: " + path);
        }

        private static void CheckSubscriptions<T>(SerializedProperty array, T[] expected) where T : UnityEngine.Object
        {
            if (array.arraySize != expected.Length) throw new InvalidOperationException("Audio event subscription count differs from scene objects.");
            for (int i = 0; i < expected.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < array.arraySize; j++) if (array.GetArrayElementAtIndex(j).objectReferenceValue == expected[i]) found = true;
                if (!found) throw new InvalidOperationException("A gameplay audio event subscription is missing.");
            }
        }
    }
}
