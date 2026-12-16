using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Campaign
{
    /// <summary>
    /// F-074: Rare Team Fortress 2-style Unusual Hat Easter Egg in Campaign Road Mode (Levels 1 & 2).
    /// - Listens to GenerateNewTile.OnTileSpawned and rolls CampaignEngine.UnusualRoadEasterEggChancePerTile (8%).
    /// - When triggered, spawns a hovering, spinning 3D Unusual Hat pickup wreathed in TF2 Burning Flames
    ///   and Orbiting Violet/Cyan Stars particles cleanly over a lane on that road tile.
    /// - Only Player 1 (human) can collect it: permanently unlocks HatId.UnusualHat, immediately mounts
    ///   the flaming TF2 Unusual Hat on Player 1's car, bursts celebratory sparkles, and flashes a rare toast!
    /// - Owns and destroys every temporary Material / Canvas cleanly in OnDestroy (0 memory leaks).
    /// </summary>
    public class CampaignUnusualHatEasterEgg : MonoBehaviour
    {
        public static CampaignUnusualHatEasterEgg Instance { get; private set; }

        public bool HasSpawnedThisMatch { get; private set; }
        public bool WasCollectedThisMatch { get; private set; }
        public GameObject ActivePickup { get; private set; }

        private int _tilesObserved;
        private GameObject _toastCanvas;
        private readonly List<Object> _ownedAssets = new List<Object>();

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            GenerateNewTile.OnTileSpawned += HandleRoadTileSpawned;
        }

        private void OnDisable()
        {
            GenerateNewTile.OnTileSpawned -= HandleRoadTileSpawned;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (ActivePickup != null)
            {
                Destroy(ActivePickup);
                ActivePickup = null;
            }
            if (_toastCanvas != null) Destroy(_toastCanvas);
            for (int i = 0; i < _ownedAssets.Count; i++)
                if (_ownedAssets[i] != null) Destroy(_ownedAssets[i]);
            _ownedAssets.Clear();
        }

        private void HandleRoadTileSpawned(GameObject tileObj)
        {
            if (tileObj == null || !CampaignSession.IsActive) return;
            _tilesObserved++;

            // Give the player a moment past the opening pre-spawned tile
            if (_tilesObserved < 2) return;

            bool alreadyOwned = CosmeticProgressStore.Shared.IsUnlocked(HatId.UnusualHat);
            if (!CampaignEngine.RollUnusualHatEasterEgg(Random.value, HasSpawnedThisMatch, alreadyOwned))
                return;

            Vector3 spawnPos = ComputeRoadPickupPosition(tileObj);
            SpawnUnusualPickupAt(spawnPos, tileObj.transform);
        }

        /// <summary>
        /// Deterministic entry point (also used by PlayMode tests) to spawn the Unusual Hat pickup at a road point.
        /// </summary>
        public GameObject ForceSpawnAtPosition(Vector3 worldPos)
        {
            return SpawnUnusualPickupAt(worldPos, null);
        }

        private static Vector3 ComputeRoadPickupPosition(GameObject tileObj)
        {
            RoadData rd = tileObj.GetComponent<RoadData>();
            if (rd != null)
            {
                Transform cps = rd.GetCheckpoints();
                if (cps != null && cps.childCount > 0)
                {
                    Transform mid = cps.GetChild(cps.childCount / 2);
                    Vector3 lateral = mid.right * Random.Range(-3.2f, 3.2f);
                    return mid.position + lateral + Vector3.up * 1.55f;
                }
            }
            return tileObj.transform.position + Vector3.up * 1.55f;
        }

        private GameObject SpawnUnusualPickupAt(Vector3 worldPos, Transform parentTile)
        {
            if (ActivePickup != null) Destroy(ActivePickup);

            HasSpawnedThisMatch = true;
            GameObject root = new GameObject("UnusualHatEasterEggPickup");
            if (parentTile != null) root.transform.SetParent(parentTile, true);
            root.transform.position = worldPos;

            // 1. Sculpted 3D Unusual Hat visual rotating smoothly inside a glowing TF2 aura!
            GameObject hatHolder = new GameObject("UnusualPickupVisual");
            hatHolder.transform.SetParent(root.transform, false);
            hatHolder.transform.localScale = Vector3.one * 2.15f;

            Shader toonShader = Shader.Find("MotorBrawl/URP/CarToonOutline")
                ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? toonShader;

            Material plumMat = new Material(toonShader);
            plumMat.color = new Color(0.28f, 0.12f, 0.44f, 1f);
            if (plumMat.HasProperty("_BaseColor")) plumMat.SetColor("_BaseColor", plumMat.color);
            _ownedAssets.Add(plumMat);

            Material neonBandMat = new Material(unlitShader);
            neonBandMat.color = new Color(0.76f, 0.28f, 1.00f, 1f);
            if (neonBandMat.HasProperty("_BaseColor")) neonBandMat.SetColor("_BaseColor", neonBandMat.color);
            _ownedAssets.Add(neonBandMat);

            Material cyanGemMat = new Material(unlitShader);
            cyanGemMat.color = new Color(0.24f, 0.96f, 1.00f, 1f);
            if (cyanGemMat.HasProperty("_BaseColor")) cyanGemMat.SetColor("_BaseColor", cyanGemMat.color);
            _ownedAssets.Add(cyanGemMat);

            AttachSculptedPart(hatHolder.transform, "PickupBrim",
                CarHatMeshFactory.BuildLatheMesh("UnusualHatBrim", new[]
                {
                    new Vector2(0.27f, 0.01f), new Vector2(0.46f, 0.015f), new Vector2(0.55f, 0.09f),
                    new Vector2(0.48f, 0.095f), new Vector2(0.28f, 0.05f)
                }, 24), plumMat);
            AttachSculptedPart(hatHolder.transform, "PickupCrown",
                CarHatMeshFactory.BuildLatheMesh("UnusualHatCrown", new[]
                {
                    new Vector2(0.305f, 0.045f), new Vector2(0.295f, 0.25f),
                    new Vector2(0.26f, 0.48f), new Vector2(0.14f, 0.59f), new Vector2(0.002f, 0.58f)
                }, 24), plumMat);
            AttachSculptedPart(hatHolder.transform, "PickupBand",
                CarHatMeshFactory.BuildLatheMesh("UnusualHatBand", new[]
                {
                    new Vector2(0.312f, 0.088f), new Vector2(0.304f, 0.205f)
                }, 24, capBottom: false, capTop: false), neonBandMat);
            GameObject gemObj = AttachSculptedPart(hatHolder.transform, "PickupGem",
                CarHatMeshFactory.BuildFacetedGem("UnusualHatGem"), cyanGemMat);
            gemObj.transform.localPosition = new Vector3(0f, 0.15f, 0.33f);
            gemObj.transform.localScale = Vector3.one * 1.5f;

            // 2. Glowing purple-gold Unusual beacon ring on the road
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "UnusualBeaconRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, -1.35f, 0f);
            ring.transform.localScale = new Vector3(4.8f, 0.05f, 4.8f);
            Material ringMat = new Material(unlitShader);
            ringMat.color = new Color(0.74f, 0.26f, 1.00f, 0.65f);
            if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", ringMat.color);
            _ownedAssets.Add(ringMat);
            ring.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

            // 3. TF2 Unusual Burning Flames + Orbiting Stars particles around the hovering pickup!
            AddUnusualFx(root.transform, "PickupBurningFlamesFX",
                new Color(1.00f, 0.44f, 0.08f, 0.95f), new Color(1.00f, 0.90f, 0.20f, 0.98f), false, 24f);
            AddUnusualFx(root.transform, "PickupOrbitStarsFX",
                new Color(0.76f, 0.32f, 1.00f, 0.96f), new Color(0.24f, 0.94f, 1.00f, 0.98f), true, 16f);

            SphereCollider trig = root.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 3.2f;

            UnusualHatPickupBehaviour beh = root.AddComponent<UnusualHatPickupBehaviour>();
            beh.Initialize(this, hatHolder.transform);

            ActivePickup = root;
            return root;
        }

        private static GameObject AttachSculptedPart(Transform parent, string name, Mesh mesh, Material mat)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        private static void AddUnusualFx(Transform parent, string name, Color colA, Color colB, bool stars, float rate)
        {
            GameObject fx = new GameObject(name);
            fx.transform.SetParent(parent, false);
            ParticleSystem ps = fx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.78f);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.gravityModifier = -0.35f;
            main.maxParticles = 40;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 1.05f;

            var psr = fx.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = stars
                ? CartoonParticleMaterials.GetSparkBurstMaterial(name, Color.white, additive: true)
                : CartoonParticleMaterials.GetSoftOrbMaterial(name, Color.white, additive: true);
            ps.Play();
        }

        internal void NotifyCollectedByPlayer1(PlayerVehicleScript p1Vehicle)
        {
            if (WasCollectedThisMatch) return;
            WasCollectedThisMatch = true;

            CosmeticProgressStore.Shared.UnlockUnusualRoadEasterEggHat();
            CosmeticProgressStore.Shared.SetEquippedHat(0, HatId.UnusualHat);

            if (p1Vehicle != null)
            {
                CarHatAttachment hat = p1Vehicle.GetComponent<CarHatAttachment>()
                    ?? p1Vehicle.gameObject.AddComponent<CarHatAttachment>();
                hat.EquipHat(HatId.UnusualHat);
            }

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.45f);

            ShowRareUnusualToast();
        }

        private void ShowRareUnusualToast()
        {
            if (_toastCanvas != null) Destroy(_toastCanvas);
            CartoonUITheme.RefreshFontCache();

            _toastCanvas = new GameObject("UnusualHatFoundToastCanvas");
            Canvas canvas = _toastCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 29;
            CanvasScaler scaler = _toastCanvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject banner = new GameObject("UnusualFoundBanner");
            banner.transform.SetParent(_toastCanvas.transform, false);
            RectTransform rt = banner.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -86f);
            rt.sizeDelta = new Vector2(700f, 72f);
            Image bg = banner.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.RoyalPurple, pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // F-121: Cohesive 1998 retro cursed Unusual Hat toast with icon + RubikGlitch SDF-outlined display text!
            GameObject iconObj = new GameObject("UnusualToastIcon", typeof(RectTransform));
            iconObj.transform.SetParent(banner.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0.5f);
            iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(16f, 0f);
            iRt.sizeDelta = new Vector2(52f, 52f);
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.raycastTarget = false;
            iconImg.sprite = HatIconFactory.GetIcon(HatId.UnusualHat);
            CartoonUITheme.EnsurePreserveAspect(iconImg);

            string title = LocalizationManager.TranslateText("UNUSUAL HAT FOUND!!");
            TextMeshProUGUI txt = CartoonUITheme.CreateComicText("Label", banner.transform,
                Vector2.zero, Vector2.one, new Vector2(78f, 4f), new Vector2(-18f, -4f),
                title, 30f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            TMP_FontAsset glitchFont = CartoonUITheme.GetCursedDisplayFont();
            if (glitchFont != null) { txt.font = glitchFont; txt.fontStyle = FontStyles.Normal; }
            txt.enableWordWrapping = false;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 18f;
            txt.fontSizeMax = 30f;
            CartoonUITheme.ApplyCrispTextOutline(txt, outlineWidth: 0.28f, outlineColor: CartoonUITheme.InkNavy, withUnderlayShadow: true, faceDilate: 0.06f);
            Transform bBorder = banner.transform.Find("MB_ComicBorder");
            if (bBorder != null) bBorder.SetAsLastSibling();

            Destroy(_toastCanvas, 5.5f);
        }
    }

    public sealed class UnusualHatPickupBehaviour : MonoBehaviour
    {
        private CampaignUnusualHatEasterEgg _owner;
        private Transform _visual;
        private Vector3 _baseLocalPos;
        private bool _collected;

        // F-121: Crisp 1998 retro cursed ScreenSpaceOverlay on-map badge tracking the rare Unusual Hat pickup!
        private Canvas _badgeCanvas;
        private RectTransform _badgeCanvasRect;
        private RectTransform _badgeRt;
        private Image _badgeBg;
        private Image _badgeBorder;

        public RectTransform OnMapBadgeRect => _badgeRt;

        public void Initialize(CampaignUnusualHatEasterEgg owner, Transform visual)
        {
            _owner = owner;
            _visual = visual;
            _baseLocalPos = visual != null ? visual.localPosition : Vector3.zero;
            BuildOnMapBadge();
        }

        private void BuildOnMapBadge()
        {
            CartoonUITheme.RefreshFontCache();
            GameObject canvasObj = new GameObject("UnusualHatWorldBadgeCanvas");
            _badgeCanvas = canvasObj.AddComponent<Canvas>();
            _badgeCanvasRect = canvasObj.GetComponent<RectTransform>();
            _badgeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _badgeCanvas.sortingOrder = 41;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject pill = new GameObject("UnusualHatMapBadge", typeof(RectTransform));
            pill.transform.SetParent(canvasObj.transform, false);
            _badgeRt = pill.GetComponent<RectTransform>();
            _badgeRt.anchorMin = new Vector2(0.5f, 0.5f);
            _badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
            _badgeRt.pivot = new Vector2(0.5f, 0.0f);
            _badgeRt.sizeDelta = new Vector2(254f, 56f);

            _badgeBg = pill.AddComponent<Image>();
            _badgeBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(
                _badgeBg,
                CartoonUITheme.RoyalPurple,
                pill: false,
                shadowOffsetY: -6f,
                addInkBorder: true,
                borderColor: CartoonUITheme.SunGold);
            Transform borderT = pill.transform.Find("MB_ComicBorder");
            if (borderT != null) _badgeBorder = borderT.GetComponent<Image>();

            GameObject iconObj = new GameObject("UnusualBadgeIcon", typeof(RectTransform));
            iconObj.transform.SetParent(pill.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0.5f);
            iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(10f, 0f);
            iRt.sizeDelta = new Vector2(42f, 42f);
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.raycastTarget = false;
            iconImg.sprite = HatIconFactory.GetIcon(HatId.UnusualHat);
            CartoonUITheme.EnsurePreserveAspect(iconImg);

            TextMeshProUGUI lbl = CartoonUITheme.CreateComicText(
                "UnusualBadgeText", pill.transform,
                Vector2.zero, Vector2.one, new Vector2(56f, 2f), new Vector2(-10f, -2f),
                "UNUSUAL HAT!", 25f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);
            TMP_FontAsset glitchFont = CartoonUITheme.GetCursedDisplayFont();
            if (glitchFont != null) { lbl.font = glitchFont; lbl.fontStyle = FontStyles.Normal; }
            lbl.enableWordWrapping = false;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 17f;
            lbl.fontSizeMax = 25f;
            lbl.raycastTarget = false;
            CartoonUITheme.ApplyCrispTextOutline(lbl, outlineWidth: 0.28f, outlineColor: CartoonUITheme.InkNavy, withUnderlayShadow: true, faceDilate: 0.06f);

            if (borderT != null) borderT.SetAsLastSibling();
            _badgeCanvas.enabled = false;
        }

        private void Update()
        {
            if (_visual != null)
            {
                _visual.Rotate(Vector3.up, 110f * Time.deltaTime, Space.Self);
                _visual.localPosition = _baseLocalPos + new Vector3(0f, Mathf.Sin(Time.time * 4.2f) * 0.25f, 0f);
            }
            UpdateOnMapBadge();
        }

        private void UpdateOnMapBadge()
        {
            if (_badgeCanvas == null || _badgeRt == null) return;
            Camera cam = Camera.main;
            if (cam == null || _collected || SceneUIBeautifier.IsBlockingArenaModalOpen())
            {
                _badgeCanvas.enabled = false;
                return;
            }

            Vector3 vp = cam.WorldToViewportPoint(transform.position + Vector3.up * 1.95f);
            if (vp.z <= 0.1f || vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f)
            {
                _badgeCanvas.enabled = false;
                return;
            }

            RectTransform canvasRt = _badgeCanvasRect != null ? _badgeCanvasRect : _badgeCanvas.GetComponent<RectTransform>();
            Vector2 canvasSize = canvasRt != null && canvasRt.rect.size.x > 1f
                ? canvasRt.rect.size
                : new Vector2(1920f, 1080f);
            float halfW = canvasSize.x * 0.5f;
            float halfH = canvasSize.y * 0.5f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.5f);

            float px = Mathf.Clamp((vp.x - 0.5f) * canvasSize.x, -halfW + 135f, halfW - 135f);
            float py = Mathf.Clamp((vp.y - 0.5f) * canvasSize.y + 18f, -halfH + 24f, halfH - 80f);
            _badgeRt.anchoredPosition = new Vector2(px, py);
            _badgeRt.localScale = Vector3.one * (1.0f + 0.05f * pulse);
            _badgeRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 4.0f) * 2.0f);
            if (_badgeBorder != null)
                _badgeBorder.color = Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse * 0.7f);
            _badgeCanvas.enabled = true;
        }

        private void OnDestroy()
        {
            if (_badgeCanvas != null)
            {
                Destroy(_badgeCanvas.gameObject);
                _badgeCanvas = null;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_collected || other == null) return;
            PlayerVehicleScript pv = other.GetComponentInParent<PlayerVehicleScript>();
            if (pv == null || pv.iaEnabled || pv.playerNum != 0) return;

            _collected = true;
            if (_owner != null)
                _owner.NotifyCollectedByPlayer1(pv);
            Destroy(gameObject);
        }
    }
}
