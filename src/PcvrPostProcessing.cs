using System.Collections.Generic;
using Il2CppInterop.Runtime;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PCVRGraphics
{
    /// <summary>
    /// Persistent global Volume (priority 999) carrying Bloom, ACES, color grading, Lift/Gamma/Gain and an
    /// optional light vignette. Also forces Motion Blur / Lens Distortion / Chromatic Aberration to zero so
    /// no level volume can ever add VR-nausea effects while the mod is on.
    /// </summary>
    public sealed class PcvrPostProcessing
    {
        private GameObject _root;
        private Volume _volume;
        private VolumeProfile _profile;
        private Bloom _bloom;
        private Tonemapping _tonemap;
        private ColorAdjustments _color;
        private LiftGammaGain _lgg;
        private Vignette _vignette;
        private MotionBlur _motionBlur;
        private LensDistortion _lensDistortion;
        private ChromaticAberration _chromatic;

        private readonly Dictionary<int, CameraSnapshot> _cameras = new();
        private bool _shaderChecked;
        private bool _shadersAvailable;

        public bool Active { get; private set; }

        private struct CameraSnapshot
        {
            public UniversalAdditionalCameraData Data;
            public bool RenderPostProcessing;
            public bool Dithering;
        }

        /// <summary>
        /// Quest builds may strip URP's post shaders. If the uber shader is missing we never turn on camera
        /// post-processing (that would spam errors / break the frame) and the rest of the mod still works.
        /// </summary>
        public bool ShadersAvailable
        {
            get
            {
                if (!_shaderChecked)
                {
                    _shaderChecked = true;
                    _shadersAvailable = Shader.Find("Hidden/Universal Render Pipeline/UberPost") != null;
                    if (!_shadersAvailable)
                        MelonLogger.Warning("[Post] URP UberPost shader is not in this build - bloom/tonemapping/grading are unavailable; other features still apply.");
                    else
                        MelonLogger.Msg("[Post] URP post-processing shaders found.");
                }
                return _shadersAvailable;
            }
        }

        private void EnsureVolume()
        {
            if (_root != null && _volume != null && _profile != null) return;

            _root = new GameObject("PCVRGraphics_GlobalVolume");
            Object.DontDestroyOnLoad(_root);
            _root.hideFlags = HideFlags.DontSave;

            _volume = _root.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 999f;
            _volume.weight = 1f;

            _profile = ScriptableObject.CreateInstance(Il2CppType.Of<VolumeProfile>()).Cast<VolumeProfile>();
            _profile.hideFlags = HideFlags.DontSave;
            _profile.name = "PCVRGraphics_Profile";

            _bloom = AddOverride<Bloom>();
            _tonemap = AddOverride<Tonemapping>();
            _color = AddOverride<ColorAdjustments>();
            _lgg = AddOverride<LiftGammaGain>();
            _vignette = AddOverride<Vignette>();
            _motionBlur = AddOverride<MotionBlur>();
            _lensDistortion = AddOverride<LensDistortion>();
            _chromatic = AddOverride<ChromaticAberration>();

            _volume.sharedProfile = _profile;
            _volume.profile = _profile;
            _root.SetActive(false);
        }

        private T AddOverride<T>() where T : VolumeComponent
        {
            VolumeComponent comp = _profile.Add(Il2CppType.Of<T>(), false);
            comp.hideFlags = HideFlags.DontSave;
            comp.active = true;
            return comp.Cast<T>();
        }

        public void Apply(GraphicsConfig c)
        {
            if (!c.PostProcessing || !ShadersAvailable)
            {
                Restore();
                return;
            }

            EnsureVolume();

            // 1. Bloom - cheap mobile path
            _bloom.active = c.Bloom;
            _bloom.highQualityFiltering.Override(false);
            _bloom.threshold.Override(0.88f);
            _bloom.intensity.Override(c.Bloom ? c.BloomIntensity : 0f);
            _bloom.scatter.Override(0.68f);
            _bloom.clamp.Override(65472f);
            _bloom.tint.Override(Color.white);
            _bloom.dirtIntensity.Override(0f);

            // 2. ACES filmic
            _tonemap.active = c.AcesTonemapping;
            _tonemap.mode.Override(c.AcesTonemapping ? TonemappingMode.ACES : TonemappingMode.None);

            // 3. Color adjustments + LGG (cool shadows, warm mids: PCVR's gritty industrial grade)
            _color.active = true;
            _color.contrast.Override(c.Contrast);
            _color.saturation.Override(c.Saturation);
            _color.postExposure.Override(c.PostExposure);
            _color.hueShift.Override(0f);
            _color.colorFilter.Override(Color.white);

            _lgg.active = true;
            _lgg.lift.Override(new Vector4(0.985f, 1.0f, 1.035f, -0.015f));
            _lgg.gamma.Override(new Vector4(1.03f, 1.0f, 0.975f, 0.0f));
            _lgg.gain.Override(new Vector4(1.0f, 1.0f, 1.0f, 0.0f));

            // 4. Optional subtle vignette (hard capped at 0.15)
            float vig = Mathf.Min(c.VignetteIntensity, 0.15f);
            _vignette.active = c.Vignette;
            _vignette.intensity.Override(c.Vignette ? vig : 0f);
            _vignette.smoothness.Override(0.45f);
            _vignette.rounded.Override(false);
            _vignette.color.Override(Color.black);
            _vignette.center.Override(new Vector2(0.5f, 0.5f));

            // Never-nausea guarantees: zero these out above every other volume.
            _motionBlur.active = true;
            _motionBlur.intensity.Override(0f);
            _lensDistortion.active = true;
            _lensDistortion.intensity.Override(0f);
            _chromatic.active = true;
            _chromatic.intensity.Override(0f);

            _root.SetActive(true);
            Active = true;
            RefreshCameras();
        }

        /// <summary>Enables post-processing on every active camera (VR eye cameras included). Called on apply,
        /// level load and from the 1-second slow tick when Camera.main changes.</summary>
        public void RefreshCameras()
        {
            if (!Active) return;
            var cams = Camera.allCameras;
            for (int i = 0; i < cams.Length; i++)
            {
                Camera cam = cams[i];
                if (cam == null) continue;
                int id = cam.GetInstanceID();
                if (_cameras.ContainsKey(id)) continue;
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data == null) continue;
                _cameras[id] = new CameraSnapshot
                {
                    Data = data,
                    RenderPostProcessing = data.renderPostProcessing,
                    Dithering = data.dithering
                };
                data.renderPostProcessing = true;
                data.dithering = true; // removes ACES banding on the Quest panel for free
            }
        }

        public void ForgetDeadCameras()
        {
            var dead = new List<int>();
            foreach (var kv in _cameras)
                if (kv.Value.Data == null) dead.Add(kv.Key);
            foreach (int id in dead) _cameras.Remove(id);
        }

        public void Restore()
        {
            foreach (var kv in _cameras)
            {
                var d = kv.Value.Data;
                if (d == null) continue;
                d.renderPostProcessing = kv.Value.RenderPostProcessing;
                d.dithering = kv.Value.Dithering;
            }
            _cameras.Clear();
            if (_root != null) _root.SetActive(false);
            Active = false;
        }
    }
}
