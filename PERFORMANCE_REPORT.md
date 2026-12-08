# Android projectile profiling

The preserved source baseline is `2a8586a0f5d9070dc16bb9ad03bb4007235c9abf`. The existing profiling APK was retained at `build/DariusGame-Profiling.apk` and copied to `build/Baseline/DariusGame-Profiling-2a8586a.apk`. The SHA-256 of the existing artifact and copy is `A6415E5A8DB95A2E2E3A6C78825D04A2F4F37868FF94FABA2FAD90B551BD4F81`. The revision is independently reproducible with the Android Profiling profile. The existing binary did not include a verified embedded Git revision. The baseline capture directory was empty at the audit. Retain any recorded captures independently from builds.

The pooling-only APK is `build/DariusGame-Pooling-Only-Profiling.apk`. It was built from Git commit `08e8b8e` with the original Player Settings. Its SHA-256 is `D5DA8AC27EC5925C5CBA2BF6FB57C12BE9D256628197A762DB5E44E0695A0805`. Both comparison APKs are debug-signed, use ARM64, target API 36, and identify as version 1.0 (code 1). The full release-branch profiling APK is `build/DariusGame-Pooled-Profiling.apk`. Use the pooling-only pair for the controlled comparison so the ad and localization stack stays out of the workload.

## Matched capture procedure

The three profiling APKs share a debug signing certificate. With a dedicated test phone connected and USB debugging authorized, install the baseline first. Capture the baseline workload before replacing it with the pooling-only APK.

```powershell
adb install -r "build/Baseline/DariusGame-Profiling-2a8586a.apk"
# Record the baseline captures, then install the comparison build.
adb install -r "build/DariusGame-Pooling-Only-Profiling.apk"
```

1. Prepare the same unlocked progress and device state. Record device, OS, resolution, refresh rate, quality, Unity version, commit, thermal state, battery state and Juice setting. Use the same Android handset for both builds within each comparison.
2. Use Development Build and Connect Profiler in both builds. Leave Deep Profiling and script debugging off. Select the connected Android Player in the Unity Profiler and warm up for 30 seconds.
3. Record at least three 30-second windows per build while firing continuously from the same clear position in Green Valley. Repeat with the same collision-heavy route in Enemy Arena or the boss scene. Keep Juice ON for the main comparison. Run any Juice OFF experiment separately.
4. Record CPU timeline and GC Alloc alongside frame time, physics, and rendering counters. Save raw captures with device, build, scene, Juice state, and repetition. Use a separate short capture for allocation call stacks where needed.
5. Compare median and P95 frame time, main-thread time, GC bytes per frame and firing window, collection spikes, and projectile samples. Check scene-entry cost for prewarming. Note fired shots, impacts, and expirations to establish comparable workload. The physical device target is at least 30 FPS, equivalent to about 33.3 ms per frame.

No before/after data or FPS measurements were captured during implementation.
