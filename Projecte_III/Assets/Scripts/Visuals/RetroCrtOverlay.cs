using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-095 (feature/newStyle): Subtle 1998 CRT scanlines, phosphor aperture grille, rolling VHS hum bar,
    /// and soft dark-purple glass corner vignette overlay (raycastTarget=false, zero gameplay obstruction,
    /// 1 statically cached material -> 0 leaks). Toggleable cleanly via F8 with VisualPolishManager.
    /// </summary>
    public sealed class RetroCrtOverlay : MonoBehaviour
    {
        public static RetroCrtOverlay Instance { get; private set; }

        private static Material _sharedCrtMat;

        private Canvas _canvas;
        private RawImage _overlayImg;

        public bool IsCrtVisible => _overlayImg != null && _overlayImg.enabled && gameObject.activeInHierarchy;

        public static RetroCrtOverlay EnsureAttached(Transform parent)
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("RetroCrtOverlay");
            if (parent != null) go.transform.SetParent(parent, false);
            return go.AddComponent<RetroCrtOverlay>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildOverlay();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildOverlay()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 999;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject imgObj = new GameObject("CrtScanlineQuad", typeof(RectTransform));
            imgObj.transform.SetParent(transform, false);
            RectTransform rt = imgObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _overlayImg = imgObj.AddComponent<RawImage>();
            _overlayImg.raycastTarget = false;
            _overlayImg.color = Color.white;
            _overlayImg.material = GetSharedCrtMaterial();
            _overlayImg.enabled = VisualPolishManager.EnhancedVisualsEnabled;
        }

        private void LateUpdate()
        {
            if (_overlayImg != null)
            {
                bool want = VisualPolishManager.EnhancedVisualsEnabled;
                if (_overlayImg.enabled != want)
                    _overlayImg.enabled = want;
            }
        }

        private static Material GetSharedCrtMaterial()
        {
            if (_sharedCrtMat != null) return _sharedCrtMat;
            Shader sh = Shader.Find("MotorBrawl/UI/RetroCrtOverlay");
            if (sh == null) return null;
            _sharedCrtMat = new Material(sh);
            _sharedCrtMat.name = "MB_RetroCrtOverlayMat";
            return _sharedCrtMat;
        }
    }
}
