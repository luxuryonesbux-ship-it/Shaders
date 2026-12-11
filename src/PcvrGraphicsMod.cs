using System;
using BoneLib;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(PCVRGraphics.PcvrGraphicsMod), "PCVR Graphics Overhaul", "1.0.0", "PCVRGraphics")]
[assembly: MelonGame("Stress Level Zero", "BONELAB")]
[assembly: MelonAdditionalDependencies("BoneLib")]

namespace PCVRGraphics
{
    /// <summary>
    /// Orchestrator. Off by default; every subsystem snapshots vanilla values before its first change and can
    /// restore them instantly. Scene scans happen once per level, a little after load. Per-frame work is limited to
    /// float timers; the 0.35 s tick does distance checks on cached transforms only.
    /// </summary>
    public sealed class PcvrGraphicsMod : MelonMod
    {
        public static PcvrGraphicsMod Instance { get; private set; }

        public GraphicsConfig Config { get; } = new GraphicsConfig();
        public bool Enabled { get; private set; }

        private readonly UrpSettingsController _urp = new();
        private readonly PcvrPostProcessing _post = new();
        private readonly DynamicLightingAndFog _lighting = new();
        private readonly ReflectionsAndPbrBoost _pbr = new();
        private readonly VolumetricAndFogSystem _fog = new();
        private readonly TextureAndLodController _textures = new();
        private BoneMenuUI _menu;

        private const float FastTick = 0.35f;
        private const float SlowTick = 1.0f;
        private const float LevelScanDelay = 1.25f;

        private bool _gameStarted;
        private bool _levelReady;
        private bool _levelScanned;
        private float _scanAt = -1f;
        private bool _dirty;
        private float _nextFast;
        private float _nextSlow;
        private int _lastMainCameraId;

        public override void OnInitializeMelon()
        {
            Instance = this;
            Config.Load();

            Hooking.OnMarrowGameStarted += OnGameStarted;
            Hooking.OnLevelLoaded += OnLevelLoaded;
            Hooking.OnLevelUnloaded += OnLevelUnloaded;

            _menu = new BoneMenuUI(this);
            _menu.Build();

            LoggerInstance.Msg($"PCVR Graphics Overhaul loaded. Enabled={(Config.AutoEnableOnLaunch ? "auto (on launch)" : "off - turn on in BoneMenu")}");
        }

        private void OnGameStarted()
        {
            _gameStarted = true;
            _urp.Capture();
            if (Config.AutoEnableOnLaunch && !Enabled) SetEnabled(true);
        }

        private void OnLevelLoaded(LevelInfo info)
        {
            _levelReady = true;
            _levelScanned = false;
            _scanAt = Time.unscaledTime + LevelScanDelay; // let streamed content / rig settle first
            LoggerInstance.Msg($"Level loaded: {info.title}");
        }

        private void OnLevelUnloaded()
        {
            // Restore + forget everything tied to the old scene so nothing stacks or dangles.
            _lighting.ClearLevel();
            _pbr.ClearLevel();
            _fog.ClearLevel();
            _textures.ClearLevel();
            _post.ForgetDeadCameras();
            _levelReady = false;
            _levelScanned = false;
            _scanAt = -1f;
        }

        public void SetEnabled(bool on)
        {
            if (on == Enabled) return;
            Enabled = on;
            if (on)
            {
                if (!_gameStarted) _gameStarted = true;
                ApplyAll();
                LoggerInstance.Msg("PCVR graphics ON");
            }
            else
            {
                RestoreAll();
                LoggerInstance.Msg("PCVR graphics OFF - vanilla Quest 2 restored");
            }
        }

        public void VanillaReset()
        {
            if (Enabled) SetEnabled(false);
            else RestoreAll();
        }

        public void MarkDirty() => _dirty = true;

        private void ScanLevel()
        {
            _lighting.CaptureLevel();
            _pbr.CaptureLevel();
            _fog.CaptureLevel();
            _textures.CaptureLevel();
            _levelScanned = true;
        }

        private void ApplyAll()
        {
            try
            {
                _urp.Apply(Config);
                if (_levelReady && !_levelScanned && _scanAt < 0f) ScanLevel();
                if (_levelScanned)
                {
                    _textures.Apply(Config);
                    _lighting.Apply(Config);
                    _pbr.Apply(Config);
                    _fog.Apply(Config, _lighting.VanillaAmbientTint(), _lighting.SpotLights);
                }
                else
                {
                    _textures.Apply(Config); // global part is safe before the first level scan
                }
                _post.Apply(Config);
                _pbr.ForceProbeRefresh();
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Apply failed, restoring vanilla: {ex}");
                RestoreAll();
                Enabled = false;
                _menu?.SyncFromConfig();
            }
            _dirty = false;
        }

        private void RestoreAll()
        {
            try { _post.Restore(); } catch (Exception ex) { LoggerInstance.Warning($"Post restore: {ex.Message}"); }
            try { _fog.Restore(); } catch (Exception ex) { LoggerInstance.Warning($"Fog restore: {ex.Message}"); }
            try { _pbr.Restore(); } catch (Exception ex) { LoggerInstance.Warning($"PBR restore: {ex.Message}"); }
            try { _lighting.Restore(); } catch (Exception ex) { LoggerInstance.Warning($"Lighting restore: {ex.Message}"); }
            try { _textures.Restore(); } catch (Exception ex) { LoggerInstance.Warning($"Texture restore: {ex.Message}"); }
            try { _urp.Restore(); } catch (Exception ex) { LoggerInstance.Warning($"URP restore: {ex.Message}"); }
            _dirty = false;
        }

        public override void OnUpdate()
        {
            if (!Enabled) return;
            float now = Time.unscaledTime;

            // Deferred one-time level scan
            if (_scanAt > 0f && now >= _scanAt)
            {
                _scanAt = -1f;
                ScanLevel();
                ApplyAll();
                _lastMainCameraId = 0;
            }

            if (now >= _nextFast)
            {
                _nextFast = now + FastTick;
                if (_dirty) ApplyAll();

                Vector3 viewer = ViewerPosition();
                _lighting.CullShadows(viewer, Config);
                _fog.TickVisibility(viewer);
                _pbr.TickPlayerProbe(viewer);
            }

            if (now >= _nextSlow)
            {
                _nextSlow = now + SlowTick;
                _urp.Reassert(Config);
                Camera main = Camera.main;
                int id = main != null ? main.GetInstanceID() : 0;
                if (id != _lastMainCameraId)
                {
                    _lastMainCameraId = id;
                    _post.ForgetDeadCameras();
                    _post.RefreshCameras(); // only runs when the rig camera actually changed
                }
            }
        }

        private static Vector3 ViewerPosition()
        {
            Transform head = Player.Head;
            if (head != null) return head.position;
            Camera main = Camera.main;
            return main != null ? main.transform.position : Vector3.zero;
        }

        public override void OnApplicationQuit()
        {
            Config.Save();
        }
    }
}
