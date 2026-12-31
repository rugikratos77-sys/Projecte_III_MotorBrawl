using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233: Zero-leak 3D Car Progression Visuals (Unlockable Exhaust Trails + Car Underglow Halos).
    /// Shares statically cached meshes & CartoonParticleMaterials with MaterialPropertyBlock tinting
    /// so equipping or animating any trail/underglow across 4 cars allocates ZERO extra Material objects!
    /// </summary>
    public sealed class CarProgressionVisuals : MonoBehaviour
    {
        public TrailId CurrentTrail { get; private set; } = TrailId.None;
        public UnderglowId CurrentUnderglow { get; private set; } = UnderglowId.None;
        public bool IsLobbyShowcase { get; private set; }

        private static Mesh _sharedGlowQuadMesh;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Transform _mountParent;
        private Rigidbody _rb;
        private ParticleSystem _trailPs;
        private ParticleSystemRenderer _trailRenderer;
        private GameObject _glowOuterObj;
        private MeshRenderer _glowOuterRenderer;
        private GameObject _glowInnerObj;
        private MeshRenderer _glowInnerRenderer;
        private MaterialPropertyBlock _outerMpb;
        private MaterialPropertyBlock _innerMpb;
        private float _animClock;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            Transform chasis = transform.Find("vehicleChasis");
            _mountParent = chasis != null ? chasis : transform;
            _outerMpb = new MaterialPropertyBlock();
            _innerMpb = new MaterialPropertyBlock();
        }

        public void ApplyLoadout(TrailId trail, UnderglowId underglow, bool isLobbyShowcase = false)
        {
            if (_mountParent == null)
            {
                Transform chasis = transform.Find("vehicleChasis");
                _mountParent = chasis != null ? chasis : transform;
            }
            if (_outerMpb == null) _outerMpb = new MaterialPropertyBlock();
            if (_innerMpb == null) _innerMpb = new MaterialPropertyBlock();

            CurrentTrail = trail;
            CurrentUnderglow = underglow;
            IsLobbyShowcase = isLobbyShowcase;

            ConfigureTrailVisual(trail, isLobbyShowcase);
            ConfigureUnderglowVisual(underglow);
        }

        private void ConfigureTrailVisual(TrailId trail, bool isLobbyShowcase)
        {
            if (trail == TrailId.None)
            {
                if (_trailPs != null)
                {
                    _trailPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    _trailPs.gameObject.SetActive(false);
                }
                return;
            }

            if (_trailPs == null)
            {
                GameObject psObj = new GameObject("MB_ProgressionTrail");
                psObj.transform.SetParent(_mountParent, false);
                psObj.transform.localPosition = new Vector3(0f, 0.46f, -1.95f);
                psObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                _trailPs = psObj.AddComponent<ParticleSystem>();
                _trailRenderer = psObj.GetComponent<ParticleSystemRenderer>();
                _trailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _trailRenderer.receiveShadows = false;

                var main = _trailPs.main;
                main.playOnAwake = false;
                main.loop = true;
                main.maxParticles = 96;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.68f);

                var shape = _trailPs.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(1.15f, 0.22f, 0.12f);

                var sizeOverLife = _trailPs.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.08f));

                var colorOverLife = _trailPs.colorOverLifetime;
                colorOverLife.enabled = true;
                Gradient fadeGrad = new Gradient();
                fadeGrad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.55f), new GradientAlphaKey(0f, 1f) });
                colorOverLife.color = new ParticleSystem.MinMaxGradient(fadeGrad);
            }

            TrailDefinition def = PlayerProgressionStore.GetTrailDef(trail);
            bool sparkStyle = trail == TrailId.TurboSparks
                || trail == TrailId.CyberLightning
                || trail == TrailId.StarlightConfetti;

            if (_trailRenderer != null)
            {
                _trailRenderer.sharedMaterial = sparkStyle
                    ? CartoonParticleMaterials.GetSparkBurstMaterial("ProgTrailSpark", Color.white, additive: true)
                    : CartoonParticleMaterials.GetSoftOrbMaterial("ProgTrailOrb", Color.white, additive: true);
            }

            var mainMod = _trailPs.main;
            mainMod.simulationSpace = isLobbyShowcase
                ? ParticleSystemSimulationSpace.Local
                : ParticleSystemSimulationSpace.World;
            mainMod.startColor = new ParticleSystem.MinMaxGradient(def.PrimaryColor, def.SecondaryColor);
            mainMod.startSize = sparkStyle
                ? new ParticleSystem.MinMaxCurve(0.34f, 0.72f)
                : new ParticleSystem.MinMaxCurve(0.42f, 0.82f);

            var emission = _trailPs.emission;
            emission.enabled = true;
            emission.rateOverTime = isLobbyShowcase ? 16f : 12f;

            _trailPs.gameObject.SetActive(true);
            if (!_trailPs.isPlaying)
                _trailPs.Play();
        }

        private void ConfigureUnderglowVisual(UnderglowId underglow)
        {
            if (underglow == UnderglowId.None)
            {
                if (_glowOuterObj != null) _glowOuterObj.SetActive(false);
                if (_glowInnerObj != null) _glowInnerObj.SetActive(false);
                return;
            }

            EnsureUnderglowQuads();
            _glowOuterObj.SetActive(true);
            _glowInnerObj.SetActive(true);
            ApplyUnderglowColorNow(0f);
        }

        private void EnsureUnderglowQuads()
        {
            Mesh quad = GetSharedHorizontalQuadMesh();
            Material sharedMat = CartoonParticleMaterials.GetSoftOrbMaterial("ProgUnderglowHalo", Color.white, additive: true);

            if (_glowOuterObj == null)
            {
                _glowOuterObj = CreateGlowQuad("MB_UnderglowOuter", new Vector3(0f, 0.10f, -0.05f), new Vector3(3.6f, 1f, 5.1f), quad, sharedMat, out _glowOuterRenderer);
            }
            if (_glowInnerObj == null)
            {
                _glowInnerObj = CreateGlowQuad("MB_UnderglowInner", new Vector3(0f, 0.13f, -0.05f), new Vector3(2.2f, 1f, 3.2f), quad, sharedMat, out _glowInnerRenderer);
            }
        }

        private GameObject CreateGlowQuad(string objName, Vector3 localPos, Vector3 localScale, Mesh mesh, Material sharedMat, out MeshRenderer mr)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        private void Update()
        {
            _animClock += Time.unscaledDeltaTime;

            if (CurrentUnderglow != UnderglowId.None && _glowOuterRenderer != null && _glowOuterObj.activeSelf)
            {
                ApplyUnderglowColorNow(_animClock);
            }

            if (CurrentTrail != TrailId.None && _trailPs != null && _trailPs.gameObject.activeSelf)
            {
                var emission = _trailPs.emission;
                if (IsLobbyShowcase)
                {
                    emission.rateOverTime = 16f;
                }
                else
                {
                    float speed = _rb != null ? _rb.velocity.magnitude : 12f;
                    emission.rateOverTime = Mathf.Lerp(8f, 44f, Mathf.Clamp01(speed / 28f));
                }

                if (CurrentTrail == TrailId.RainbowNitro)
                {
                    float h1 = Mathf.Repeat(_animClock * 0.65f, 1f);
                    float h2 = Mathf.Repeat(h1 + 0.16f, 1f);
                    var main = _trailPs.main;
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        Color.HSVToRGB(h1, 0.92f, 1f),
                        Color.HSVToRGB(h2, 0.92f, 1f));
                }
            }
        }

        private void ApplyUnderglowColorNow(float t)
        {
            UnderglowDefinition def = PlayerProgressionStore.GetUnderglowDef(CurrentUnderglow);
            Color baseCol = def.IsRainbow
                ? Color.HSVToRGB(Mathf.Repeat(t * 0.35f, 1f), 0.90f, 1f)
                : def.GlowColor;

            float pulse = 0.78f + 0.22f * Mathf.Sin(t * 4.2f);
            Color outerCol = new Color(baseCol.r, baseCol.g, baseCol.b, 0.62f * pulse);
            Color innerCol = new Color(
                Mathf.Lerp(baseCol.r, 1f, 0.35f),
                Mathf.Lerp(baseCol.g, 1f, 0.35f),
                Mathf.Lerp(baseCol.b, 1f, 0.35f),
                0.85f * pulse);

            if (_glowOuterRenderer != null)
            {
                _outerMpb.SetColor(BaseColorId, outerCol);
                _outerMpb.SetColor(ColorId, outerCol);
                _glowOuterRenderer.SetPropertyBlock(_outerMpb);
            }
            if (_glowInnerRenderer != null)
            {
                _innerMpb.SetColor(BaseColorId, innerCol);
                _innerMpb.SetColor(ColorId, innerCol);
                _glowInnerRenderer.SetPropertyBlock(_innerMpb);
            }
        }

        private static Mesh GetSharedHorizontalQuadMesh()
        {
            if (_sharedGlowQuadMesh != null) return _sharedGlowQuadMesh;

            _sharedGlowQuadMesh = new Mesh { name = "MB_ProgressionUnderglowQuad" };
            _sharedGlowQuadMesh.hideFlags = HideFlags.HideAndDontSave;
            _sharedGlowQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f)
            };
            _sharedGlowQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            _sharedGlowQuadMesh.normals = new[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            _sharedGlowQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _sharedGlowQuadMesh.RecalculateBounds();
            return _sharedGlowQuadMesh;
        }
    }
}
