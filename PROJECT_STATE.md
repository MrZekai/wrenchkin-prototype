# Prototype source · 2026-12-13

The Relay scene binds the runtime generator. Prepare assigns URP and persists the shader before building. The station, MOTE-01, modules and track are generated at runtime. No Blender dependency.

Verified on Windows: Tests/Run.ps1 compiled Contract.cs with the .NET Framework compiler and passed 89 assertions across the 16 combinations and negative cases. Save coverage here uses XML. C# syntax and PowerShell build script parsing passed.

Pending: package restore, Unity compilation, three Play Mode tests including PlayerPrefs and wheel motion, full round trip by human input, APK build, Android touch and performance. No screenshot or build exists. Check steering in reverse, ramp clearance under load, the moving shuttle and the 3 s stall threshold first. See Docs/ART_BIBLE.md for visual limitations.
