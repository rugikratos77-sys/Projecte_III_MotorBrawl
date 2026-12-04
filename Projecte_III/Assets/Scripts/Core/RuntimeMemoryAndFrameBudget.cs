using System;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Core
{
    /// <summary>
    /// Enforces a strict low-memory (< 1 GB) and capped frame-rate runtime budget across macOS/desktop builds:
    /// - Prevents unbounded 700+ FPS CPU/GPU churn (60 FPS focused, 30 FPS unfocused for dual-instance online testing).
    /// - Tunes texture mipmap streaming & async upload buffer sizes for lean unified memory usage.
    /// - Periodically monitors Unity native + managed memory and runs non-blocking asset cleanup if
    ///   usage ever approaches the soft threshold, keeping total footprint comfortably under 1 GB.
    /// </summary>
    public class RuntimeMemoryAndFrameBudget : MonoBehaviour
    {
        public const int FocusedTargetFps = 60;
        public const int BackgroundTargetFps = 30;
        public const float SoftCleanupThresholdMB = 480f;
        public const float HardBudgetLimitMB = 768f;
        private const float PollIntervalSeconds = 10f;
        private const float MinCleanupIntervalSeconds = 25f;

        public static RuntimeMemoryAndFrameBudget Instance { get; private set; }

        private float _pollTimer;
        private float _lastCleanupRealtime = -999f;
        private AsyncOperation _activeUnloadOp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            EnsureActive();
        }

        public static RuntimeMemoryAndFrameBudget EnsureActive()
        {
            if (Instance != null) return Instance;

            GameObject go = new GameObject("RuntimeMemoryAndFrameBudget");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<RuntimeMemoryAndFrameBudget>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            ApplyLowMemoryQualityBudget();
            ApplyFrameRateBudget(Application.isFocused);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (Instance == this)
                Instance = null;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            ApplyFrameRateBudget(hasFocus);
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            ApplyFrameRateBudget(!pauseStatus && Application.isFocused);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyFrameRateBudget(Application.isFocused);
            // Release orphaned scene assets cleanly after every scene transition
            TriggerSoftCleanupIfReady(force: true);
        }

        private static void ApplyLowMemoryQualityBudget()
        {
            // Keep VSync on and texture streaming/async upload buffers lean so resident RAM stays well below 1 GB
            QualitySettings.vSyncCount = 1;
            QualitySettings.asyncUploadBufferSize = 8;
            QualitySettings.asyncUploadTimeSlice = 2;
            QualitySettings.streamingMipmapsActive = true;
            QualitySettings.streamingMipmapsMemoryBudget = 256f;
        }

        public static void ApplyFrameRateBudget(bool focused)
        {
            if (Application.isBatchMode)
                return;

            QualitySettings.vSyncCount = focused ? 1 : 0;
            Application.targetFrameRate = focused ? FocusedTargetFps : BackgroundTargetFps;
        }

        public static float GetCurrentAllocatedMegabytes()
        {
            long unityBytes = Profiler.GetTotalAllocatedMemoryLong();
            long monoBytes = Profiler.GetMonoUsedSizeLong();
            // Total allocated memory already encompasses native + managed heaps in Unity, take max as safe floor
            long bytes = Math.Max(unityBytes, monoBytes);
            return bytes / (1024f * 1024f);
        }

        private void Update()
        {
            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer < PollIntervalSeconds)
                return;

            _pollTimer = 0f;
            float allocatedMb = GetCurrentAllocatedMegabytes();
            if (allocatedMb >= HardBudgetLimitMB)
            {
                Debug.LogWarning($"[MemoryBudget] Allocated memory reached {allocatedMb:0.1f} MB (hard guard {HardBudgetLimitMB:0} MB). Forcing asset & GC cleanup.");
                TriggerSoftCleanupIfReady(force: true);
            }
            else if (allocatedMb >= SoftCleanupThresholdMB)
            {
                TriggerSoftCleanupIfReady(force: false);
            }
        }

        public void TriggerSoftCleanupIfReady(bool force)
        {
            if (_activeUnloadOp != null && !_activeUnloadOp.isDone)
                return;

            float now = Time.realtimeSinceStartup;
            if (!force && (now - _lastCleanupRealtime) < MinCleanupIntervalSeconds)
                return;

            _lastCleanupRealtime = now;
            _activeUnloadOp = Resources.UnloadUnusedAssets();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
        }
    }
}
