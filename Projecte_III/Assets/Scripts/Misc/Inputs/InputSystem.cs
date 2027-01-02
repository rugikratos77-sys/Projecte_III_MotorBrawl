using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InputSystem : MonoBehaviour
{
    public const float INPUT_THRESHOLD = 0.3f;

    public enum KeyCodes { FORWARD, BACKWARD, LEFT, RIGHT, START, ESCAPE, DRIFT, SHOOT_FORWARD, SHOOT_BACKWARD, SHOOT_LEFT, SHOOT_RIGHT, MENU_UP, MENU_DOWN, MENU_RIGHT, MENU_LEFT, MENU_ACCEPT, MENU_DECLINE };
    public enum AxisCodes { CHOOSE_ITEM };
    public enum DeviceTypes { DEFAULT, KEYBOARD, CONTROLLER };

    public class ControlData
    {
        public int mainDeviceId, mouseDeviceId;
        public DeviceTypes deviceType;

        public ControlData() { }

        public void InitKeyboard(QuadControls _controls, int _keyboardIdx, int _mouseIdx)
        {
            deviceType = DeviceTypes.KEYBOARD;

            mainDeviceId = _controls.Quad.ActivateController.controls[_keyboardIdx].device.deviceId;
            mouseDeviceId = _mouseIdx >= 0 ? _controls.Quad.ActivateController.controls[_mouseIdx].device.deviceId : -1;

        }
        public void InitController(QuadControls _controls, int _controllerIdx)
        {
            deviceType = DeviceTypes.CONTROLLER;

            mainDeviceId = _controls.Quad.ActivateController.controls[_controllerIdx].device.deviceId;
            mouseDeviceId = -1;

        }

        public void InitFromDeviceId(int _deviceId, DeviceTypes _type, int _mouseId = -1)
        {
            deviceType = _type;
            mainDeviceId = _deviceId;
            mouseDeviceId = _mouseId;
        }

    }
    public class KeyData
    {
        public int deviceId = -1;
        public DeviceTypes deviceType = DeviceTypes.DEFAULT;
        public bool pressed = false;
        public KeyData(int _deviceId, DeviceTypes _deviceType, bool _pressed) { deviceId = _deviceId; deviceType = _deviceType; pressed = _pressed; }
    }


    public static QuadControls controls;
    private static int activeInstances = 0;
    private static readonly KeyData UnpressedKeyData = new KeyData(-1, DeviceTypes.DEFAULT, false);

    Dictionary<int, Vector2> j2Dirs = new Dictionary<int, Vector2>();

    List<ControlData> activatedControllers = new List<ControlData>();

    // F-270: Cross-platform single-controller duplicate/mirror join guards (prevents 1 physical pad exposed
    // twice via XInput+HID / DS4Windows / Steam Input / macOS bridge or Keyboard mirroring from joining 2 bays!)
    private int _lastSlotJoinFrame = -10;
    private int _lastClaimedStartFrame = -10;
    private int _lastClaimedSouthFrame = -10;
    private readonly HashSet<int> _blockedUntilReleaseIds = new HashSet<int>();
    private readonly List<int> _pruneBlockedBuf = new List<int>(8);
    private readonly Dictionary<int, int> _suspectedMirrorOf = new Dictionary<int, int>();
    private readonly Dictionary<int, int> _mirrorSoloHoldFrames = new Dictionary<int, int>();

    public static void EnsureControls()
    {
        if (controls == null)
        {
            controls = new QuadControls();
        }
        if (!controls.asset.enabled)
        {
            controls.Enable();
        }
    }

    void Awake()
    {
        activeInstances++;
        EnsureControls();
        LogConnectedDevices();
    }

    public static void LogConnectedDevices()
    {
        var devs = UnityEngine.InputSystem.InputSystem.devices;
        Debug.Log($"[MotorBrawlInput] Connected devices ({devs.Count}):");
        for (int i = 0; i < devs.Count; i++)
        {
            var d = devs[i];
            Debug.Log($"[MotorBrawlInput]  #{i} id={d.deviceId} type={d.GetType().Name} layout={d.layout} isGamepad={d is UnityEngine.InputSystem.Gamepad} name='{d.name}' display='{d.displayName}' desc={d.description.ToJson()}");
        }
    }

    void OnDestroy()
    {
        activeInstances = Mathf.Max(0, activeInstances - 1);
        if (activeInstances == 0 && controls != null)
        {
            controls.Disable();
            controls.Dispose();
            controls = null;
        }
    }

    // Start is called before the first frame update
    void Start()
    {
        EnsureControls();
    }

    public void ReleaseController(int deviceId)
    {
        if (deviceId < 0) return;
        for (int i = activatedControllers.Count - 1; i >= 0; i--)
        {
            ControlData cd = activatedControllers[i];
            if (cd == null || cd.mainDeviceId == deviceId || cd.mouseDeviceId == deviceId)
                activatedControllers.RemoveAt(i);
        }
    }

    private void PruneDisconnectedActivatedControllers()
    {
        var devices = UnityEngine.InputSystem.InputSystem.devices;
        for (int i = activatedControllers.Count - 1; i >= 0; i--)
        {
            ControlData cd = activatedControllers[i];
            if (cd == null)
            {
                activatedControllers.RemoveAt(i);
                continue;
            }
            bool stillConnected = false;
            for (int d = 0; d < devices.Count; d++)
            {
                if (devices[d] != null && devices[d].deviceId == cd.mainDeviceId)
                {
                    stillConnected = true;
                    break;
                }
            }
            if (!stillConnected)
                activatedControllers.RemoveAt(i);
        }
    }

    private static bool IsKeyboardDevice(UnityEngine.InputSystem.InputDevice device)
    {
        return device is UnityEngine.InputSystem.Keyboard;
    }

    private static bool IsMouseDevice(UnityEngine.InputSystem.InputDevice device)
    {
        return device is UnityEngine.InputSystem.Mouse;
    }

    // Plantejat perque puguis fer inputs amb tots el devices en el mode d'un jugador
    public ControlData[] GetAllControllersData()
    {
        EnsureControls();
        List<ControlData> controllers = new List<ControlData>();
        HashSet<int> addedDeviceIds = new HashSet<int>();
        int keyboardIdx = -1, mouseIdx = -1;
        for (int i = 0; i < controls.Quad.ActivateController.controls.Count; i++)
        {
            var ctrl = controls.Quad.ActivateController.controls[i];
            if (IsKeyboardDevice(ctrl.device) || ctrl.path.Contains("Keyboard"))
                keyboardIdx = i;
            else if (IsMouseDevice(ctrl.device) || ctrl.path.Contains("Mouse"))
                mouseIdx = i;
            else if (addedDeviceIds.Add(ctrl.device.deviceId))
            {
                controllers.Add(new ControlData());
                controllers[controllers.Count - 1].InitController(controls, i);
            }
        }

        if (keyboardIdx >= 0)
        {
            controllers.Add(new ControlData());
            controllers[controllers.Count - 1].InitKeyboard(controls, keyboardIdx, mouseIdx);
        }

        // Also include any connected Unity Gamepads that weren't yet listed
        foreach (var gp in UnityEngine.InputSystem.Gamepad.all)
        {
            if (gp != null && addedDeviceIds.Add(gp.deviceId))
            {
                var cd = new ControlData();
                cd.InitFromDeviceId(gp.deviceId, DeviceTypes.CONTROLLER);
                controllers.Add(cd);
            }
        }

        return controllers.ToArray();
    }

    public static bool IsDeviceConnected(int deviceId)
    {
        if (deviceId < 0) return false;
        var devices = UnityEngine.InputSystem.InputSystem.devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] != null && devices[i].deviceId == deviceId)
                return true;
        }
        return false;
    }

    public static UnityEngine.InputSystem.Gamepad FindGamepadByDeviceId(int deviceId)
    {
        if (deviceId < 0) return null;
        var pads = UnityEngine.InputSystem.Gamepad.all;
        for (int i = 0; i < pads.Count; i++)
        {
            if (pads[i] != null && pads[i].deviceId == deviceId)
                return pads[i];
        }
        return null;
    }

    public static bool IsIntentionalKeyboardJoinKeyPressed(UnityEngine.InputSystem.Keyboard kb)
    {
        if (kb == null) return false;
        // F-266: Only intentional gameplay/confirm keys join Keyboard+Mouse in Local Multiplayer;
        // Escape, Tab, F-keys, or clicking Lobby UI buttons NEVER silently spawn a phantom Keyboard P2!
        return kb.enterKey.isPressed
            || kb.numpadEnterKey.isPressed
            || kb.spaceKey.isPressed
            || kb.wKey.isPressed
            || kb.aKey.isPressed
            || kb.sKey.isPressed
            || kb.dKey.isPressed
            || kb.upArrowKey.isPressed
            || kb.downArrowKey.isPressed
            || kb.leftArrowKey.isPressed
            || kb.rightArrowKey.isPressed;
    }

    public static bool IsIntentionalGamepadJoinPressed(UnityEngine.InputSystem.Gamepad gp)
    {
        if (gp == null) return false;
        // F-266 / F-270: Join strictly via Start or A/Cross (never B/Back, Y/Garage, Select, stick drift,
        // or analog rightTrigger which some uncalibrated HID controllers report as 1.0 at rest!).
        return gp.startButton.isPressed
            || gp.buttonSouth.isPressed;
    }

    private void RefreshClaimedJoinMirrorState()
    {
        // Track live Start / A presses on every already-claimed Gamepad so a duplicate driver/HID mirror
        // of the same physical controller can NEVER join a second Lobby bay!
        var pads = UnityEngine.InputSystem.Gamepad.all;
        for (int i = 0; i < pads.Count; i++)
        {
            var gp = pads[i];
            if (gp == null) continue;
            if (IsDeviceAlreadyClaimed(gp.deviceId))
            {
                if (gp.startButton.isPressed) _lastClaimedStartFrame = Time.frameCount;
                if (gp.buttonSouth.isPressed) _lastClaimedSouthFrame = Time.frameCount;
            }
        }

        // Release blocked devices once their join button is genuinely released
        if (_blockedUntilReleaseIds.Count > 0)
        {
            _pruneBlockedBuf.Clear();
            var kb = UnityEngine.InputSystem.Keyboard.current;
            foreach (int id in _blockedUntilReleaseIds)
            {
                var gp = FindGamepadByDeviceId(id);
                if (gp != null)
                {
                    if (!IsIntentionalGamepadJoinPressed(gp))
                        _pruneBlockedBuf.Add(id);
                }
                else if (kb != null && kb.deviceId == id)
                {
                    if (!IsIntentionalKeyboardJoinKeyPressed(kb))
                        _pruneBlockedBuf.Add(id);
                }
                else
                {
                    _pruneBlockedBuf.Add(id);
                }
            }
            for (int i = 0; i < _pruneBlockedBuf.Count; i++)
                _blockedUntilReleaseIds.Remove(_pruneBlockedBuf[i]);
        }
    }

    private void BlockCoPressedDevicesUntilRelease(int joinedDeviceId, bool joinedWithStart, bool joinedWithSouth)
    {
        var pads = UnityEngine.InputSystem.Gamepad.all;
        for (int i = 0; i < pads.Count; i++)
        {
            var gp = pads[i];
            if (gp == null || gp.deviceId == joinedDeviceId) continue;
            if ((joinedWithStart && gp.startButton.isPressed) || (joinedWithSouth && gp.buttonSouth.isPressed))
            {
                _blockedUntilReleaseIds.Add(gp.deviceId);
                _suspectedMirrorOf[gp.deviceId] = joinedDeviceId;
                _mirrorSoloHoldFrames[gp.deviceId] = 0;
            }
        }
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.deviceId != joinedDeviceId
            && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed))
        {
            _blockedUntilReleaseIds.Add(kb.deviceId);
        }
    }

    private bool IsPendingMirrorVerification(UnityEngine.InputSystem.Gamepad gp)
    {
        if (gp == null || !_suspectedMirrorOf.TryGetValue(gp.deviceId, out int ownerId))
            return false;

        // If the original claimed controller disconnected or was released, lift mirror suspicion cleanly
        var ownerGp = FindGamepadByDeviceId(ownerId);
        if (ownerGp == null || !IsDeviceAlreadyClaimed(ownerId))
        {
            _suspectedMirrorOf.Remove(gp.deviceId);
            _mirrorSoloHoldFrames.Remove(gp.deviceId);
            return false;
        }

        // If the owner is also pressing any join button, reset solo counter and keep blocked
        if (IsIntentionalGamepadJoinPressed(ownerGp))
        {
            _mirrorSoloHoldFrames[gp.deviceId] = 0;
            _blockedUntilReleaseIds.Add(gp.deviceId);
            return true;
        }

        // Require 3 consecutive frames held while owner is completely idle to prove physical independence
        int solo = _mirrorSoloHoldFrames.TryGetValue(gp.deviceId, out int prev) ? prev + 1 : 1;
        _mirrorSoloHoldFrames[gp.deviceId] = solo;
        if (solo < 3)
            return true;

        _suspectedMirrorOf.Remove(gp.deviceId);
        _mirrorSoloHoldFrames.Remove(gp.deviceId);
        return false;
    }

    private int FindActiveClaimedGamepadPressing(bool startBtn, bool southBtn)
    {
        var pads = UnityEngine.InputSystem.Gamepad.all;
        for (int i = 0; i < pads.Count; i++)
        {
            var gp = pads[i];
            if (gp == null || !IsDeviceAlreadyClaimed(gp.deviceId)) continue;
            if ((startBtn && gp.startButton.isPressed) || (southBtn && gp.buttonSouth.isPressed))
                return gp.deviceId;
        }
        return -1;
    }

    // Plantejat pel mode multijugador
    public ControlData GetActiveControllerData()
    {
        return GetActiveControllerData(allowMouseJoin: false);
    }

    public ControlData GetActiveControllerData(bool allowMouseJoin)
    {
        EnsureControls();
        RefreshClaimedJoinMirrorState();

        // F-270: Never allow two Lobby bays to join on the exact same frame!
        if (_lastSlotJoinFrame == Time.frameCount)
            return null;

        // 1. Check all connected Gamepads first with intentional join inputs (never B/Y/Select/stick noise!)
        var pads = UnityEngine.InputSystem.Gamepad.all;
        for (int i = 0; i < pads.Count; i++)
        {
            var gp = pads[i];
            if (gp == null) continue;
            if (!IsIntentionalGamepadJoinPressed(gp)) continue;
            if (IsDeviceAlreadyClaimed(gp.deviceId)) continue;
            if (_blockedUntilReleaseIds.Contains(gp.deviceId)) continue;

            bool pressingStart = gp.startButton.isPressed;
            bool pressingSouth = gp.buttonSouth.isPressed;
            // F-270: If an already-claimed Gamepad ALSO pressed/held this exact same join button within <=1 frame,
            // treat this unclaimed Gamepad as a mirrored duplicate of the same physical controller (XInput+HID /
            // DS4Windows / Steam Input / macOS bridge) and block it until released!
            bool mirrorsClaimedStart = pressingStart && (Time.frameCount - _lastClaimedStartFrame <= 1);
            bool mirrorsClaimedSouth = pressingSouth && (Time.frameCount - _lastClaimedSouthFrame <= 1);
            if (mirrorsClaimedStart || mirrorsClaimedSouth)
            {
                _blockedUntilReleaseIds.Add(gp.deviceId);
                int ownerId = FindActiveClaimedGamepadPressing(mirrorsClaimedStart, mirrorsClaimedSouth);
                if (ownerId >= 0)
                {
                    _suspectedMirrorOf[gp.deviceId] = ownerId;
                    _mirrorSoloHoldFrames[gp.deviceId] = 0;
                }
                continue;
            }
            if (IsPendingMirrorVerification(gp))
                continue;

            ControlData matched = TryRegisterActiveDevice(gp);
            if (matched != null)
            {
                _lastSlotJoinFrame = Time.frameCount;
                if (pressingStart) _lastClaimedStartFrame = Time.frameCount;
                if (pressingSouth) _lastClaimedSouthFrame = Time.frameCount;
                BlockCoPressedDevicesUntilRelease(gp.deviceId, pressingStart, pressingSouth);
                return matched;
            }
        }

        // 2. Check Keyboard ONLY for intentional join keys (Enter, Space, WASD, Arrows — never Esc/Tab/F8)
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (IsIntentionalKeyboardJoinKeyPressed(kb) && !_blockedUntilReleaseIds.Contains(kb.deviceId))
        {
            // F-270: Block synthetic Enter/Space emitted by Steam Desktop Controller / JoyToKey in lockstep with a Gamepad
            bool confirmKey = kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed;
            bool gamepadMirroredConfirm = confirmKey
                && ((Time.frameCount - _lastClaimedStartFrame <= 2) || (Time.frameCount - _lastClaimedSouthFrame <= 2));
            if (gamepadMirroredConfirm)
            {
                _blockedUntilReleaseIds.Add(kb.deviceId);
            }
            else
            {
                ControlData matched = TryRegisterActiveDevice(kb);
                if (matched != null)
                {
                    _lastSlotJoinFrame = Time.frameCount;
                    return matched;
                }
            }
        }

        // 3. Mouse join ONLY when explicitly requested (e.g. clicking an unoccupied dark bay overlay),
        //    NEVER when clicking Mode/Map/AI/Garage/Back/Color/Hat UI controls!
        if (allowMouseJoin)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.isPressed)
            {
                ControlData matched = TryRegisterActiveDevice(mouse);
                if (matched != null)
                {
                    _lastSlotJoinFrame = Time.frameCount;
                    return matched;
                }
            }
        }

        return null;
    }

    public ControlData TryRegisterKeyboardDirectly()
    {
        EnsureControls();
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
            return TryRegisterActiveDevice(kb);
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null)
            return TryRegisterActiveDevice(mouse);
        return null;
    }

    private bool IsDeviceAlreadyClaimed(int deviceId)
    {
        if (deviceId < 0) return false;
        PruneDisconnectedActivatedControllers();
        for (int i = 0; i < activatedControllers.Count; i++)
        {
            ControlData cd = activatedControllers[i];
            if (cd != null && (cd.mainDeviceId == deviceId || cd.mouseDeviceId == deviceId))
                return true;
        }

        // Also check persisted DontDestroyOnLoad players across scene reloads so a new scene's InputSystem
        // can NEVER re-assign a controller that another player already owns.
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null)
        {
            PlayersManager pm = pmObj.GetComponent<PlayersManager>();
            if (pm != null && pm.players != null)
            {
                for (int i = 0; i < pm.players.Length; i++)
                {
                    Transform p = pm.players[i];
                    if (p == null) continue;
                    PlayerInputs pi = p.GetComponent<PlayerInputs>();
                    if (pi == null || !pi.Inited() || pi.ControlData == null) continue;
                    for (int j = 0; j < pi.ControlData.Length; j++)
                    {
                        ControlData cd = pi.ControlData[j];
                        if (cd != null && (cd.mainDeviceId == deviceId || cd.mouseDeviceId == deviceId))
                            return true;
                    }
                }
            }
        }
        return false;
    }

    private ControlData TryRegisterActiveDevice(UnityEngine.InputSystem.InputDevice device)
    {
        if (device == null) return null;
        int deviceId = device.deviceId;
        if (IsDeviceAlreadyClaimed(deviceId))
            return null;

        if (IsKeyboardDevice(device))
        {
            int mouseId = UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.deviceId : -1;
            ControlData control = new ControlData();
            control.InitFromDeviceId(deviceId, DeviceTypes.KEYBOARD, mouseId);
            activatedControllers.Add(control);
            Debug.Log("Added " + control.deviceType + " " + control.mainDeviceId);
            return control;
        }
        else if (IsMouseDevice(device))
        {
            if (UnityEngine.InputSystem.Keyboard.current != null)
            {
                int kbId = UnityEngine.InputSystem.Keyboard.current.deviceId;
                if (IsDeviceAlreadyClaimed(kbId))
                    return null;
                ControlData control = new ControlData();
                control.InitFromDeviceId(kbId, DeviceTypes.KEYBOARD, deviceId);
                activatedControllers.Add(control);
                Debug.Log("Added " + control.deviceType + " " + control.mainDeviceId);
                return control;
            }
            return null;
        }
        else
        {
            ControlData control = new ControlData();
            control.InitFromDeviceId(deviceId, DeviceTypes.CONTROLLER, -1);
            activatedControllers.Add(control);
            Debug.Log("Added " + control.deviceType + " " + control.mainDeviceId);
            return control;
        }
    }

    public ControlData GetControllerData(int _deviceId)
    {
        EnsureControls();
        if (_deviceId < 0) return null;
        if (IsDeviceAlreadyClaimed(_deviceId)) return null;

        for (int i = 0; i < controls.Quad.ActivateController.controls.Count; i++)
        {
            var ctrl = controls.Quad.ActivateController.controls[i];
            if (ctrl.device.deviceId != _deviceId)
                continue;

            if (IsKeyboardDevice(ctrl.device) || ctrl.path.Contains("Keyboard"))
            {
                int mouseId = UnityEngine.InputSystem.Mouse.current != null ? UnityEngine.InputSystem.Mouse.current.deviceId : -1;
                ControlData controller = new ControlData();
                controller.InitFromDeviceId(_deviceId, DeviceTypes.KEYBOARD, mouseId);
                activatedControllers.Add(controller);
                return controller;
            }
            else if (!IsMouseDevice(ctrl.device))
            {
                ControlData controller = new ControlData();
                controller.InitFromDeviceId(_deviceId, DeviceTypes.CONTROLLER, -1);
                activatedControllers.Add(controller);
                return controller;
            }
        }

        // Fallback check directly against Gamepad.all (e.g., bridged macOS GCController devices)
        foreach (var gp in UnityEngine.InputSystem.Gamepad.all)
        {
            if (gp != null && gp.deviceId == _deviceId)
            {
                ControlData controller = new ControlData();
                controller.InitFromDeviceId(_deviceId, DeviceTypes.CONTROLLER, -1);
                activatedControllers.Add(controller);
                return controller;
            }
        }

        return null;
    }


    public float GetKeyFloat(KeyCodes _key, ControlData[] _controlData)
    {
        EnsureControls();
        if (_controlData == null) return 0.0f;
        for (int idx = 0; idx < _controlData.Length; idx++)
        {
            if (_controlData[idx] == null) continue;
            int mainDeviceId = _controlData[idx].mainDeviceId;
            switch (_key)
            {
                case KeyCodes.FORWARD:
                    for (int i = 0; i < controls.Quad.Forward.controls.Count; i++)
                    {
                        if (controls.Quad.Forward.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Forward is " + controls.Quad.Forward.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Forward.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD)
                                return controls.Quad.Forward.controls[i].EvaluateMagnitude();
                        }
                    }

                    break;

                case KeyCodes.BACKWARD:
                    for (int i = 0; i < controls.Quad.Backward.controls.Count; i++)
                    {
                        if (controls.Quad.Backward.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Backward is " + controls.Quad.Backward.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Backward.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD)
                                return controls.Quad.Backward.controls[i].EvaluateMagnitude();
                        }
                    }

                    break;

                case KeyCodes.LEFT:
                    for (int i = 0; i < controls.Quad.Left.controls.Count; i++)
                    {
                        if (controls.Quad.Left.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Left is " + controls.Quad.Left.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Left.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD)
                                return controls.Quad.Left.controls[i].EvaluateMagnitude();
                        }
                    }

                    break;

                case KeyCodes.RIGHT:
                    for (int i = 0; i < controls.Quad.Right.controls.Count; i++)
                    {
                        if (controls.Quad.Right.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Right is " + controls.Quad.Right.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Right.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD)
                                return controls.Quad.Right.controls[i].EvaluateMagnitude();
                        }
                    }

                    break;

                case KeyCodes.DRIFT:
                    for (int i = 0; i < controls.Quad.Drift.controls.Count; i++)
                    {
                        if (controls.Quad.Drift.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Drift is " + controls.Quad.Drift.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Drift.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD)
                                return controls.Quad.Drift.controls[i].EvaluateMagnitude();
                        }
                    }

                    break;

                default:
                    break;
            }

        }

        return 0.0f;

    }

    private static bool IsActionPressed(UnityEngine.InputSystem.InputAction action, int mainDeviceId)
    {
        if (action == null) return false;
        var actionControls = action.controls;
        for (int i = 0; i < actionControls.Count; i++)
        {
            var ctrl = actionControls[i];
            if (ctrl.device.deviceId != mainDeviceId) continue;
            // F-234: Respect true ButtonControl.isPressed (digital bit / >= 0.5 pressPoint) so
            // low-level analog noise or resting HID offset (> 0.3) never falsely activates buttons/items!
            if (ctrl is UnityEngine.InputSystem.Controls.ButtonControl btn)
            {
                if (btn.isPressed)
                    return true;
            }
            else if (ctrl.EvaluateMagnitude() > INPUT_THRESHOLD)
            {
                return true;
            }
        }
        return false;
    }

    public KeyData GetKeyData(KeyCodes _key, ControlData[] _controlData)
    {
        EnsureControls();
        if (_controlData == null || _controlData.Length == 0) return UnpressedKeyData;

        UnityEngine.InputSystem.InputAction targetAction;
        switch (_key)
        {
            case KeyCodes.FORWARD: targetAction = controls.Quad.Forward; break;
            case KeyCodes.BACKWARD: targetAction = controls.Quad.Backward; break;
            case KeyCodes.LEFT: targetAction = controls.Quad.Left; break;
            case KeyCodes.RIGHT: targetAction = controls.Quad.Right; break;
            case KeyCodes.START: targetAction = controls.Quad.Start; break;
            case KeyCodes.ESCAPE: targetAction = controls.Quad.Escape; break;
            case KeyCodes.DRIFT: targetAction = controls.Quad.Drift; break;
            case KeyCodes.SHOOT_FORWARD: targetAction = controls.Quad.ShootForward; break;
            case KeyCodes.SHOOT_BACKWARD: targetAction = controls.Quad.ShootBackwards; break;
            case KeyCodes.SHOOT_LEFT: targetAction = controls.Quad.ShootLeft; break;
            case KeyCodes.SHOOT_RIGHT: targetAction = controls.Quad.ShootRight; break;
            case KeyCodes.MENU_UP: targetAction = controls.BuildingMenu.Up; break;
            case KeyCodes.MENU_DOWN: targetAction = controls.BuildingMenu.Down; break;
            case KeyCodes.MENU_RIGHT: targetAction = controls.BuildingMenu.Right; break;
            case KeyCodes.MENU_LEFT: targetAction = controls.BuildingMenu.Left; break;
            case KeyCodes.MENU_ACCEPT: targetAction = controls.BuildingMenu.Accept; break;
            case KeyCodes.MENU_DECLINE: targetAction = controls.BuildingMenu.Decline; break;
            default: return UnpressedKeyData;
        }

        for (int idx = 0; idx < _controlData.Length; idx++)
        {
            ControlData cd = _controlData[idx];
            if (cd == null) continue;
            if (IsActionPressed(targetAction, cd.mainDeviceId))
                return new KeyData(cd.mainDeviceId, cd.deviceType, true);
        }

        return UnpressedKeyData;
    }

    public Vector2 GetAxis(AxisCodes _joystick, ControlData[] _controlData)
    {
        if (_controlData == null) return Vector2.zero;
        for (int idx = 0; idx < _controlData.Length; idx++)
        {
            if (_controlData[idx] == null) continue;
            switch (_joystick)
            {
                default:
                    break;
            }
        }

        return Vector2.zero;
    }

    public static QuadControls.QuadActions GetQuadActions()
    {
        EnsureControls();
        return controls.Quad;
    }



    bool IsInThreshold(Vector2 _v) => !(Mathf.Abs(_v.x) > INPUT_THRESHOLD || Mathf.Abs(_v.y) > INPUT_THRESHOLD);


    void RefreshJ2Dirs(int _key, Vector2 _v)
    {
        if (j2Dirs.ContainsKey(_key)) j2Dirs[_key] = _v;
        else j2Dirs.Add(_key, _v);
    }


}
