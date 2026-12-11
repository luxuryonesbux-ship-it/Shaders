using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCVRGraphics
{
    /// <summary>
    /// Light-vs-shadow contrast: darker flat ambient, crisp hard shadows on realtime key lights, slight key light
    /// boost, and a throttled distance culler that drops shadows on far point/spot lights.
    /// All values are written as (vanilla * factor) from a per-level snapshot, so re-applying never stacks.
    /// </summary>
    public sealed class DynamicLightingAndFog
    {
        private sealed class LightEntry
        {
            public Light Light;
            public Transform Transform;
            public LightType Type;
            public LightShadows Shadows;
            public float ShadowStrength;
            public LightShadowResolution ShadowResolution;
            public float Intensity;
            public bool Upgraded;
            public bool ShadowCulled;
        }

        private readonly List<LightEntry> _lights = new();
        private bool _ambientCaptured;
        private float _ambientIntensity;
        private Color _ambientLight;
        private Color _ambientSky;
        private Color _ambientEquator;
        private Color _ambientGround;

        public bool Active { get; private set; }
        public IReadOnlyList<Light> SpotLights => _spotLights;
        private readonly List<Light> _spotLights = new();

        /// <summary>Scan once per level (never in Update).</summary>
        public void CaptureLevel()
        {
            _lights.Clear();
            _spotLights.Clear();

            _ambientIntensity = RenderSettings.ambientIntensity;
            _ambientLight = RenderSettings.ambientLight;
            _ambientSky = RenderSettings.ambientSkyColor;
            _ambientEquator = RenderSettings.ambientEquatorColor;
            _ambientGround = RenderSettings.ambientGroundColor;
            _ambientCaptured = true;

            var found = Object.FindObjectsOfType<Light>(true);
            for (int i = 0; i < found.Length; i++)
            {
                Light l = found[i];
                if (l == null) continue;
                var e = new LightEntry
                {
                    Light = l,
                    Transform = l.transform,
                    Type = l.type,
                    Shadows = l.shadows,
                    ShadowStrength = l.shadowStrength,
                    ShadowResolution = l.shadowResolution,
                    Intensity = l.intensity
                };
                _lights.Add(e);
                if (e.Type == LightType.Spot) _spotLights.Add(l);
            }
            MelonLogger.Msg($"[Lighting] Cached {_lights.Count} lights ({_spotLights.Count} spot).");
        }

        private static bool IsFullyBaked(Light l)
        {
            LightBakingOutput bo = l.bakingOutput;
            return bo.isBaked && bo.lightmapBakeType == LightmapBakeType.Baked;
        }

        public void Apply(GraphicsConfig c)
        {
            if (!c.DynamicShadowsAndContrast) { Restore(); return; }
            if (!_ambientCaptured) CaptureLevel();

            float m = c.AmbientMultiplier;
            RenderSettings.ambientIntensity = _ambientIntensity * m;
            RenderSettings.ambientLight = Scale(_ambientLight, m);
            RenderSettings.ambientSkyColor = Scale(_ambientSky, m);
            RenderSettings.ambientEquatorColor = Scale(_ambientEquator, m);
            RenderSettings.ambientGroundColor = Scale(_ambientGround, m);

            LightShadowResolution res = c.ShadowResolution >= 2048 ? LightShadowResolution.VeryHigh : LightShadowResolution.High;

            for (int i = 0; i < _lights.Count; i++)
            {
                var e = _lights[i];
                if (e.Light == null) continue;
                if (IsFullyBaked(e.Light)) continue; // baked lights do nothing at runtime; boosting would be a no-op

                bool key = e.Type == LightType.Directional || e.Type == LightType.Spot || e.Type == LightType.Point;
                if (!key) continue;

                e.Light.intensity = e.Intensity * c.KeyLightBoost;

                // Only lights SLZ authored as shadow casters get upgraded; adding new casters would blow the Quest budget.
                if (e.Shadows != LightShadows.None)
                {
                    e.Light.shadows = LightShadows.Hard;
                    e.Light.shadowStrength = Mathf.Clamp(Mathf.Max(e.ShadowStrength, 0.85f), 0.85f, 1.0f);
                    e.Light.shadowResolution = res;
                    e.Upgraded = true;
                    e.ShadowCulled = false;
                }
            }
            Active = true;
        }

        /// <summary>Called every 0.35 s. Distance check uses cached transforms only.</summary>
        public void CullShadows(Vector3 viewer, GraphicsConfig c)
        {
            if (!Active) return;
            float max2 = c.ShadowCullDistance * c.ShadowCullDistance;
            for (int i = 0; i < _lights.Count; i++)
            {
                var e = _lights[i];
                if (!e.Upgraded || e.Type == LightType.Directional) continue;
                if (e.Light == null || e.Transform == null) continue;

                bool far = (e.Transform.position - viewer).sqrMagnitude > max2;
                if (far && !e.ShadowCulled)
                {
                    e.Light.shadows = LightShadows.None;
                    e.ShadowCulled = true;
                }
                else if (!far && e.ShadowCulled)
                {
                    e.Light.shadows = LightShadows.Hard;
                    e.ShadowCulled = false;
                }
            }
        }

        public void Restore()
        {
            if (_ambientCaptured && Active)
            {
                RenderSettings.ambientIntensity = _ambientIntensity;
                RenderSettings.ambientLight = _ambientLight;
                RenderSettings.ambientSkyColor = _ambientSky;
                RenderSettings.ambientEquatorColor = _ambientEquator;
                RenderSettings.ambientGroundColor = _ambientGround;
            }
            for (int i = 0; i < _lights.Count; i++)
            {
                var e = _lights[i];
                if (e.Light == null) continue;
                e.Light.intensity = e.Intensity;
                e.Light.shadows = e.Shadows;
                e.Light.shadowStrength = e.ShadowStrength;
                e.Light.shadowResolution = e.ShadowResolution;
                e.Upgraded = false;
                e.ShadowCulled = false;
            }
            Active = false;
        }

        /// <summary>Level is unloading: restore anything still alive, then drop references.</summary>
        public void ClearLevel()
        {
            Restore();
            _lights.Clear();
            _spotLights.Clear();
            _ambientCaptured = false;
        }

        public Color VanillaAmbientTint()
        {
            Color baseCol = RenderSettings.ambientMode == AmbientMode.Flat ? _ambientLight : _ambientSky;
            if (!_ambientCaptured) baseCol = RenderSettings.ambientSkyColor;
            return baseCol;
        }

        private static Color Scale(Color col, float m) => new Color(col.r * m, col.g * m, col.b * m, col.a);
    }
}
