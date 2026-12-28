using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MotorBrawl.Scrap
{
    public struct ScrapVehicleSpec
    {
        public Mesh BodyMesh;
        public Vector3 BodyLocalPos;
        public Quaternion BodyLocalRot;
        public Vector3 BodyLocalScale;

        public Mesh WheelMesh;
        public Vector3[] WheelLocalPositions;
        public Quaternion[] WheelLocalRotations;
        public Vector3[] WheelLocalScales;

        public Material BodyMaterial;
        public Mesh AttachmentMesh;
        public Material AttachmentMaterial;

        public Vector3 RootScale;
        public Vector3 VisualOffset;
        public Vector3 ColliderSize;
        public bool UsesAuthenticVehicle;
    }

    /// <summary>
    /// F-202: Builds cohesive MotorBrawl-style SCRAP enemy vehicles by pairing the game's real Toon Vehicles Free
    /// car models (Sedan, Hatchback, Police, Ambulance + BaseS/BaseM wheels) and CarToonStylizer CarToonOutline
    /// Gradient materials with crisp welded scrapyard role attachments (GT wing, roof TNT bomb, bulldozer plow,
    /// spiked battering ram, repair crane, cyan shield emitter dish, Titan smokestacks, Shredder jaws).
    /// Zero runtime instantiations, zero per-spawn allocations, and zero leaked assets on Dispose().
    /// </summary>
    public sealed class ScrapEnemyMeshFactory : IDisposable
    {
        private const int Ink = 0, Gunmetal = 1, Chrome = 2, Glass = 3, White = 4, Gold = 5, HazardYellow = 6,
            Rust = 7, Violet = 8, Crimson = 9, Olive = 10, Emerald = 11, DarkRed = 12, Cyan = 13,
            Pink = 14, Blue = 15, MoltenOrange = 16, Mint = 17;

        private enum ChassisKind { Sedan, Hatchback, Police, Ambulance }

        private struct ChassisTemplate
        {
            public bool Valid;
            public Mesh BodyMesh;
            public Vector3 BodyLocalPos;
            public Quaternion BodyLocalRot;
            public Vector3 BodyLocalScale;
            public Mesh WheelMesh;
            public Vector3[] WheelPositions;
            public Quaternion[] WheelRotations;
            public Vector3[] WheelScales;
            public Bounds BodyLocalBounds;
            public Bounds CombinedBounds;
        }

        private readonly ScrapAssets _assets = new ScrapAssets();
        private readonly ScrapVehicleSpec[] _specs = new ScrapVehicleSpec[(int)ScrapEnemyKind.EscortTruck + 1];
        private readonly Dictionary<string, Material> _toonPaintByName = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

        public Material SharedMaterial { get; }
        public Material AttachmentMaterial { get; }
        public Material HitFlashMaterial { get; }
        public Material PlayerHurtFlashMaterial { get; }
        public bool HasAuthenticKit { get; }

        public ScrapEnemyMeshFactory()
        {
            var palette = _assets.Own(new Texture2D(8, 8, TextureFormat.RGBA32, false)
            {
                name = "Scrap Attachments Palette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            });
            int[] swatches =
            {
                0x191724, // 0 Ink / dark iron
                0x4a5568, // 1 Gunmetal steel
                0xcbd5e1, // 2 Brushed chrome
                0x1b3358, // 3 Tinted visor glass
                0xf8f6e8, // 4 Bone white
                0xffbe1a, // 5 Warm gold
                0xf5d922, // 6 Hazard yellow
                0xb85224, // 7 Scrap rust orange
                0x7e3af2, // 8 Pursuit violet
                0xd92626, // 9 Danger red
                0x5a7334, // 10 Military olive
                0x1fc458, // 11 Repair emerald
                0x9c1428, // 12 Deep crimson
                0x16d2f5, // 13 Shield cyan
                0xe84896, // 14 Splitter pink
                0x2574f5, // 15 Ally blue
                0xff6a14, // 16 Molten orange
                0x7cf5da  // 17 Mint glow
            };
            for (int i = 0; i < swatches.Length; i++)
            {
                int rgb = swatches[i];
                palette.SetPixel(i % 8, i / 8, new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
            }
            palette.Apply(false, true);

            AttachmentMaterial = _assets.CreateCohesiveCarToonMaterial("Scrap Attachments Toon", palette);
            SharedMaterial = AttachmentMaterial;
            HitFlashMaterial = _assets.CreateUnlitFlashMaterial("Scrap Hit Flash");
            PlayerHurtFlashMaterial = _assets.Paint("Scrap Player Hurt Flash", new Color(1.0f, 0.14f, 0.18f, 1.0f), unlit: true);

            ScrapVehicleKit kit = Resources.Load<ScrapVehicleKit>("Scrap/ScrapVehicleKit");
            LoadMotorBrawlPaintMaterials(kit);

            var templates = new ChassisTemplate[4];
            if (kit != null)
            {
                templates[(int)ChassisKind.Sedan] = ExtractChassis(kit.SedanPrefab);
                templates[(int)ChassisKind.Hatchback] = ExtractChassis(kit.HatchbackPrefab);
                templates[(int)ChassisKind.Police] = ExtractChassis(kit.PolicePrefab);
                templates[(int)ChassisKind.Ambulance] = ExtractChassis(kit.AmbulancePrefab);
            }

            // Fallback: if kit asset hasn't been loaded, inspect live player Vehicle Set 1 Sedan in Resources
            if (!templates[(int)ChassisKind.Sedan].Valid)
            {
                GameObject playerSet = Resources.Load<GameObject>("Prefabs/Player/Vehicle Set 1");
                if (playerSet != null)
                    templates[(int)ChassisKind.Sedan] = ExtractChassisFromPlayerSet(playerSet);
            }

            HasAuthenticKit = templates[(int)ChassisKind.Sedan].Valid
                && templates[(int)ChassisKind.Hatchback].Valid
                && templates[(int)ChassisKind.Police].Valid
                && templates[(int)ChassisKind.Ambulance].Valid;

            var geo = new ScrapGeometry();
            for (int i = 0; i < _specs.Length; i++)
            {
                ScrapEnemyKind kind = (ScrapEnemyKind)i;
                _specs[i] = BuildSpecForKind(kind, templates, geo);
            }
        }

        public ScrapVehicleSpec GetSpec(ScrapEnemyKind kind) => _specs[(int)kind];
        public Mesh GetMesh(ScrapEnemyKind kind) => _specs[(int)kind].BodyMesh;
        public Vector3 GetColliderSize(ScrapEnemyKind kind) => _specs[(int)kind].ColliderSize;
        public void Dispose() => _assets.Dispose();

        private void LoadMotorBrawlPaintMaterials(ScrapVehicleKit kit)
        {
            Material[] grads = Resources.LoadAll<Material>("Materials/CarMaterials/Gradient");
            if (grads != null)
            {
                for (int i = 0; i < grads.Length; i++)
                {
                    if (grads[i] == null) continue;
                    Material toon = CarToonStylizer.GetOrCreateToonMaterial(grads[i]);
                    _toonPaintByName[grads[i].name] = toon != null ? toon : grads[i];
                }
            }
            if (kit != null && kit.CarsBlackMaterial != null)
            {
                Material blackToon = CarToonStylizer.GetOrCreateToonMaterial(kit.CarsBlackMaterial);
                _toonPaintByName["Cars_Black"] = blackToon != null ? blackToon : kit.CarsBlackMaterial;
            }
        }

        private Material ResolvePaint(string carMatName, string fallbackName = "Cars_Gray")
        {
            if (!string.IsNullOrEmpty(carMatName) && _toonPaintByName.TryGetValue(carMatName, out Material m) && m != null)
                return m;
            if (!string.IsNullOrEmpty(fallbackName) && _toonPaintByName.TryGetValue(fallbackName, out Material fb) && fb != null)
                return fb;
            foreach (var kv in _toonPaintByName)
                if (kv.Value != null) return kv.Value;
            return AttachmentMaterial;
        }

        private Material ResolveTintedPaint(string carMatName, Color tint, string tintTag)
        {
            Material baseToon = ResolvePaint(carMatName);
            if (tint == Color.white || baseToon == null) return baseToon;
            Material tinted = _assets.Own(new Material(baseToon) { name = $"{baseToon.name}_{tintTag}" });
            tinted.SetColor(tinted.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", tint);
            return tinted;
        }

        private static ChassisTemplate ExtractChassis(GameObject prefab)
        {
            var tpl = new ChassisTemplate();
            if (prefab == null) return tpl;

            Transform root = prefab.transform;
            var wheelPos = new List<Vector3>(4);
            var wheelRot = new List<Quaternion>(4);
            var wheelScl = new List<Vector3>(4);
            Mesh wheelMesh = null;

            Matrix4x4 rootInv = root.worldToLocalMatrix;
            Bounds combined = new Bounds();
            bool hasCombined = false;

            MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                Matrix4x4 rel = rootInv * mf.transform.localToWorldMatrix;
                ExtractTRS(rel, out Vector3 lPos, out Quaternion lRot, out Vector3 lScl);
                Bounds partB = TransformBounds(mf.sharedMesh.bounds, rel);
                if (!hasCombined) { combined = partB; hasCombined = true; }
                else combined.Encapsulate(partB);

                bool isWheel = IsWheelTransform(mf.transform, root);
                if (isWheel)
                {
                    if (wheelMesh == null) wheelMesh = mf.sharedMesh;
                    if (wheelPos.Count < 4)
                    {
                        wheelPos.Add(lPos);
                        wheelRot.Add(lRot);
                        wheelScl.Add(lScl);
                    }
                }
                else if (tpl.BodyMesh == null)
                {
                    tpl.BodyMesh = mf.sharedMesh;
                    tpl.BodyLocalPos = lPos;
                    tpl.BodyLocalRot = lRot;
                    tpl.BodyLocalScale = lScl;
                    tpl.BodyLocalBounds = partB;
                }
            }

            if (tpl.BodyMesh == null) return tpl;
            tpl.Valid = true;
            tpl.WheelMesh = wheelMesh;
            tpl.WheelPositions = wheelPos.ToArray();
            tpl.WheelRotations = wheelRot.ToArray();
            tpl.WheelScales = wheelScl.ToArray();
            tpl.CombinedBounds = hasCombined ? combined : tpl.BodyLocalBounds;
            return tpl;
        }

        private static ChassisTemplate ExtractChassisFromPlayerSet(GameObject playerSet)
        {
            var tpl = new ChassisTemplate();
            Transform chasis = FindChildRecursive(playerSet.transform, "vehicleChasis");
            if (chasis == null || chasis.childCount == 0) return tpl;
            MeshFilter bodyMf = chasis.GetChild(0).GetComponent<MeshFilter>();
            if (bodyMf == null || bodyMf.sharedMesh == null) return tpl;

            tpl.Valid = true;
            tpl.BodyMesh = bodyMf.sharedMesh;
            tpl.BodyLocalPos = Vector3.zero;
            tpl.BodyLocalRot = Quaternion.identity;
            tpl.BodyLocalScale = Vector3.one;
            tpl.BodyLocalBounds = bodyMf.sharedMesh.bounds;
            tpl.CombinedBounds = tpl.BodyLocalBounds;
            tpl.WheelPositions = Array.Empty<Vector3>();
            tpl.WheelRotations = Array.Empty<Quaternion>();
            tpl.WheelScales = Array.Empty<Vector3>();
            return tpl;
        }

        private static Transform FindChildRecursive(Transform parent, string name)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == name) return c;
                Transform found = FindChildRecursive(c, name);
                if (found != null) return found;
            }
            return null;
        }

        private static bool IsWheelTransform(Transform t, Transform stopAt)
        {
            Transform cur = t;
            while (cur != null && cur != stopAt)
            {
                if (cur.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0
                    || cur.name.StartsWith("Base", StringComparison.OrdinalIgnoreCase))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private static void ExtractTRS(Matrix4x4 m, out Vector3 pos, out Quaternion rot, out Vector3 scl)
        {
            pos = m.GetColumn(3);
            Vector3 cx = new Vector3(m.m00, m.m10, m.m20);
            Vector3 cy = new Vector3(m.m01, m.m11, m.m21);
            Vector3 cz = new Vector3(m.m02, m.m12, m.m22);
            scl = new Vector3(cx.magnitude, cy.magnitude, cz.magnitude);
            if (scl.x > 1e-5f) cx /= scl.x;
            if (scl.y > 1e-5f) cy /= scl.y;
            if (scl.z > 1e-5f) cz /= scl.z;
            rot = Quaternion.LookRotation(cz, cy);
        }

        private static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            Vector3 min = b.min;
            Vector3 max = b.max;
            Bounds res = new Bounds(m.MultiplyPoint3x4(min), Vector3.zero);
            for (int xi = 0; xi <= 1; xi++)
            for (int yi = 0; yi <= 1; yi++)
            for (int zi = 0; zi <= 1; zi++)
            {
                Vector3 corner = new Vector3(xi == 0 ? min.x : max.x, yi == 0 ? min.y : max.y, zi == 0 ? min.z : max.z);
                res.Encapsulate(m.MultiplyPoint3x4(corner));
            }
            return res;
        }

        private ScrapVehicleSpec BuildSpecForKind(ScrapEnemyKind kind, ChassisTemplate[] templates, ScrapGeometry geo)
        {
            GetRoleStyle(kind, out ChassisKind chassis, out string paintName, out Vector3 scale, out Color bodyTint);
            ChassisTemplate tpl = templates[(int)chassis];
            if (!tpl.Valid) tpl = templates[(int)ChassisKind.Sedan];

            if (!tpl.Valid)
            {
                // Pure-code fallback only when no prefabs exist at all
                BuildFallbackSilhouette(geo, kind);
                Mesh fbMesh = _assets.Own(geo.Finish("ScrapFallback_" + kind, centre: true));
                return new ScrapVehicleSpec
                {
                    BodyMesh = fbMesh,
                    BodyLocalPos = Vector3.zero,
                    BodyLocalRot = Quaternion.identity,
                    BodyLocalScale = Vector3.one,
                    BodyMaterial = AttachmentMaterial,
                    AttachmentMaterial = AttachmentMaterial,
                    RootScale = Vector3.one,
                    VisualOffset = Vector3.zero,
                    ColliderSize = fbMesh.bounds.size,
                    UsesAuthenticVehicle = false
                };
            }

            Mesh attachmentMesh = null;
            Bounds totalLocal = tpl.CombinedBounds;

            BuildRoleAttachment(geo, kind, tpl.BodyLocalBounds);
            if (geo.VertexCount > 0)
            {
                attachmentMesh = _assets.Own(geo.Finish("ScrapAttach_" + kind, centre: false));
                totalLocal.Encapsulate(attachmentMesh.bounds);
            }

            // Center visual strictly vertically around combined bottom..top so tires rest dead-flush at BoxCollider bottom!
            Vector3 scaledSize = Vector3.Scale(totalLocal.size, scale);
            // Keep collider cleanly sized around chassis footprint (avoid oversized decorative wings distorting collisions)
            Vector3 chassisScaled = Vector3.Scale(tpl.CombinedBounds.size, scale);
            Vector3 colliderSize = new Vector3(
                Mathf.Max(chassisScaled.x, Mathf.Min(scaledSize.x, chassisScaled.x * 1.25f)),
                Mathf.Max(chassisScaled.y, Mathf.Min(scaledSize.y, chassisScaled.y * 1.20f)),
                Mathf.Max(chassisScaled.z, Mathf.Min(scaledSize.z, chassisScaled.z * 1.18f)));

            float bottomScaledY = tpl.CombinedBounds.min.y * scale.y;
            float visualOffsetY = -colliderSize.y * 0.5f - bottomScaledY;

            return new ScrapVehicleSpec
            {
                BodyMesh = tpl.BodyMesh,
                BodyLocalPos = tpl.BodyLocalPos,
                BodyLocalRot = tpl.BodyLocalRot,
                BodyLocalScale = tpl.BodyLocalScale,
                WheelMesh = tpl.WheelMesh,
                WheelLocalPositions = tpl.WheelPositions,
                WheelLocalRotations = tpl.WheelRotations,
                WheelLocalScales = tpl.WheelScales,
                BodyMaterial = ResolveTintedPaint(paintName, bodyTint, kind.ToString()),
                AttachmentMesh = attachmentMesh,
                AttachmentMaterial = AttachmentMaterial,
                RootScale = scale,
                VisualOffset = new Vector3(0f, visualOffsetY, 0f),
                ColliderSize = colliderSize,
                UsesAuthenticVehicle = true
            };
        }

        private static void GetRoleStyle(ScrapEnemyKind kind, out ChassisKind chassis, out string paintName, out Vector3 scale, out Color bodyTint)
        {
            // Anchored directly to MotorBrawl's player Sedan scale (0.875) for 100% cohesive world proportions!
            bodyTint = Color.white;
            switch (kind)
            {
                case ScrapEnemyKind.Rookie:
                    chassis = ChassisKind.Sedan; paintName = "Cars_Brown"; scale = new Vector3(0.84f, 0.84f, 0.84f); break;
                case ScrapEnemyKind.Sprinter:
                    chassis = ChassisKind.Hatchback; paintName = "Cars_Yellow"; scale = new Vector3(0.82f, 0.78f, 0.88f); break;
                case ScrapEnemyKind.Hunter:
                    chassis = ChassisKind.Police; paintName = "Cars_Violet"; scale = new Vector3(0.90f, 0.90f, 0.90f); break;
                case ScrapEnemyKind.Kamikaze:
                    chassis = ChassisKind.Hatchback; paintName = "Cars_Red"; scale = new Vector3(0.80f, 0.80f, 0.80f); break;
                case ScrapEnemyKind.Tank:
                    chassis = ChassisKind.Ambulance; paintName = "Cars_Green"; scale = new Vector3(1.06f, 1.04f, 1.02f);
                    bodyTint = new Color(0.66f, 0.76f, 0.56f, 1f); break;
                case ScrapEnemyKind.Mechanic:
                    chassis = ChassisKind.Ambulance; paintName = "Cars_White"; scale = new Vector3(0.94f, 0.94f, 0.94f); break;
                case ScrapEnemyKind.Rammer:
                    chassis = ChassisKind.Police; paintName = "Cars_Red"; scale = new Vector3(1.02f, 0.88f, 1.04f); break;
                case ScrapEnemyKind.Guardian:
                    chassis = ChassisKind.Ambulance; paintName = "Cars_Turquoise"; scale = new Vector3(0.98f, 0.98f, 0.98f);
                    bodyTint = new Color(0.76f, 0.95f, 1.00f, 1f); break;
                case ScrapEnemyKind.Splitter:
                    chassis = ChassisKind.Hatchback; paintName = "Cars_Pink"; scale = new Vector3(0.96f, 0.94f, 0.96f); break;
                case ScrapEnemyKind.Mini:
                    chassis = ChassisKind.Hatchback; paintName = "Cars_Pink"; scale = new Vector3(0.55f, 0.57f, 0.55f); break;
                case ScrapEnemyKind.Convoy:
                    chassis = ChassisKind.Ambulance; paintName = "Cars_Gray"; scale = new Vector3(1.12f, 1.10f, 1.24f);
                    bodyTint = new Color(0.68f, 0.72f, 0.78f, 1f); break;
                case ScrapEnemyKind.Fugitive:
                    chassis = ChassisKind.Police; paintName = "Cars_Yellow"; scale = new Vector3(0.92f, 0.84f, 0.98f); break;
                case ScrapEnemyKind.EscortTruck:
                    chassis = ChassisKind.Ambulance; paintName = "Cars_Blue"; scale = new Vector3(1.10f, 1.08f, 1.20f); break;
                case ScrapEnemyKind.Titan:
                    chassis = ChassisKind.Ambulance; paintName = "Cars_Orange"; scale = new Vector3(1.48f, 1.44f, 1.46f);
                    bodyTint = new Color(0.88f, 0.66f, 0.44f, 1f); break;
                case ScrapEnemyKind.Boss:
                    chassis = ChassisKind.Ambulance; paintName = "Cars_Black"; scale = new Vector3(1.72f, 1.66f, 1.70f);
                    bodyTint = new Color(0.32f, 0.28f, 0.34f, 1f); break;
                default:
                    chassis = ChassisKind.Sedan; paintName = "Cars_Orange"; scale = new Vector3(0.84f, 0.84f, 0.84f); break;
            }
        }

        private static void BuildRoleAttachment(ScrapGeometry g, ScrapEnemyKind kind, Bounds b)
        {
            float frontZ = b.max.z;
            float rearZ = b.min.z;
            float roofY = b.max.y;
            float bumperY = Mathf.Lerp(b.min.y, b.max.y, 0.28f);
            float halfW = b.extents.x;

            switch (kind)
            {
                case ScrapEnemyKind.Rookie:
                    // Welded scrap-steel push bar on front bumper + tilted roof rack
                    g.Box(Gunmetal, 0f, bumperY, frontZ + 0.08f, halfW * 1.45f, 0.22f, 0.16f);
                    g.Box(Rust, -halfW * 0.45f, bumperY + 0.14f, frontZ + 0.10f, 0.14f, 0.34f, 0.14f);
                    g.Box(Rust,  halfW * 0.45f, bumperY + 0.14f, frontZ + 0.10f, 0.14f, 0.34f, 0.14f);
                    break;

                case ScrapEnemyKind.Sprinter:
                    // Bold street-racer GT rear wing + dark hood air intake
                    for (int s = -1; s <= 1; s += 2)
                        g.Box(Ink, s * halfW * 0.56f, roofY - 0.12f, rearZ + 0.26f, 0.12f, 0.46f, 0.24f);
                    g.Box(HazardYellow, 0f, roofY + 0.12f, rearZ + 0.24f, halfW * 2.15f, 0.14f, 0.42f, Quaternion.Euler(10f, 0f, 0f));
                    g.Box(Ink, 0f, Mathf.Lerp(bumperY, roofY, 0.52f), frontZ - 0.65f, 0.36f, 0.16f, 0.62f);
                    break;

                case ScrapEnemyKind.Hunter:
                    // Aggressive front bull-bar fangs flanking the Police interceptor bumper
                    g.Box(Ink, 0f, bumperY + 0.04f, frontZ + 0.10f, halfW * 1.65f, 0.24f, 0.18f);
                    for (int s = -1; s <= 1; s += 2)
                        g.Drum(Chrome, s * halfW * 0.68f, bumperY + 0.12f, frontZ + 0.42f, 0.18f, 0.05f, 0.72f, 6, Quaternion.Euler(78f, s * 10f, 0f));
                    break;

                case ScrapEnemyKind.Kamikaze:
                    // Giant strapped cartoon iron TNT bomb + burning orange fuse spark on the roof!
                    g.Box(Gunmetal, 0f, roofY + 0.04f, -0.08f, halfW * 1.15f, 0.12f, 0.95f);
                    g.Drum(Ink, 0f, roofY + 0.48f, -0.08f, 0.56f, 0.56f, 0.88f, 12);
                    g.Drum(Crimson, 0f, roofY + 0.48f, -0.08f, 0.59f, 0.59f, 0.24f, 12);
                    g.Box(Gold, 0.10f, roofY + 1.08f, -0.08f, 0.16f, 0.38f, 0.16f, Quaternion.Euler(0f, 0f, -26f));
                    g.Box(MoltenOrange, 0.24f, roofY + 1.32f, -0.08f, 0.30f, 0.30f, 0.30f, Quaternion.Euler(22f, 45f, 18f));
                    break;

                case ScrapEnemyKind.Tank:
                    // Heavy steel front bulldozer plow + armored roof hatch turret
                    g.Box(Chrome, 0f, bumperY + 0.10f, frontZ + 0.24f, halfW * 2.25f, 0.74f, 0.24f, Quaternion.Euler(-18f, 0f, 0f));
                    g.Box(HazardYellow, 0f, bumperY + 0.48f, frontZ + 0.14f, halfW * 2.28f, 0.18f, 0.28f);
                    g.Drum(Olive, 0f, roofY + 0.22f, -0.15f, 0.62f, 0.54f, 0.40f, 10);
                    g.Box(Gunmetal, 0f, roofY + 0.26f, 0.35f, 0.24f, 0.22f, 0.90f);
                    break;

                case ScrapEnemyKind.Mechanic:
                    // Bright emerald repair cross sign on roof + rear workshop crane boom
                    g.Box(Emerald, 0f, roofY + 0.14f, 0.45f, 0.88f, 0.22f, 0.28f);
                    g.Box(Emerald, 0f, roofY + 0.14f, 0.45f, 0.28f, 0.22f, 0.88f);
                    g.Box(Gunmetal, 0f, roofY + 0.26f, -0.55f, 0.42f, 0.48f, 0.42f);
                    g.Box(Emerald, 0f, roofY + 0.60f, -1.05f, 0.26f, 0.28f, 1.25f, Quaternion.Euler(26f, 0f, 0f));
                    g.Box(Gold, 0f, roofY + 0.64f, -1.62f, 0.22f, 0.52f, 0.22f);
                    break;

                case ScrapEnemyKind.Rammer:
                    // Massive welded chrome spiked battering-ram wedge on nose + dual side exhaust pipes
                    g.Box(DarkRed, 0f, bumperY + 0.08f, frontZ + 0.18f, halfW * 1.95f, 0.54f, 0.34f);
                    g.Drum(Chrome, 0f, bumperY + 0.10f, frontZ + 0.62f, 0.58f, 0.10f, 1.05f, 4, Quaternion.Euler(90f, 0f, 0f));
                    for (int s = -1; s <= 1; s += 2)
                        g.Drum(Gunmetal, s * (halfW + 0.12f), bumperY + 0.16f, -0.35f, 0.12f, 0.12f, 1.65f, 8, Quaternion.Euler(90f, 0f, 0f));
                    break;

                case ScrapEnemyKind.Guardian:
                    // Elevated glowing cyan shield emitter dish & pylon mounted on roof
                    g.Drum(Gunmetal, 0f, roofY + 0.18f, -0.10f, 0.36f, 0.30f, 0.36f, 8);
                    g.Drum(Cyan, 0f, roofY + 0.52f, -0.05f, 0.34f, 0.82f, 0.40f, 12, Quaternion.Euler(18f, 0f, 0f));
                    g.Drum(Mint, 0f, roofY + 0.72f, 0.06f, 0.42f, 0.22f, 0.22f, 10, Quaternion.Euler(18f, 0f, 0f));
                    break;

                case ScrapEnemyKind.Splitter:
                    // Twin side-mounted bright pink & emerald energy split-pods + roof coupler
                    g.Box(Chrome, 0f, roofY + 0.10f, -0.05f, halfW * 1.85f, 0.16f, 0.36f);
                    g.Drum(Pink, -halfW * 0.82f, roofY + 0.26f, -0.05f, 0.28f, 0.24f, 0.92f, 10, Quaternion.Euler(90f, 0f, 0f));
                    g.Drum(Emerald, halfW * 0.82f, roofY + 0.26f, -0.05f, 0.28f, 0.24f, 0.92f, 10, Quaternion.Euler(90f, 0f, 0f));
                    break;

                case ScrapEnemyKind.Mini:
                    // Clean cute miniature hatchback (no heavy attachments needed)
                    break;

                case ScrapEnemyKind.Convoy:
                    // Armored crimson roll-bars & heavy front ram bumper
                    g.Box(Crimson, 0f, bumperY + 0.06f, frontZ + 0.16f, halfW * 2.05f, 0.44f, 0.28f);
                    for (int j = -1; j <= 1; j++)
                        g.Box(Crimson, 0f, roofY + 0.10f, -0.35f + j * 0.85f, halfW * 1.98f, 0.20f, 0.22f);
                    break;

                case ScrapEnemyKind.Fugitive:
                    // Sleek dual gold turbo tail fins + gleaming roof crown beacon
                    for (int s = -1; s <= 1; s += 2)
                        g.Box(Gold, s * halfW * 0.72f, roofY - 0.10f, rearZ + 0.55f, 0.18f, 0.44f, 1.10f, Quaternion.Euler(14f, 0f, 0f));
                    g.Box(Mint, 0f, roofY + 0.16f, -0.05f, 0.42f, 0.22f, 0.75f);
                    break;

                case ScrapEnemyKind.EscortTruck:
                    // Friendly golden escort roof beacon & protective blue-gold rail
                    g.Box(Gold, 0f, bumperY + 0.06f, frontZ + 0.14f, halfW * 2.02f, 0.38f, 0.24f);
                    g.Box(Gold, 0f, roofY + 0.16f, 0.05f, 0.46f, 0.28f, 1.65f);
                    g.Box(White, 0f, roofY + 0.34f, 0.05f, 0.34f, 0.14f, 0.65f);
                    break;

                case ScrapEnemyKind.Titan:
                    // Monster hazard-striped front cowcatcher plow + twin tall vertical smokestacks + roof roll cage
                    g.Box(Ink, 0f, bumperY + 0.12f, frontZ + 0.26f, halfW * 2.35f, 0.66f, 0.34f);
                    for (int j = -2; j <= 2; j++)
                        g.Box(HazardYellow, j * halfW * 0.44f, bumperY + 0.12f, frontZ + 0.36f, 0.22f, 0.70f, 0.26f, Quaternion.Euler(0f, 0f, -24f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        g.Drum(Gunmetal, s * (halfW + 0.12f), roofY + 0.42f, -0.20f, 0.18f, 0.18f, 1.48f, 8);
                        g.Drum(Gold, s * (halfW + 0.12f), roofY + 1.18f, -0.20f, 0.22f, 0.22f, 0.18f, 8);
                    }
                    g.Box(Gunmetal, 0f, roofY + 0.14f, -0.60f, halfW * 1.95f, 0.24f, 1.55f);
                    break;

                case ScrapEnemyKind.Boss:
                    // THE SHREDDER: Giant crimson mandible jaws with chrome saw teeth + molten-orange roof visor + twin exhaust stacks!
                    g.Box(MoltenOrange, 0f, roofY + 0.14f, 0.55f, halfW * 1.65f, 0.24f, 0.42f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        g.Drum(Gunmetal, s * (halfW + 0.10f), roofY + 0.48f, -0.85f, 0.24f, 0.24f, 1.65f, 8);
                        g.Drum(MoltenOrange, s * (halfW + 0.10f), roofY + 1.32f, -0.85f, 0.28f, 0.28f, 0.22f, 8);
                        g.Box(Crimson, s * halfW * 0.86f, bumperY + 0.26f, frontZ + 0.68f, 0.48f, 0.86f, 1.35f, Quaternion.Euler(0f, s * 6f, 0f));
                        for (int j = 0; j < 3; j++)
                            g.Drum(Chrome, s * halfW * 0.44f, bumperY + 0.30f, frontZ + 0.26f + j * 0.40f, 0.24f, 0.06f, 0.58f, 4, Quaternion.Euler(0f, 0f, s * 90f));
                    }
                    break;
            }
        }

        private static void BuildFallbackSilhouette(ScrapGeometry g, ScrapEnemyKind kind)
        {
            g.Box(Gunmetal, 0f, 0.6f, 0f, 1.7f, 0.8f, 3.0f);
            g.Box(Glass, 0f, 1.15f, -0.1f, 1.4f, 0.5f, 1.4f, Quaternion.identity, 0.78f);
        }
    }

    internal sealed class ScrapAssets : IDisposable
    {
        private readonly List<Object> _ownedAssets = new List<Object>();

        internal T Own<T>(T asset) where T : Object
        {
            _ownedAssets.Add(asset);
            return asset;
        }

        internal Material CreateCohesiveCarToonMaterial(string name, Texture2D palette)
        {
            Shader shader = Shader.Find("MotorBrawl/URP/CarToonOutline")
                ?? Shader.Find("MotorBrawl/URP/WorldToonCel")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            var mat = Own(new Material(shader) { name = name });
            mat.SetColor(mat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", Color.white);
            if (palette != null)
                mat.SetTexture(mat.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex", palette);

            // Match CarToonStylizer's exact MotorBrawl sunset key, dusk-violet shadow, ink outline & PSX grime!
            if (mat.HasProperty("_SunTint")) mat.SetColor("_SunTint", new Color(1.10f, 0.96f, 0.78f, 1f));
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", new Color(0.44f, 0.36f, 0.66f, 1f));
            if (mat.HasProperty("_HighlightColor")) mat.SetColor("_HighlightColor", new Color(1.16f, 1.04f, 0.86f, 1f));
            if (mat.HasProperty("_ShadowThreshold")) mat.SetFloat("_ShadowThreshold", 0.50f);
            if (mat.HasProperty("_ShadowFeather")) mat.SetFloat("_ShadowFeather", 0.045f);
            if (mat.HasProperty("_SaturationBoost")) mat.SetFloat("_SaturationBoost", 1.15f);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(1.00f, 0.78f, 0.44f, 1f));
            if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 0.34f);
            if (mat.HasProperty("_InnerInkStrength")) mat.SetFloat("_InnerInkStrength", 0.22f);
            if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.09f, 1f));
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.020f);
            if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", 2.2f);
            if (mat.HasProperty("_PsxCrushScale")) mat.SetFloat("_PsxCrushScale", 0.085f);
            if (mat.HasProperty("_PsxGrimeStrength")) mat.SetFloat("_PsxGrimeStrength", 0.32f);
            return mat;
        }

        internal Material CreateUnlitFlashMaterial(string name)
        {
            return Paint(name, Color.white, unlit: true);
        }

        internal Material Paint(string name, Color color, bool unlit = false)
        {
            Shader shader = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"))
                : (Shader.Find("MotorBrawl/URP/CarToonOutline")
                    ?? Shader.Find("MotorBrawl/URP/WorldToonCel")
                    ?? Shader.Find("Universal Render Pipeline/Lit"));
            var paint = Own(new Material(shader ?? Shader.Find("Standard")) { name = name });
            paint.SetColor(paint.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", color);
            if (!unlit)
            {
                if (paint.HasProperty("_SunTint")) paint.SetColor("_SunTint", new Color(1.10f, 0.96f, 0.78f, 1f));
                if (paint.HasProperty("_ShadeColor")) paint.SetColor("_ShadeColor", new Color(0.44f, 0.36f, 0.66f, 1f));
                if (paint.HasProperty("_HighlightColor")) paint.SetColor("_HighlightColor", new Color(1.16f, 1.04f, 0.86f, 1f));
                if (paint.HasProperty("_OutlineColor")) paint.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.09f, 1f));
                if (paint.HasProperty("_OutlinePixels")) paint.SetFloat("_OutlinePixels", 2.2f);
                if (paint.HasProperty("_PsxCrushScale")) paint.SetFloat("_PsxCrushScale", 0.09f);
                if (paint.HasProperty("_PsxGrimeStrength")) paint.SetFloat("_PsxGrimeStrength", 0.28f);
            }
            return paint;
        }

        public void Dispose()
        {
            for (int i = _ownedAssets.Count - 1; i >= 0; i--)
            {
                if (Application.isPlaying) Object.Destroy(_ownedAssets[i]);
                else Object.DestroyImmediate(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
        }
    }

    internal sealed class ScrapGeometry
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<int> _indices = new List<int>();
        private readonly List<Vector2> _uv = new List<Vector2>();

        internal int VertexCount => _vertices.Count;

        private void Face(int color, Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
        {
            int start = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _indices.Add(start);
            _indices.Add(start + 1);
            _indices.Add(start + 2);
            if (d.HasValue)
            {
                _vertices.Add(d.Value);
                _indices.Add(start);
                _indices.Add(start + 2);
                _indices.Add(start + 3);
            }
            var uv = new Vector2((color % 8 + .5f) / 8f, (color / 8 + .5f) / 8f);
            while (_uv.Count < _vertices.Count) _uv.Add(uv);
        }

        internal void Box(int color, float x, float y, float z, float w, float h, float d,
            Quaternion? orientation = null, float roof = 1f)
        {
            Vector3 centre = new Vector3(x, y, z);
            Quaternion rotation = orientation ?? Quaternion.identity;
            Vector3 right = rotation * Vector3.right * (w * .5f);
            Vector3 up = rotation * Vector3.up * (h * .5f);
            Vector3 front = rotation * Vector3.forward * (d * .5f);
            Vector3 a = centre - up - right - front, b = centre - up + right - front;
            Vector3 c = centre - up + right + front, e = centre - up - right + front;
            Vector3 f = centre + up - (right + front) * roof, g = centre + up + (right - front) * roof;
            Vector3 j = centre + up + (right + front) * roof, k = centre + up + (front - right) * roof;
            Face(color, a, b, c, e);
            Face(color, f, k, j, g);
            Face(color, a, f, g, b);
            Face(color, b, g, j, c);
            Face(color, c, j, k, e);
            Face(color, e, k, f, a);
        }

        internal void Drum(int color, float x, float y, float z, float bottom, float top, float height,
            int sides, Quaternion? orientation = null, float bore = 0)
        {
            Quaternion rotation = orientation ?? Quaternion.identity;
            Vector3 half = rotation * Vector3.up * (height * .5f);
            Vector3 low = new Vector3(x, y, z) - half, high = low + 2 * half;
            Vector3 u = rotation * Vector3.right;
            for (int i = 1; i <= sides; i++)
            {
                float angle = 2f * Mathf.PI * i / sides;
                Vector3 v = rotation * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 a = low + bottom * u, b = low + bottom * v, c = high + top * v, d = high + top * u;
                Face(color, a, d, c, b);
                if (bore > 0)
                {
                    Vector3 p = low + bore * u, q = low + bore * v, r = high + bore * v, s = high + bore * u;
                    Face(color, p, q, r, s);
                    Face(color, p, a, b, q);
                    Face(color, s, r, c, d);
                }
                else
                {
                    Face(color, low, a, b);
                    Face(color, high, c, d);
                }
                u = v;
            }
        }

        internal Mesh Finish(string name, bool centre = false)
        {
            if (centre && _vertices.Count > 0)
            {
                var bounds = new Bounds(_vertices[0], Vector3.zero);
                foreach (Vector3 v in _vertices) bounds.Encapsulate(v);
                for (int i = 0; i < _vertices.Count; i++) _vertices[i] -= bounds.center;
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _vertices.Clear();
            _indices.Clear();
            _uv.Clear();
            return mesh;
        }
    }
}
