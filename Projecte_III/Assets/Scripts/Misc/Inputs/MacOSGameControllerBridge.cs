#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MotorBrawl.Inputs
{
    /// <summary>
    /// Bridges Apple GameController.framework (GCController) devices into Unity's Input System
    /// as full Gamepad devices on macOS. Fixes USB-C / Bluetooth Xbox Series X|S controllers
    /// claimed by macOS DriverKit (com.apple.gamecontroller.driver.XboxGamepad) that Unity 2022.3's
    /// IOHIDManager backend does not enumerate.
    /// F-268 (#4): Maps each GCController by its stable native identity (pointer ID) instead of
    /// shifting array indices, and matches native Unity Gamepads by controller family/name so
    /// unplugging P1 NEVER moves P2 onto P1's car and mixed DualSense + Xbox setups never duplicate!
    /// </summary>
    public class MacOSGameControllerBridge : MonoBehaviour
    {
        private const string NativeLib = "MotorBrawlGCBridge";
        private const int MaxGcControllers = 8;

        [StructLayout(LayoutKind.Sequential)]
        private struct MBGCState
        {
            public int connected;
            public float leftX;
            public float leftY;
            public float rightX;
            public float rightY;
            public float leftTrigger;
            public float rightTrigger;
            public uint buttonsMask;
        }

        [DllImport(NativeLib)]
        private static extern void MBGC_Initialize();

        [DllImport(NativeLib)]
        private static extern int MBGC_GetControllerIds([Out] ulong[] outIds, int maxCount);

        [DllImport(NativeLib)]
        private static extern int MBGC_GetControllerNameById(ulong controllerId, StringBuilder buffer, int bufferSize);

        [DllImport(NativeLib)]
        private static extern int MBGC_PollControllerById(ulong controllerId, out MBGCState outState);

        private static MacOSGameControllerBridge _instance;
        private readonly Dictionary<ulong, Gamepad> _bridgedById = new Dictionary<ulong, Gamepad>();
        private readonly HashSet<Gamepad> _bridgedSet = new HashSet<Gamepad>();
        private readonly ulong[] _idBuffer = new ulong[MaxGcControllers];
        private readonly List<ulong> _liveIds = new List<ulong>(MaxGcControllers);
        private readonly List<ulong> _staleIds = new List<ulong>(MaxGcControllers);
        private readonly List<string> _nativeNames = new List<string>(8);
        private readonly List<bool> _nativeMatched = new List<bool>(8);
        private readonly StringBuilder _nameBuf = new StringBuilder(128);
        private readonly List<ulong> _gcIdList = new List<ulong>(MaxGcControllers);
        private readonly List<string> _gcNameList = new List<string>(MaxGcControllers);
        private int _nextVirtualSerial;
        private int _initFrame = -1;
        private bool _nativeAvailable = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Application.isBatchMode) return;
            if (_instance != null) return;

            GameObject go = new GameObject("MacOSGameControllerBridge");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MacOSGameControllerBridge>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);

            try
            {
                MBGC_Initialize();
            }
            catch (Exception ex)
            {
                _nativeAvailable = false;
                Debug.LogWarning($"[MacOSGameControllerBridge] Native bridge unavailable: {ex.Message}");
                return;
            }

            _initFrame = Time.frameCount;
            UnityEngine.InputSystem.InputSystem.onBeforeUpdate += PollControllers;
        }

        private void OnDestroy()
        {
            UnityEngine.InputSystem.InputSystem.onBeforeUpdate -= PollControllers;
            RemoveAllBridgedGamepads();
            if (_instance == this) _instance = null;
        }

        private static string ClassifyControllerFamily(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "";
            string n = rawName.ToLowerInvariant();
            if (n.Contains("dualsense") || n.Contains("dualshock") || n.Contains("playstation") || n.Contains("ps4") || n.Contains("ps5") || n.Contains("sony"))
                return "playstation";
            if (n.Contains("xbox") || n.Contains("microsoft"))
                return "xbox";
            if (n.Contains("switch") || n.Contains("pro controller") || n.Contains("joy-con") || n.Contains("nintendo"))
                return "nintendo";
            return n;
        }

        private static bool DoesGcNameMatchNative(string gcName, IReadOnlyList<string> nativeNames, bool[] nativeMatched)
        {
            string gcFamily = ClassifyControllerFamily(gcName);
            // 1. Exact controller family match against an unmatched native Unity Gamepad
            if (!string.IsNullOrEmpty(gcFamily))
            {
                for (int i = 0; i < nativeNames.Count; i++)
                {
                    if (nativeMatched[i]) continue;
                    string natFamily = ClassifyControllerFamily(nativeNames[i]);
                    if (!string.IsNullOrEmpty(natFamily) && natFamily == gcFamily)
                    {
                        nativeMatched[i] = true;
                        return true;
                    }
                }
            }
            // 2. Fallback: substring match on vendor/display name
            if (!string.IsNullOrEmpty(gcName))
            {
                string lowGc = gcName.ToLowerInvariant();
                for (int i = 0; i < nativeNames.Count; i++)
                {
                    if (nativeMatched[i]) continue;
                    string lowNat = nativeNames[i].ToLowerInvariant();
                    if (lowNat.Contains(lowGc) || lowGc.Contains(lowNat))
                    {
                        nativeMatched[i] = true;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// F-270: Pure deterministic deduplication selector ensuring total bridged + native Unity Gamepads
        /// NEVER exceeds the physical macOS GCController count (eliminates 1 controller -> 2 players bug!)
        /// while preserving stable pointer IDs across disconnects for multi-Xbox setups.
        /// </summary>
        public static void ComputeBridgedIds(
            IReadOnlyList<ulong> gcIds,
            IReadOnlyList<string> gcNames,
            IReadOnlyList<string> nativeNames,
            ICollection<ulong> existingBridgedIds,
            List<ulong> outLiveIds)
        {
            outLiveIds.Clear();
            if (gcIds == null || gcIds.Count == 0) return;

            int nativeCount = nativeNames != null ? nativeNames.Count : 0;
            int maxAllowedBridged = Mathf.Max(0, gcIds.Count - nativeCount);
            if (maxAllowedBridged == 0)
                return;

            bool[] nativeMatched = nativeCount > 0 ? new bool[nativeCount] : Array.Empty<bool>();
            bool[] gcHandledNatively = new bool[gcIds.Count];

            // Pass 1: Identify every GCController that Unity ALREADY enumerates natively (even if previously bridged!)
            if (nativeCount > 0)
            {
                for (int i = 0; i < gcIds.Count; i++)
                {
                    string name = (gcNames != null && i < gcNames.Count) ? gcNames[i] : "";
                    if (DoesGcNameMatchNative(name, nativeNames, nativeMatched))
                        gcHandledNatively[i] = true;
                }
            }

            // Pass 2: Preserve already-bridged unmatched IDs first so unplugging P1 NEVER swaps P2 onto P1's car
            if (existingBridgedIds != null)
            {
                for (int i = 0; i < gcIds.Count && outLiveIds.Count < maxAllowedBridged; i++)
                {
                    ulong id = gcIds[i];
                    if (id == 0 || gcHandledNatively[i]) continue;
                    if (existingBridgedIds.Contains(id) && !outLiveIds.Contains(id))
                        outLiveIds.Add(id);
                }
            }

            // Pass 3: Fill any remaining unmatched slots up to the strict physical cap maxAllowedBridged
            for (int i = 0; i < gcIds.Count && outLiveIds.Count < maxAllowedBridged; i++)
            {
                ulong id = gcIds[i];
                if (id == 0 || gcHandledNatively[i]) continue;
                if (!outLiveIds.Contains(id))
                    outLiveIds.Add(id);
            }
        }

        private void PollControllers()
        {
            if (!_nativeAvailable) return;

            int gcCount;
            try
            {
                gcCount = MBGC_GetControllerIds(_idBuffer, MaxGcControllers);
            }
            catch (Exception ex)
            {
                _nativeAvailable = false;
                Debug.LogWarning($"[MacOSGameControllerBridge] Poll failed: {ex.Message}");
                return;
            }

            // 1. Prune any externally removed virtual gamepads
            _staleIds.Clear();
            foreach (var kv in _bridgedById)
            {
                if (kv.Value == null || !kv.Value.added)
                    _staleIds.Add(kv.Key);
            }
            for (int i = 0; i < _staleIds.Count; i++)
            {
                if (_bridgedById.TryGetValue(_staleIds[i], out Gamepad dead))
                    _bridgedSet.Remove(dead);
                _bridgedById.Remove(_staleIds[i]);
            }

            // 2. Collect native (non-bridged) Unity Gamepads so we never duplicate a controller Unity already reads natively
            _nativeNames.Clear();
            _nativeMatched.Clear();
            foreach (Gamepad gp in Gamepad.all)
            {
                if (gp == null || _bridgedSet.Contains(gp)) continue;
                string desc = $"{gp.displayName} {gp.name} {gp.description.manufacturer} {gp.description.product}";
                _nativeNames.Add(desc);
                _nativeMatched.Add(false);
            }

            // 3. Collect all live macOS GCController IDs & names and compute exact deduplicated bridge set
            _gcIdList.Clear();
            _gcNameList.Clear();
            for (int i = 0; i < gcCount; i++)
            {
                ulong gcId = _idBuffer[i];
                if (gcId == 0) continue;
                string ctrlName = "Xbox / GameController";
                _nameBuf.Clear();
                try
                {
                    if (MBGC_GetControllerNameById(gcId, _nameBuf, _nameBuf.Capacity) != 0 && _nameBuf.Length > 0)
                        ctrlName = _nameBuf.ToString();
                }
                catch { }
                _gcIdList.Add(gcId);
                _gcNameList.Add(ctrlName);
            }

            ComputeBridgedIds(_gcIdList, _gcNameList, _nativeNames, _bridgedById.Keys, _liveIds);

            // 4. Remove disconnected OR newly native-duplicated bridged Gamepads immediately!
            _staleIds.Clear();
            foreach (var kv in _bridgedById)
            {
                if (!_liveIds.Contains(kv.Key))
                    _staleIds.Add(kv.Key);
            }
            for (int i = 0; i < _staleIds.Count; i++)
            {
                ulong staleId = _staleIds[i];
                if (_bridgedById.TryGetValue(staleId, out Gamepad gp))
                {
                    _bridgedById.Remove(staleId);
                    _bridgedSet.Remove(gp);
                    if (gp != null && gp.added)
                        UnityEngine.InputSystem.InputSystem.RemoveDevice(gp);
                }
            }

            // 5. Wait 2 frames after startup so Unity's native IOHIDManager finishes enumerating before creating new virtual pads
            bool canCreateNew = _initFrame < 0 || (Time.frameCount - _initFrame) >= 2;
            if (canCreateNew)
            {
                for (int i = 0; i < _liveIds.Count; i++)
                {
                    ulong gcId = _liveIds[i];
                    if (_bridgedById.ContainsKey(gcId)) continue;
                    Gamepad virtualGp = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>($"MacOS_GC_{_nextVirtualSerial++}");
                    if (virtualGp == null) continue;
                    _bridgedById[gcId] = virtualGp;
                    _bridgedSet.Add(virtualGp);
                    int nameIdx = _gcIdList.IndexOf(gcId);
                    string ctrlName = nameIdx >= 0 ? _gcNameList[nameIdx] : "GameController";
                    Debug.Log($"[MacOSGameControllerBridge] Bridged macOS GameController id=0x{gcId:X} ('{ctrlName}') as Unity Gamepad (deviceId={virtualGp.deviceId})");
                }
            }

            // 6. Push live GCController state into each controller's dedicated virtual Unity Gamepad
            for (int i = 0; i < _liveIds.Count; i++)
            {
                ulong gcId = _liveIds[i];
                if (!_bridgedById.TryGetValue(gcId, out Gamepad gp) || gp == null || !gp.added)
                    continue;

                MBGCState raw;
                try
                {
                    if (MBGC_PollControllerById(gcId, out raw) == 0 || raw.connected == 0)
                        continue;
                }
                catch (Exception ex)
                {
                    _nativeAvailable = false;
                    Debug.LogWarning($"[MacOSGameControllerBridge] PollControllerById failed: {ex.Message}");
                    return;
                }

                uint unityButtons = 0;
                if ((raw.buttonsMask & (1u << 0)) != 0) unityButtons |= 1u << (int)GamepadButton.South;
                if ((raw.buttonsMask & (1u << 1)) != 0) unityButtons |= 1u << (int)GamepadButton.East;
                if ((raw.buttonsMask & (1u << 2)) != 0) unityButtons |= 1u << (int)GamepadButton.West;
                if ((raw.buttonsMask & (1u << 3)) != 0) unityButtons |= 1u << (int)GamepadButton.North;
                if ((raw.buttonsMask & (1u << 4)) != 0) unityButtons |= 1u << (int)GamepadButton.LeftShoulder;
                if ((raw.buttonsMask & (1u << 5)) != 0) unityButtons |= 1u << (int)GamepadButton.RightShoulder;
                if ((raw.buttonsMask & (1u << 6)) != 0) unityButtons |= 1u << (int)GamepadButton.Start;
                if ((raw.buttonsMask & (1u << 7)) != 0) unityButtons |= 1u << (int)GamepadButton.Select;
                if ((raw.buttonsMask & (1u << 8)) != 0) unityButtons |= 1u << (int)GamepadButton.DpadUp;
                if ((raw.buttonsMask & (1u << 9)) != 0) unityButtons |= 1u << (int)GamepadButton.DpadDown;
                if ((raw.buttonsMask & (1u << 10)) != 0) unityButtons |= 1u << (int)GamepadButton.DpadLeft;
                if ((raw.buttonsMask & (1u << 11)) != 0) unityButtons |= 1u << (int)GamepadButton.DpadRight;
                if ((raw.buttonsMask & (1u << 12)) != 0) unityButtons |= 1u << (int)GamepadButton.LeftStick;
                if ((raw.buttonsMask & (1u << 13)) != 0) unityButtons |= 1u << (int)GamepadButton.RightStick;

                GamepadState state = new GamepadState
                {
                    buttons = unityButtons,
                    leftStick = new Vector2(raw.leftX, raw.leftY),
                    rightStick = new Vector2(raw.rightX, raw.rightY),
                    leftTrigger = raw.leftTrigger,
                    rightTrigger = raw.rightTrigger
                };

                InputState.Change(gp, state);
            }
        }

        private void RemoveAllBridgedGamepads()
        {
            foreach (var kv in _bridgedById)
            {
                if (kv.Value != null && kv.Value.added)
                    UnityEngine.InputSystem.InputSystem.RemoveDevice(kv.Value);
            }
            _bridgedById.Clear();
            _bridgedSet.Clear();
        }
    }
}
#endif
