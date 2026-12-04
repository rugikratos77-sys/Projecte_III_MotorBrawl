using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// Configures lightweight URP post-processing (Bloom, ACES Tonemapping, Color Adjustments, Vignette)
    /// and attaches CarToonStylizer to all player vehicles. Keeps GPU overhead low for 4 local players.
    /// Press F8 in-game to toggle Enhanced Visuals on/off for quick A/B comparison.
    /// </summary>
    public class VisualPolishManager : MonoBehaviour
    {
        private const string PrefEnhancedVisuals = "MotorBrawl_EnhancedVisuals";

        public static VisualPolishManager Instance { get; private set; }

        private static bool _loadedPref;
        private static bool _enhancedVisualsEnabled = true;

        public static bool EnhancedVisualsEnabled
        {
            get
            {
                if (!_loadedPref)
                {
                    _loadedPref = true;
                    _enhancedVisualsEnabled = PlayerPrefs.GetInt(PrefEnhancedVisuals, 1) != 0;
                }
                return _enhancedVisualsEnabled;
            }
            set
            {
                _loadedPref = true;
                _enhancedVisualsEnabled = value;
                PlayerPrefs.SetInt(PrefEnhancedVisuals, value ? 1 : 0);
                PlayerPrefs.Save();
                if (Instance != null)
                    Instance.ApplyPostProcessingState();
            }
        }

        public Volume GlobalVolume { get; private set; }
        public VolumeProfile RuntimeProfile { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            SetupUrpPostProcessing();
            AttachStylizersToVehicles();
            ApplyPostProcessingState();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (RuntimeProfile != null) Destroy(RuntimeProfile);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                EnhancedVisualsEnabled = !EnhancedVisualsEnabled;
                Debug.Log($"[VisualPolish] Enhanced Visuals {(EnhancedVisualsEnabled ? "ENABLED" : "DISABLED")}");
            }
        }

        private void SetupUrpPostProcessing()
        {
            // Enable post-processing on all active cameras in the scene
            Camera[] cameras = FindObjectsOfType<Camera>(true);
            foreach (Camera cam in cameras)
            {
                if (cam == null) continue;
                var camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                }
            }

            // Build a lightweight global URP Volume profile tuned for bright arcade party visuals
            GameObject volObj = new GameObject("MotorBrawlPostProcessVolume");
            volObj.transform.SetParent(transform, false);
            GlobalVolume = volObj.AddComponent<Volume>();
            GlobalVolume.isGlobal = true;
            GlobalVolume.priority = 10f;

            RuntimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();

            Bloom bloom = RuntimeProfile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.62f);
            bloom.highQualityFiltering.Override(false); // Fast mobile/arcade bloom for 4 local players

            Tonemapping tonemap = RuntimeProfile.Add<Tonemapping>(true);
            tonemap.mode.Override(TonemappingMode.ACES);

            ColorAdjustments colorAdj = RuntimeProfile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.08f);
            colorAdj.contrast.Override(8f);
            colorAdj.saturation.Override(14f);

            Vignette vignette = RuntimeProfile.Add<Vignette>(true);
            vignette.intensity.Override(0.15f);
            vignette.smoothness.Override(0.45f);

            GlobalVolume.profile = RuntimeProfile;
        }

        public void AttachStylizersToVehicles()
        {
            VehicleTriggerAndCollisionEvents[] vehicles = FindObjectsOfType<VehicleTriggerAndCollisionEvents>(true);
            foreach (var v in vehicles)
            {
                if (v == null) continue;
                if (v.GetComponent<CarToonStylizer>() == null)
                    v.gameObject.AddComponent<CarToonStylizer>();
            }
        }

        private void ApplyPostProcessingState()
        {
            if (GlobalVolume != null)
                GlobalVolume.enabled = EnhancedVisualsEnabled;
        }
    }
}
