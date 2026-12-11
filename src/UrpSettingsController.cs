using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PCVRGraphics
{
    /// <summary>
    /// Drives the global UniversalRenderPipelineAsset (render scale, MSAA, HDR, per-pixel lights, shadows).
    /// The asset is global for the whole session, so the vanilla values are captured exactly once.
    /// </summary>
    public sealed class UrpSettingsController
    {
        private UniversalRenderPipelineAsset _asset;
        private bool _captured;

        // Vanilla snapshot
        private float _renderScale;
        private int _msaa;
        private bool _hdr;
        private float _shadowDistance;
        private int _shadowCascades;
        private float _cascade2Split;
        private int _mainShadowRes;
        private int _addShadowRes;
        private bool _mainShadows;
        private bool _addShadows;
        private bool _softShadows;
        private LightRenderingMode _addLightsMode;
        private int _maxAddLights;
        private ColorGradingMode _gradingMode;
        private float _qualityShadowDistance;

        public bool Active { get; private set; }

        public UniversalRenderPipelineAsset Asset
        {
            get
            {
                if (_asset == null)
                {
                    RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
                    if (rp == null) rp = GraphicsSettings.renderPipelineAsset;
                    if (rp == null) rp = QualitySettings.renderPipeline;
                    _asset = rp != null ? rp.TryCast<UniversalRenderPipelineAsset>() : null;
                }
                return _asset;
            }
        }

        public void Capture()
        {
            if (_captured) return;
            var a = Asset;
            if (a == null)
            {
                MelonLogger.Warning("[URP] No UniversalRenderPipelineAsset found yet; will retry.");
                return;
            }
            _renderScale = a.renderScale;
            _msaa = a.msaaSampleCount;
            _hdr = a.supportsHDR;
            _shadowDistance = a.shadowDistance;
            _shadowCascades = a.shadowCascadeCount;
            _cascade2Split = a.cascade2Split;
            _mainShadowRes = a.mainLightShadowmapResolution;
            _addShadowRes = a.additionalLightsShadowmapResolution;
            _mainShadows = a.supportsMainLightShadows;
            _addShadows = a.supportsAdditionalLightShadows;
            _softShadows = a.supportsSoftShadows;
            _addLightsMode = a.additionalLightsRenderingMode;
            _maxAddLights = a.maxAdditionalLightsCount;
            _gradingMode = a.colorGradingMode;
            _qualityShadowDistance = QualitySettings.shadowDistance;
            _captured = true;
            MelonLogger.Msg($"[URP] Vanilla captured: scale={_renderScale:0.00} msaa={_msaa} hdr={_hdr} shadowDist={_shadowDistance:0.0} cascades={_shadowCascades} mainRes={_mainShadowRes} addMode={_addLightsMode} maxAdd={_maxAddLights}");
        }

        public void Apply(GraphicsConfig c)
        {
            Capture();
            if (!_captured) return;
            var a = Asset;
            if (a == null) return;

            a.renderScale = c.RenderScale;
            a.msaaSampleCount = c.Msaa;
            a.supportsHDR = c.Hdr;
            a.colorGradingMode = c.Hdr ? ColorGradingMode.HighDynamicRange : ColorGradingMode.LowDynamicRange;

            a.additionalLightsRenderingMode = LightRenderingMode.PerPixel;
            a.maxAdditionalLightsCount = c.MaxAdditionalLights;

            a.supportsMainLightShadows = true;
            a.supportsAdditionalLightShadows = c.DynamicShadowsAndContrast;
            a.supportsSoftShadows = false; // crisp hard shadows avoid the Quest URP soft-shadow camera bug
            a.shadowDistance = c.ShadowDistance;
            a.shadowCascadeCount = c.ShadowCascades;
            if (c.ShadowCascades == 2) a.cascade2Split = 0.3f;
            a.mainLightShadowmapResolution = c.ShadowResolution;
            a.additionalLightsShadowmapResolution = c.ShadowResolution;
            QualitySettings.shadowDistance = c.ShadowDistance;

            Active = true;
        }

        /// <summary>Cheap guard (called ~1x/sec): if the game rewrote render scale or MSAA, push ours back.</summary>
        public void Reassert(GraphicsConfig c)
        {
            if (!Active) return;
            var a = Asset;
            if (a == null) return;
            if (Mathf.Abs(a.renderScale - c.RenderScale) > 0.001f) a.renderScale = c.RenderScale;
            if (a.msaaSampleCount != c.Msaa) a.msaaSampleCount = c.Msaa;
        }

        public void Restore()
        {
            if (!_captured || !Active) { Active = false; return; }
            var a = Asset;
            if (a != null)
            {
                a.renderScale = _renderScale;
                a.msaaSampleCount = _msaa;
                a.supportsHDR = _hdr;
                a.colorGradingMode = _gradingMode;
                a.additionalLightsRenderingMode = _addLightsMode;
                a.maxAdditionalLightsCount = _maxAddLights;
                a.supportsMainLightShadows = _mainShadows;
                a.supportsAdditionalLightShadows = _addShadows;
                a.supportsSoftShadows = _softShadows;
                a.shadowDistance = _shadowDistance;
                a.shadowCascadeCount = _shadowCascades;
                a.cascade2Split = _cascade2Split;
                a.mainLightShadowmapResolution = _mainShadowRes;
                a.additionalLightsShadowmapResolution = _addShadowRes;
            }
            QualitySettings.shadowDistance = _qualityShadowDistance;
            Active = false;
        }
    }
}
