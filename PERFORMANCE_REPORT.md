# Android projectile profiling

The preserved source baseline is `2a8586a0f5d9070dc16bb9ad03bb4007235c9abf`. The existing profiling APK was retained at `build/DariusGame-Profiling.apk` and copied to `build/Baseline/DariusGame-Profiling-2a8586a.apk`. The SHA-256 of the existing artifact and copy is `A6415E5A8DB95A2E2E3A6C78825D04A2F4F37868FF94FABA2FAD90B551BD4F81`. The revision is independently reproducible with the Android Profiling profile. The existing binary did not include a verified embedded Git revision. The baseline capture directory was empty at the audit. Retain any recorded captures independently from builds.

After Unity activation, use the pooling-only Git commit with the same original Player Settings when isolating the effect of pooling. Build the post-pooling APK to a distinct path. On the release branch the **Tools → Zhuzbai → Game Feel → Build Android Profiling APK** command uses `build/DariusGame-Pooled-Profiling.apk`. To measure just pooling, use the pooling commit and select the output filename directly in Unity’s Android Profiling profile.

## Matched capture procedure

1. Prepare the same unlocked progress and device state. Record device, OS, resolution, refresh rate, quality, Unity version, commit, thermal state, battery state and Juice setting. Use the same Android handset for both builds within each comparison.
2. Use Development Build and Connect Profiler in both builds. Leave Deep Profiling and script debugging off. Select the connected Android Player in the Unity Profiler and warm up for 30 seconds.
3. Record at least three 30-second windows per build while firing continuously from the same clear position in Green Valley. Repeat with the same collision-heavy route in Enemy Arena or the boss scene. Keep Juice ON for the main comparison. Run any Juice OFF experiment separately.
4. Record CPU timeline and GC Alloc alongside frame time, physics, and rendering counters. Save raw captures with device, build, scene, Juice state, and repetition. Use a separate short capture for allocation call stacks where needed.
5. Compare median and P95 frame time, main-thread time, GC bytes per frame and firing window, collection spikes, and projectile samples. Check scene-entry cost for prewarming. Note fired shots, impacts, and expirations to establish comparable workload. The physical device target is at least 30 FPS, equivalent to about 33.3 ms per frame.

No before/after data or FPS measurements were captured during implementation.
