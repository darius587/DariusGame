# Development Decisions — Darius Game

## Android release preparation

- The player projectile pool belongs to the scene and resets launch state on reuse. Boss hit deduplication belongs to each launch so a reused bullet can still deal exactly one hit.
- Rewarded revival uses 1 HP and keeps the current session. The boss restarts its attack loop after a revive and retains its HP and phase. The supported interstitial placement is Next Level.
- Language assets use Unity Localization StringTables packaged locally. The chosen locale persists separately from progress and survives Reset Progress. TMP presentation retains the legacy UI references used by scene setup tools.
- Android release and profiling builds have separate output paths. Release signing is configured by the key owner outside the repository.
- Unity 6000.6.0f1 enforces Android API 26 as its minimum. The release retains this engine and uses target API 36.

## Week 10 — Enemy AI

- **Goal:** Implement three different enemy AI behaviors for Stage 2 — Enemy AI Arena.
- **AI Assistance:** I used ChatGPT and Codex to understand and implement finite state machines, enemy detection, raycasting, and attack cooldowns.
- **My Decisions:** I chose three enemy types: Patroller, Shooter, and Charger. I also decided to create a separate arena without changing the main campaign.
- **Problems and Solutions:** Enemy attacks needed to be predictable, so I added warning phases before attacks. Raycasting was used to prevent detection through walls.
- **Result:** I implemented three enemy behaviors, a stage selection menu, arena background music, victory and defeat sounds.

## Week 10 — AI Tuning

- **Shooter:** Increased attack wind-up from 0.6 to 0.8 seconds to give the player more time to react.
- **Charger:** Reduced charge speed from 8 to 6 to make charging attacks easier to avoid.
- **Testing:** I tested both changes in Unity and confirmed that Shooter's attack became easier to anticipate and Charger's attack became slower.
- **Decision:** I kept both changes to improve gameplay balance and fairness.

### AI Tuning Results

| Enemy | Parameter | Before | After |
|---|---|---|---|
| Shooter | Wind Up Seconds | 0.6 s | 0.8 s |
| Charger | Charge Speed | 8 | 6 |

## Week 11 — Data and saves

16.11.2026 — I asked AI to move player, enemy, and item balance values into ScriptableObject assets. I tested the system by changing player health from 3 to 6 without editing code.

16.11.2026 — I asked AI to implement JSON saving for coins, best score, unlocked levels, and completed levels. I tested a corrupted save file and confirmed that the game loaded default progress without crashing.

17.11.2026 — I decided to make coins optional in the three campaign levels because I wanted players to choose how many coins to collect before reaching the exit.

17.11.2026 — I kept BestScore as the highest coin score from one completed level and TotalCoins as the accumulated coins from all completed runs.

17.11.2026 — I tested Reset Progress and confirmed that Cancel preserves progress while Confirm resets it. I also verified that settings persist after restarting Unity Play Mode.

## Week 12 — Sound Pass

24.11.2026 — I asked ChatGPT and Codex to improve the audio system using Audio Mixer groups, sound effects, music crossfading, and random pitch variation. I decided to keep the existing music tracks and use two AudioSources for smooth transitions without restarting the music on Retry.

24.11.2026 — I decided to add Master, Music, and SFX volume sliders with persistent settings. I also added a Paused snapshot that reduces music volume and applies a low-pass filter during gameplay pauses.

25.11.2026 — During gameplay testing, I noticed that the Shooter's firing sound was too long and identical to the player's sound. I decided to create a separate 0.200-second ShooterLaser clip while keeping the original player firing sound.

25.11.2026 — I discovered that the main menu buttons and gameplay HUD behaved differently in Game View and Device Simulator. With AI assistance, I fixed invalid safe-area calculations while preserving the original UI design and mobile screen support.

25.11.2026 — I noticed that the Shooter's charging sound was too long and overlapped when I dodged attacks. I asked Codex to shorten the sound from 9.888 to 0.600 seconds and manage charging audio separately for each Shooter. I kept the original attack timing and gameplay balance.

## Week 13 — Juice Pass

28.11.2026 — I asked ChatGPT and Codex to improve the game feel by adding particle effects for enemy hits, enemy deaths, player damage, coin collection, jumping, landing, boss defeat, and level completion. I decided to keep the original pixel-art style and gameplay balance while making visual feedback more noticeable.

28.11.2026 — I decided to add a Shader Graph hit flash, camera shake, and 0.05-second hit stop to improve combat feedback. I also added URP Bloom, Color Adjustments, and Vignette effects while maintaining gameplay readability. A Juice ON/OFF toggle and an FPS counter were added for visual comparison and performance testing.

29.11.2026 — During gameplay testing, I noticed corrupted characters in ShadowKing's attack warnings. I asked Codex to fix the text using standard ASCII punctuation. The warnings were corrected to "ENERGY SHOT - DODGE!" and "LOW WAVE - JUMP!" without changing the boss mechanics.

30.11.2026 — I noticed that rocks and bombs were missing visual feedback. I decided to add dust and stone debris for rock impacts, and sparks, smoke, and a brief flash for bomb explosions. I also integrated camera shake and hit stop where appropriate while preserving the original damage, audio, and gameplay mechanics.

01.12.2026 — During gameplay testing, I discovered that the level completion particles were hidden by the victory panel. With AI assistance, I fixed particle sorting and added a 0.5-second celebration before displaying the victory panel. I decided to freeze gameplay during the celebration to prevent damage and repeated completion events while preserving progression saves and victory audio. With Juice OFF, the victory panel appears immediately.

## Week 14 — Monetization and Optimization

04.12.2026 — I asked ChatGPT and Codex to integrate Google AdMob into Darius Game. I decided to use official test ad IDs instead of production advertisements to safely test the advertising system during development.

04.12.2026 — I decided to add rewarded advertisements that allow the player to revive with one heart after losing all health. The reward is granted only after the successful reward callback, and revival is limited to once per level attempt to preserve gameplay balance.

05.12.2026 — I decided to display banner advertisements only in menu screens and interstitial advertisements only between levels. A minimum cooldown of 180 seconds was added to prevent frequent interruptions during gameplay.

05.12.2026 — With Codex assistance, I implemented Object Pooling for player projectiles to reduce repeated object creation and unnecessary memory allocations. I also updated projectile hit detection to ensure that reused bullets correctly damage ShadowKing without changing the original combat mechanics.

08.12.2026 — I tested the advertising system and compared performance before and after optimization on my Samsung Galaxy A54 using Unity Profiler. Selected profiling frames showed a reduction in Instantiate-related GC allocation from 72 bytes to 0 bytes.

## Week 15 — Localization and Release Preparation

06.12.2026 — I asked Codex to implement English, Russian, and Kazakh localization. I decided to integrate language selection into the existing settings menu and save the selected language between game sessions.

07.12.2026 — I decided to validate TextMeshPro font support for Cyrillic and specific Kazakh characters to prevent missing symbols and incorrect text rendering. I tested language switching in Unity while preserving the existing interface design.

07.12.2026 — I configured the Android release settings to use IL2CPP and ARM64. I updated the game version to 1.1.0 and the version code to 2. I kept the minimum Android API at 26 to maintain compatibility with the current Unity version.

08.12.2026 — With ChatGPT assistance, I created a new pixel-art game icon featuring DariusMan. I also created separate foreground and background textures for Android Adaptive Icons to support different Android launcher shapes while maintaining the original visual style.

08.12.2026 — I decided to keep the project documentation organized by removing unnecessary separate Markdown reports and updating README.md and DECISIONS.md. I also kept the release changes in the feature/release-preparation branch to maintain a clear Git development history.