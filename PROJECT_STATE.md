# Sera P0 input + Gate 0b · 2026-12-14 (Claude review, Sonnet sub-agent implementation)

- Diagnosis (code reading, not device-verified): ProjectSettings.asset is not in the repo, so CI builds use Unity's default active input handler. The earlier Xiaomi build (6ca6556) read only Touchscreen.current/Mouse.current from the Input System; with the legacy handler that backend reports nothing, which matches the frozen robot in the owner's video. 95f8e24 already preferred legacy touches; this change reads legacy first, falls back to EnhancedTouch when legacy reports none, logs both define states, and accepts touches first seen already Ended (very short taps).
- Gate 0b: removed the objective/progress bar and nine instruction lines; remote radio tap no longer aims the light (it only drives MOTE closer); Ada speaks one first-night line; radio plays a three-note motif every 7 s until answered; floor ring pulses where MOTE faces before the first move; idle chime after 8 s. No auto-route.
- Diagnostics: SeraLog counts raw touches, gestures, accepted/rejected moves (clamp, nav), focus loss, orientation changes, stages and p95 frame time. Long-press top-right copies the report to the clipboard and writes sera_report.txt locally. No network.
- Tests: GlasshouseScreenTap now requires an aimed drag through Sample to hear Ada and asserts a remote radio tap does not; new GlasshouseShortTap. AndroidTouch.py swipes from MOTE (mark logged when MOTE stops) to the radio.
- What ran: nothing compiled or executed locally (no Unity, no dotnet, no pwsh). Tests/Run.ps1 not run. Physical-phone result unknown until the owner installs the new APK. Still open: uGUI/UI Toolkit subtitle (OnGUI kept for one subtitle line), per-plate ScriptableObject data, light-only rhythm cue when sound is off, Gate H human model.

# Son Sinyal · Sera 07 · 2026-12-14

- Feature branch build 6ca6556a21d6e8b3d5b38b4342a09f3c5e97ec99, Actions 49344166198. Android development APK artifact 16787824798 passed unzip -tq. APK SHA256 a63e2b9cb6853b1fae731fd52135483935b339cbcd8ce8ee71da2881f9a9ae80.
- Local Tests/Run.ps1 passed 124 existing checks. No local Unity editor. After an editor crash on reload, the cloud retry passed 24 Unity PlayMode tests, 0 skipped. GlasshouseSmoke scripted the radio, reach, three flashes, movement to the chosen point and iris opening. Five editor camera captures in artifact 16788342685, without UI.
- One room with 3D MOTE and painted scenery. Ada is a 32-year-old greenhouse engineer in the memory 12 years earlier. Physical touch, sound, Android installation, performance and player experience remain unverified.

# Rescue Lab · 2026-12-14

- Feature branch build ca076aa96e63480941871e1bac74c1ef4aeae5fc, GitHub Actions run 49327072247. Android ARM64 development APK artifact 16775704203, archive integrity check passed. APK SHA256 6fb567bbf893cf6c19457115de81579c2efc5f517e91449168b687360a1b5ef4.
- Unity PlayMode 23 passed, 0 skipped. The new Lab test used scripted down/up inputs and wheel physics through all ten stages on the starter build. All ten reached the rescue target with three stars. Tested wrong gear refusal, level lock, pause, timeout, retry, credits and reload. The original driving mode remains under classic missions.
- Windows Tests/Run.ps1 passed 124 checks, Tests/Mutation.ps1 caught 10/10 isolated faults and python -B Tests/TestFieldLog.py passed 5 checks. These cover earlier mechanics and report analysis. No local Unity editor.
- Inspected five live editor camera previews (fit, bridge, lift, pulse and reunion) from artifact 16776926127. No overlay or video capture. Real Android installation, touch feel, audio, export and player enjoyment remain unverified. All ten routes use three tool mechanics in one industrial setting. Diagnose lab attempts as 101–110. Existing manual-drive saves are retained.

# District field build · 2026-12-14

- Android ARM64 development APK from 53f49fdc232b2250b30fb4be240a92b0b506f991, GitHub run 49296033377. PlayMode 18 passed, 0 skipped, EditMode 0. First Android attempt exited 139 in IL2CPP, retry succeeded. Zip check passed. APK SHA256 389d2a6a3c5f013b42da089241302a3b833d1cb0a9fc9a591694cdfac86a4f99.
- Scripted shared driving input, no teleport on completed drives. Fresh save through both purchases, three deliveries and reload, plus Ridge ramp. Loaded brake from +3.684 to -0.070 m/s in 0.9 s. Reviewed 12 editor camera previews including three dock finishes. Robot visible on all three. No IMGUI in these frames. Four synthetic safe rectangles check pad bounds only. No human session, Android install, full UI tap recording, video, audio, thermal, FPS or export verification. Owner acceptance pending.
- Windows Tests/Run.ps1 passed 124 checks. Tests/Mutation.ps1 caught 9/10 then 10/10 after discharging the boosted cell before the second reserve request. Python Tests/TestFieldLog.py passed 5 synthetic analyzer checks. These are separate from PlayMode.
- Settings > Device QA ON. MARK during driving, QA > EXPORT JSON to Downloads (Android 10+). Local only. Last 6000 samples, 1800 events, one previous session. Device specs and gameplay included. Run python Tests/FieldLog.py report.json [other.json] for incidents and route comparisons. Use one final file per session. Only exact duplicates are deduplicated. No automatic transfer.
- Prior 8360977 packaging also succeeded on retry. Historical notes follow.

# District recovery · 2026-12-14

- 8360977 on feature/mote-01-v1-model: Tests/Run.ps1 passed 123 assertions. GitHub run 49264648089 passed 17 PlayMode cases on retry, zero EditMode cases. This includes fresh-profile completion and reload, both Relay routes, blocked Ridge and tow, reserve and ownership checks across the portable and Unity suites. Loaded speed 3.684 to -0.070 m/s in 0.9 s. Android packaging encountered Maven HTTP 429 on attempt 2. 
- Inspected live Unity camera frames (no player overlay, Editor Standard fallback, not an Android recording). Found partially cropped delivery and the bay wall outside view. Follow-up moves the bay wall and tracks the delivered rover, with a viewport assertion. No local Unity editor. Real device, sound, touch, overlay clipping, sustained FPS, session length and owner acceptance remain unverified. Older entries below are historical.

# Prototype source · 2026-12-13

## Modular master · 2026-12-14

Art/MOTE-01/v12/Modular holds the single-root FBX, GLB and socket notes. Local structural checks verified both formats and the 16 selections. All 36 mesh payloads matched the two existing V1.2 GLBs. Compact's recovery hitch extends 39 mm below its nominal contact plane. No Unity import was run. See the MOTE-01 v1.2 modular studio job for Blender reopen, clean FBX reimport and render results. The job is restricted to the approved feature-branch transition. No V1.1 workflow or existing model was edited.

## MOTE-01 art revision 1.2 · 2026-12-14

Independent art files in Art/MOTE-01/v12 and Tools/Blender/v12. V1.1 and Unity runtime unchanged. Portable FBX and GLB files generated for Ridge/Climb/Long/Cradle and Compact/Eco/Light/Mast. Local checks covered the wheel positions, radii, socket heights, parenting and face areas in 16 combinations. Binary FBX structure, transforms, indices and vertices matched the authoring data. Both GLBs passed buffer, index and bounds checks plus hierarchy and UV attribute checks. Tests/Run.ps1 passed 89 existing assertions. No Unity import or Blender run here. The studio script was syntax checked only. No CI changes.

## MOTE-01 art revision 1.1

[Model, views and reproducible export](Docs/MOTE-01/README.md). Original v1 assets and the Unity runtime are unchanged. GitHub Actions run 49162205178 saved the Blender scene, reopened all 20 mesh objects, rendered with Cycles, reimported 20 FBX meshes and verified the exported GLB (84 primitives, 47,980 triangles). The same GLB structural checks passed for the independent local preview. Zero zero-area faces remained after pole cleanup. Six raster views were inspected locally. The Cycles output was confirmed in the job log but not inspected locally. Tests/Run.ps1 passed 89 assertions. No Unity import, suspension simulation or device validation for this model yet.

## Runtime baseline

The Relay scene binds the runtime generator. Prepare assigns URP and persists the shader before building. The station, MOTE-01, modules and track are generated at runtime. No Blender dependency.

Verified on Windows: Tests/Run.ps1 compiled Contract.cs with the .NET Framework compiler and passed 89 assertions across the 16 combinations and negative cases. Save coverage here uses XML. C# syntax and PowerShell build script parsing passed.

Pending: package restore, Unity compilation, three Play Mode tests including PlayerPrefs and wheel motion, full round trip by human input, APK build, Android touch and performance. No screenshot or build exists. Check steering in reverse, ramp clearance under load, the moving shuttle and the 3 s stall threshold first. See Docs/ART_BIBLE.md for visual limitations.
