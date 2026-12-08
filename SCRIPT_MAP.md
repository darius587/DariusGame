# Release script map

| Component | Connects to | Responsibility |
|---|---|---|
| `PlayerFoundation` → `PlayerBulletPool` | Player and Bullet prefabs, `Player_Stats` | Preserves input, muzzle blocking, and fire cadence. Owns the pool for the current scene. |
| `BulletProjectile` → `ShadowKingHealth` | Physics, enemy damage, audio, effects | Resets launch state, records one boss hit per launch, and returns on collision or scaled expiry. |
| `GameMenuController` → `AdService` | Menus, `LevelSession`, `SaveManager` | Starts a rewarded request from Game Over and offers interstitials only on Next Level after saving. Controls the banner allowlist. |
| `AdService` → Google Mobile Ads and UMP | Android SDKs, main-thread dispatcher, PlayerPrefs | Owns consent, initialization, test ad inventory, display, cleanup, and cooldown. After a prior full-screen request, a cold start conservatively waits 180 seconds before an interstitial. |
| `PlayerHealth` → `ShadowKingBoss`, `CameraFollow2D`, `AudioManager` | Existing health and game state | On an earned and closed reward, returns the player to the safe spawn with 1 HP, resets input and camera, and clears stale boss attacks while retaining boss HP. |
| `ReleaseLanguage` | Unity Localization locales and StringTables, Noto Sans, TMP | Loads local assets synchronously for offline operation. Retains original UI authoring components and displays localized TMP labels using the same rects. |
| `ReleaseConfiguration` | Shared Settings and hosted policy | Keeps the Privacy Policy button disabled until an HTTPS URL is configured. |
| `AndroidReleaseBuild` | Unity BuildPipeline and Android profiles | Produces deliberately signed APK or AAB when the authorized upload keystore is selected. |
| `AndroidAdManifest` | Generated Android activity manifest | Keeps Unity’s launcher activity and enables hardware acceleration on it for native banner video. |

## Asset and configuration locations

- `Assets/Resources/Release/Localization` contains English, Russian and Kazakh Locale and StringTable assets.
- `Assets/Settings/Localization/Interface.asset` groups the tables for Editor authoring. Unity generated local Addressables configuration for the localization assets during import.
- `Assets/Resources/Release` contains the OFL-licensed Noto Sans source and license. `Assets/TextMesh Pro` contains Unity’s TMP essentials.
- `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset` contains Google’s sample app ID and default UMP debug settings.
- `Assets/Plugins/Android` contains Unity/EDM Gradle templates with the Google Ads and UMP Maven requirements.
- `Assets/Art/Branding` and `docs/store` contain launcher and Play listing art based on project sprites.
- `ProjectSettings/ProjectSettings.asset` and `Assets/Settings/Build Profiles` contain the Android identity and build configuration.
- `docs/privacy/index.html` is the static privacy policy draft. No policy was published from this project.
