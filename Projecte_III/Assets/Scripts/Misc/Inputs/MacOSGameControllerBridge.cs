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
    /// </summary>
    public class MacOSGameControllerBridge : MonoBehaviour
    {
        private const string NativeLib = "MotorBrawlGCBridge";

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
        private static extern int MBGC_GetControllerCount();

        [DllImport(NativeLib)]
        private static extern int MBGC_GetControllerName(int index, StringBuilder buffer, int bufferSize);

        [DllImport(NativeLib)]
        private static extern int MBGC_PollController(int index, out MBGCState outState);

        private static MacOSGameControllerBridge _instance;
        private readonly List<Gamepad> _bridgedGamepads = new List<Gamepad>();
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

            UnityEngine.InputSystem.InputSystem.onBeforeUpdate += PollControllers;
            PollControllers();
        }

        private void OnDestroy()
        {
            UnityEngine.InputSystem.InputSystem.onBeforeUpdate -= PollControllers;
            RemoveAllBridgedGamepads();
            if (_instance == this) _instance = null;
        }

        private void PollControllers()
        {
            if (!_nativeAvailable) return;

            int gcCount;
            try
            {
                gcCount = MBGC_GetControllerCount();
            }
            catch (Exception ex)
            {
                _nativeAvailable = false;
                Debug.LogWarning($"[MacOSGameControllerBridge] Poll failed: {ex.Message}");
                return;
            }

            // Prune externally removed bridged devices first so list stays accurate
            for (int i = _bridgedGamepads.Count - 1; i >= 0; i--)
            {
                if (_bridgedGamepads[i] == null || !_bridgedGamepads[i].added)
                    _bridgedGamepads.RemoveAt(i);
            }

            // Count how many non-bridged gamepads Unity already sees natively so we never double-register
            int nativeGamepadCount = 0;
            foreach (Gamepad gp in Gamepad.all)
            {
                if (gp != null && !_bridgedGamepads.Contains(gp))
                    nativeGamepadCount++;
            }

            int desiredBridged = Mathf.Max(0, gcCount - nativeGamepadCount);

            // Sync bridged device list size
            while (_bridgedGamepads.Count < desiredBridged)
            {
                int idx = _bridgedGamepads.Count;
                int gcIdx = nativeGamepadCount + idx;
                StringBuilder nameBuf = new StringBuilder(128);
                string ctrlName = "Xbox / GameController";
                try
                {
                    if (MBGC_GetControllerName(gcIdx, nameBuf, nameBuf.Capacity) != 0 && nameBuf.Length > 0)
                        ctrlName = nameBuf.ToString();
                }
                catch { }

                Gamepad virtualGp = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>($"MacOS_GC_{idx}");
                if (virtualGp == null) break;
                _bridgedGamepads.Add(virtualGp);
                Debug.Log($"[MacOSGameControllerBridge] Bridged macOS GameController #{gcIdx} ('{ctrlName}') as Unity Gamepad (deviceId={virtualGp.deviceId})");
            }

            while (_bridgedGamepads.Count > desiredBridged)
            {
                int last = _bridgedGamepads.Count - 1;
                Gamepad gp = _bridgedGamepads[last];
                _bridgedGamepads.RemoveAt(last);
                if (gp != null && gp.added)
                    UnityEngine.InputSystem.InputSystem.RemoveDevice(gp);
            }

            // Push live GCController state into each bridged Unity Gamepad
            for (int i = 0; i < _bridgedGamepads.Count; i++)
            {
                Gamepad gp = _bridgedGamepads[i];
                if (gp == null || !gp.added) continue;

                int gcIdx = nativeGamepadCount + i;
                MBGCState raw;
                try
                {
                    if (MBGC_PollController(gcIdx, out raw) == 0 || raw.connected == 0)
                        continue;
                }
                catch (Exception ex)
                {
                    _nativeAvailable = false;
                    Debug.LogWarning($"[MacOSGameControllerBridge] PollController failed: {ex.Message}");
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
            foreach (Gamepad gp in _bridgedGamepads)
            {
                if (gp != null && gp.added)
                    UnityEngine.InputSystem.InputSystem.RemoveDevice(gp);
            }
            _bridgedGamepads.Clear();
        }
    }
}
#endif
