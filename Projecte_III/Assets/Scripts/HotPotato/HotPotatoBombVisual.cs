using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.HotPotato
{
    /// <summary>
    /// Procedural 3D bomb mounted above the current Hot Potato holder's car,
    /// including a pulsing danger aura, glowing fuse tip, oversized crisp screen-space countdown badge
    /// (F-110: razor-sharp above the pixelation pass and never occluded), world-space backup label,
    /// and an explosion particle burst on detonation.
    /// </summary>
    public class HotPotatoBombVisual : MonoBehaviour
    {
        private Transform _bombRoot;
        private Transform _attachedCarRoot;
        private Transform _bodySphere;
        private Transform _auraRing;
        private Renderer _bodyRenderer;
        private Renderer _sparkRenderer;
        private Renderer _auraRenderer;
        private TextMeshPro _timerLabel;
        private Canvas _hudCanvas;
        private RectTransform _hudCanvasRect;
        private RectTransform _hudBadgeRect;
        private Image _hudBadgeBg;
        private Image _hudBadgeBorder;
        private TextMeshProUGUI _hudTimerText;
        private string _lastFormattedTimer;
        private Material _bodyMat;
        private Material _collarMat;
        private Material _fuseMat;
        private Material _sparkMat;
        private Material _auraMat;
        private static Material _sharedBurstParticleMat;

        private float _pulsePhase;
        private float _passFlashTimer;
        private float _lastTimeRemaining = 10f;

        public RectTransform ScreenTimerBadgeRect => _hudBadgeRect;
        public TextMeshProUGUI ScreenTimerLabel => _hudTimerText;
        public float LastTimeRemaining => _lastTimeRemaining;

        private static readonly Color BodyBaseColor = new Color(0.12f, 0.12f, 0.16f, 1f);
        private static readonly Color BodyDangerColor = new Color(0.85f, 0.12f, 0.08f, 1f);
        private static readonly Color SparkSafeColor = new Color(1.0f, 0.65f, 0.1f, 1f);
        private static readonly Color SparkUrgentColor = new Color(1.0f, 0.15f, 0.05f, 1f);
        private static readonly Color CooldownColor = new Color(0.15f, 0.85f, 1.0f, 0.55f);

        public static HotPotatoBombVisual Create()
        {
            GameObject root = new GameObject("HotPotatoBombVisual");
            HotPotatoBombVisual visual = root.AddComponent<HotPotatoBombVisual>();
            visual.BuildGeometry();
            return visual;
        }

        private void BuildGeometry()
        {
            _bombRoot = new GameObject("BombRig").transform;
            _bombRoot.SetParent(transform, false);

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? litShader;

            // Main bomb sphere
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "BombBody";
            DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(_bombRoot, false);
            sphere.transform.localScale = Vector3.one * 0.95f;
            _bodySphere = sphere.transform;
            _bodyRenderer = sphere.GetComponent<Renderer>();
            _bodyMat = new Material(litShader);
            _bodyMat.color = BodyBaseColor;
            if (_bodyMat.HasProperty("_BaseColor")) _bodyMat.SetColor("_BaseColor", BodyBaseColor);
            if (_bodyMat.HasProperty("_Smoothness")) _bodyMat.SetFloat("_Smoothness", 0.65f);
            _bodyRenderer.sharedMaterial = _bodyMat;

            // Fuse collar
            GameObject collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            collar.name = "FuseCollar";
            DestroyImmediate(collar.GetComponent<Collider>());
            collar.transform.SetParent(_bodySphere, false);
            collar.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            collar.transform.localScale = new Vector3(0.35f, 0.16f, 0.35f);
            _collarMat = new Material(litShader);
            Color metalColor = new Color(0.55f, 0.55f, 0.62f, 1f);
            _collarMat.color = metalColor;
            if (_collarMat.HasProperty("_BaseColor")) _collarMat.SetColor("_BaseColor", metalColor);
            collar.GetComponent<Renderer>().sharedMaterial = _collarMat;

            // Fuse stem
            GameObject fuse = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fuse.name = "FuseStem";
            DestroyImmediate(fuse.GetComponent<Collider>());
            fuse.transform.SetParent(_bodySphere, false);
            fuse.transform.localPosition = new Vector3(0.1f, 0.78f, 0f);
            fuse.transform.localRotation = Quaternion.Euler(0f, 0f, -22f);
            fuse.transform.localScale = new Vector3(0.11f, 0.28f, 0.11f);
            _fuseMat = new Material(litShader);
            Color ropeColor = new Color(0.8f, 0.68f, 0.45f, 1f);
            _fuseMat.color = ropeColor;
            if (_fuseMat.HasProperty("_BaseColor")) _fuseMat.SetColor("_BaseColor", ropeColor);
            fuse.GetComponent<Renderer>().sharedMaterial = _fuseMat;

            // Glowing spark tip
            GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "FuseSpark";
            DestroyImmediate(spark.GetComponent<Collider>());
            spark.transform.SetParent(_bodySphere, false);
            spark.transform.localPosition = new Vector3(0.22f, 1.05f, 0f);
            spark.transform.localScale = Vector3.one * 0.28f;
            _sparkRenderer = spark.GetComponent<Renderer>();
            _sparkMat = new Material(unlitShader);
            _sparkMat.color = SparkSafeColor;
            if (_sparkMat.HasProperty("_BaseColor")) _sparkMat.SetColor("_BaseColor", SparkSafeColor);
            _sparkRenderer.sharedMaterial = _sparkMat;

            // Danger halo ring around car
            GameObject aura = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            aura.name = "DangerAura";
            DestroyImmediate(aura.GetComponent<Collider>());
            aura.transform.SetParent(_bombRoot, false);
            aura.transform.localPosition = new Vector3(0f, -2.4f, 0f);
            aura.transform.localScale = new Vector3(2.8f, 0.04f, 2.8f);
            _auraRing = aura.transform;
            _auraRenderer = aura.GetComponent<Renderer>();
            _auraMat = new Material(unlitShader);
            SetTransparentMaterial(_auraMat, new Color(1f, 0.35f, 0.05f, 0.35f));
            _auraRenderer.sharedMaterial = _auraMat;

            // World-space timer text above bomb (kept enlarged as 3D backup & test hook)
            GameObject textObj = new GameObject("BombTimerWorldText");
            textObj.transform.SetParent(_bombRoot, false);
            textObj.transform.localPosition = new Vector3(0f, 1.95f, 0f);
            _timerLabel = textObj.AddComponent<TextMeshPro>();
            _timerLabel.alignment = TextAlignmentOptions.Center;
            _timerLabel.fontSize = 14f;
            _timerLabel.fontStyle = FontStyles.Bold | FontStyles.Italic;
            _timerLabel.color = new Color(1f, 0.92f, 0.15f, 1f);
            _timerLabel.outlineWidth = 0.28f;
            _timerLabel.outlineColor = new Color32(10, 4, 24, 255);
            _timerLabel.text = "10.0";
            _timerLabel.enableWordWrapping = false;
            // Hide 3D text when crisp screen-space overlay badge is active so there is zero double-text overlap!
            _timerLabel.enabled = false;

            BuildScreenTimerOverlay();
        }

        /// <summary>
        /// F-110: Builds a large, high-contrast, razor-sharp 1998 arcade screen-space countdown badge
        /// that tracks right above the bomb car (never blurred by RetroPixelatePass, never occluded by roofs/hats/bridges).
        /// </summary>
        private void BuildScreenTimerOverlay()
        {
            // Keep BombTimerOverlayCanvas as a clean root Canvas (never parented under the 3D rotating car)
            // so its CanvasScaler (1920x1080) matches OverheadPlayerTagHUD pixel-for-pixel! Destroyed in OnDestroy().
            GameObject canvasObj = new GameObject("BombTimerOverlayCanvas");
            _hudCanvas = canvasObj.AddComponent<Canvas>();
            _hudCanvasRect = canvasObj.GetComponent<RectTransform>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // F-114: Render cleanly above OverheadPlayerTagHUD (sortingOrder 40) and float strictly above P1..P4
            _hudCanvas.sortingOrder = 42;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            GameObject badgeObj = new GameObject("BombTimerBadge", typeof(RectTransform));
            badgeObj.transform.SetParent(canvasObj.transform, false);
            _hudBadgeRect = badgeObj.GetComponent<RectTransform>();
            _hudBadgeRect.anchorMin = new Vector2(0.5f, 0.5f);
            _hudBadgeRect.anchorMax = new Vector2(0.5f, 0.5f);
            _hudBadgeRect.pivot = new Vector2(0.5f, 0.0f);
            _hudBadgeRect.sizeDelta = new Vector2(178f, 66f);

            _hudBadgeBg = badgeObj.AddComponent<Image>();
            _hudBadgeBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(_hudBadgeBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -6f,
                addInkBorder: true, borderColor: CartoonUITheme.SunGold);
            Transform borderT = badgeObj.transform.Find("MB_ComicBorder");
            if (borderT != null) _hudBadgeBorder = borderT.GetComponent<Image>();

            _hudTimerText = CartoonUITheme.CreateComicText(
                "BombCountdownValue", badgeObj.transform,
                Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -4f),
                "10.0s", 44f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);
            TMP_FontAsset bombFont = CartoonUITheme.GetCursedDisplayFont();
            if (bombFont != null) { _hudTimerText.font = bombFont; _hudTimerText.fontStyle = FontStyles.Normal; }
            _hudTimerText.enableWordWrapping = false;
            _hudTimerText.raycastTarget = false;
            CartoonUITheme.ApplyCrispTextOutline(
                _hudTimerText,
                outlineWidth: 0.28f,
                outlineColor: CartoonUITheme.InkNavy,
                withUnderlayShadow: true,
                faceDilate: 0.06f);

            if (borderT != null) borderT.SetAsLastSibling();
            _hudCanvas.enabled = false;
        }

        private void LateUpdate()
        {
            SyncScreenBadgePosition();
        }

        private void SyncScreenBadgePosition()
        {
            if (_hudCanvas == null || _hudBadgeRect == null) return;
            if (!gameObject.activeInHierarchy || _bombRoot == null || SceneUIBeautifier.IsBlockingArenaModalOpen())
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

            // F-114 / F-122: When OverheadPlayerTagHUD (P1..P4) is visible on this car (Derby, Toilet, Race),
            // align pixel-for-pixel on the exact same X and stack cleanly +8px strictly above the P1..P4 tag
            // (and +64px higher if the car also carries the Crown Rush Golden Crown badge)!
            if (OverheadPlayerTagHUD.Instance != null && _attachedCarRoot != null
                && OverheadPlayerTagHUD.Instance.TryGetTagAnchoredPosition(_attachedCarRoot, out Vector2 tagPos, out float tagHeight))
            {
                bool alsoHoldsCrown = MotorBrawl.CrownRush.CrownRushVisual.ActiveInstance != null
                    && MotorBrawl.CrownRush.CrownRushVisual.ActiveInstance.IsAttachedToCar(_attachedCarRoot);
                float extraCrownOffset = alsoHoldsCrown ? 64f : 0f;
                float pxAligned = Mathf.Clamp(tagPos.x, -halfW + 100f, halfW - 100f);
                float pyAligned = Mathf.Clamp(tagPos.y + tagHeight + 8f + extraCrownOffset, -halfH + 24f, halfH - 86f);
                _hudBadgeRect.anchoredPosition = new Vector2(pxAligned, pyAligned);
                _hudCanvas.enabled = true;
                return;
            }

            bool hasOverheadTag = MotorBrawl.Core.GameModeConfig.IsDerbyArena || OverheadPlayerTagHUD.Instance != null;
            Vector3 worldAnchor = (hasOverheadTag && _attachedCarRoot != null)
                ? (_attachedCarRoot.position + Vector3.up * OverheadPlayerTagHUD.TagAnchorWorldHeight)
                : (_bombRoot.position + Vector3.up * 1.15f);
            Vector3 vp = cam.WorldToViewportPoint(worldAnchor);
            if (vp.z <= 0.1f)
            {
                _hudCanvas.enabled = false;
                return;
            }

            float verticalLift = hasOverheadTag
                ? (OverheadPlayerTagHUD.TagBaseLiftPx + OverheadPlayerTagHUD.TagBoxHeightPx + 10f)
                : 22f;
            float px = Mathf.Clamp((vp.x - 0.5f) * canvasSize.x, -halfW + 100f, halfW - 100f);
            float py = Mathf.Clamp((vp.y - 0.5f) * canvasSize.y + verticalLift, -halfH + 24f, halfH - 86f);

            _hudBadgeRect.anchoredPosition = new Vector2(px, py);
            _hudCanvas.enabled = true;
        }

        private static void SetTransparentMaterial(Material mat, Color color)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f); // Transparent in URP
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

        public void AttachToCar(Transform vehicleTransform)
        {
            if (vehicleTransform == null)
            {
                _attachedCarRoot = null;
                if (_hudCanvas != null) _hudCanvas.enabled = false;
                gameObject.SetActive(false);
                return;
            }

            _attachedCarRoot = vehicleTransform;
            Transform chasis = vehicleTransform.Find("vehicleChasis");
            Transform parentTarget = chasis != null ? chasis : vehicleTransform;
            transform.SetParent(parentTarget, false);
            // Float cleanly above the car roof + any equipped cosmetic hat
            transform.localPosition = new Vector3(0f, 3.05f, -0.15f);
            transform.localRotation = Quaternion.identity;
            gameObject.SetActive(true);
            _passFlashTimer = 0.45f;
        }

        public void Detach()
        {
            _attachedCarRoot = null;
            transform.SetParent(null);
            if (_hudCanvas != null) _hudCanvas.enabled = false;
            gameObject.SetActive(false);
        }

        public void UpdateState(float timeRemaining, float totalDuration, float passCooldownRemaining)
        {
            if (!gameObject.activeSelf) return;

            float normalized = totalDuration > 0f ? Mathf.Clamp01(timeRemaining / totalDuration) : 0f;
            float urgency = 1f - normalized;
            float pulseFreq = Mathf.Lerp(3.5f, 18f, urgency * urgency);
            _pulsePhase += Time.deltaTime * pulseFreq;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_pulsePhase);

            if (_passFlashTimer > 0f)
                _passFlashTimer -= Time.deltaTime;

            float scaleBoost = Mathf.Lerp(0.08f, 0.34f, urgency) * pulse;
            if (_bodySphere != null)
            {
                _bodySphere.localScale = Vector3.one * (0.95f + scaleBoost);
                _bodySphere.localPosition = new Vector3(0f, Mathf.Sin(_pulsePhase * 0.5f) * 0.12f, 0f);
            }

            Color bodyColor = Color.Lerp(BodyBaseColor, BodyDangerColor, pulse * Mathf.Lerp(0.25f, 1f, urgency));
            if (_bodyMat != null)
            {
                _bodyMat.color = bodyColor;
                if (_bodyMat.HasProperty("_BaseColor")) _bodyMat.SetColor("_BaseColor", bodyColor);
            }

            Color sparkColor = Color.Lerp(SparkSafeColor, SparkUrgentColor, urgency);
            if (_sparkMat != null)
            {
                _sparkMat.color = sparkColor;
                if (_sparkMat.HasProperty("_BaseColor")) _sparkMat.SetColor("_BaseColor", sparkColor);
            }

            if (_auraMat != null && _auraRing != null)
            {
                Color auraCol = passCooldownRemaining > 0f || _passFlashTimer > 0f
                    ? CooldownColor
                    : new Color(1f, Mathf.Lerp(0.45f, 0.08f, urgency), 0.05f, Mathf.Lerp(0.22f, 0.58f, pulse));
                _auraMat.color = auraCol;
                if (_auraMat.HasProperty("_BaseColor")) _auraMat.SetColor("_BaseColor", auraCol);
                float ringScale = 2.6f + 0.45f * pulse;
                _auraRing.localScale = new Vector3(ringScale, 0.04f, ringScale);
            }

            _lastTimeRemaining = timeRemaining;
            bool urgent = timeRemaining <= 3.5f;
            string formatted = urgent ? (timeRemaining.ToString("0.0") + "!") : (timeRemaining.ToString("0.0") + "s");
            bool textChanged = _lastFormattedTimer != formatted;
            if (textChanged) _lastFormattedTimer = formatted;

            if (_timerLabel != null)
            {
                if (textChanged) _timerLabel.text = formatted;
                _timerLabel.color = urgent
                    ? Color.Lerp(Color.yellow, Color.red, pulse)
                    : new Color(1f, 0.92f, 0.25f, 1f);

                if (_timerLabel.enabled)
                {
                    Camera cam = Camera.main;
                    if (cam != null)
                        _timerLabel.transform.rotation = Quaternion.LookRotation(_timerLabel.transform.position - cam.transform.position);
                }
            }

            if (_hudTimerText != null && _hudBadgeRect != null)
            {
                if (textChanged) _hudTimerText.text = formatted;
                _hudTimerText.fontSize = urgent ? 48f : 42f;
                _hudTimerText.color = urgent
                    ? Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse)
                    : CartoonUITheme.SunGold;

                if (_hudBadgeBg != null)
                {
                    _hudBadgeBg.color = urgent
                        ? Color.Lerp(CartoonUITheme.HotCrimson, new Color(0.55f, 0.04f, 0.14f, 0.98f), pulse)
                        : CartoonUITheme.NavyPanel;
                }
                if (_hudBadgeBorder != null)
                {
                    _hudBadgeBorder.color = urgent
                        ? Color.Lerp(CartoonUITheme.SunGold, Color.white, pulse)
                        : (passCooldownRemaining > 0f ? CartoonUITheme.ArcadeBlue : CartoonUITheme.HotOrange);
                }

                float badgeScale = urgent ? (1.08f + 0.16f * pulse) : (1.0f + 0.04f * pulse);
                _hudBadgeRect.localScale = Vector3.one * badgeScale;
                _hudBadgeRect.localRotation = Quaternion.Euler(0f, 0f, urgent ? Mathf.Sin(_pulsePhase * 1.4f) * 4.5f : -1.5f);
            }
        }

        public static void SpawnExplosionBurst(Vector3 worldPos)
        {
            GameObject fxObj = new GameObject("HotPotatoExplosionFX");
            fxObj.transform.position = worldPos + Vector3.up * 1.2f;

            ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.8f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.85f, 0.15f, 1f),
                new Color(1f, 0.18f, 0.05f, 1f));
            main.gravityModifier = 0.6f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 55) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.6f;

            var renderer = fxObj.GetComponent<ParticleSystemRenderer>();
            _sharedBurstParticleMat = MotorBrawl.Visuals.CartoonParticleMaterials.GetSparkBurstMaterial(
                "HotPotatoExplosion", new Color(1f, 0.75f, 0.35f, 1f), additive: true);
            renderer.sharedMaterial = _sharedBurstParticleMat;

            ps.Play();
            Destroy(fxObj, 2.5f);
        }

        private void OnDestroy()
        {
            if (_hudCanvas != null)
            {
                Destroy(_hudCanvas.gameObject);
                _hudCanvas = null;
            }
            if (_bodyMat != null) Destroy(_bodyMat);
            if (_collarMat != null) Destroy(_collarMat);
            if (_fuseMat != null) Destroy(_fuseMat);
            if (_sparkMat != null) Destroy(_sparkMat);
            if (_auraMat != null) Destroy(_auraMat);
        }
    }
}
