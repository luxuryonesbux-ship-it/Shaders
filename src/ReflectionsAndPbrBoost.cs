using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCVRGraphics
{
    /// <summary>
    /// Reflection probe upgrades, an optional throttled player-centred realtime probe, and a one-shot PBR pass that
    /// deepens normal maps and adds specular smoothness to opaque materials (queue &lt; 3000, no particles/UI).
    /// </summary>
    public sealed class ReflectionsAndPbrBoost
    {
        private sealed class ProbeEntry
        {
            public ReflectionProbe Probe;
            public int Resolution;
            public bool BoxProjection;
            public float Intensity;
        }

        private sealed class MaterialEntry
        {
            public Material Material;
            public bool HasBump;
            public float Bump;
            public int SmoothId;
            public float Smooth;
        }

        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");

        private readonly List<ProbeEntry> _probes = new();
        private readonly Dictionary<int, MaterialEntry> _materials = new();
        private bool _scanned;

        private GameObject _playerProbeGo;
        private ReflectionProbe _playerProbe;
        private Vector3 _lastProbePos = new Vector3(99999f, 99999f, 99999f);
        private float _lastProbeRender = -999f;

        public bool Active { get; private set; }
        public int MaterialCount => _materials.Count;

        /// <summary>Single scan at level load. Opaque renderers only.</summary>
        public void CaptureLevel()
        {
            _probes.Clear();
            _materials.Clear();

            var probes = Object.FindObjectsOfType<ReflectionProbe>(true);
            for (int i = 0; i < probes.Length; i++)
            {
                var p = probes[i];
                if (p == null || p == _playerProbe) continue;
                _probes.Add(new ProbeEntry { Probe = p, Resolution = p.resolution, BoxProjection = p.boxProjection, Intensity = p.intensity });
            }

            var renderers = Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (r.TryCast<ParticleSystemRenderer>() != null) continue;
                if (r.TryCast<LineRenderer>() != null) continue;
                if (r.TryCast<TrailRenderer>() != null) continue;
                if (r.gameObject.layer == 5) continue; // UI layer

                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    int id = mat.GetInstanceID();
                    if (_materials.ContainsKey(id)) continue;
                    if (mat.renderQueue >= 3000) continue;

                    var e = new MaterialEntry { Material = mat };
                    if (mat.HasProperty(BumpScaleId) && mat.HasProperty(BumpMapId) && mat.GetTexture(BumpMapId) != null)
                    {
                        e.HasBump = true;
                        e.Bump = mat.GetFloat(BumpScaleId);
                    }
                    if (mat.HasProperty(SmoothnessId)) { e.SmoothId = SmoothnessId; e.Smooth = mat.GetFloat(SmoothnessId); }
                    else if (mat.HasProperty(GlossinessId)) { e.SmoothId = GlossinessId; e.Smooth = mat.GetFloat(GlossinessId); }

                    if (e.HasBump || e.SmoothId != 0) _materials[id] = e;
                }
            }
            _scanned = true;
            MelonLogger.Msg($"[PBR] Cached {_probes.Count} reflection probes and {_materials.Count} boostable materials.");
        }

        public void Apply(GraphicsConfig c)
        {
            if (!c.ReflectionsAndPbr) { Restore(); return; }
            if (!_scanned) CaptureLevel();

            int res = c.ProbeResolution;
            for (int i = 0; i < _probes.Count; i++)
            {
                var e = _probes[i];
                if (e.Probe == null) continue;
                // resolution only matters for realtime probes (baked cubemaps are fixed), but it's harmless on baked ones
                if (e.Probe.mode == ReflectionProbeMode.Realtime) e.Probe.resolution = Mathf.Max(e.Resolution, res);
                e.Probe.boxProjection = true;
                e.Probe.intensity = e.Intensity * 1.08f;
            }

            foreach (var e in _materials.Values)
            {
                if (e.Material == null) continue;
                if (e.HasBump) e.Material.SetFloat(BumpScaleId, e.Bump * c.NormalBoost);
                if (e.SmoothId != 0 && e.Smooth > 0.05f) // leave fully matte surfaces (cloth, raw concrete) matte
                    e.Material.SetFloat(e.SmoothId, Mathf.Min(e.Smooth + c.SmoothnessBoost, 0.92f));
            }

            if (c.PlayerReflectionProbe) EnsurePlayerProbe(c);
            else DestroyPlayerProbe();

            Active = true;
        }

        private void EnsurePlayerProbe(GraphicsConfig c)
        {
            if (_playerProbe == null)
            {
                _playerProbeGo = new GameObject("PCVRGraphics_PlayerProbe");
                Object.DontDestroyOnLoad(_playerProbeGo);
                _playerProbeGo.hideFlags = HideFlags.DontSave;
                _playerProbe = _playerProbeGo.AddComponent<ReflectionProbe>();
                _playerProbe.mode = ReflectionProbeMode.Realtime;
                _playerProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                _playerProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces; // spread cost over frames
                _playerProbe.boxProjection = false;
                _playerProbe.importance = 100;
                _playerProbe.size = new Vector3(18f, 10f, 18f);
                _playerProbe.farClipPlane = 40f;
                _playerProbe.hdr = false;
                _lastProbeRender = -999f;
                _lastProbePos = new Vector3(99999f, 99999f, 99999f);
            }
            _playerProbe.resolution = c.ProbeResolution;
            _playerProbeGo.SetActive(true);
        }

        /// <summary>Throttled: re-renders only after 3 m of movement (and at most every 2 s) or every 12 s.</summary>
        public void TickPlayerProbe(Vector3 head)
        {
            if (!Active || _playerProbe == null) return;
            float now = Time.unscaledTime;
            float moved = (head - _lastProbePos).sqrMagnitude;
            bool movedFar = moved > 9f && now - _lastProbeRender > 2f;
            bool stale = now - _lastProbeRender > 12f;
            if (!movedFar && !stale) return;

            _playerProbeGo.transform.position = head;
            _playerProbe.RenderProbe();
            _lastProbePos = head;
            _lastProbeRender = now;
        }

        public void ForceProbeRefresh() => _lastProbeRender = -999f;

        private void DestroyPlayerProbe()
        {
            if (_playerProbeGo != null) Object.Destroy(_playerProbeGo);
            _playerProbeGo = null;
            _playerProbe = null;
        }

        public void Restore()
        {
            for (int i = 0; i < _probes.Count; i++)
            {
                var e = _probes[i];
                if (e.Probe == null) continue;
                e.Probe.resolution = e.Resolution;
                e.Probe.boxProjection = e.BoxProjection;
                e.Probe.intensity = e.Intensity;
            }
            foreach (var e in _materials.Values)
            {
                if (e.Material == null) continue;
                if (e.HasBump) e.Material.SetFloat(BumpScaleId, e.Bump);
                if (e.SmoothId != 0) e.Material.SetFloat(e.SmoothId, e.Smooth);
            }
            DestroyPlayerProbe();
            Active = false;
        }

        /// <summary>Shared material assets can outlive a level, so always restore before dropping references.</summary>
        public void ClearLevel()
        {
            Restore();
            _probes.Clear();
            _materials.Clear();
            _scanned = false;
        }
    }
}
