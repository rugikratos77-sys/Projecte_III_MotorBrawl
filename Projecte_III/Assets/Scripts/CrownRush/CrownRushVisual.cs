using TMPro;
using UnityEngine;

namespace MotorBrawl.CrownRush
{
    /// <summary>
    /// Radiant 3D Golden Crown visual for Crown Rush mode.
    /// - When loose on the road: floats with a tall golden beacon pillar, pulsing ground pickup ring,
    ///   and billboard "CROWN!" callout so every racer can spot and contest it immediately.
    /// - When carried: spins cleanly above the holder's car roof (above cosmetic hats) with a
    ///   golden ground aura (switching briefly to cyan during steal-protection cooldown).
    /// </summary>
    public class CrownRushVisual : MonoBehaviour
    {
        private Transform _crownRig;
        private Transform _beaconPillar;
        private Transform _groundRing;
        private Material _ringMat;
        private Material _beaconMat;
        private readonly System.Collections.Generic.List<Material> _ownedMaterials = new System.Collections.Generic.List<Material>();
        private static Material _sharedCrownBurstMat;
        private TextMeshPro _worldLabel;

        private bool _isAttached;
        private float _spinAngle;
        private float _stealFlashTimer;
        private Vector3 _looseBasePos;

        private static readonly Color GoldPrimary = new Color(1.00f, 0.82f, 0.14f, 1f);
        private static readonly Color GoldRim = new Color(0.96f, 0.64f, 0.08f, 1f);
        private static readonly Color RubyGem = new Color(0.95f, 0.14f, 0.24f, 1f);
        private static readonly Color SapphireGem = new Color(0.16f, 0.68f, 1.00f, 1f);
        private static readonly Color ShieldCyan = new Color(0.20f, 0.90f, 1.00f, 0.52f);
        private static readonly Color SprintGold = new Color(1.00f, 0.52f, 0.12f, 0.55f);

        public bool IsAttached => _isAttached;
        public Vector3 WorldPickupPosition => _isAttached ? transform.position : _looseBasePos;

        public static CrownRushVisual Create()
        {
            GameObject root = new GameObject("CrownRushGoldenCrown");
            CrownRushVisual visual = root.AddComponent<CrownRushVisual>();
            visual.BuildGeometry();
            return visual;
        }

        private void BuildGeometry()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? litShader;

            _crownRig = new GameObject("CrownRig").transform;
            _crownRig.SetParent(transform, false);

            Material goldMat = CreateLitMaterial(litShader, GoldPrimary, 0.78f);
            Material rimMat = CreateLitMaterial(litShader, GoldRim, 0.72f);
            Material velvetMat = CreateLitMaterial(litShader, new Color(0.48f, 0.10f, 0.72f, 1f), 0.35f);
            Material rubyMat = CreateLitMaterial(litShader, RubyGem, 0.85f);
            Material sapphireMat = CreateLitMaterial(litShader, SapphireGem, 0.85f);
            _ownedMaterials.Add(goldMat);
            _ownedMaterials.Add(rimMat);
            _ownedMaterials.Add(velvetMat);
            _ownedMaterials.Add(rubyMat);
            _ownedMaterials.Add(sapphireMat);

            // Crown base band
            CreatePart(PrimitiveType.Cylinder, "CrownBand", _crownRig,
                new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(1.18f, 0.22f, 1.18f), goldMat);

            // Lower decorative rim ring
            CreatePart(PrimitiveType.Cylinder, "CrownRim", _crownRig,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(1.26f, 0.07f, 1.26f), rimMat);

            // Royal purple velvet inner cap
            CreatePart(PrimitiveType.Sphere, "RoyalVelvetCap", _crownRig,
                new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(0.92f, 0.48f, 0.92f), velvetMat);

            // 6 flared golden crown spikes + top orbs + alternating ruby/sapphire jewels
            const int spikeCount = 6;
            for (int i = 0; i < spikeCount; i++)
            {
                float rad = (i / (float)spikeCount) * Mathf.PI * 2f;
                float sx = Mathf.Cos(rad) * 0.50f;
                float sz = Mathf.Sin(rad) * 0.50f;
                float rotY = -rad * Mathf.Rad2Deg;

                CreatePart(PrimitiveType.Cube, $"CrownSpike_{i}", _crownRig,
                    new Vector3(sx, 0.54f, sz), new Vector3(0f, rotY, -12f), new Vector3(0.24f, 0.52f, 0.14f), goldMat);

                CreatePart(PrimitiveType.Sphere, $"SpikeTipOrb_{i}", _crownRig,
                    new Vector3(sx * 1.12f, 0.84f, sz * 1.12f), Vector3.zero, Vector3.one * 0.18f, goldMat);

                CreatePart(PrimitiveType.Sphere, $"BandGem_{i}", _crownRig,
                    new Vector3(Mathf.Cos(rad) * 0.60f, 0.19f, Mathf.Sin(rad) * 0.60f), Vector3.zero,
                    Vector3.one * 0.17f, (i % 2 == 0) ? rubyMat : sapphireMat);
            }

            // Center finial jewel atop the velvet cap
            CreatePart(PrimitiveType.Sphere, "TopFinial", _crownRig,
                new Vector3(0f, 0.68f, 0f), Vector3.zero, Vector3.one * 0.24f, goldMat);

            // Tall translucent golden beacon pillar (visible when Crown is loose on the road)
            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "CrownBeaconPillar";
            DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.transform.SetParent(transform, false);
            beacon.transform.localPosition = new Vector3(0f, 4.4f, 0f);
            beacon.transform.localScale = new Vector3(1.45f, 5.6f, 1.45f);
            _beaconPillar = beacon.transform;
            _beaconMat = new Material(unlitShader);
            SetTransparentMaterial(_beaconMat, new Color(1.00f, 0.84f, 0.18f, 0.24f));
            beacon.GetComponent<Renderer>().sharedMaterial = _beaconMat;

            // Ground aura / pickup ring
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "CrownGroundAura";
            DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, -1.25f, 0f);
            ring.transform.localScale = new Vector3(3.4f, 0.05f, 3.4f);
            _groundRing = ring.transform;
            _ringMat = new Material(unlitShader);
            SetTransparentMaterial(_ringMat, new Color(1.00f, 0.82f, 0.15f, 0.44f));
            ring.GetComponent<Renderer>().sharedMaterial = _ringMat;

            // Billboard label above the Crown ("CROWN!" / "2X CROWN!")
            GameObject txtObj = new GameObject("CrownWorldLabel");
            txtObj.transform.SetParent(transform, false);
            txtObj.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            _worldLabel = txtObj.AddComponent<TextMeshPro>();
            _worldLabel.alignment = TextAlignmentOptions.Center;
            _worldLabel.fontSize = 6.8f;
            _worldLabel.fontStyle = FontStyles.Bold;
            _worldLabel.color = GoldPrimary;
            _worldLabel.text = "CROWN!";
            _worldLabel.enableWordWrapping = false;
        }

        private static GameObject CreatePart(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 euler,
            Vector3 scale,
            Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            DestroyImmediate(obj.GetComponent<Collider>());
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localRotation = Quaternion.Euler(euler);
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            return obj;
        }

        private static Material CreateLitMaterial(Shader shader, Color color, float smoothness)
        {
            Material mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private static void SetTransparentMaterial(Material mat, Color color)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        }

        public void PlaceLooseAt(Vector3 roadSurfacePos)
        {
            _isAttached = false;
            _looseBasePos = roadSurfacePos;
            transform.SetParent(null);
            transform.position = roadSurfacePos + Vector3.up * 1.45f;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one * 1.18f;
            if (_beaconPillar != null) _beaconPillar.gameObject.SetActive(true);
            if (_groundRing != null)
            {
                _groundRing.localPosition = new Vector3(0f, -1.25f, 0f);
                _groundRing.localScale = new Vector3(3.6f, 0.05f, 3.6f);
            }
            if (_worldLabel != null)
            {
                _worldLabel.text = "GRAB CROWN!";
                _worldLabel.gameObject.SetActive(true);
            }
            gameObject.SetActive(true);
        }

        public void AttachToCar(Transform vehicleTransform)
        {
            if (vehicleTransform == null)
            {
                gameObject.SetActive(false);
                return;
            }

            _isAttached = true;
            _stealFlashTimer = 0.45f;

            Transform chasis = vehicleTransform.Find("vehicleChasis");
            Transform parentTarget = chasis != null ? chasis : vehicleTransform;
            transform.SetParent(parentTarget, false);
            // Float cleanly above the car roof + any equipped cosmetic hat
            transform.localPosition = new Vector3(0f, 3.12f, -0.15f);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * 0.96f;

            if (_beaconPillar != null) _beaconPillar.gameObject.SetActive(false);
            if (_groundRing != null)
            {
                _groundRing.localPosition = new Vector3(0f, -2.45f, 0f);
                _groundRing.localScale = new Vector3(3.0f, 0.04f, 3.0f);
            }
            if (_worldLabel != null)
            {
                _worldLabel.gameObject.SetActive(true);
            }
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            _isAttached = false;
            transform.SetParent(null);
            gameObject.SetActive(false);
        }

        public void UpdateAnimation(float dt, float stealCooldownRemaining, bool isDoublePoints)
        {
            if (!gameObject.activeSelf) return;

            _spinAngle += dt * (_isAttached ? 125f : 95f);
            float bob = Mathf.Sin(Time.unscaledTime * (_isAttached ? 4.8f : 3.6f)) * 0.18f;

            if (_stealFlashTimer > 0f)
                _stealFlashTimer = Mathf.Max(0f, _stealFlashTimer - dt);

            if (_crownRig != null)
            {
                _crownRig.localPosition = new Vector3(0f, bob, 0f);
                _crownRig.localRotation = Quaternion.Euler(0f, _spinAngle, Mathf.Sin(Time.unscaledTime * 3.1f) * 6f);
                float pop = 1f + _stealFlashTimer * 0.45f;
                _crownRig.localScale = Vector3.one * pop;
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (isDoublePoints ? 10f : 5.5f));

            if (_groundRing != null && _ringMat != null)
            {
                Color ringCol;
                if (_isAttached && (stealCooldownRemaining > 0f || _stealFlashTimer > 0f))
                    ringCol = ShieldCyan;
                else if (isDoublePoints)
                    ringCol = Color.Lerp(SprintGold, new Color(1f, 0.90f, 0.25f, 0.65f), pulse);
                else
                    ringCol = new Color(1f, 0.84f, 0.16f, Mathf.Lerp(0.28f, 0.58f, pulse));

                _ringMat.color = ringCol;
                if (_ringMat.HasProperty("_BaseColor")) _ringMat.SetColor("_BaseColor", ringCol);

                float baseRing = _isAttached ? 2.95f : 3.55f;
                float rScale = baseRing + pulse * 0.45f;
                _groundRing.localScale = new Vector3(rScale, 0.045f, rScale);
            }

            if (_beaconPillar != null && _beaconPillar.gameObject.activeSelf && _beaconMat != null)
            {
                Color bCol = isDoublePoints
                    ? new Color(1f, 0.62f, 0.15f, Mathf.Lerp(0.18f, 0.36f, pulse))
                    : new Color(1f, 0.85f, 0.20f, Mathf.Lerp(0.15f, 0.30f, pulse));
                _beaconMat.color = bCol;
                if (_beaconMat.HasProperty("_BaseColor")) _beaconMat.SetColor("_BaseColor", bCol);
            }

            if (_worldLabel != null)
            {
                if (_isAttached)
                    _worldLabel.text = isDoublePoints ? "2X CROWN!" : "CROWN";
                else
                    _worldLabel.text = isDoublePoints ? "2X CROWN!" : "GRAB CROWN!";

                _worldLabel.color = isDoublePoints
                    ? Color.Lerp(GoldPrimary, new Color(1f, 0.42f, 0.18f, 1f), pulse)
                    : GoldPrimary;

                Camera cam = Camera.main;
                if (cam != null)
                {
                    _worldLabel.transform.rotation = Quaternion.LookRotation(_worldLabel.transform.position - cam.transform.position);
                }
            }
        }

        public static void SpawnCrownBurst(Vector3 worldPos, Color primaryColor)
        {
            GameObject fxObj = new GameObject("CrownRushBurstFX");
            fxObj.transform.position = worldPos + Vector3.up * 1.4f;

            ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.65f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 13f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startColor = new ParticleSystem.MinMaxGradient(primaryColor, Color.white);
            main.gravityModifier = 0.55f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.5f;

            var renderer = fxObj.GetComponent<ParticleSystemRenderer>();
            if (_sharedCrownBurstMat == null)
            {
                Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                if (particleShader != null)
                {
                    _sharedCrownBurstMat = new Material(particleShader);
                    _sharedCrownBurstMat.color = Color.white;
                    if (_sharedCrownBurstMat.HasProperty("_BaseColor")) _sharedCrownBurstMat.SetColor("_BaseColor", Color.white);
                }
            }
            if (_sharedCrownBurstMat != null)
                renderer.sharedMaterial = _sharedCrownBurstMat;

            ps.Play();
            Destroy(fxObj, 2.0f);
        }

        private void OnDestroy()
        {
            if (_ringMat != null) Destroy(_ringMat);
            if (_beaconMat != null) Destroy(_beaconMat);
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }
    }
}
