# Darius Game

Darius Game is a 2D pixel platformer developed in Unity 6.

The player controls a superhero named DariusMan. The main goal is to explore different levels, collect coins, defeat enemies, avoid obstacles, and reach the exit gate.

## Features

- Three playable campaign levels
- Boss fight with ShadowKing
- Enemy AI Arena with three unique enemy types
- Player movement and jumping
- Shooting system and enemy combat
- Coin collection and health system
- Main menu and stage selection
- Pause menu and settings
- Mobile joystick and buttons
- Sound effects and background music
- Audio Mixer with Master, Music, SFX, and UI groups
- Smooth music crossfading
- Persistent Master, Music, and SFX volume settings
- Normal and Paused audio snapshots
- Low-pass filter during gameplay pauses
- Random pitch variation for sound effects
- Enemy attack warning sounds
- Dedicated Shooter charging and firing sounds
- Victory and game-over screens
- ScriptableObject game balance system
- Data-driven level configuration
- JSON save and load system
- Automatic progress saving
- BestScore and TotalCoins tracking
- Locked and unlocked levels
- Reset Progress with confirmation
- Persistent game settings
- Google AdMob test advertisements
- Rewarded player revival
- English, Russian, and Kazakh localization
- Object Pooling for player projectiles
- Custom game icon and Android Adaptive Icons

## Game Stages

### Stage 1 — Campaign

The main campaign includes three levels and a boss fight.

#### Level 1 — Green Valley

The first level introduces basic movement and jumping.

There are 8 coins in this level. Collecting all coins is optional. The player can complete the level by reaching the exit gate.

#### Level 2 — Desert Canyon

The second level includes enemies, falling rocks, and more difficult obstacles.

There are 10 coins in this level. The player can collect any number of coins and reach the exit gate to complete the level.

#### Level 3 — Dark Castle

The third level includes moving platforms, falling bombs, and stronger enemies.

There are 12 coins in this level. Collecting every coin is not required to complete the level.

### Boss Fight — ShadowKing

ShadowKing is the main boss of Darius Game.

The player must avoid his attacks and use shooting to defeat him.

### Stage 2 — Enemy AI Arena

Enemy AI Arena is a separate stage featuring three different enemy types:

- **Patroller** — Patrols the area, chases the player, and attacks at close range.
- **Shooter** — Detects the player and attacks with projectiles.
- **Charger** — Prepares a powerful charging attack toward the player.

The player must survive enemy attacks, defeat enemies, collect three coins, and unlock the exit gate.

## Data and Save System

Darius Game uses ScriptableObjects to store player statistics, enemy statistics, item values, and level configurations.

Three campaign levels use LevelData assets.

Game progress is saved in a JSON file using `Application.persistentDataPath`.

The save system stores:

- BestScore — the highest coin score earned in one completed level.
- TotalCoins — the total coins earned across completed runs, including replays.
- Unlocked levels.
- Completed levels.

Progress is saved automatically after completing a level and when the application is paused.

The game also saves settings and restores them after restarting.

If the save file is missing or corrupted, the game loads default progress without crashing.

Players can reset their progress through a confirmation panel in the settings menu.

## Audio System

Darius Game uses a persistent AudioManager and Unity Audio Mixer to manage background music, sound effects, and UI sounds.

### Audio Mixer

The Audio Mixer includes the following groups:

- **Master** — Controls overall game volume.
- **Music** — Controls background music.
- **SFX** — Controls gameplay sound effects.
- **UI** — Controls interface sound effects.

### Music

The game uses two AudioSources to create smooth music transitions between scenes.

Music crossfading takes approximately one second. Restarting a level does not restart the music when the same track is already playing.

### Sound Effects

The project contains 32 audio assets: 23 MP3 files and 9 WAV files.

Sound effects include:

- Player jumping
- Player shooting
- Player taking damage
- Player death
- Coin collection
- Enemy death
- Enemy attack warnings
- Shooter laser charging
- Shooter laser firing
- Charger attacks
- Bomb warning and explosion
- UI button interactions
- Victory and game-over sounds

Gameplay sound effects use random pitch variation between 0.92 and 1.08 where appropriate to reduce repetition.

### Audio Snapshots

The Audio Mixer uses two snapshots:

- **Normal** — Standard gameplay audio.
- **Paused** — Reduces music volume by 6 dB and applies an 800 Hz low-pass filter.

Normal audio is restored when the player resumes the game.

### Audio Settings

Players can adjust Master, Music, and SFX volume through the settings menu.

Volume sliders use logarithmic conversion to provide natural volume adjustment.

Audio settings are saved using PlayerPrefs and restored after restarting the game.

### Shooter Audio

The Shooter uses dedicated charging and firing sounds.

- ShooterWindup.mp3 — 0.600-second charging sound, synchronized with the attack preparation.
- ShooterLaser.mp3 — 0.200-second laser firing sound.

Each Shooter manages its own charging AudioSource to prevent overlapping sounds when the player dodges or an attack is cancelled.

The player's original firing sound remains unchanged.

### Audio Script Map

| Script | Responsibility |
|---|---|
| AudioManager.cs | Manages music playback, sound effects, crossfading, volume settings, and audio snapshots. |
| ShooterEnemy.cs | Controls Shooter attack preparation, charging audio, and laser firing. |
| GameMenuController.cs | Handles menu navigation, pause, resume, and settings interactions. |
| GameAudioSetup.cs | Configures and validates audio assets and mixer routing. |

Gameplay scripts request sound effects through the shared audio system. AudioManager manages audio playback and routes sounds through the Unity Audio Mixer.

## Gameplay Feedback

The game features particle effects for enemy hits, enemy defeats, player damage, coin collection, jumping, landing, boss defeat, and level completion. Enemies briefly flash on surviving hits using a Shader Graph material. Strong impacts trigger camera shake and a short 0.05-second hit stop. Gameplay cameras use subtle URP Bloom, Color Adjustments, and Vignette effects to enhance the visual experience while maintaining gameplay readability.

In Desert Canyon, falling rocks produce dust and stone debris on impact, with a small camera shake when they damage the player. In Dark Castle, bombs release orange and yellow sparks, gray smoke, and a brief local flash when they explode. Nonfatal explosion damage also triggers camera shake and hit stop.

With Juice ON, reaching an unlocked exit gate triggers a golden particle burst around the player and gate for approximately 0.5 seconds before displaying the victory panel. ShadowKing's defeat uses the same celebration after his death animation. With Juice OFF, the result panel appears immediately.

The **JUICE ON/OFF** switch at the bottom of the gameplay screen allows players to compare gameplay with and without the additional visual effects. The switch defaults to ON at launch and retains its state across levels during the current session. Existing gameplay mechanics, damage, audio, and progression remain unchanged.

An adjacent FPS counter updates twice per second and supports performance monitoring on Windows and Android.

### Testing and Performance

- Open **MainMenu** in Unity and enter Play Mode.
- Compare combat, jumping, coin collection, hazard impacts, and level completion with Juice ON and OFF.
- Verify that pause, resume, retry, and level transitions work correctly.
- Use **Tools → Zhuzbai → Game Feel → Validate Gameplay Feedback** to validate the gameplay feedback setup.
- Use the **Android Profiling** build profile to generate a development APK with Profiler support.
- Test performance on a physical Android device with Juice ON, targeting at least 30 FPS.

Unity compilation, Editor regression tests, and Play Mode tests passed across all three campaign levels, the Enemy AI Arena, and ShadowKing's boss fight. Android performance profiling has been performed on a Samsung Galaxy A54.

## Advertising System

The game integrates Google AdMob using official test ad IDs.

- **Banner Ads** — Displayed in the main menu and stage selection.
- **Rewarded Ads** — Restore one heart after the reward callback, once per level attempt.
- **Interstitial Ads** — Displayed between levels with a minimum cooldown of 180 seconds.

## Localization

The game supports English, Russian, and Kazakh. Players can change the interface language in the settings menu. The selected language is saved between sessions. TextMeshPro fonts support Cyrillic and Kazakh characters.

## Performance Optimization

Unity Object Pooling is used to reuse player projectiles instead of repeatedly creating and destroying them, reducing unnecessary memory allocations. Unity Profiler is used to monitor performance.

## Android Release

The game uses a custom DariusMan icon and Android Adaptive Icons. Android version 1.1.0 (version code 2) is configured with IL2CPP and ARM64.

## Controls

### PC

- A / D or Arrow Keys — Move
- Space — Jump
- X or Left Mouse Button — Shoot
- ESC — Pause

### Mobile

- Joystick — Move
- JUMP Button — Jump
- FIRE Button — Shoot
- MENU Button — Pause

## Platforms

- Android
- Windows

## Engine

Unity 6
## Audio Sources and Licenses

The sound effects used in Darius Game were obtained from Pixabay, Sample Focus, and generated using SFX Engine.

| Source | Website | License |
|---|---|---|
| Pixabay | [pixabay.com](https://pixabay.com/sound-effects/) | Pixabay Content License |
| Sample Focus | [samplefocus.com](https://samplefocus.com/) | Standard Licensing — Royalty Free |
| SFX Engine | [sfxengine.com](https://sfxengine.com/) | AI-generated audio — license terms require verification |

### Individual Audio Credits

| Audio File | Original Name / Prompt | Author / Creator | Source | License |
|---|---|---|---|---|
| BombExplosion.mp3 | 8-Bit Bomb Explosion | Logan Jarema | [Sample Focus](https://samplefocus.com/samples/8-bit-bomb-explosion) | Standard Licensing — Royalty Free |
| BombWarning.mp3 | sub bass 4 secondsssss | uzerx (Freesound) | [Pixabay](https://pixabay.com/ru/sound-effects/музыкальный-sub-bass-4-secondsssss-6241/) | Pixabay Content License |
| RockWarning.wav | rock rumble warning game sound | Darius Studio using SFX Engine AI | [SFX Engine](https://sfxengine.com/) | License terms require verification |

### Audio Modifications

- **ShooterLaser.mp3** — Created from ShootSound.mp3 and shortened to 0.200 seconds.
- **ShooterWindup.mp3** — Shortened from 9.888 seconds to 0.600 seconds with a 25 ms fade-out.
- **BombExplosion.mp3** — Converted to MP3 and adjusted for gameplay audio balance.

Audio assets are used for gameplay, enemy attacks, environmental hazards, and user interface interactions.

Additional individual audio sources, authors, and license terms require further verification.

## Developer

Darius Studio
