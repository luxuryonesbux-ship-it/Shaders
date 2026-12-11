using MelonLoader;

namespace PCVRGraphics
{
    public enum GraphicsPreset
    {
        Balanced,
        High,
        Ultra
    }

    /// <summary>
    /// All user-tunable values. Persisted with MelonPreferences so the chosen look survives restarts.
    /// </summary>
    public sealed class GraphicsConfig
    {
        // Master
        public bool AutoEnableOnLaunch;

        // URP / clarity
        public float RenderScale = 1.0f;
        public int Msaa = 2;
        public bool Hdr;
        public float ShadowDistance = 16f;
        public int ShadowResolution = 1024;
        public int ShadowCascades = 1;
        public int MaxAdditionalLights = 4;

        // Post processing
        public bool PostProcessing = true;
        public bool Bloom = true;
        public float BloomIntensity = 0.55f;
        public bool AcesTonemapping = true;
        public float Contrast = 14f;
        public float Saturation = 8f;
        public float PostExposure = 0.05f;
        public bool Vignette;
        public float VignetteIntensity = 0.10f;

        // Lighting
        public bool DynamicShadowsAndContrast = true;
        public float AmbientMultiplier = 0.78f;
        public float KeyLightBoost = 1.15f;
        public float ShadowCullDistance = 22f;

        // Reflections / PBR
        public bool ReflectionsAndPbr = true;
        public bool PlayerReflectionProbe;
        public int ProbeResolution = 128;
        public float NormalBoost = 1.25f;
        public float SmoothnessBoost = 0.10f;

        // Fog / cones
        public bool FogAndLightCones = true;
        public float FogDensity = 0.010f;
        public int MaxLightCones = 4;
        public bool DustMotes;

        // Textures / LOD
        public bool CrispTextures = true;
        public float LodBias = 1.8f;
        public int AnisoMin = 4;
        public int AnisoMax = 8;

        public void ApplyPreset(GraphicsPreset p)
        {
            switch (p)
            {
                case GraphicsPreset.Balanced:
                    RenderScale = 1.0f; Msaa = 2; Hdr = false;
                    ShadowDistance = 16f; ShadowResolution = 1024; ShadowCascades = 1; MaxAdditionalLights = 4;
                    PostProcessing = true; Bloom = true; BloomIntensity = 0.55f; AcesTonemapping = true;
                    Contrast = 14f; Saturation = 8f; PostExposure = 0.05f; Vignette = false; VignetteIntensity = 0.08f;
                    DynamicShadowsAndContrast = true; AmbientMultiplier = 0.82f; KeyLightBoost = 1.10f; ShadowCullDistance = 18f;
                    ReflectionsAndPbr = true; PlayerReflectionProbe = false; ProbeResolution = 128; NormalBoost = 1.20f; SmoothnessBoost = 0.08f;
                    FogAndLightCones = true; FogDensity = 0.008f; MaxLightCones = 4; DustMotes = false;
                    CrispTextures = true; LodBias = 1.8f; AnisoMin = 4; AnisoMax = 8;
                    break;
                case GraphicsPreset.High:
                    RenderScale = 1.15f; Msaa = 4; Hdr = true;
                    ShadowDistance = 22f; ShadowResolution = 2048; ShadowCascades = 1; MaxAdditionalLights = 6;
                    PostProcessing = true; Bloom = true; BloomIntensity = 0.65f; AcesTonemapping = true;
                    Contrast = 18f; Saturation = 11f; PostExposure = 0.08f; Vignette = true; VignetteIntensity = 0.10f;
                    DynamicShadowsAndContrast = true; AmbientMultiplier = 0.78f; KeyLightBoost = 1.15f; ShadowCullDistance = 22f;
                    ReflectionsAndPbr = true; PlayerReflectionProbe = true; ProbeResolution = 128; NormalBoost = 1.28f; SmoothnessBoost = 0.11f;
                    FogAndLightCones = true; FogDensity = 0.012f; MaxLightCones = 8; DustMotes = false;
                    CrispTextures = true; LodBias = 2.1f; AnisoMin = 4; AnisoMax = 8;
                    break;
                case GraphicsPreset.Ultra:
                    RenderScale = 1.35f; Msaa = 4; Hdr = true;
                    ShadowDistance = 30f; ShadowResolution = 2048; ShadowCascades = 2; MaxAdditionalLights = 8;
                    PostProcessing = true; Bloom = true; BloomIntensity = 0.75f; AcesTonemapping = true;
                    Contrast = 22f; Saturation = 14f; PostExposure = 0.12f; Vignette = true; VignetteIntensity = 0.15f;
                    DynamicShadowsAndContrast = true; AmbientMultiplier = 0.72f; KeyLightBoost = 1.20f; ShadowCullDistance = 28f;
                    ReflectionsAndPbr = true; PlayerReflectionProbe = true; ProbeResolution = 256; NormalBoost = 1.35f; SmoothnessBoost = 0.14f;
                    FogAndLightCones = true; FogDensity = 0.016f; MaxLightCones = 14; DustMotes = true;
                    CrispTextures = true; LodBias = 2.5f; AnisoMin = 8; AnisoMax = 16;
                    break;
            }
        }

        // ---------------- Persistence ----------------
        private MelonPreferences_Category _cat;
        private readonly System.Collections.Generic.Dictionary<string, MelonPreferences_Entry> _entries = new();

        public void Load()
        {
            _cat = MelonPreferences.CreateCategory("PCVRGraphics", "PCVR Graphics Overhaul");
            AutoEnableOnLaunch = Bind("AutoEnableOnLaunch", AutoEnableOnLaunch);
            RenderScale = Bind("RenderScale", RenderScale);
            Msaa = Bind("Msaa", Msaa);
            Hdr = Bind("Hdr", Hdr);
            ShadowDistance = Bind("ShadowDistance", ShadowDistance);
            ShadowResolution = Bind("ShadowResolution", ShadowResolution);
            ShadowCascades = Bind("ShadowCascades", ShadowCascades);
            MaxAdditionalLights = Bind("MaxAdditionalLights", MaxAdditionalLights);
            PostProcessing = Bind("PostProcessing", PostProcessing);
            Bloom = Bind("Bloom", Bloom);
            BloomIntensity = Bind("BloomIntensity", BloomIntensity);
            AcesTonemapping = Bind("AcesTonemapping", AcesTonemapping);
            Contrast = Bind("Contrast", Contrast);
            Saturation = Bind("Saturation", Saturation);
            PostExposure = Bind("PostExposure", PostExposure);
            Vignette = Bind("Vignette", Vignette);
            VignetteIntensity = Bind("VignetteIntensity", VignetteIntensity);
            DynamicShadowsAndContrast = Bind("DynamicShadowsAndContrast", DynamicShadowsAndContrast);
            AmbientMultiplier = Bind("AmbientMultiplier", AmbientMultiplier);
            KeyLightBoost = Bind("KeyLightBoost", KeyLightBoost);
            ShadowCullDistance = Bind("ShadowCullDistance", ShadowCullDistance);
            ReflectionsAndPbr = Bind("ReflectionsAndPbr", ReflectionsAndPbr);
            PlayerReflectionProbe = Bind("PlayerReflectionProbe", PlayerReflectionProbe);
            ProbeResolution = Bind("ProbeResolution", ProbeResolution);
            NormalBoost = Bind("NormalBoost", NormalBoost);
            SmoothnessBoost = Bind("SmoothnessBoost", SmoothnessBoost);
            FogAndLightCones = Bind("FogAndLightCones", FogAndLightCones);
            FogDensity = Bind("FogDensity", FogDensity);
            MaxLightCones = Bind("MaxLightCones", MaxLightCones);
            DustMotes = Bind("DustMotes", DustMotes);
            CrispTextures = Bind("CrispTextures", CrispTextures);
            LodBias = Bind("LodBias", LodBias);
            AnisoMin = Bind("AnisoMin", AnisoMin);
            AnisoMax = Bind("AnisoMax", AnisoMax);
            Sanitize();
        }

        private T Bind<T>(string key, T def)
        {
            var e = _cat.CreateEntry(key, def);
            _entries[key] = e;
            return e.Value;
        }

        private void Put<T>(string key, T value)
        {
            if (_entries.TryGetValue(key, out var e) && e is MelonPreferences_Entry<T> typed)
                typed.Value = value;
        }

        public void Save()
        {
            if (_cat == null) return;
            Sanitize();
            Put("AutoEnableOnLaunch", AutoEnableOnLaunch);
            Put("RenderScale", RenderScale);
            Put("Msaa", Msaa);
            Put("Hdr", Hdr);
            Put("ShadowDistance", ShadowDistance);
            Put("ShadowResolution", ShadowResolution);
            Put("ShadowCascades", ShadowCascades);
            Put("MaxAdditionalLights", MaxAdditionalLights);
            Put("PostProcessing", PostProcessing);
            Put("Bloom", Bloom);
            Put("BloomIntensity", BloomIntensity);
            Put("AcesTonemapping", AcesTonemapping);
            Put("Contrast", Contrast);
            Put("Saturation", Saturation);
            Put("PostExposure", PostExposure);
            Put("Vignette", Vignette);
            Put("VignetteIntensity", VignetteIntensity);
            Put("DynamicShadowsAndContrast", DynamicShadowsAndContrast);
            Put("AmbientMultiplier", AmbientMultiplier);
            Put("KeyLightBoost", KeyLightBoost);
            Put("ShadowCullDistance", ShadowCullDistance);
            Put("ReflectionsAndPbr", ReflectionsAndPbr);
            Put("PlayerReflectionProbe", PlayerReflectionProbe);
            Put("ProbeResolution", ProbeResolution);
            Put("NormalBoost", NormalBoost);
            Put("SmoothnessBoost", SmoothnessBoost);
            Put("FogAndLightCones", FogAndLightCones);
            Put("FogDensity", FogDensity);
            Put("MaxLightCones", MaxLightCones);
            Put("DustMotes", DustMotes);
            Put("CrispTextures", CrispTextures);
            Put("LodBias", LodBias);
            Put("AnisoMin", AnisoMin);
            Put("AnisoMax", AnisoMax);
            _cat.SaveToFile(false);
        }

        /// <summary>Clamp everything into Quest-safe ranges (protects against hand-edited prefs files).</summary>
        public void Sanitize()
        {
            RenderScale = Clamp(RenderScale, 0.85f, 1.35f);
            Msaa = Msaa >= 4 ? 4 : 2;
            ShadowDistance = Clamp(ShadowDistance, 12f, 30f);
            ShadowResolution = ShadowResolution >= 2048 ? 2048 : 1024;
            ShadowCascades = ShadowCascades >= 2 ? 2 : 1;
            MaxAdditionalLights = (int)Clamp(MaxAdditionalLights, 1, 8);
            BloomIntensity = Clamp(BloomIntensity, 0f, 1.0f);
            Contrast = Clamp(Contrast, -10f, 40f);
            Saturation = Clamp(Saturation, -20f, 30f);
            PostExposure = Clamp(PostExposure, -0.5f, 0.5f);
            VignetteIntensity = Clamp(VignetteIntensity, 0f, 0.15f); // hard cap: never heavier than 0.15
            AmbientMultiplier = Clamp(AmbientMultiplier, 0.5f, 1.0f);
            KeyLightBoost = Clamp(KeyLightBoost, 1.0f, 1.3f);
            ShadowCullDistance = Clamp(ShadowCullDistance, 8f, 40f);
            ProbeResolution = ProbeResolution >= 256 ? 256 : 128;
            NormalBoost = Clamp(NormalBoost, 1.0f, 1.5f);
            SmoothnessBoost = Clamp(SmoothnessBoost, 0f, 0.2f);
            FogDensity = Clamp(FogDensity, 0f, 0.03f);
            MaxLightCones = (int)Clamp(MaxLightCones, 0, 24);
            LodBias = Clamp(LodBias, 1.0f, 2.5f);
            AnisoMin = (int)Clamp(AnisoMin, 1, 16);
            AnisoMax = (int)Clamp(AnisoMax, AnisoMin, 16);
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
