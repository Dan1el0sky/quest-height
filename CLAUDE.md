# Quest Height: instructions for Claude

Read this file and `NOTES.md` first. `NOTES.md` is the running log from the session that wrote the code.

## What this is
A Unity app for the Meta Quest 3, sideloaded as an APK. It measures the user's height:
1. Controller flat on the floor (buttons up). A ring fills in about 1.5 s while the controller is still and under 8 degrees of tilt. That saves the floor height.
2. Controller flat on top of the head (under 10 degrees). Same ring. That saves the head height.
3. The headset shows the result in cm and ft/in, plus a mixed reality mirror.

Stack: Unity 6000.3.30f1, Meta XR Core SDK 210.0.0 (scoped registry npm.developer.oculus.com), OpenXR, built-in render pipeline, Vulkan, IL2CPP ARM64.

## State
All code is written and **never compiled**. The previous session ran in a Linux container with no Unity license, so nothing was built or tested on a headset. Expect compile errors. Your first job is to get it compiling, then build the APK.

## First steps
1. Confirm Unity 6000.3.30f1 is installed (Mac: `/Applications/Unity/Hub/Editor/6000.3.30f1/Unity.app/Contents/MacOS/Unity`) with Android Build Support, OpenJDK, and SDK and NDK tools. The user uses the free Personal license, activated through Unity Hub. Never ask for their Unity password.
2. Build from the command line:
   ```
   <Unity path> -batchmode -nographics -quit -projectPath . \
     -executeMethod QuestHeight.Editor.BuildScript.Build -logFile build.log
   ```
   The first run imports packages and may need several tries. Read `build.log`, fix errors, repeat. Output: `Builds/QuestHeight.apk` (git-ignored).
3. Report the APK path and how to sideload it (below).

## Likely trouble spots
- `Assets/Editor/BuildScript.cs`: XR Management and OpenXR APIs were written from memory. The OpenXR feature names (Meta XR Feature, Touch controller profiles) may need adjusting. The Meta SDK has an Project Setup tool (Edit > Project Settings > Meta XR) that lists required fixes.
- The Meta package assembly `Oculus.VR` references URP, TextMeshPro, Input System and XR Hands. `Packages/manifest.json` adds ugui and inputsystem. Add more packages if the compiler asks.
- Passthrough: `OVRManager.isInsightPassthroughEnabled` plus `OVRPassthroughLayer`, set up at runtime in `HeightApp.BuildRig`. The Android manifest needs the passthrough feature, which `OVRProjectConfig` sets in `BuildScript.ConfigureMeta`.
- Text uses legacy `TextMesh` with Geist fonts. The size formula (`em = fontSize * characterSize * 0.1`) in `Gfx.cs` was never verified on a device. Tune if text looks wrong.
- The tilt and "buttons up" logic assume the controller's local +Y axis is the buttons side.

## Requirements the user set (keep them)
- Height is purely vertical: head Y minus floor Y. Horizontal offset between the two readings is ignored, and the ground is assumed level.
- The controller's tracked point sits inside the body. The offset cancels because both readings use the same orientation, so no correction is applied.
- Tilt guidance always points toward 0 degrees. The countdown starts under the limit, and it resets if the controller moves or the tilt changes by more than 1.5 degrees (`HoldDetector`).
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
