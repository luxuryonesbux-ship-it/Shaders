using BoneLib.BoneMenu;
using UnityEngine;

namespace PCVRGraphics
{
    /// <summary>BoneMenu page "PCVR Graphics Overhaul" with master toggles, quick presets and live controls.</summary>
    public sealed class BoneMenuUI
    {
        private readonly PcvrGraphicsMod _mod;
        private GraphicsConfig C => _mod.Config;

        private BoolElement _enabled;
        private BoolElement _autoEnable;
        private FloatElement _renderScale;
        private IntElement _msaa;
        private BoolElement _hdr;
        private FloatElement _shadowDistance;
        private BoolElement _post;
        private BoolElement _bloom;
        private FloatElement _bloomIntensity;
        private BoolElement _aces;
        private FloatElement _contrast;
        private FloatElement _saturation;
        private BoolElement _vignette;
        private BoolElement _dynShadows;
        private BoolElement _reflections;
        private BoolElement _playerProbe;
        private BoolElement _fog;
        private FloatElement _fogDensity;
        private IntElement _cones;
        private BoolElement _dust;
        private BoolElement _crisp;
        private FloatElement _lodBias;

        private static readonly Color Accent = new Color(0.35f, 0.85f, 1f);
        private static readonly Color Good = new Color(0.45f, 1f, 0.55f);
        private static readonly Color Warn = new Color(1f, 0.75f, 0.3f);
        private static readonly Color Bad = new Color(1f, 0.4f, 0.4f);

        public BoneMenuUI(PcvrGraphicsMod mod) { _mod = mod; }

        public void Build()
        {
            Page root = Page.Root.CreatePage("PCVR Graphics Overhaul", Accent, 0, true);

            _enabled = root.CreateBool("PCVR Graphics Enabled", Good, _mod.Enabled, v => _mod.SetEnabled(v));
            _autoEnable = root.CreateBool("Auto-Enable on Launch", Color.white, C.AutoEnableOnLaunch, v => { C.AutoEnableOnLaunch = v; C.Save(); });

            Page presets = root.CreatePage("Quick Presets", Accent, 0, true);
            presets.CreateFunction("Balanced PCVR (72Hz Friendly)", Good, () => Preset(GraphicsPreset.Balanced));
            presets.CreateFunction("High PCVR", Warn, () => Preset(GraphicsPreset.High));
            presets.CreateFunction("Ultra / Screenshot Mode", Bad, () => Preset(GraphicsPreset.Ultra));
            presets.CreateFunction("Vanilla Quest 2 Reset", Color.white, () => { _mod.VanillaReset(); SyncFromConfig(); });

            Page clarity = root.CreatePage("Clarity & Shadows", Accent, 0, true);
            _renderScale = clarity.CreateFloat("Render Scale", Color.white, C.RenderScale, 0.05f, 0.85f, 1.35f, v => Set(() => C.RenderScale = v));
            _msaa = clarity.CreateInt("MSAA Level", Color.white, C.Msaa, 2, 2, 4, v => Set(() => C.Msaa = v));
            _hdr = clarity.CreateBool("HDR", Color.white, C.Hdr, v => Set(() => C.Hdr = v));
            _shadowDistance = clarity.CreateFloat("Shadow Distance", Color.white, C.ShadowDistance, 1f, 12f, 30f, v => Set(() => C.ShadowDistance = v));
            _dynShadows = clarity.CreateBool("Dynamic Shadows & Ambient Contrast", Color.white, C.DynamicShadowsAndContrast, v => Set(() => C.DynamicShadowsAndContrast = v));
            _crisp = clarity.CreateBool("Crisp Textures (Aniso + LOD Bias)", Color.white, C.CrispTextures, v => Set(() => C.CrispTextures = v));
            _lodBias = clarity.CreateFloat("LOD Bias", Color.white, C.LodBias, 0.1f, 1.0f, 2.5f, v => Set(() => C.LodBias = v));

            Page post = root.CreatePage("Post Processing", Accent, 0, true);
            _post = post.CreateBool("Post Processing Stack", Color.white, C.PostProcessing, v => Set(() => C.PostProcessing = v));
            _bloom = post.CreateBool("Bloom Enabled", Color.white, C.Bloom, v => Set(() => C.Bloom = v));
            _bloomIntensity = post.CreateFloat("Bloom Intensity", Color.white, C.BloomIntensity, 0.05f, 0f, 1f, v => Set(() => C.BloomIntensity = v));
            _aces = post.CreateBool("ACES Tonemapping", Color.white, C.AcesTonemapping, v => Set(() => C.AcesTonemapping = v));
            _contrast = post.CreateFloat("Contrast", Color.white, C.Contrast, 1f, -10f, 40f, v => Set(() => C.Contrast = v));
            _saturation = post.CreateFloat("Saturation", Color.white, C.Saturation, 1f, -20f, 30f, v => Set(() => C.Saturation = v));
            _vignette = post.CreateBool("Subtle Vignette", Color.white, C.Vignette, v => Set(() => C.Vignette = v));

            Page world = root.CreatePage("World Atmosphere", Accent, 0, true);
            _reflections = world.CreateBool("Reflections & PBR Material Boost", Color.white, C.ReflectionsAndPbr, v => Set(() => C.ReflectionsAndPbr = v));
            _playerProbe = world.CreateBool("Player Reflection Probe", Color.white, C.PlayerReflectionProbe, v => Set(() => C.PlayerReflectionProbe = v));
            _fog = world.CreateBool("Atmospheric Fog & Light Cones", Color.white, C.FogAndLightCones, v => Set(() => C.FogAndLightCones = v));
            _fogDensity = world.CreateFloat("Fog Density", Color.white, C.FogDensity, 0.002f, 0f, 0.03f, v => Set(() => C.FogDensity = v));
            _cones = world.CreateInt("Max Light Cones", Color.white, C.MaxLightCones, 1, 0, 24, v => Set(() => C.MaxLightCones = v));
            _dust = world.CreateBool("Dust Motes", Color.white, C.DustMotes, v => Set(() => C.DustMotes = v));
        }

        private void Set(System.Action change)
        {
            change();
            C.Sanitize();
            C.Save();
            _mod.MarkDirty();
        }

        private void Preset(GraphicsPreset p)
        {
            C.ApplyPreset(p);
            C.Save();
            if (!_mod.Enabled) _mod.SetEnabled(true);
            else _mod.MarkDirty();
            SyncFromConfig();
        }

        /// <summary>Push current config values back into the menu after presets / reset.</summary>
        public void SyncFromConfig()
        {
            if (_enabled == null) return;
            _enabled.Value = _mod.Enabled;
            _autoEnable.Value = C.AutoEnableOnLaunch;
            _renderScale.Value = C.RenderScale;
            _msaa.Value = C.Msaa;
            _hdr.Value = C.Hdr;
            _shadowDistance.Value = C.ShadowDistance;
            _post.Value = C.PostProcessing;
            _bloom.Value = C.Bloom;
            _bloomIntensity.Value = C.BloomIntensity;
            _aces.Value = C.AcesTonemapping;
            _contrast.Value = C.Contrast;
            _saturation.Value = C.Saturation;
            _vignette.Value = C.Vignette;
            _dynShadows.Value = C.DynamicShadowsAndContrast;
            _reflections.Value = C.ReflectionsAndPbr;
            _playerProbe.Value = C.PlayerReflectionProbe;
            _fog.Value = C.FogAndLightCones;
            _fogDensity.Value = C.FogDensity;
            _cones.Value = C.MaxLightCones;
            _dust.Value = C.DustMotes;
            _crisp.Value = C.CrispTextures;
            _lodBias.Value = C.LodBias;
        }
    }
}
