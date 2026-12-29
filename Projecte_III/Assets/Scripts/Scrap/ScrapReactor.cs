using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    public sealed class ScrapReactor : MonoBehaviour
    {
        public const float CollisionRadius = 3.15f;
        public const float MinPlayerClearanceRadius = CollisionRadius + 1.25f;
        // F-230: Exact Vehicle Set 1 BoxCollider half-extents (1.95m half-Z, 0.98m half-X) + bumper margin
        public const float PlayerHalfLength = 2.02f;
        public const float PlayerHalfWidth = 1.04f;
        public const float OrientationMargin = 0.14f;
        public Vector3 Position => transform.position;

        /// <summary>
        /// F-230: Orientation-aware horizontal center-to-center clearance so a car's 3.90m nose or corner
        /// can NEVER penetrate the 3.15m Reactor cylinder (~4.33m broadside, ~5.31m nose-in, ~5.45m corner-in).
        /// </summary>
        public static float ComputeOrientedPlayerClearance(Vector3 radialDirXZ, Vector3 carForward, Vector3 carRight)
        {
            Vector3 dir = new Vector3(radialDirXZ.x, 0f, radialDirXZ.z);
            if (dir.sqrMagnitude < 0.0001f)
                return CollisionRadius + PlayerHalfLength + OrientationMargin;
            dir.Normalize();

            Vector3 fwd = new Vector3(carForward.x, 0f, carForward.z);
            Vector3 right = new Vector3(carRight.x, 0f, carRight.z);
            float fProj = fwd.sqrMagnitude > 0.0001f ? Mathf.Abs(Vector3.Dot(fwd.normalized, dir)) : 1f;
            float rProj = right.sqrMagnitude > 0.0001f ? Mathf.Abs(Vector3.Dot(right.normalized, dir)) : 0f;
            float footprintExtent = fProj * PlayerHalfLength + rProj * PlayerHalfWidth;
            return Mathf.Max(MinPlayerClearanceRadius, CollisionRadius + footprintExtent + OrientationMargin);
        }

        private const float FlashDuration = .12f;
        private const float RepairDuration = .7f;
        private readonly ScrapAssets _assets = new ScrapAssets();
        private Transform _body, _turbine;
        private MeshRenderer _plasma;
        private Material _glow, _flash;
        private ParticleSystem _smoke;
        private int _colorId;
        private float _health = 1f, _hit, _repair, _pulse;

        public static ScrapReactor Create(Transform parent, Vector3 position)
        {
            var root = new GameObject("Scrap Reactor") { tag = "Untagged" };
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            // F-222: Tall strictly-vertical cylinder-wall CapsuleCollider (height 14m, center y=0.5m, r=3.15m)
            // so the cylindrical vertical wall spans y=-3.35m..+4.35m with ZERO inward-curving sphere under-lip!
            var shell = root.AddComponent<CapsuleCollider>();
            shell.center = Vector3.up * 0.5f;
            shell.height = 14.0f;
            shell.radius = CollisionRadius;
            shell.isTrigger = false;

            var reactor = root.AddComponent<ScrapReactor>();
            var slipMat = reactor._assets.Own(new PhysicMaterial("ScrapReactorSlip")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0.12f,
                frictionCombine = PhysicMaterialCombine.Minimum,
                bounceCombine = PhysicMaterialCombine.Minimum
            });
            shell.sharedMaterial = slipMat;
            reactor.Build();
            return reactor;
        }

        private void Build()
        {
            _body = new GameObject("Reactor Housing").transform;
            _body.SetParent(transform, false);

            var armor = _assets.Paint("Reactor Gunmetal", new Color(.22f, .27f, .43f));
            var gold = _assets.Paint("Reactor Brass", CartoonUITheme.SunGoldDark);
            _glow = _assets.Paint("Reactor Plasma", CartoonUITheme.ArcadeBlue, true);
            _flash = _assets.Paint("Reactor Flash", Color.white * 2f, true);
            _colorId = Shader.PropertyToID(_glow.HasProperty("_BaseColor") ? "_BaseColor" : "_Color");

            var metal = new ScrapGeometry();
            var trim = new ScrapGeometry();
            var light = new ScrapGeometry();
            metal.Drum(0, 0, .45f, 0, 3f, 2.64f, .9f, 12);
            trim.Drum(0, 0, 1, 0, 2.48f, 2.31f, .36f, 12);
            metal.Drum(0, 0, 1.33f, 0, 2.35f, 2.06f, .36f, 12);
            light.Drum(0, 0, 2.57f, 0, 1.54f, 1.54f, 2.3f, 12);
            metal.Drum(0, 0, 3.8f, 0, 2.07f, 1.83f, .48f, 12);
            trim.Drum(0, 0, 4.17f, 0, 1.54f, 1.31f, .32f, 12);
            light.Drum(0, 0, 4.56f, 0, 1.04f, .91f, .53f, 10);
            light.Drum(0, 0, 5f, 0, .91f, .45f, .39f, 10);

            for (int i = 0; i < 4; i++)
            {
                Quaternion radial = Quaternion.Euler(0, 45 + i * 90, 0);
                Quaternion slope = radial * Quaternion.Euler(-17, 0, 0);
                Vector3 leg = radial * new Vector3(0, 2f, 2.17f);
                metal.Box(0, leg.x, leg.y, leg.z, .89f, 3.84f, .74f, slope);
                for (int j = -1; j <= 1; j++)
                {
                    Vector3 stripe = leg + slope * (Vector3.up * (.85f * j));
                    trim.Box(0, stripe.x, stripe.y, stripe.z, 1.02f, .39f, .92f, slope * Quaternion.Euler(0, 0, -23));
                }
            }

            Part(metal, "Armoured Collar", armor);
            Part(trim, "Hazard Bands", gold);
            _plasma = Part(light, "Core and Beacon", _glow);

            // The ring rotates around the beacon, above the stationary struts.
            metal.Drum(0, 0, 4.34f, 0, 2.12f, 2.12f, .35f, 16, bore: 1.6f);
            for (int i = 0; i < 8; i++)
            {
                Quaternion yaw = Quaternion.Euler(0, i * 45, 0);
                Vector3 p = yaw * (Vector3.forward * 2.23f);
                metal.Box(0, p.x, 4.35f, p.z, .58f, .39f, 1.03f, yaw * Quaternion.Euler(0, 28, 0));
            }
            _turbine = Part(metal, "Turbine", gold).transform;

            var vent = new GameObject("Reactor Smoke");
            vent.transform.SetParent(_body, false);
            vent.transform.localPosition = Vector3.up * 5.1f;
            _smoke = vent.AddComponent<ParticleSystem>();
            _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _smoke.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = 24;
            main.startColor = new Color(.11f, .07f, .18f, .88f);
            main.startLifetime = 1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.7f, 2.9f);
            main.startSpeed = 1.8f;
            var shape = _smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 19f;
            shape.radius = .55f;
            vent.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            vent.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                CartoonParticleMaterials.GetSoftOrbMaterial("ScrapSmoke", Color.white);
            UpdateGlow();
        }

        private MeshRenderer Part(ScrapGeometry shape, string partName, Material paint)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(_body, false);
            part.AddComponent<MeshFilter>().sharedMesh = _assets.Own(shape.Finish(partName));
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            return renderer;
        }

        public void SetHealthRatio(float ratio01)
        {
            float ratio = Mathf.Clamp01(ratio01);
            if (_health == ratio) return;
            bool wasDestroyed = _health <= 0;
            _health = ratio;
            if (_health <= 0)
            {
                _repair = 0;
                _smoke.Play();
            }
            else if (wasDestroyed) _smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            UpdateGlow();
        }

        public void TriggerHitFlash()
        {
            _hit = FlashDuration;
            _plasma.sharedMaterial = _flash;
        }

        public void TriggerRepairPulse()
        {
            _repair = RepairDuration;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            if (_hit > 0)
            {
                _hit = Mathf.Max(0, _hit - dt);
                float t = _hit / FlashDuration;
                _body.localRotation = Quaternion.Euler(0, 0, 3f * t * Mathf.Sin(t * Mathf.PI * 2));
                if (_hit <= 0) _plasma.sharedMaterial = _glow;
            }
            if (_health <= 0) return;
            _repair = Mathf.Max(0, _repair - dt);
            _pulse += dt * (_health < .25f ? 16f : 4f);
            _turbine.Rotate(0, dt * (32f + 106f * _health + 140f * _repair), 0);
            UpdateGlow();
        }

        private void UpdateGlow()
        {
            Color color = _health < .25f ? CartoonUITheme.HotCrimson
                : _health < .55f ? new Color(1f, .51f, .02f) : new Color(.02f, 1f, .78f);
            float pulse = .5f + .5f * Mathf.Sin(_pulse);
            color *= _health < .25f ? .38f + pulse * 1.8f : .91f + pulse * .55f;
            if (_repair > 0)
            {
                Color shimmer = Color.Lerp(CartoonUITheme.Emerald, CartoonUITheme.SunGold, .5f + .5f * Mathf.Cos(_repair * 24));
                color = Color.Lerp(color, 1.7f * shimmer, Mathf.Clamp01(_repair * 4f));
            }
            color.a = 1;
            _glow.SetColor(_colorId, _health <= 0 ? CartoonUITheme.InkNavy : color);
        }

        private void OnDestroy() => _assets.Dispose();
    }
}
