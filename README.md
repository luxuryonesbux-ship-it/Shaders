# PCVR Graphics Overhaul (BONELAB Quest 2)

MelonLoader `net8.0` Il2Cpp mod that pushes Quest 2 BONELAB toward the PCVR look. **Off by default.** Turn it on in
BoneMenu -> *PCVR Graphics Overhaul*. Requires BoneLib.

## Install (Quest 2, no PC)
Copy `Mods/PCVRGraphics.dll` into
`/storage/emulated/0/MelonLoader/com.StressLevelZero.BONELAB/Mods/` with a Quest file manager.

## BoneMenu
- **PCVR Graphics Enabled**: master switch (starts OFF every launch unless *Auto-Enable on Launch* is ON).
- **Quick Presets**: Balanced PCVR (72Hz Friendly) / High PCVR / Ultra / Screenshot Mode / Vanilla Quest 2 Reset.
- **Clarity & Shadows**: Render Scale, MSAA, HDR, Shadow Distance, Dynamic Shadows & Ambient Contrast, Crisp Textures, LOD Bias.
- **Post Processing**: stack on/off, Bloom + intensity, ACES, Contrast, Saturation, Subtle Vignette (capped at 0.15).
- **World Atmosphere**: Reflections & PBR boost, player reflection probe, Fog & Light Cones, fog density, cone count, dust motes.

Settings save to `UserData/MelonPreferences.cfg` under `[PCVRGraphics]`.

## Safety
- Every subsystem snapshots vanilla values before its first change; OFF / Vanilla Reset restores instantly.
- Scene scans run once per level (1.25 s after load). Per-frame work is timers only; a 0.35 s tick does distance
  checks on cached transforms (shadow culling beyond the cull distance, cone visibility, player probe).
- Motion blur, lens distortion and chromatic aberration are forced to 0 by the mod's priority-999 volume.
- If the build has no URP post shaders, post-processing is skipped (logged) and everything else still applies.
- Any exception during apply auto-restores vanilla and switches the mod off.

## Build
Put these in `libs/` (from `MelonLoader/net8`, `MelonLoader/Il2CppAssemblies` and BoneLib):
MelonLoader, 0Harmony, Il2CppInterop.Runtime, Il2CppInterop.Common, Il2Cppmscorlib, Il2CppSystem, Il2CppSystem.Core,
UnityEngine, UnityEngine.CoreModule, UnityEngine.XRModule, UnityEngine.ParticleSystemModule, UnityEngine.PhysicsModule,
Unity.RenderPipelines.Core.Runtime, Unity.RenderPipelines.Universal.Runtime, Il2CppSLZ.Marrow, BoneLib.

`dotnet build -c Release`. The GitHub workflow builds, size-checks and zips `Mods/PCVRGraphics.dll` + `manifest.json`
(artifact on every push, release asset on `v*` tags). Don't commit the game DLLs to a public repo: use a private
repo or the `LIBS_ZIP_URL` secret.

## Prebuilt
`prebuilt/PCVRGraphics.dll` is the Release build compiled against BONELAB's Quest Il2Cpp assemblies. CI packages it
when `libs/` isn't available (this repo is public, so the game DLLs aren't committed).
