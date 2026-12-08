using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace Zhuzbai.Platformer
{
    public enum GameSound
    {
        Coin, Jump, Fall, Shoot, Damage, Click, Landing, PlayerDeath, BulletImpact, GateUnlock,
        RockWarning, RockImpact, BombWarning, BombFuse, BombExplosion, EnemyDeath,
        PatrollerWindup, PatrollerAttack, ShooterWindup, ChargerWindup, ChargerAttack,
        BossEnergyWindup, BossEnergyAttack, BossWaveWindup, BossWaveAttack, ShooterLaser
    }

    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }
        [SerializeField] private AudioClip music = null;
        [SerializeField] private AudioClip mainMenuMusic = null;
        [SerializeField] private AudioClip levelMusic = null;
        [SerializeField] private AudioClip bossMusic = null;
        [SerializeField] private AudioClip arenaMusic = null;
        [SerializeField] private AudioClip gameOver = null;
        [SerializeField] private AudioClip win = null;
        [SerializeField] private AudioClip footsteps = null;
        [SerializeField] private AudioClip coin = null;
        [SerializeField] private AudioClip jump = null;
        [SerializeField] private AudioClip fall = null;
        [SerializeField] private AudioClip shoot = null;
        [SerializeField] private AudioClip damage = null;
        [SerializeField] private AudioClip click = null;
        [SerializeField] private AudioSource musicSource = null;
        [SerializeField] private AudioSource effectsSource = null;
        [SerializeField] private AudioSource uiSource = null;
        [SerializeField] private AudioSource footstepsSource = null;
        [SerializeField] private AudioMixer mixer;
        [SerializeField] private AudioSource alternateMusicSource;
        [SerializeField] private AudioClip[] gameplayCues;
        public const string MasterKey = "Zhuzbai.MasterVolume";
        public float MasterVolume { get; private set; }
        public float SfxVolume { get; private set; }
        public float MusicVolume { get; private set; }
        public bool Fullscreen { get; private set; }
        private bool gameplayPaused;
        private bool arenaOutcomeActive;
        private AudioSource targetMusic;
        private AudioClip queuedMusic;
        private float crossfadeRemaining;
        private const float MusicGain = 0.65f;
        private readonly AudioSource[] variedVoices = new AudioSource[6];
        private readonly HashSet<AudioSource> shooterCharges = new HashSet<AudioSource>();
        private readonly float[] nextCueTime = new float[Enum.GetValues(typeof(GameSound)).Length];
        private bool walking;
        private bool initialized;
        private const string SfxKey = "Zhuzbai.SfxVolume";
        private const string MusicKey = "Zhuzbai.MusicVolume";
        private const string FullscreenKey = "Zhuzbai.Fullscreen";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void OnEnable() { if (Application.isPlaying && Instance == null) Awake(); }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            ConfigureAudioSources();
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 1f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 0.8f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.45f));
            Fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;
            if (!Application.isMobilePlatform) Screen.fullScreen = Fullscreen;
            if (mixer != null) mixer.updateMode = AudioMixerUpdateMode.UnscaledTime;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void Start()
        {
            ApplyVolumes();
            initialized = true;
            PlaySceneMusic(SceneManager.GetActiveScene());
        }

        public void ConfigureAudioSources()
        {
            bool hadMusic = musicSource != null;
            musicSource = ResolveChannel(musicSource, "music Channel", true);
            effectsSource = ResolveChannel(effectsSource, "effects Channel", false, musicSource);
            uiSource = ResolveChannel(uiSource, "ui Channel", false, musicSource, effectsSource);
            footstepsSource = ResolveChannel(footstepsSource, "footsteps Channel", true, musicSource, effectsSource, uiSource);
            alternateMusicSource = ResolveChannel(alternateMusicSource, "alternate Music Channel", true,
                musicSource, effectsSource, uiSource, footstepsSource);
            Route(musicSource, "Music/Tracks", 32);
            Route(alternateMusicSource, "Music/Tracks", 32);
            Route(effectsSource, "SFX", 48);
            Route(uiSource, "UI", 24);
            Route(footstepsSource, "SFX", 160);
            if (!Application.isPlaying && musicSource.clip != music) musicSource.clip = music;
            if (footstepsSource.clip != footsteps) footstepsSource.clip = footsteps;
            if (Application.isPlaying && Instance == this && initialized)
            {
                SetChannelVolumes();
                if (!hadMusic) PlaySceneMusic(SceneManager.GetActiveScene());
            }
        }

        private void Route(AudioSource source, string path, int priority)
        {
            if (mixer != null)
            {
                var groups = mixer.FindMatchingGroups(path);
                if (groups.Length == 1) source.outputAudioMixerGroup = groups[0];
            }
            source.priority = priority;
        }

        private AudioSource ResolveChannel(AudioSource current, string channelName, bool loop, params AudioSource[] reserved)
        {
            bool reusable = current != null && current.transform.IsChildOf(transform);
            for (int i = 0; i < reserved.Length; i++) if (current == reserved[i]) reusable = false;
            AudioSource source = reusable ? current : null;
            if (source == null)
            {
                Transform channel = transform.Find(channelName);
                if (channel == null)
                {
                    channel = new GameObject(channelName).transform;
                    channel.SetParent(transform, false);
                }
                if (!channel.TryGetComponent<AudioSource>(out source))
                    source = channel.gameObject.AddComponent<AudioSource>();
                if (source == null) throw new InvalidOperationException("Could not create AudioSource for " + channelName);
                for (int i = 0; i < reserved.Length; i++)
                    if (source == reserved[i]) throw new InvalidOperationException("Audio channels must use distinct AudioSources: " + channelName);
            }
        
            if (source.GetComponents<AudioSource>().Length != 1)
                throw new InvalidOperationException("Expected one AudioSource on " + source.gameObject.name + ". Remove the extra channel component before applying audio setup.");
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = loop;
            source.enabled = true;
            if (!source.gameObject.activeSelf) source.gameObject.SetActive(true);
            return source;
        }

        private bool SourcesReady => musicSource != null && effectsSource != null && uiSource != null && footstepsSource != null &&
            musicSource != effectsSource && musicSource != uiSource && musicSource != footstepsSource &&
            effectsSource != uiSource && effectsSource != footstepsSource && uiSource != footstepsSource && alternateMusicSource != null;
        private void EnsureSourcesReady()
        {
            if (!SourcesReady) ConfigureAudioSources();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureSourcesReady();
            SetFootsteps(false);
            effectsSource.Stop();
            foreach (var voice in variedVoices) if (voice != null) voice.Stop();
            if (arenaOutcomeActive)
            {
                uiSource.Stop();
                arenaOutcomeActive = false;
            }
            SetGameplayPaused(false);
            if (initialized) PlaySceneMusic(scene);
        }
        private void PlaySceneMusic(Scene scene)
        {
            AudioClip selected = scene.name switch {
                "MainMenu" => mainMenuMusic,
                "MainLevel" or "Level2" or "Level3" => levelMusic,
                "Level4" => bossMusic,
                "EnemyAI" => arenaMusic, _ => music
            };
            if (selected == null)
            {
                Debug.LogError("Missing music for " + scene.name, this);
                return;
            }

            RequestMusic(selected);
        }

        private void RequestMusic(AudioClip selected)
        {
            queuedMusic = null;
            if (targetMusic != null && targetMusic.clip == selected && targetMusic.isPlaying) return;
            AudioSource incoming;
            if (musicSource.clip == selected && musicSource.isPlaying) incoming = musicSource;
            else if (alternateMusicSource.clip == selected && alternateMusicSource.isPlaying) incoming = alternateMusicSource;
            else if (musicSource.isPlaying && alternateMusicSource.isPlaying)
            {
                // Let the outgoing track fade to silence before reusing its source for a third track.
                queuedMusic = selected;
                return;
            }
            else
            {
                incoming = musicSource.isPlaying ? alternateMusicSource : musicSource;
                incoming.clip = selected;
                incoming.volume = 0;
                incoming.Play();
            }

            targetMusic = incoming;
            AudioSource outgoing = OtherTrack;
            if (outgoing.isPlaying) crossfadeRemaining = 1f;
            else
            {
                crossfadeRemaining = 0;
                incoming.volume = MusicGain;
            }
        }

        private AudioSource OtherTrack => targetMusic == musicSource ? alternateMusicSource : musicSource;

        private void Update()
        {
            if (crossfadeRemaining <= 0 || targetMusic == null) return;
            float step = Mathf.Clamp01(Time.unscaledDeltaTime / crossfadeRemaining);
            var outgoing = OtherTrack;
            targetMusic.volume = Mathf.Lerp(targetMusic.volume, MusicGain, step);
            outgoing.volume = Mathf.Lerp(outgoing.volume, 0, step);
            crossfadeRemaining = Mathf.Max(0, crossfadeRemaining - Time.unscaledDeltaTime);
            if (crossfadeRemaining > 0) return;
            outgoing.Stop();
            if (queuedMusic != null) RequestMusic(queuedMusic);
        }

        public void PlayGameOver()
        {
            EnsureSourcesReady();
            if (gameOver != null) uiSource.PlayOneShot(gameOver, 0.7f / 0.45f);
        }

        internal void PlayArenaOutcome(bool won)
        {
            EnsureSourcesReady();
            arenaOutcomeActive = true;
            if (won) PlayVictory(null);
            else PlayGameOver();
        }

        internal void ResumeAfterGameOver()
        {
            arenaOutcomeActive = false;
            if (uiSource != null) uiSource.Stop();
        }
        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
        public void Play(GameSound sound, bool finishDuringPause = false)
        {
            if (sound != GameSound.Click && gameplayPaused) return;
            EnsureSourcesReady();
            AudioClip clip = sound switch {
                GameSound.Coin => coin, GameSound.Jump => jump, GameSound.Fall => fall,
                GameSound.Shoot => shoot, GameSound.Damage => damage, GameSound.Click => click,
                _ => GameplayCue(sound)
            };
            if (clip == null) return;

            // Keep attack telegraphs recognizable. Rate limit only repetitive feedback.
            bool vary = !finishDuringPause && (sound is GameSound.Shoot or GameSound.ShooterLaser or GameSound.Coin or GameSound.Jump
                or GameSound.Landing or GameSound.BulletImpact or GameSound.RockImpact or GameSound.Damage);
            if ((vary && sound != GameSound.ShooterLaser) || sound == GameSound.Click)
            {
                int key = (int)sound;
                if (Time.unscaledTime < nextCueTime[key]) return;
                nextCueTime[key] = Time.unscaledTime + (sound == GameSound.Click ? 0.06f : 0.045f);
            }

            if (sound == GameSound.Click || finishDuringPause)
                uiSource.PlayOneShot(clip, finishDuringPause ? 0.9f : 0.75f);
            else if (vary)
                PlayVaried(clip);
            else
            {
                // The warning rises through its tail, and the explosion peaks near full scale.
                float gain = sound switch
                {
                    GameSound.BombWarning => 0.30f,
                    GameSound.BombExplosion => 0.60f,
                    _ => 1f
                };
                effectsSource.PlayOneShot(clip, gain);
            }
        }

        private AudioClip GameplayCue(GameSound sound)
        {
            int index = (int)sound - (int)GameSound.Landing;
            return gameplayCues != null && index >= 0 && index < gameplayCues.Length ? gameplayCues[index] : null;
        }

        internal AudioSource PlayShooterCharge(GameObject owner, AudioSource source, float windupSeconds)
        {
            AudioClip clip = GameplayCue(GameSound.ShooterWindup);
            if (gameplayPaused || clip == null) return source;

            EnsureSourcesReady();
            if (source == null)
            {
                source = owner.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.outputAudioMixerGroup = effectsSource.outputAudioMixerGroup;
                source.priority = effectsSource.priority;
            }

            source.Stop();
            source.clip = clip;
            source.volume = effectsSource.volume;
            // Match the current windup without random pitch extending the warning.
            source.pitch = clip.length / windupSeconds;
            shooterCharges.Add(source);
            source.Play();
            return source;
        }

        internal void StopShooterCharge(AudioSource source)
        {
            source.Stop();
            shooterCharges.Remove(source);
        }

        private void PlayVaried(AudioClip clip)
        {
            for (int i = 0; i < variedVoices.Length; i++)
            {
                var voice = variedVoices[i];
                if (voice == null)
                {
                    voice = ResolveChannel(null, "SFX voice " + (i + 1), false);
                    Route(voice, "SFX", 96);
                    voice.volume = 0.7f;
                    variedVoices[i] = voice;
                }
                if (voice.isPlaying) continue;

                // Each voice holds its pitch until it is free again.
                voice.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                voice.PlayOneShot(clip);
                return;
            }
        }

        public void SetFootsteps(bool playing)
        {
            EnsureSourcesReady();
            playing &= !gameplayPaused && footsteps != null;
            if (walking == playing && (!playing || footstepsSource.isPlaying)) return;
            walking = playing;
            if (playing && footsteps != null) footstepsSource.Play();
            else footstepsSource.Stop();
        }
        public void PlayVictory(AudioClip clip)
        {
            EnsureSourcesReady();
            if (win != null) clip = win;
            if (clip != null) uiSource.PlayOneShot(clip, 0.7f / 0.45f);
        }
        public void SetGameplayPaused(bool paused)
        {
            EnsureSourcesReady();
            if (gameplayPaused == paused) return;
            gameplayPaused = paused;
            if (paused) { SetFootsteps(false); effectsSource.Pause(); }
            else effectsSource.UnPause();
            foreach (var voice in variedVoices)
            {
                if (voice == null) continue;
                if (paused) voice.Pause();
                else voice.UnPause();
            }
            foreach (var charge in shooterCharges)
            {
                if (charge == null) continue;
                if (paused) charge.Pause();
                else charge.UnPause();
            }
            if (mixer != null) mixer.FindSnapshot(paused ? "Paused" : "Normal")?.TransitionTo(0.3f);
        }
        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterKey, MasterVolume);
            ApplyVolumes();
            PlayerPrefs.Save();
        }

        public void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxKey, SfxVolume);
            ApplyVolumes();
            PlayerPrefs.Save();
        }
        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            ApplyVolumes();
            PlayerPrefs.Save();
        }
        public void SetFullscreen(bool value)
        {
            Fullscreen = value;
            if (!Application.isMobilePlatform) Screen.fullScreen = value;
            PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
        public void ResetSavedSettings()
        {
            MasterVolume = 1f;
            SfxVolume = 0.8f;
            MusicVolume = 0.45f;
            Fullscreen = !Application.isMobilePlatform;
            if (!Application.isMobilePlatform) Screen.fullScreen = Fullscreen;
            ApplyVolumes();
        }
        private void ApplyVolumes()
        {
            EnsureSourcesReady();
            SetChannelVolumes();
        }
        private void SetChannelVolumes()
        {
            if (mixer != null)
            {
                mixer.SetFloat("MasterVol", ToDecibels(MasterVolume));
                mixer.SetFloat("MusicVol", ToDecibels(MusicVolume));
                mixer.SetFloat("SFXVol", ToDecibels(SfxVolume));
            }
            effectsSource.volume = 0.7f;
            uiSource.volume = SfxVolume * 0.65f;
            footstepsSource.volume = 0.23f;
        }

        private static float ToDecibels(float value) => Mathf.Log10(Mathf.Max(value, 0.0001f)) * 20f;
    }
}
