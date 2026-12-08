# Release QA

## Checks completed during implementation

- Compiled Android and Editor C# sources directly with Roslyn against Unity 6000.6.0f1 references, the downloaded Google SDK, and Unity Localization dependencies. This checked source and API compatibility.
- Verified 77 nonempty entries per locale, matching format placeholders, and all 20 required characters in the Noto Sans source font. The project includes **Tools → Zhuzbai → Validate Release Localization** to exercise TMP atlas generation in the Editor.
- Verified artwork dimensions, listing short-description limits, and signing-file ignore patterns. The preserved APK copy matches the original SHA-256.
- Unity built `build/DariusGame-Pooled-Profiling.apk` with IL2CPP. The APK reports `com.DariusStudio.DariusGame`, version `1.1.0`, code `2`, minimum API 26, target and compile API 36, and `arm64-v8a`. The merged manifest has Google’s sample AdMob app ID and hardware acceleration enabled on Unity GameActivity. The Android debug signature, ZIP alignment, and ELF load-segment alignment passed for 16 KB. APK SHA-256 is `1e4151845a131b07b2b9bb5669365ceb78048d11ffc0fc6ce505a32cff8d005f`.
- Unity also built the isolation APK from the pooling-only commit. Its metadata matches the baseline version, SDK, and ABI. Both APKs pass the Android debug signature check and 16 KB alignment checks. See [PERFORMANCE_REPORT.md](PERFORMANCE_REPORT.md) for the comparison procedure.
- In a disposable project copy, I reapplied **Setup Main Menu and UI** and **Setup Game Levels**. The locale and string-table files remained byte-for-byte equal. The regenerated Main Menu still bound its Play and Settings labels to Kazakh through the TMP localization layer.
- Unity Package Manager installed Google Mobile Ads 11.7.0 and Unity Localization 1.5.14. A separate Gradle 9.1 dependency probe resolved the official Android Ads and UMP libraries. This verified Maven resolution independently of Unity’s final Android package.
- Unity’s project validation passed, including locale and string-table loading, TMP atlas coverage, save behavior, and the existing gameplay, UI, and audio configuration checks.
- Unity’s Play Mode suite passed. It used physical projectile hits to defeat Shadow King with the same pooled instance reused across shots. It also checked jump and landing effects, coins, arena combat, pause, audio, hazards, campaign completion, and progression. The shader pixel probe was skipped in headless mode.
- A local callback probe compiled the actual Android `AdService.cs` against simulated Unity and Google SDK callbacks. It passed consent gating, single initialization, banner show/hide, earned rewards after closure, early closure, show failure, duplicate callbacks, the 180-second boundary, and the cold-start cooldown. The local probe is at `build/ReleaseValidation/AdFlowProbe` and can be rerun with the Unity-bundled .NET SDK and `dotnet run --project build/ReleaseValidation/AdFlowProbe/AdFlowProbe.csproj`.

## Device checklist

Use two ARM64 physical phones. Prefer a lower-spec phone, ideally running the API 26 floor, and a recent Android phone with a cutout and gesture navigation. Record model, OS API, refresh rate, build hash, locale, and result for every case. Test a 16 KB environment separately if neither phone provides one.

| Check | Expected result |
|---|---|
| Installation and startup | Package and version match the intended artifact. Startup works online and offline. Signatures are checked before installing over an existing app. |
| Gameplay and pool | Move, jump, hold Fire, aim into a wall, hit enemies, and let shots expire. Repeat after pausing, retrying, and switching scenes. Verify collisions, sounds, sparks, damage, and no stuck inputs. |
| Boss | Beat Shadow King by firing normally. Verify Phase 2 and victory, then die on a retry. Game Over offers Retry and Main Menu. |
| Rewarded revive | On both ordinary and boss levels, complete a Google test reward and continue with 1 HP after close. Coins and score remain, and the boss retains HP and phase. A subsequent death on that attempt offers no second revive. Retry allows a new attempt. |
| Reward failure paths | Dismiss a test ad before reward, switch away, and test offline and unavailable states. Verify no revive or loss of recovery navigation. |
| Interstitial | Complete a campaign level and use Next Level after the cooldown. Verify progression exists before display, and the transition runs once on dismiss or failure. Try another valid transition within 180 seconds, including after a rewarded ad, and immediately after restarting. |
| Banner | Check Main Menu and Stage Selection in landscape. Check Settings, Controls, gameplay and Pause for banner removal. Verify screen edges and that no target or navigation element is covered. |
| Consent and privacy | With a private validation build and registered test device, exercise required form, rejection, prior consent, failure and privacy options. Verify SDK requests follow UMP eligibility. Confirm the configured public policy opens from both Settings entry paths. |
| Localization | Change all three languages in Settings while on menu and in gameplay. Verify the locale after scene changes, Reset Progress and cold restart. Check the full Kazakh glyph set, control help, score, environment warnings, and mobile text clipping. |
| Save, pause, and audio | Finish a level, restart and confirm progress. Verify pause, music and SFX, audio settings persistence, revitalized input after ad close, and existing Juice toggle. |
| Performance | Run the procedure in [PERFORMANCE_REPORT.md](PERFORMANCE_REPORT.md) on both phones. Record measured results against the 30 FPS target. |

ADB reported zero authorized devices. Physical device QA, ad playback, screenshot capture, and measured performance are pending.
