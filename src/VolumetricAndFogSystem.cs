using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCVRGraphics
{
    /// <summary>
    /// Exponential-squared atmospheric haze tinted from each level's ambient palette, plus ultra-cheap fake
    /// volumetric light cones: 4 crossed additive "fins" per spot light whose vertex alpha fades toward the edges
    /// and the far end (no raymarching, no custom shader). Optional sparse dust motes inside the brightest shafts.
    /// </summary>
    public sealed class VolumetricAndFogSystem
    {
        private bool _fogCaptured;
        private bool _fog;
        private FogMode _fogMode;
        private float _fogDensity;
        private Color _fogColor;
        private float _fogStart;
        private float _fogEnd;

        private sealed class Cone
        {
            public GameObject Go;
            public Light Light;
            public Transform LightTransform;
            public MeshRenderer Renderer;
            public ParticleSystem Dust;
        }

        private readonly List<Cone> _cones = new();
        private Mesh _coneMesh;
        private Material _coneMaterial;
        private Material _dustMaterial;
        private bool _shaderSearched;
        private Shader _additiveShader;
        private bool _additiveIsUrpParticles;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");

        public bool Active { get; private set; }

        public void CaptureLevel()
        {
            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogDensity = RenderSettings.fogDensity;
            _fogColor = RenderSettings.fogColor;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
            _fogCaptured = true;
        }

        public void Apply(GraphicsConfig c, Color ambientTint, IReadOnlyList<Light> spotLights)
        {
            if (!c.FogAndLightCones) { Restore(); return; }
            if (!_fogCaptured) CaptureLevel();

            // Haze: desaturated, darkened version of the level's ambient color so it never looks like a white wash.
            float lum = ambientTint.r * 0.299f + ambientTint.g * 0.587f + ambientTint.b * 0.114f;
            Color grey = new Color(lum, lum, lum, 1f);
            Color tint = Color.Lerp(grey, ambientTint, 0.45f) * 0.55f;
            tint.a = 1f;
            if (_fog && _fogMode != FogMode.Linear) tint = Color.Lerp(tint, _fogColor, 0.5f); // respect authored fog

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = Mathf.Max(c.FogDensity, _fog ? _fogDensity : 0f);
            RenderSettings.fogColor = tint;

            BuildCones(c, spotLights);
            Active = true;
        }

        // ---------------- Light cones ----------------

        private void FindShader()
        {
            if (_shaderSearched) return;
            _shaderSearched = true;
            string[] candidates =
            {
                "Universal Render Pipeline/Particles/Unlit",
                "Legacy Shaders/Particles/Additive",
                "Mobile/Particles/Additive",
                "Particles/Standard Unlit",
                "Sprites/Default"
            };
            foreach (var n in candidates)
            {
                var s = Shader.Find(n);
                if (s == null) continue;
                _additiveShader = s;
                _additiveIsUrpParticles = n.StartsWith("Universal");
                MelonLogger.Msg($"[Cones] Using shader '{n}'.");
                return;
            }
            MelonLogger.Warning("[Cones] No additive-capable shader in this build; light cones disabled (fog still applies).");
        }

        private Material MakeAdditiveMaterial(string name)
        {
            var m = new Material(_additiveShader) { name = name, hideFlags = HideFlags.DontSave };
            if (_additiveIsUrpParticles)
            {
                m.SetFloat("_Surface", 1f);   // transparent
                m.SetFloat("_Blend", 2f);     // additive
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            m.renderQueue = 3100;
            return m;
        }

        private static void SetTint(Material m, Color c)
        {
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, c);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
            if (m.HasProperty(TintColorId)) m.SetColor(TintColorId, c);
        }

        /// <summary>Unit cone along +Z (length 1, radius 1 at the base): 4 crossed fins, 3 columns x 4 rows each.
        /// Vertex alpha = edge falloff * length falloff, which reads as a soft volumetric shaft from any angle.</summary>
        private Mesh BuildConeMesh()
        {
            const int fins = 4;
            const int rows = 4;
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            for (int f = 0; f < fins; f++)
            {
                float ang = Mathf.PI * f / fins;
                Vector3 side = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                int start = verts.Count;
                for (int r = 0; r < rows; r++)
                {
                    float t = r / (float)(rows - 1);
                    float lengthFade = Mathf.Pow(1f - t, 1.6f) * Mathf.Clamp01(t * 6f + 0.15f);
                    for (int k = -1; k <= 1; k++)
                    {
                        verts.Add(new Vector3(0f, 0f, t) + side * (k * t));
                        float a = (k == 0 ? 1f : 0f) * lengthFade;
                        cols.Add(new Color(1f, 1f, 1f, a));
                    }
                }
                for (int r = 0; r < rows - 1; r++)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        int i0 = start + r * 3 + k;
                        int i1 = i0 + 1;
                        int i2 = i0 + 3;
                        int i3 = i2 + 1;
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
                }
            }
            var mesh = new Mesh { name = "PCVRGraphics_LightCone", hideFlags = HideFlags.DontSave };
            mesh.vertices = verts.ToArray();
            mesh.colors = cols.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildCones(GraphicsConfig c, IReadOnlyList<Light> spots)
        {
            DestroyCones();
            if (c.MaxLightCones <= 0 || spots == null || spots.Count == 0) return;
            FindShader();
            if (_additiveShader == null) return;

            if (_coneMesh == null) _coneMesh = BuildConeMesh();
            if (_coneMaterial == null) _coneMaterial = MakeAdditiveMaterial("PCVRGraphics_ConeMat");

            // Pick the strongest enabled realtime spot lights (one-time sort at level load).
            var sorted = new List<Light>();
            for (int i = 0; i < spots.Count; i++)
            {
                var l = spots[i];
                if (l == null || !l.enabled || !l.gameObject.activeInHierarchy) continue;
                if (l.intensity <= 0.05f || l.range < 1.5f) continue;
                sorted.Add(l);
            }
            sorted.Sort((a, b) => (b.intensity * b.range).CompareTo(a.intensity * a.range));

            int count = Mathf.Min(c.MaxLightCones, sorted.Count);
            for (int i = 0; i < count; i++)
            {
                Light l = sorted[i];
                float length = Mathf.Clamp(l.range * 0.8f, 1.5f, 7f);
                float radius = Mathf.Tan(Mathf.Deg2Rad * Mathf.Clamp(l.spotAngle, 5f, 120f) * 0.5f) * length * 0.85f;

                var go = new GameObject("PCVRGraphics_LightCone");
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(l.transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                Vector3 ls = l.transform.lossyScale; // compensate scaled light rigs so the cone keeps world size
                go.transform.localScale = new Vector3(radius / SafeScale(ls.x), radius / SafeScale(ls.y), length / SafeScale(ls.z));

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = _coneMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                // Per-cone tint via its own instance (tiny: <= 24 materials), keeps batching simple and restore trivial.
                var mat = new Material(_coneMaterial) { hideFlags = HideFlags.DontSave };
                Color lc = l.color;
                float strength = Mathf.Clamp(l.intensity * 0.035f, 0.035f, 0.11f);
                SetTint(mat, new Color(lc.r, lc.g, lc.b, strength));
                mr.sharedMaterial = mat;

                var cone = new Cone { Go = go, Light = l, LightTransform = l.transform, Renderer = mr };
                if (c.DustMotes && i < 3) cone.Dust = CreateDust(go.transform, length, radius, lc);
                _cones.Add(cone);
            }
            MelonLogger.Msg($"[Cones] Spawned {_cones.Count} light cones.");
        }

        private static float SafeScale(float v) => Mathf.Abs(v) < 0.0001f ? 1f : Mathf.Abs(v);

        private ParticleSystem CreateDust(Transform parent, float length, float radius, Color tint)
        {
            try
            {
                if (_dustMaterial == null) _dustMaterial = MakeAdditiveMaterial("PCVRGraphics_DustMat");

                var go = new GameObject("PCVRGraphics_Dust");
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(parent.parent, false); // the light, not the scaled cone
                go.transform.localPosition = new Vector3(0f, 0f, length * 0.45f);
                go.transform.localRotation = Quaternion.identity;

                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.maxParticles = 24;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.005f, 0.03f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(tint.r, tint.g, tint.b, 0.35f));
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.002f);

                var emission = ps.emission;
                emission.rateOverTime = new ParticleSystem.MinMaxCurve(3f);

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(radius * 0.9f, radius * 0.9f, length * 0.8f);

                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = new ParticleSystem.MinMaxCurve(0.03f);
                noise.frequency = 0.25f;

                var pr = go.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = _dustMaterial;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                pr.renderMode = ParticleSystemRenderMode.Billboard;

                ps.Play(true);
                return ps;
            }
            catch (System.Exception ex)
            {
                MelonLogger.Warning($"[Cones] Dust motes unavailable: {ex.Message}");
                return null;
            }
        }

        /// <summary>Throttled (0.35 s): hide cones whose light is off or that are far from the viewer.</summary>
        public void TickVisibility(Vector3 viewer)
        {
            if (!Active) return;
            for (int i = 0; i < _cones.Count; i++)
            {
                var c = _cones[i];
                if (c.Go == null || c.Light == null || c.LightTransform == null) continue;
                bool visible = c.Light.enabled && c.Light.gameObject.activeInHierarchy
                               && (c.LightTransform.position - viewer).sqrMagnitude < 35f * 35f;
                if (c.Renderer.enabled != visible) c.Renderer.enabled = visible;
                if (c.Dust != null)
                {
                    var em = c.Dust.emission;
                    if (em.enabled != visible) em.enabled = visible;
                }
            }
        }

        private void DestroyCones()
        {
            for (int i = 0; i < _cones.Count; i++)
            {
                var c = _cones[i];
                if (c.Dust != null) Object.Destroy(c.Dust.gameObject);
                if (c.Renderer != null && c.Renderer.sharedMaterial != null) Object.Destroy(c.Renderer.sharedMaterial);
                if (c.Go != null) Object.Destroy(c.Go);
            }
            _cones.Clear();
        }

        public void Restore()
        {
            if (_fogCaptured && Active)
            {
                RenderSettings.fog = _fog;
                RenderSettings.fogMode = _fogMode;
                RenderSettings.fogDensity = _fogDensity;
                RenderSettings.fogColor = _fogColor;
                RenderSettings.fogStartDistance = _fogStart;
                RenderSettings.fogEndDistance = _fogEnd;
            }
            DestroyCones();
            Active = false;
        }

        public void ClearLevel()
        {
            Restore();
            _fogCaptured = false;
        }
    }
}
