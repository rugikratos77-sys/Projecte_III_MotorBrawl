using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-238: Rocket League-style live interactive 3D Car Showroom rendered into a crisp RenderTexture
    /// inside the GARAGE modal. Instantiates a pure-visual copy of Vehicle Set 1 on a glowing cartoon
    /// arcade turntable pedestal off-world (y = -185), strips all physics/colliders/audio/gameplay scripts,
    /// and previews Colors, Paint Finishes/Textures, 3D Hats, 3D Wheel Rims, 3D Rear Spoilers, Exhaust Trails,
    /// Neon Underglows, and KO Explosions live in real time with drag + Right-Stick 360° turntable spin!
    /// </summary>
    public sealed class GarageShowroom3D : MonoBehaviour
    {
        public RenderTexture OutputTexture => _renderTex;
        public bool IsReady => _carRoot != null && _renderTex != null;

        private static readonly Vector3 StudioOrigin = new Vector3(0f, -185f, 0f);
        private RenderTexture _renderTex;
        private Camera _cam;
        private Transform _turntable;
        private GameObject _carRoot;
        private Transform _carLogicRoot;
        private CarHatAttachment _hatComp;
        private CarProgressionVisuals _visComp;
        private readonly Transform[] _wheels = new Transform[4];
        private float _yawDeg = 32f;
        private float _manualSpinHold;
        private bool _autoSpin = true;

        public void Initialize(int resolution = 640)
        {
            if (_renderTex != null) return;
            transform.position = StudioOrigin;

            _renderTex = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32)
            {
                name = "MB_GarageShowroomRT",
                antiAliasing = 2
            };
            _renderTex.Create();

            // Studio Camera framed with clean arcade breathing room around the entire 3D car & glowing turntable
            GameObject camObj = new GameObject("ShowroomCamera");
            camObj.transform.SetParent(transform, false);
            camObj.transform.localPosition = new Vector3(0f, 2.55f, 7.55f);
            camObj.transform.localRotation = Quaternion.Euler(14.8f, 180f, 0f);
            _cam = camObj.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.065f, 0.082f, 0.165f, 1f);
            _cam.fieldOfView = 35f;
            _cam.nearClipPlane = 0.2f;
            _cam.farClipPlane = 45f;
            _cam.targetTexture = _renderTex;
            _cam.allowHDR = false;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                _cam.enabled = false;

            // Studio 3-point key & warm rim lights (local point/spot lights so scene sunlight stays untouched)
            CreateStudioLight("KeyLight", new Vector3(4.5f, 6.2f, 5.5f), new Color(1.00f, 0.96f, 0.88f), 22f, 3.2f);
            CreateStudioLight("RimLight", new Vector3(-4.8f, 4.4f, -4.6f), new Color(0.28f, 0.82f, 1.00f), 20f, 2.4f);
            CreateStudioLight("WarmFill", new Vector3(-3.2f, 2.2f, 4.2f), new Color(1.00f, 0.78f, 0.34f), 16f, 1.5f);

            // Rotating Turntable Pedestal
            GameObject ttObj = new GameObject("ShowroomTurntable");
            ttObj.transform.SetParent(transform, false);
            ttObj.transform.localPosition = Vector3.zero;
            _turntable = ttObj.transform;

            BuildPedestal(_turntable);
            BuildShowcaseCar(_turntable);
        }

        private void CreateStudioLight(string name, Vector3 localPos, Color color, float range, float intensity)
        {
            GameObject lObj = new GameObject(name);
            lObj.transform.SetParent(transform, false);
            lObj.transform.localPosition = localPos;
            Light l = lObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        private static void BuildPedestal(Transform parent)
        {
            Mesh deck = CarHatMeshFactory.BuildLatheMesh("ShowroomPedestalDeck", new[]
            {
                new Vector2(2.75f, -0.35f),
                new Vector2(2.82f, -0.08f),
                new Vector2(2.58f,  0.00f),
                new Vector2(0.01f,  0.00f)
            }, 36);
            Mesh goldRing = CarHatMeshFactory.BuildTorusMesh("ShowroomPedestalGoldRing", 2.68f, 0.068f, 36, 10);
            Mesh neonRing = CarHatMeshFactory.BuildTorusMesh("ShowroomPedestalNeonRing", 2.25f, 0.036f, 36, 10);

            CreateStudioMesh(parent, "PedestalDeck", deck, Vector3.zero, CartoonUITheme.NavyPanel, unlit: false);
            CreateStudioMesh(parent, "PedestalGoldTrim", goldRing, new Vector3(0f, -0.02f, 0f), CartoonUITheme.SunGold, unlit: true);
            CreateStudioMesh(parent, "PedestalNeonRing", neonRing, new Vector3(0f, 0.01f, 0f), CartoonUITheme.ArcadeBlue, unlit: true);
        }

        private static readonly System.Collections.Generic.Dictionary<ulong, Material> StudioMats =
            new System.Collections.Generic.Dictionary<ulong, Material>();

        private static void CreateStudioMesh(Transform parent, string name, Mesh mesh, Vector3 pos, Color color, bool unlit)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetStudioMat(color, unlit);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Material GetStudioMat(Color color, bool unlit)
        {
            Color32 c = (Color32)color;
            ulong key = ((ulong)c.r) | ((ulong)c.g << 8) | ((ulong)c.b << 16) | (unlit ? (1UL << 24) : 0UL);
            if (StudioMats.TryGetValue(key, out Material cached) && cached != null) return cached;
            Shader s = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"))
                : (Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material mat = new Material(s) { hideFlags = HideFlags.DontUnloadUnusedAsset, color = color };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", 1.8f);
            if (mat.HasProperty("_PsxCrushScale")) mat.SetFloat("_PsxCrushScale", 0.02f);
            StudioMats[key] = mat;
            return mat;
        }

        private void BuildShowcaseCar(Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>("Prefabs/Player/Vehicle Set 1");
            if (prefab != null)
            {
                _carRoot = Instantiate(prefab, parent);
                _carRoot.name = "ShowroomCar";
                // Orient hero front-left 3/4 toward studio camera & rest wheels flush on the pedestal surface!
                _carRoot.transform.localPosition = new Vector3(0f, 0.50f, 0f);
                _carRoot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                _carRoot.transform.localScale = Vector3.one * 0.88f;
                StripGameplayComponents(_carRoot);

                // Mount Hats & ProgressionVisuals on VehicleLogic1 (matching real Lobby & Arena hierarchy!)
                Transform logic = _carRoot.transform.Find("VehicleLogic1");
                _carLogicRoot = logic != null ? logic : _carRoot.transform;
            }
            else
            {
                _carRoot = new GameObject("ShowroomCar");
                _carRoot.transform.SetParent(parent, false);
                _carLogicRoot = _carRoot.transform;
                Mesh fallback = CarHatMeshFactory.BuildBeveledSquareBase("FallbackCarBody", 1.2f, 0.25f, 0.85f);
                GameObject chasis = new GameObject("vehicleChasis");
                chasis.transform.SetParent(_carRoot.transform, false);
                CreateStudioMesh(chasis.transform, "Body", fallback, new Vector3(0f, 0.45f, 0f), CartoonUITheme.CoralRed, false);
            }

            _hatComp = _carLogicRoot.GetComponent<CarHatAttachment>() ?? _carLogicRoot.gameObject.AddComponent<CarHatAttachment>();
            _visComp = _carLogicRoot.GetComponent<CarProgressionVisuals>() ?? _carLogicRoot.gameObject.AddComponent<CarProgressionVisuals>();

            string[] wNames = { "Wheel_FL", "Wheel_FR", "Wheel_BL", "Wheel_BR" };
            for (int i = 0; i < wNames.Length; i++)
                _wheels[i] = FindDeepChild(_carRoot.transform, wNames[i]);
        }

        private static void StripGameplayComponents(GameObject root)
        {
            // Disable/destroy every gameplay MonoBehaviour, AudioSource, Collider, Rigidbody, ParticleSystem, TextMeshPro
            // so the Showroom car is 100% pure visual with zero side effects or physics interactions!
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null) DestroyImmediate(mb);
            foreach (var aud in root.GetComponentsInChildren<AudioSource>(true))
                if (aud != null) DestroyImmediate(aud);
            foreach (var wc in root.GetComponentsInChildren<WheelCollider>(true))
                if (wc != null) DestroyImmediate(wc);
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                if (col != null) DestroyImmediate(col);
            foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true))
                if (rb != null) DestroyImmediate(rb);
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                if (ps != null) DestroyImmediate(ps.gameObject);
            foreach (var tr in root.GetComponentsInChildren<TrailRenderer>(true))
                if (tr != null) DestroyImmediate(tr);

            // Hide any world-space PlayerNumText / Spatula child objects on the preview car
            Transform pText = FindDeepChild(root.transform, "PlayerNumText");
            if (pText != null) pText.gameObject.SetActive(false);
            Transform spat = FindDeepChild(root.transform, "Spatula_Child");
            if (spat != null) spat.gameObject.SetActive(false);
        }

        public void ApplyPreviewLoadout(
            int carColorIndex,
            PaintFinishId paintFinish,
            HatId hat,
            WheelStyleId wheelStyle,
            SpoilerStyleId spoilerStyle,
            TrailId trail,
            UnderglowId underglow)
        {
            if (_carRoot == null) return;
            Color bodyColor = PlayerProgressionStore.GetCarColorDef(carColorIndex).SwatchColor;
            if (_hatComp != null && _hatComp.CurrentHat != hat)
                _hatComp.EquipHat(hat);
            if (_visComp != null)
                _visComp.ApplyFullLoadout(trail, underglow, paintFinish, wheelStyle, spoilerStyle, bodyColor, isLobbyShowcase: true, explicitColorIndex: carColorIndex);
        }

        public void TriggerKoExplosionPreview(KoExplosionId style)
        {
            if (_turntable == null) return;
            CarProgressionVisuals.SpawnKoExplosion(_turntable.position + Vector3.up * 0.65f, style, _turntable, scale: 0.78f);
        }

        public void RotateByDegrees(float deltaDegrees)
        {
            _yawDeg = Mathf.Repeat(_yawDeg + deltaDegrees, 360f);
            _manualSpinHold = 2.2f;
        }

        public void FocusRearQuarterAngle()
        {
            _yawDeg = 35f; // Crisp rear-3/4 angle showing spoilers & exhaust trail plumes clearly!
            _manualSpinHold = 2.6f;
        }

        public void SetCameraActive(bool active)
        {
            if (_cam != null)
            {
                bool allowRender = active && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
                _cam.enabled = allowRender;
            }
        }

        private void Update()
        {
            if (_turntable == null || _cam == null || !_cam.enabled) return;
            float dt = Time.unscaledDeltaTime;

            // Right-Stick turntable rotation from any connected gamepad!
            var pads = UnityEngine.InputSystem.Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                var g = pads[i];
                if (g == null) continue;
                float rx = g.rightStick.x.ReadValue();
                if (Mathf.Abs(rx) > 0.22f)
                {
                    _yawDeg = Mathf.Repeat(_yawDeg - rx * 135f * dt, 360f);
                    _manualSpinHold = 1.6f;
                }
            }

            if (_manualSpinHold > 0f)
                _manualSpinHold -= dt;
            else if (_autoSpin)
                _yawDeg = Mathf.Repeat(_yawDeg + 22f * dt, 360f);

            _turntable.localRotation = Quaternion.Euler(0f, _yawDeg, 0f);

            // Smooth showcase tire spin so 3D Wheel Rims glint dynamically!
            for (int i = 0; i < _wheels.Length; i++)
                if (_wheels[i] != null) _wheels[i].Rotate(Vector3.right, 95f * dt, Space.Self);
        }

        private void OnDestroy()
        {
            if (_cam != null) _cam.targetTexture = null;
            if (_renderTex != null)
            {
                _renderTex.Release();
                Destroy(_renderTex);
                _renderTex = null;
            }
        }

        private static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == targetName) return c;
                Transform nested = FindDeepChild(c, targetName);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
