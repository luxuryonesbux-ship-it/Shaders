using System.Collections.Generic;
using MelonLoader;
using UnityEngine;

namespace PCVRGraphics
{
    /// <summary>
    /// Full-resolution mips, anisotropic filtering on world textures and a farther LOD distance.
    /// Note: BONELAB's Unity 2021.3 exposes the mip limit as QualitySettings.masterTextureLimit
    /// (globalTextureMipmapLimit only exists from Unity 2022.2).
    /// </summary>
    public sealed class TextureAndLodController
    {
        private bool _globalCaptured;
        private int _masterTextureLimit;
        private AnisotropicFiltering _aniso;
        private float _lodBias;
        private int _maxLod;

        private readonly Dictionary<int, (Texture tex, int aniso)> _textures = new();
        private static readonly string[] TextureProps = { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_DetailAlbedoMap", "_DetailNormalMap" };

        public bool Active { get; private set; }

        private void CaptureGlobal()
        {
            if (_globalCaptured) return;
            _masterTextureLimit = QualitySettings.masterTextureLimit;
            _aniso = QualitySettings.anisotropicFiltering;
            _lodBias = QualitySettings.lodBias;
            _maxLod = QualitySettings.maximumLODLevel;
            _globalCaptured = true;
            MelonLogger.Msg($"[Textures] Vanilla: mipLimit={_masterTextureLimit} aniso={_aniso} lodBias={_lodBias:0.00} maxLOD={_maxLod}");
        }

        /// <summary>Collect world textures once per level from opaque renderers.</summary>
        public void CaptureLevel()
        {
            _textures.Clear();
            var renderers = Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (r.TryCast<ParticleSystemRenderer>() != null) continue;
                if (r.gameObject.layer == 5) continue;
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.renderQueue >= 3000) continue;
                    for (int p = 0; p < TextureProps.Length; p++)
                    {
                        if (!mat.HasProperty(TextureProps[p])) continue;
                        Texture t = mat.GetTexture(TextureProps[p]);
                        if (t == null) continue;
                        int id = t.GetInstanceID();
                        if (!_textures.ContainsKey(id)) _textures[id] = (t, t.anisoLevel);
                    }
                }
            }
            MelonLogger.Msg($"[Textures] Cached {_textures.Count} world textures.");
        }

        public void Apply(GraphicsConfig c)
        {
            if (!c.CrispTextures) { Restore(); return; }
            CaptureGlobal();

            if (QualitySettings.masterTextureLimit != 0) QualitySettings.masterTextureLimit = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            // ForceEnable would otherwise clamp every texture to 9..16; cap it to a Quest-friendly window instead.
            Texture.SetGlobalAnisotropicFilteringLimits(c.AnisoMin, c.AnisoMax);
            QualitySettings.lodBias = c.LodBias;
            QualitySettings.maximumLODLevel = 0;

            foreach (var kv in _textures)
            {
                var t = kv.Value.tex;
                if (t == null) continue;
                t.anisoLevel = Mathf.Max(kv.Value.aniso, 8);
            }
            Active = true;
        }

        public void Restore()
        {
            if (!Active) return;
            if (_globalCaptured)
            {
                if (QualitySettings.masterTextureLimit != _masterTextureLimit) QualitySettings.masterTextureLimit = _masterTextureLimit;
                QualitySettings.anisotropicFiltering = _aniso;
                Texture.SetGlobalAnisotropicFilteringLimits(-1, -1); // Unity defaults
                QualitySettings.lodBias = _lodBias;
                QualitySettings.maximumLODLevel = _maxLod;
            }
            foreach (var kv in _textures)
            {
                var t = kv.Value.tex;
                if (t == null) continue;
                t.anisoLevel = kv.Value.aniso;
            }
            Active = false;
        }

        public void ClearLevel()
        {
            // Texture assets can persist across levels: put them back before forgetting them.
            foreach (var kv in _textures)
            {
                var t = kv.Value.tex;
                if (t != null) t.anisoLevel = kv.Value.aniso;
            }
            _textures.Clear();
        }
    }
}
