# Quest Height

Measures height on a Meta Quest 3: controller flat on the floor, then flat on top of the head.
Unity 6000.3.30f1, Meta XR Core SDK 210, OpenXR.

Build: open in Unity Hub, wait for import, then menu **Quest Height > Build APK**.
Output: Builds/QuestHeight.apk

## Build status

Branch `first-working-build`: builds a Quest 3 APK in batch mode (Unity 6000.3.30f1). Installs and launches on a Quest 3. Hold logic and mirror are being tuned on the headset. See CLAUDE.md.
Not yet tested on a headset. Notes for building:

- Do not add entries to `m_AlwaysIncludedShaders` in GraphicsSettings: it broke the `unity_builtin_extra` write.
- `Assets/Plugins/Android/launcherTemplate.gradle` sets `pickFirsts` for `libopenxr_loader.so` (three copies otherwise collide).
- Gradle downloads from Maven Central can return 429 behind a shared proxy; rerun the build, the cache keeps progress.
