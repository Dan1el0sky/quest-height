# Quest Height: instructions for Claude

Read this file and `NOTES.md` first. `NOTES.md` is the running log from the session that wrote the code.

## What this is
A Unity app for the Meta Quest 3, sideloaded as an APK. It measures the user's height:
1. Controller flat on the floor (buttons up). A ring fills in about 1.5 s while the controller is still and under 8 degrees of tilt. That saves the floor height.
2. Controller flat on top of the head (under 10 degrees). Same ring. That saves the head height.
3. The headset shows the result in cm and ft/in, plus a mixed reality mirror.

Stack: Unity 6000.3.30f1, Meta XR Core SDK 210.0.0 (scoped registry npm.developer.oculus.com), OpenXR, built-in render pipeline, Vulkan, IL2CPP ARM64.

## State
The project **compiles and builds an APK** (built in a Linux container, Unity 6000.3.30f1). The user installed it on a Quest 3 and it launches. Behaviour on the headset is still being tuned. Latest changes are untested on a headset:
- OpenXR features are enabled in `BuildScript.ConfigureXR` (Meta XR Feature plus Touch controller profiles). Before this the app hung on the Quest loading dots. Color space is Linear (the Meta SDK requires it) and `VertexColor.shader` converts vertex colours with `GammaToLinearSpace`.
- "Flat" is **calibrated**, not assumed. The floor step measures the controller's resting orientation (`HoldDetector.MeanUp`), and the head step guides the controller back to that orientation (`FlatUp`). The floor step does not judge tilt. Stillness is measured over a 0.3 s window.
- The panel is centred between the eyes (midpoint of the left and right eye anchors). The mirror is re-placed in front of the user after a re-centre (`OVRManager.display.RecenteredPose`) or when it ends up behind or far away.
- A small debug line on the panel shows pitch, roll, speed and state. Keep it until the hold logic is confirmed on the headset.
- `Tests/LogicTests.cs` and `Tests/Shim.cs` are 25 logic tests for `HoldDetector` and `HeightMath` that run outside Unity against a Vector3/Quaternion shim. Compile them with Unity's bundled csc or any C# compiler together with `Assets/Scripts/HoldDetector.cs` and `HeightMath.cs`.

Known issues to check on the device (user feedback, newest first):
- Countdown did not start with the controller on the floor, and tilt was not detected (v3 is the fix, unverified).
- Mirror and the reflected figure ended up in different places, and after a re-centre the mirror was behind the user.
- Hint panel was centred on the left eye.
- No app icon yet verified in the Library (an icon is set from `Assets/Icons/AppIcon.png`).

## First steps (Mac with the headset attached)
1. Confirm Unity 6000.3.30f1 is installed (Mac: `/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity`) with Android Build Support, OpenJDK, and SDK and NDK tools. Free Personal license, activated through Unity Hub. Never ask for their Unity password.
2. Build from the command line:
   ```
   <Unity path> -batchmode -nographics -quit -projectPath . \
     -executeMethod QuestHeight.Editor.BuildScript.Build -logFile build.log
   ```
   Output: `Builds/QuestHeight.apk` (git-ignored). Install with `adb install -r Builds/QuestHeight.apk`, read the device with `adb logcat -d | grep -iE "unity|openxr|questheight"`.
3. Test on the headset, read the debug line, fix, rebuild.

## Build pitfalls already solved
- Do not add entries to `m_AlwaysIncludedShaders` in `ProjectSettings/GraphicsSettings.asset`. It broke the `unity_builtin_extra` write. The shader and fonts live in `Assets/Resources` (keep `Fonts/` and `Shaders/` directly under it).
- `Assets/Plugins/Android/launcherTemplate.gradle` sets `pickFirsts` for `libopenxr_loader.so`. Three copies collide otherwise.
- The manifest lists the built-in `com.unity.modules.*` packages explicitly. Without them the compile fails.
- Gradle downloads can return 429 from Maven Central behind a shared proxy. Rerun, the cache keeps progress. On a Mac this should not happen.
- `ConfigureXR` calls `FeatureHelpers.RefreshFeatures` first. In batch mode the OpenXR feature list is empty otherwise, and the build now fails with a clear error if the Meta feature is not found.

## Requirements the user set (keep them)
- Height is purely vertical: head Y minus floor Y. Horizontal offset between the two readings is ignored, and the ground is assumed level.
- The controller's tracked point sits inside the body. The offset cancels because both readings use the same orientation, so no correction is applied.
- Tilt guidance always points toward 0 degrees (the calibrated flat orientation). The countdown starts under 8 degrees, and it resets if the controller moves or the tilt changes by more than about 3 degrees (`HoldDetector`).
- Tilt feedback uses two bars (front/back, left/right), not a 3D model.
- Hold time is short (1.5 s). Audio and haptic confirmation play on each save, because the user cannot see the panel with the controller on their head.
- Mirror: a virtual, very light, mostly transparent pane so passthrough stays visible. It shows a reflected figure where tracked parts (head, hands) are solid and estimated parts (neck, shoulders, torso, arms, legs) are dashed and dim, a ruler along the edge, and the height line. Do not make it heavy or opaque.
- Design follows the UNSLOP skill: quiet graphite panels, one amber accent (`#f2b84b`) used only for the ring, active marker and height line, Geist type at two weights, sentence-case copy with no exclamation marks or emoji, one easing curve (`cubic-bezier(0.22, 1, 0.36, 1)`), no looping animation, 4 px-style consistent spacing. Tokens live in `Assets/Scripts/Theme.cs`.

## Sideloading to the Quest 3 (Mac)
1. Headset: turn on Developer Mode in the Meta Horizon phone app.
2. Install Meta Quest Developer Hub, connect by USB-C, accept the USB debugging prompt in the headset.
3. Drag the APK onto the device in Developer Hub (or `adb install -r Builds/QuestHeight.apk`).
4. In the headset: Library > Unknown Sources.

## Working style
- Keep short running notes in `NOTES.md` as you go, enough to recover after a context reset.
- Do not address the user by name in every message.
- Do one thing at a time. Do not interleave code writing with install or build checks.
- Commit and push only when the user asks.
