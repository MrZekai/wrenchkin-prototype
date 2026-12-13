# WRENCHKIN · Build & Test

**BUILD. TEST. CONQUER.**

An offline-first Android engineering game. Assemble MOTE-01 in the workshop, recover a power core from a relay station and bring it home under load. A failed run should tell you what to change.

The first milestone is a single playable contract in Unity 6 URP. No network service or ads are required.

## Run the first contract

Open the repository root in Unity 6000.0.38f1 with Android Build Support, SDK, NDK and OpenJDK. Allow package restore, then choose **Wrenchkin → Prepare** and enter Play. This creates the local URP assets and configures the included launch scene. The scene is populated at runtime. Use **Wrenchkin → Build Android** after selecting Android to produce Builds/Wrenchkin.apk. For batch builds use -buildTarget Android -executeMethod WrenchBuild.Android.

Fit all four modules. Hold DRIVE to go toward the amber pickup, then BACK to reverse to the cyan dock. Steer with the arrows and release to brake. Keyboard controls use W/S and A/D. The raised lane is on the left, the narrow shortcut on the right. Wait for the shuttle to pass.

Run the portable contract tests with PowerShell -File Tests/Run.ps1 on Windows with .NET Framework. See [project state](PROJECT_STATE.md) for what has actually been verified.

## Verification

With Unity closed, run `./Tests/Unity.ps1 -Editor "C:\path\to\Unity.exe" -Build` in PowerShell. This prepares URP, runs Play Mode tests and requests an ARM64 development APK only after passing tests. Inspect Builds for XML and logs. A device run is still required.

Try Compact, Climb, Long and Cradle for the first attempt. Move left early to line up with the ridge. Reverse steering follows the physical front axle. Stop pressing DRIVE when the cargo indicator changes. REMOVE reopens a socket and disables launch.
