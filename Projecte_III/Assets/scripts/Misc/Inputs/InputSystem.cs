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

    Dictionary<int, Vector2> j2Dirs = new Dictionary<int, Vector2>();
    Dictionary<int, Vector2> lateJ2Dirs = new Dictionary<int, Vector2>();
    int notUpdatedIts = 0, itsToUpdate = 4;

    List<ControlData> activatedControllers = new List<ControlData>();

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

    private void LateUpdate()
    {
        if (notUpdatedIts < itsToUpdate)
            notUpdatedIts++;
        else
        {
            notUpdatedIts = 0;
            lateJ2Dirs = new Dictionary<int, Vector2>(j2Dirs);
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

    // Plantejat pel mode multijugador
    public ControlData GetActiveControllerData()
    {
        EnsureControls();

        // Check activeControl on ActivateController first (only when actively pressed)
        if (controls.Quad.ActivateController.activeControl != null
            && (controls.Quad.ActivateController.IsPressed()
                || controls.Quad.ActivateController.activeControl.EvaluateMagnitude() > INPUT_THRESHOLD))
        {
            var activeDevice = controls.Quad.ActivateController.activeControl.device;
            ControlData matched = TryRegisterActiveDevice(activeDevice);
            if (matched != null) return matched;
        }

        // Also check any Gamepad pressing Start, South (A/Cross), or any face/trigger button so controllers always join reliably on macOS
        foreach (var gp in UnityEngine.InputSystem.Gamepad.all)
        {
            if (gp == null) continue;
            if (gp.startButton.isPressed || gp.buttonSouth.isPressed || gp.rightTrigger.ReadValue() > INPUT_THRESHOLD)
            {
                ControlData matched = TryRegisterActiveDevice(gp);
                if (matched != null) return matched;
            }
        }

        return null;
    }

    private bool IsDeviceAlreadyClaimed(int deviceId)
    {
        if (deviceId < 0) return false;
        if (activatedControllers.Find(_control => _control.mainDeviceId == deviceId || _control.mouseDeviceId == deviceId) != null)
            return true;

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

    public KeyData GetKeyData(KeyCodes _key, ControlData[] _controlData)
    {
        EnsureControls();
        if (_controlData == null) return new KeyData(-1, DeviceTypes.DEFAULT, false);
        for (int idx = 0; idx < _controlData.Length; idx++)
        {
            if (_controlData[idx] == null) continue;
            int mainDeviceId = _controlData[idx].mainDeviceId;
            KeyData currKeyData = new KeyData(mainDeviceId, _controlData[idx].deviceType, true);
            switch (_key)
            {
                case KeyCodes.FORWARD:
                    for (int i = 0; i < controls.Quad.Forward.controls.Count; i++)
                    {
                        if (controls.Quad.Forward.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Forward is " + controls.Quad.Forward.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Forward.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.BACKWARD:
                    for (int i = 0; i < controls.Quad.Backward.controls.Count; i++)
                    {
                        if (controls.Quad.Backward.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Backward is " + controls.Quad.Backward.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Backward.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.LEFT:
                    for (int i = 0; i < controls.Quad.Left.controls.Count; i++)
                    {
                        if (controls.Quad.Left.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Left is " + controls.Quad.Left.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Left.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.RIGHT:
                    for (int i = 0; i < controls.Quad.Right.controls.Count; i++)
                    {
                        if (controls.Quad.Right.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Right is " + controls.Quad.Right.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Right.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.START:
                    for (int i = 0; i < controls.Quad.Start.controls.Count; i++)
                    {
                        if (controls.Quad.Start.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Start is " + controls.Quad.Start.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Start.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;
                
                case KeyCodes.ESCAPE:
                    for (int i = 0; i < controls.Quad.Escape.controls.Count; i++)
                    {
                        if (controls.Quad.Escape.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Escape is " + controls.Quad.Escape.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Escape.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.DRIFT:
                    for (int i = 0; i < controls.Quad.Drift.controls.Count; i++)
                    {
                        if (controls.Quad.Drift.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("Drift is " + controls.Quad.Drift.controls[i].EvaluateMagnitude());
                            if (controls.Quad.Drift.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.SHOOT_FORWARD:
                    for (int i = 0; i < controls.Quad.ShootForward.controls.Count; i++)
                    {
                        if (controls.Quad.ShootForward.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Up is " + controls.Quad.ShootForward.controls[i].EvaluateMagnitude());
                            if (controls.Quad.ShootForward.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }
                    break;

                case KeyCodes.SHOOT_BACKWARD:
                    for (int i = 0; i < controls.Quad.ShootBackwards.controls.Count; i++)
                    {
                        if (controls.Quad.ShootBackwards.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Up is " + controls.Quad.ShootBackwards.controls[i].EvaluateMagnitude());
                            if (controls.Quad.ShootBackwards.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }
                    break;

                case KeyCodes.SHOOT_LEFT:
                    for (int i = 0; i < controls.Quad.ShootLeft.controls.Count; i++)
                    {
                        if (controls.Quad.ShootLeft.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Up is " + controls.Quad.ShootLeft.controls[i].EvaluateMagnitude());
                            if (controls.Quad.ShootLeft.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }
                    break;

                case KeyCodes.SHOOT_RIGHT:
                    for (int i = 0; i < controls.Quad.ShootRight.controls.Count; i++)
                    {
                        if (controls.Quad.ShootRight.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Up is " + controls.Quad.ShootRight.controls[i].EvaluateMagnitude());
                            if (controls.Quad.ShootRight.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }
                    break;

                //MENU_UP, MENU_DOWN, MENU_RIGHT, MENU_LEFT, MENU_ACCEPT, MENU_DECLINE
                case KeyCodes.MENU_UP:
                    for (int i = 0; i < controls.BuildingMenu.Up.controls.Count; i++)
                    {
                        if (controls.BuildingMenu.Up.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Up is " + controls.BuildingMenu.Up.controls[i].EvaluateMagnitude());
                            if (controls.BuildingMenu.Up.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.MENU_DOWN:
                    for (int i = 0; i < controls.BuildingMenu.Down.controls.Count; i++)
                    {
                        if (controls.BuildingMenu.Down.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Down is " + controls.BuildingMenu.Down.controls[i].EvaluateMagnitude());
                            if (controls.BuildingMenu.Down.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.MENU_RIGHT:
                    for (int i = 0; i < controls.BuildingMenu.Right.controls.Count; i++)
                    {
                        if (controls.BuildingMenu.Right.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Right is " + controls.BuildingMenu.Right.controls[i].EvaluateMagnitude());
                            if (controls.BuildingMenu.Right.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.MENU_LEFT:
                    for (int i = 0; i < controls.BuildingMenu.Left.controls.Count; i++)
                    {
                        if (controls.BuildingMenu.Left.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Left is " + controls.BuildingMenu.Left.controls[i].EvaluateMagnitude());
                            if (controls.BuildingMenu.Left.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.MENU_ACCEPT:
                    for (int i = 0; i < controls.BuildingMenu.Accept.controls.Count; i++)
                    {
                        if (controls.BuildingMenu.Accept.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Accept is " + controls.BuildingMenu.Accept.controls[i].EvaluateMagnitude());
                            if (controls.BuildingMenu.Accept.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                case KeyCodes.MENU_DECLINE:
                    for (int i = 0; i < controls.BuildingMenu.Decline.controls.Count; i++)
                    {
                        if (controls.BuildingMenu.Decline.controls[i].device.deviceId == mainDeviceId)
                        {
                            //Debug.Log("BuildingMenu.Decline is " + controls.BuildingMenu.Decline.controls[i].EvaluateMagnitude());
                            if (controls.BuildingMenu.Decline.controls[i].EvaluateMagnitude() > INPUT_THRESHOLD) return currKeyData;
                        }
                    }

                    break;

                default:
                    break;

            }

        }

        return new KeyData(-1, DeviceTypes.DEFAULT, false);

    }

    public Vector2 GetAxis(AxisCodes _joystick, ControlData[] _controlData)
    {
        for (int idx = 0; idx < _controlData.Length; idx++)
        {
            int mainDeviceId = _controlData[idx].mainDeviceId;
            switch (_joystick)
            {
                //case AxisCodes.CHOOSE_ITEM:
                //    // If using Keyboard
                //    if (_controlData[idx].deviceType == DeviceTypes.KEYBOARD)
                //    {
                //        for (int i = 0; i < controls.Quad.ChooseItemMouse.controls.Count; i++)
                //        {
                //            if (controls.Quad.ChooseItemMouse.controls[i].device.deviceId == _controlData[idx].mouseDeviceId)
                //            {
                //                Vector3 screenCenter = new Vector3(Screen.width / 2.0f, Screen.height / 2.0f);
                //                return (Input.mousePosition - screenCenter).normalized;
                //            }
                //        }
                //    }
                //    else    // If using Controller
                //    {
                //        for (int i = 0; i < controls.Quad.ChooseItemRight.controls.Count; i++)
                //        {
                //            if (controls.Quad.ChooseItemRight.controls[i].device.deviceId == mainDeviceId)
                //            {
                //                Vector2 tmpVec = new Vector2(
                //                    controls.Quad.ChooseItemRight.controls[i].EvaluateMagnitude() - controls.Quad.ChooseItemLeft.controls[i].EvaluateMagnitude(),
                //                    controls.Quad.ChooseItemUp.controls[i].EvaluateMagnitude() - controls.Quad.ChooseItemDown.controls[i].EvaluateMagnitude()
                //                );
                //                RefreshJ2Dirs(mainDeviceId, tmpVec);

                //                if (!IsInThreshold(tmpVec))
                //                    return tmpVec;

                //            }
                //        }
                //    }

                //    break;


                default:
                    break;
            }

        }


        return new Vector2();
    }

    public static QuadControls.QuadActions GetQuadActions()
    {
        return controls.Quad;
    }



    bool IsInThreshold(Vector2 _v) => !(Mathf.Abs(_v.x) > INPUT_THRESHOLD || Mathf.Abs(_v.y) > INPUT_THRESHOLD);


    void RefreshJ2Dirs(int _key, Vector2 _v)
    {
        if (j2Dirs.ContainsKey(_key)) j2Dirs[_key] = _v;
        else j2Dirs.Add(_key, _v);
    }


}
