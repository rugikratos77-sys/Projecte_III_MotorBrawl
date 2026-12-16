using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.CrownRush
{
    /// <summary>
    /// F-121 / F-122: Radiant 3D Golden Crown visual + razor-sharp 1998 PS1 retro cursed ScreenSpaceOverlay
    /// badge for Crown Rush mode.
    /// - When loose on the map: floats with a tall golden beacon pillar, high-contrast dark+gold ground ring,
    ///   and crisp retro "GRAB CROWN!" / "2X CROWN!" badge with Crown icon above the pixelation pass.
    /// - When carried: enlarged spinning 3D Crown + subtle golden carrier spotlight beam + high-contrast
    ///   dark-and-gold double ground ring + unmistakable glowing Crown badge stacked pixel-locked directly
    ///   above the carrier's P1..P4 overhead tag so the crown holder is spotted instantly on every arena!
    /// Zero leaked materials (destroys owned Materials and root Canvas cleanly in OnDestroy).
    /// </summary>
    public class CrownRushVisual : MonoBehaviour
    {
        public static CrownRushVisual ActiveInstance { get; private set; }

        private Transform _crownRig;
        private Transform _beaconPillar;
        private GameObject _groundAuraRoot;
        private Transform _groundRing;
        private Transform _groundOuterRing;
        private Material _ringMat;
        private Material _outerRingMat;
        private Material _beaconMat;
        private readonly System.Collections.Generic.List<Material> _ownedMaterials = new System.Collections.Generic.List<Material>();
        private static Material _sharedCrownBurstMat;
        private static Mesh _sharedOuterRingMesh;
        private static Mesh _sharedInnerRingMesh;
        private static readonly RaycastHit[] GroundHitsBuffer = new RaycastHit[8];
        private TextMeshPro _worldLabel;

        // F-121 / F-122: Crisp ScreenSpaceOverlay 1998 retro cursed badge (above RetroPixelatePass!)
        private Canvas _hudCanvas;
        private RectTransform _hudCanvasRect;
        private RectTransform _hudBadgeRect;
        private Image _hudBadgeBg;
        private Image _hudBadgeBorder;
        private Image _hudCrownIcon;
        private TextMeshProUGUI _hudBadgeText;
        private Transform _attachedCarRoot;
        private Transform _attachedChasis;
        private string _lastBadgeLabel;

        private bool _isAttached;
        private float _spinAngle;
        private float _stealFlashTimer;
        private Vector3 _looseBasePos;

        private static readonly Color GoldPrimary = new Color(1.00f, 0.86f, 0.14f, 1f);
        private static readonly Color GoldRim = new Color(0.96f, 0.64f, 0.08f, 1f);
        private static readonly Color RubyGem = new Color(0.95f, 0.14f, 0.24f, 1f);
        private static readonly Color SapphireGem = new Color(0.16f, 0.68f, 1.00f, 1f);
        private static readonly Color ShieldCyan = new Color(0.12f, 0.90f, 1.00f, 0.85f);
        private static readonly Color SprintGold = new Color(1.00f, 0.42f, 0.10f, 0.88f);

        public bool IsAttached => _isAttached;
        public Vector3 WorldPickupPosition => _isAttached ? transform.position : _looseBasePos;
        public RectTransform ScreenBadgeRect => _hudBadgeRect;
        public TextMeshProUGUI ScreenBadgeLabel => _hudBadgeText;

        public bool IsAttachedToCar(Transform carRoot)
        {
            if (!_isAttached || carRoot == null || _attachedCarRoot == null) return false;
            return _attachedCarRoot == carRoot || carRoot.IsChildOf(_attachedCarRoot) || _attachedCarRoot.IsChildOf(carRoot);
        }

        private void Awake()
        {
            ActiveInstance = this;
        }

        public static CrownRushVisual Create()
        {
            GameObject root = new GameObject("CrownRushGoldenCrown");
            CrownRushVisual visual = root.AddComponent<CrownRushVisual>();
            visual.BuildGeometry();
            return visual;
        }

        private void BuildGeometry()
        {
            CartoonUITheme.RefreshFontCache();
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

            // Tall translucent golden beacon pillar (ONLY shown when Crown is loose on the map; hidden when carried — F-136!)
            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "CrownBeaconPillar";
            DestroyImmediate(beacon.GetComponent<Collider>());
            beacon.transform.SetParent(transform, false);
            beacon.transform.localPosition = new Vector3(0f, 4.4f, 0f);
            beacon.transform.localScale = new Vector3(1.15f, 5.2f, 1.15f);
            _beaconPillar = beacon.transform;
            _beaconMat = new Material(unlitShader);
            SetTransparentMaterial(_beaconMat, new Color(1.00f, 0.84f, 0.18f, 0.24f));
            Renderer beaconRend = beacon.GetComponent<Renderer>();
            beaconRend.sharedMaterial = _beaconMat;
            beaconRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beaconRend.receiveShadows = false;

            // F-136: World-level hollow annular ground aura root (never tilts/clips with car chassis or casts shadows!)
            EnsureHollowRingMeshes();
            _groundAuraRoot = new GameObject("CrownGroundAuraRoot");

            GameObject outerRing = new GameObject("CrownGroundDarkHalo");
            outerRing.transform.SetParent(_groundAuraRoot.transform, false);
            outerRing.transform.localPosition = Vector3.zero;
            outerRing.transform.localRotation = Quaternion.identity;
            outerRing.transform.localScale = Vector3.one * 2.25f;
            outerRing.AddComponent<MeshFilter>().sharedMesh = _sharedOuterRingMesh;
            MeshRenderer outerMr = outerRing.AddComponent<MeshRenderer>();
            _outerRingMat = new Material(unlitShader);
            SetTransparentMaterial(_outerRingMat, new Color(0.05f, 0.015f, 0.14f, 0.82f));
            outerMr.sharedMaterial = _outerRingMat;
            outerMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outerMr.receiveShadows = false;
            _groundOuterRing = outerRing.transform;

            GameObject ring = new GameObject("CrownGroundAura");
            ring.transform.SetParent(_groundAuraRoot.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            ring.transform.localRotation = Quaternion.identity;
            ring.transform.localScale = Vector3.one * 2.25f;
            ring.AddComponent<MeshFilter>().sharedMesh = _sharedInnerRingMesh;
            MeshRenderer innerMr = ring.AddComponent<MeshRenderer>();
            _ringMat = new Material(unlitShader);
            SetTransparentMaterial(_ringMat, new Color(1.00f, 0.86f, 0.12f, 0.90f));
            innerMr.sharedMaterial = _ringMat;
            innerMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            innerMr.receiveShadows = false;
            _groundRing = ring.transform;
            _groundAuraRoot.SetActive(false);

            // World-space backup label (kept disabled so crisp ScreenSpaceOverlay retro badge renders with zero overlap!)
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
            _worldLabel.enabled = false;

            BuildScreenCrownOverlay();
        }

        /// <summary>
        /// F-121 / F-122: Builds a razor-sharp 1998 PS1 retro cursed ScreenSpaceOverlay Crown badge
        /// matching HotPotatoBombVisual's exact art kit (NavyPanel beveled card, glowing SunGold ink border,
        /// hard diagonal shadow, RoyalCrown icon medallion, and RubikGlitch SDF-outlined label).
        /// </summary>
        private void BuildScreenCrownOverlay()
        {
            GameObject canvasObj = new GameObject("CrownWorldBadgeCanvas");
            _hudCanvas = canvasObj.AddComponent<Canvas>();
            _hudCanvasRect = canvasObj.GetComponent<RectTransform>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 41;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject badgeObj = new GameObject("CrownStatusBadge", typeof(RectTransform));
            badgeObj.transform.SetParent(canvasObj.transform, false);
            _hudBadgeRect = badgeObj.GetComponent<RectTransform>();
            _hudBadgeRect.anchorMin = new Vector2(0.5f, 0.5f);
            _hudBadgeRect.anchorMax = new Vector2(0.5f, 0.5f);
            _hudBadgeRect.pivot = new Vector2(0.5f, 0.0f);
            _hudBadgeRect.sizeDelta = new Vector2(236f, 58f);

            _hudBadgeBg = badgeObj.AddComponent<Image>();
            _hudBadgeBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(
                _hudBadgeBg,
                CartoonUITheme.NavyPanel,
                pill: false,
                shadowOffsetY: -6f,
                addInkBorder: true,
                borderColor: CartoonUITheme.SunGold);
            Transform borderT = badgeObj.transform.Find("MB_ComicBorder");
            if (borderT != null) _hudBadgeBorder = borderT.GetComponent<Image>();

            // Crisp Royal Crown icon on the left side of the badge so the Crown carrier pops in 0.05s!
            GameObject iconObj = new GameObject("CrownBadgeIcon", typeof(RectTransform));
            iconObj.transform.SetParent(badgeObj.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0.5f);
            iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(10f, 0f);
            iRt.sizeDelta = new Vector2(44f, 44f);
            _hudCrownIcon = iconObj.AddComponent<Image>();
            _hudCrownIcon.raycastTarget = false;
            _hudCrownIcon.sprite = HatIconFactory.GetIcon(HatId.RoyalCrown);
            CartoonUITheme.EnsurePreserveAspect(_hudCrownIcon);

            _hudBadgeText = CartoonUITheme.CreateComicText(
                "CrownBadgeText", badgeObj.transform,
                Vector2.zero, Vector2.one, new Vector2(58f, 3f), new Vector2(-10f, -3f),
                "GRAB CROWN!", 26f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);
            TMP_FontAsset glitchFont = CartoonUITheme.GetCursedDisplayFont();
            if (glitchFont != null) { _hudBadgeText.font = glitchFont; _hudBadgeText.fontStyle = FontStyles.Normal; }
            _hudBadgeText.enableWordWrapping = false;
            _hudBadgeText.enableAutoSizing = true;
            _hudBadgeText.fontSizeMin = 17f;
            _hudBadgeText.fontSizeMax = 27f;
            _hudBadgeText.raycastTarget = false;
            CartoonUITheme.ApplyCrispTextOutline(
                _hudBadgeText,
                outlineWidth: 0.28f,
                outlineColor: CartoonUITheme.InkNavy,
                withUnderlayShadow: true,
                faceDilate: 0.06f);

            if (borderT != null) borderT.SetAsLastSibling();
            _hudCanvas.enabled = false;
        }

        private static void EnsureHollowRingMeshes()
        {
            if (_sharedOuterRingMesh == null)
                _sharedOuterRingMesh = BuildHollowRingMesh("MB_CrownOuterRingMesh", 0.70f, 1.02f, 40);
            if (_sharedInnerRingMesh == null)
                _sharedInnerRingMesh = BuildHollowRingMesh("MB_CrownInnerRingMesh", 0.76f, 0.96f, 40);
        }

        private static Mesh BuildHollowRingMesh(string meshName, float innerRadius, float outerRadius, int segments)
        {
            Mesh mesh = new Mesh { name = meshName };
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
            int vertCount = segments * 2;
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float frac = i / (float)segments;
                float angle = frac * Mathf.PI * 2f;
                float ca = Mathf.Cos(angle);
                float sa = Mathf.Sin(angle);

                int vi = i * 2;
                verts[vi] = new Vector3(ca * innerRadius, 0f, sa * innerRadius);
                verts[vi + 1] = new Vector3(ca * outerRadius, 0f, sa * outerRadius);
                norms[vi] = Vector3.up;
                norms[vi + 1] = Vector3.up;
                uvs[vi] = new Vector2(frac, 0f);
                uvs[vi + 1] = new Vector2(frac, 1f);

                int nextVi = ((i + 1) % segments) * 2;
                int ti = i * 6;
                // Clockwise viewed from +Y (since angle grows CCW in XZ) -> front-facing +Y upward normal!
                tris[ti] = vi;
                tris[ti + 1] = nextVi + 1;
                tris[ti + 2] = vi + 1;
                tris[ti + 3] = vi;
                tris[ti + 4] = nextVi;
                tris[ti + 5] = nextVi + 1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            SyncGroundAuraTransform();
            SyncScreenCrownBadgePosition();
        }

        private void SyncGroundAuraTransform()
        {
            if (_groundAuraRoot == null) return;
            if (!gameObject.activeInHierarchy)
            {
                if (_groundAuraRoot.activeSelf) _groundAuraRoot.SetActive(false);
                return;
            }

            if (_isAttached)
            {
                if (_attachedCarRoot == null || !_attachedCarRoot.gameObject.activeInHierarchy)
                {
                    if (_groundAuraRoot.activeSelf) _groundAuraRoot.SetActive(false);
                    return;
                }

                Transform centerRef = _attachedChasis != null ? _attachedChasis : _attachedCarRoot;
                Vector3 carPos = centerRef.position;
                if (carPos.y < -2.0f)
                {
                    if (_groundAuraRoot.activeSelf) _groundAuraRoot.SetActive(false);
                    return;
                }

                float ringY = carPos.y - 0.34f;
                Vector3 rayOrigin = new Vector3(carPos.x, carPos.y + 0.9f, carPos.z);
                int hitCount = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, GroundHitsBuffer, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float bestGroundY = float.NegativeInfinity;
                for (int i = 0; i < hitCount; i++)
                {
                    Transform ht = GroundHitsBuffer[i].transform;
                    if (ht == null) continue;
                    if (ht == _attachedCarRoot || ht.IsChildOf(_attachedCarRoot)) continue;
                    if (ht.GetComponentInParent<PlayerVehicleScript>() != null) continue;
                    if (GroundHitsBuffer[i].point.y > bestGroundY)
                        bestGroundY = GroundHitsBuffer[i].point.y;
                }
                if (bestGroundY > float.NegativeInfinity)
                    ringY = bestGroundY + 0.14f;

                if (!_groundAuraRoot.activeSelf) _groundAuraRoot.SetActive(true);
                _groundAuraRoot.transform.position = new Vector3(carPos.x, ringY, carPos.z);
                _groundAuraRoot.transform.rotation = Quaternion.identity;
            }
            else
            {
                if (!_groundAuraRoot.activeSelf) _groundAuraRoot.SetActive(true);
                _groundAuraRoot.transform.position = new Vector3(_looseBasePos.x, _looseBasePos.y + 0.14f, _looseBasePos.z);
                _groundAuraRoot.transform.rotation = Quaternion.identity;
            }
        }

        private void SyncScreenCrownBadgePosition()
        {
            if (_hudCanvas == null || _hudBadgeRect == null) return;
            if (!gameObject.activeInHierarchy || SceneUIBeautifier.IsBlockingArenaModalOpen())
            {
                _hudCanvas.enabled = false;
                return;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                _hudCanvas.enabled = false;
                return;
            }

            RectTransform canvasRt = _hudCanvasRect != null ? _hudCanvasRect : _hudCanvas.GetComponent<RectTransform>();
            Vector2 canvasSize = canvasRt != null && canvasRt.rect.size.x > 1f
                ? canvasRt.rect.size
                : new Vector2(1920f, 1080f);
            float halfW = canvasSize.x * 0.5f;
            float halfH = canvasSize.y * 0.5f;

            // F-122: When held by a player with an overhead P1..P4 tag (Derby / Toilet / Race), stack pixel-locked
            // directly ABOVE their P1..P4 tag (+8px gap) so anyone can spot the Crown holder immediately!
            if (_isAttached && _attachedCarRoot != null && OverheadPlayerTagHUD.Instance != null
                && OverheadPlayerTagHUD.Instance.TryGetTagAnchoredPosition(_attachedCarRoot, out Vector2 tagPos, out float tagHeight))
            {
                float pxAligned = Mathf.Clamp(tagPos.x, -halfW + 120f, halfW - 120f);
                float pyAligned = Mathf.Clamp(tagPos.y + tagHeight + 8f, -halfH + 24f, halfH - 80f);
                _hudBadgeRect.anchoredPosition = new Vector2(pxAligned, pyAligned);
                _hudCanvas.enabled = true;
                return;
            }

            Vector3 worldAnchor = _isAttached
                ? (transform.position + Vector3.up * 1.15f)
                : (transform.position + Vector3.up * 1.45f);
            Vector3 vp = cam.WorldToViewportPoint(worldAnchor);
            if (vp.z <= 0.1f)
            {
                _hudCanvas.enabled = false;
                return;
            }

            float px = Mathf.Clamp((vp.x - 0.5f) * canvasSize.x, -halfW + 130f, halfW - 130f);
            float py = Mathf.Clamp((vp.y - 0.5f) * canvasSize.y + (_isAttached ? 24f : 18f), -halfH + 24f, halfH - 80f);
            _hudBadgeRect.anchoredPosition = new Vector2(px, py);
            _hudCanvas.enabled = true;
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
            _attachedCarRoot = null;
            _attachedChasis = null;
            _looseBasePos = roadSurfacePos;
            transform.SetParent(null);
            transform.position = roadSurfacePos + Vector3.up * 1.45f;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one * 1.32f;
            if (_beaconPillar != null)
            {
                _beaconPillar.gameObject.SetActive(true);
                _beaconPillar.localPosition = new Vector3(0f, 4.4f, 0f);
                _beaconPillar.localScale = new Vector3(1.15f, 5.2f, 1.15f);
            }
            if (_groundOuterRing != null) _groundOuterRing.localScale = Vector3.one * 2.35f;
            if (_groundRing != null) _groundRing.localScale = Vector3.one * 2.35f;
            if (_worldLabel != null) _worldLabel.text = "GRAB CROWN!";
            if (_hudBadgeRect != null) _hudBadgeRect.sizeDelta = new Vector2(246f, 58f);
            gameObject.SetActive(true);
            SyncGroundAuraTransform();
            SyncScreenCrownBadgePosition();
        }

        public void AttachToCar(Transform vehicleTransform)
        {
            if (vehicleTransform == null)
            {
                _isAttached = false;
                _attachedCarRoot = null;
                _attachedChasis = null;
                if (_groundAuraRoot != null) _groundAuraRoot.SetActive(false);
                if (_hudCanvas != null) _hudCanvas.enabled = false;
                gameObject.SetActive(false);
                return;
            }

            _isAttached = true;
            _attachedCarRoot = vehicleTransform;
            _stealFlashTimer = 0.45f;

            Transform chasis = vehicleTransform.Find("vehicleChasis");
            _attachedChasis = chasis;
            Transform parentTarget = chasis != null ? chasis : vehicleTransform;
            transform.SetParent(parentTarget, false);
            // F-122: Enlarged radiant 3D Crown spinning clearly above the carrier car roof + hats
            transform.localPosition = new Vector3(0f, 3.35f, -0.10f);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * 1.52f;

            // F-136: Hide vertical beacon pillar when carried (in Road Mode it projected like a diagonal yellow tube over the road!)
            if (_beaconPillar != null)
                _beaconPillar.gameObject.SetActive(false);
            if (_groundOuterRing != null) _groundOuterRing.localScale = Vector3.one * 2.15f;
            if (_groundRing != null) _groundRing.localScale = Vector3.one * 2.15f;
            if (_hudBadgeRect != null) _hudBadgeRect.sizeDelta = new Vector2(198f, 56f);
            gameObject.SetActive(true);
            SyncGroundAuraTransform();
            SyncScreenCrownBadgePosition();
        }

        public void Hide()
        {
            _isAttached = false;
            _attachedCarRoot = null;
            _attachedChasis = null;
            transform.SetParent(null);
            if (_groundAuraRoot != null) _groundAuraRoot.SetActive(false);
            if (_hudCanvas != null) _hudCanvas.enabled = false;
            gameObject.SetActive(false);
        }

        public void UpdateAnimation(float dt, float stealCooldownRemaining, bool isDoublePoints)
        {
            if (!gameObject.activeSelf) return;

            _spinAngle += dt * (_isAttached ? 135f : 95f);
            float bob = Mathf.Sin(Time.unscaledTime * (_isAttached ? 5.2f : 3.6f)) * 0.18f;

            if (_stealFlashTimer > 0f)
                _stealFlashTimer = Mathf.Max(0f, _stealFlashTimer - dt);

            if (_crownRig != null)
            {
                _crownRig.localPosition = new Vector3(0f, bob, 0f);
                _crownRig.localRotation = Quaternion.Euler(0f, _spinAngle, Mathf.Sin(Time.unscaledTime * 3.1f) * 6f);
                float pop = 1f + _stealFlashTimer * 0.45f;
                _crownRig.localScale = Vector3.one * pop;
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (isDoublePoints ? 11f : 6.0f));
            bool shielded = _isAttached && (stealCooldownRemaining > 0f || _stealFlashTimer > 0f);

            if (_groundRing != null && _ringMat != null)
            {
                Color ringCol;
                if (shielded)
                    ringCol = ShieldCyan;
                else if (isDoublePoints)
                    ringCol = Color.Lerp(SprintGold, new Color(1f, 0.94f, 0.18f, 0.92f), pulse);
                else
                    ringCol = Color.Lerp(new Color(1f, 0.72f, 0.06f, 0.80f), new Color(1f, 0.95f, 0.22f, 0.94f), pulse);

                _ringMat.color = ringCol;
                if (_ringMat.HasProperty("_BaseColor")) _ringMat.SetColor("_BaseColor", ringCol);

                float baseRing = _isAttached ? 2.15f : 2.35f;
                float rScale = baseRing + pulse * 0.20f;
                _groundRing.localScale = Vector3.one * rScale;

                if (_groundOuterRing != null)
                    _groundOuterRing.localScale = Vector3.one * rScale;
            }

            if (_beaconPillar != null && _beaconPillar.gameObject.activeSelf && _beaconMat != null)
            {
                Color bCol = shielded
                    ? new Color(0.14f, 0.88f, 1.0f, Mathf.Lerp(0.14f, 0.28f, pulse))
                    : (isDoublePoints
                        ? new Color(1f, 0.56f, 0.10f, Mathf.Lerp(0.18f, 0.36f, pulse))
                        : new Color(1f, 0.86f, 0.16f, _isAttached ? Mathf.Lerp(0.14f, 0.28f, pulse) : Mathf.Lerp(0.16f, 0.32f, pulse)));
                _beaconMat.color = bCol;
                if (_beaconMat.HasProperty("_BaseColor")) _beaconMat.SetColor("_BaseColor", bCol);
            }

            string labelText = _isAttached
                ? (isDoublePoints ? "2X CROWN!" : "CROWN!")
                : (isDoublePoints ? "2X CROWN!" : "GRAB CROWN!");

            if (_lastBadgeLabel != labelText)
            {
                _lastBadgeLabel = labelText;
                if (_worldLabel != null)
                    _worldLabel.text = labelText;
                if (_hudBadgeText != null)
                    _hudBadgeText.text = labelText;
            }

            if (_hudBadgeText != null && _hudBadgeRect != null)
            {
                _hudBadgeText.color = shielded
                    ? CartoonUITheme.ArcadeBlue
                    : (isDoublePoints ? Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse) : CartoonUITheme.SunGold);

                if (_hudBadgeBg != null)
                {
                    _hudBadgeBg.color = _isAttached
                        ? (isDoublePoints
                            ? Color.Lerp(CartoonUITheme.HotOrange, CartoonUITheme.RoyalPurple, pulse)
                            : Color.Lerp(CartoonUITheme.RoyalPurpleDark, CartoonUITheme.NavyPanel, pulse * 0.6f))
                        : CartoonUITheme.NavyPanel;
                }
                if (_hudBadgeBorder != null)
                {
                    _hudBadgeBorder.color = shielded
                        ? CartoonUITheme.ArcadeBlue
                        : Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse * 0.65f);
                }

                float badgeScale = (isDoublePoints ? 1.06f : 1.0f) + 0.045f * pulse;
                _hudBadgeRect.localScale = Vector3.one * badgeScale;
                _hudBadgeRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 3.8f) * 1.8f);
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
            _sharedCrownBurstMat = MotorBrawl.Visuals.CartoonParticleMaterials.GetSparkBurstMaterial(
                "CrownBurst", Color.white, additive: true);
            renderer.sharedMaterial = _sharedCrownBurstMat;

            ps.Play();
            Destroy(fxObj, 2.0f);
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this) ActiveInstance = null;
            if (_groundAuraRoot != null)
            {
                Destroy(_groundAuraRoot);
                _groundAuraRoot = null;
            }
            if (_hudCanvas != null)
            {
                Destroy(_hudCanvas.gameObject);
                _hudCanvas = null;
            }
            if (_ringMat != null) Destroy(_ringMat);
            if (_outerRingMat != null) Destroy(_outerRingMat);
            if (_beaconMat != null) Destroy(_beaconMat);
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }
    }
}
