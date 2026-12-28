using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Derby;
using MotorBrawl.Visuals;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187 (M3): Pooled zero-leak visual & physics controller for Wave 5 TITAN (stomp warning ring + shockwave)
    /// and Wave 10 FINAL BOSS "THE SHREDDER / LA TRITURADORA" (Phase 1 front armor shield, Phase 2 swirling vacuum + stomp,
    /// Phase 3 triple-charge & bumper 4s stun). All procedural meshes/materials live in _ownedAssets and are destroyed in OnDestroy().
    /// </summary>
    public sealed class ScrapBossController : MonoBehaviour
    {
        private readonly List<Object> _ownedAssets = new List<Object>(8);
        private GameObject _stompWarningObj;
        private GameObject _vacuumRingObj;
        private GameObject _frontArmorShieldObj;
        private Material _stompMat;
        private Material _vacuumMat;
        private Material _armorShieldMat;

        // Titan runtime ability state (single Titan active at a time)
        private float _titanCooldown = 4.5f;
        private float _titanStompTelegraph;
        private bool _titanNextIsStomp = true;

        // Cardinal Derby bumper locations (0, 90, 180, 270 deg at r=31m) for Boss Phase 3 4s stun!
        private static readonly Vector3[] CardinalBumperDirs =
        {
            Vector3.right, Vector3.forward, Vector3.left, Vector3.back
        };

        public static ScrapBossController Create(Transform parent)
        {
            var go = new GameObject("ScrapBossController");
            go.transform.SetParent(parent, false);
            var ctrl = go.AddComponent<ScrapBossController>();
            ctrl.BuildVisuals();
            return ctrl;
        }

        private void BuildVisuals()
        {
            _stompMat = MakeOverlayMat("ScrapBossStompMat", new Color(1.0f, 0.18f, 0.14f, 0.56f));
            _vacuumMat = MakeOverlayMat("ScrapBossVacuumMat", new Color(0.70f, 0.25f, 1.0f, 0.42f));
            _armorShieldMat = MakeOverlayMat("ScrapBossFrontShieldMat", new Color(0.18f, 0.85f, 1.0f, 0.60f));

            Mesh stompMesh = BuildRingMesh("ScrapBossStompMesh", 0.72f, 1.0f, 36);
            Mesh vacuumMesh = BuildRingMesh("ScrapBossVacuumMesh", 0.78f, 1.0f, 40);
            Mesh shieldMesh = BuildShieldPlateMesh("ScrapBossShieldMesh", 5.2f, 3.2f, 0.35f);

            _stompWarningObj = CreateOverlayChild("BossStompWarning", stompMesh, _stompMat);
            _vacuumRingObj = CreateOverlayChild("BossVacuumRing", vacuumMesh, _vacuumMat);
            _frontArmorShieldObj = CreateOverlayChild("BossFrontArmorShield", shieldMesh, _armorShieldMat);
        }

        private GameObject CreateOverlayChild(string childName, Mesh mesh, Material mat)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        public void ResetForWave()
        {
            _titanCooldown = 4.5f;
            _titanStompTelegraph = 0f;
            _titanNextIsStomp = true;
            HideAllOverlays();
        }

        public void HideAllOverlays()
        {
            if (_stompWarningObj != null) _stompWarningObj.SetActive(false);
            if (_vacuumRingObj != null) _vacuumRingObj.SetActive(false);
            if (_frontArmorShieldObj != null) _frontArmorShieldObj.SetActive(false);
        }

        public ScrapTitanStepOutput TickTitanVisualsAndTimers(ScrapEnemyUnit titan, Vector3 arenaCenter, float dt)
        {
            ScrapTitanStepOutput outp = ScrapTitanBrain.Step(ref _titanCooldown, ref _titanStompTelegraph, ref _titanNextIsStomp, dt);
            if (_stompWarningObj != null)
            {
                bool showRing = _titanStompTelegraph > 0f && titan != null && titan.IsActive;
                _stompWarningObj.SetActive(showRing);
                if (showRing)
                {
                    float progress = 1f - Mathf.Clamp01(_titanStompTelegraph / ScrapTitanBrain.StompWarningSec);
                    float r = Mathf.Lerp(ScrapTitanBrain.StompRadius * 0.45f, ScrapTitanBrain.StompRadius, progress);
                    Vector3 p = titan.transform.position;
                    _stompWarningObj.transform.position = new Vector3(p.x, arenaCenter.y + 0.14f, p.z);
                    _stompWarningObj.transform.localScale = new Vector3(r, 1f, r);
                }
            }
            return outp;
        }

        public void UpdateShredderVisuals(ScrapEnemyUnit boss, ScrapBossState state, Vector3 arenaCenter, float timeSec)
        {
            if (boss == null || !boss.IsActive || state == null || state.IsDead)
            {
                HideAllOverlays();
                return;
            }

            Vector3 bp = boss.transform.position;

            // Phase 1 Armored: glowing energy shield plate mounted on the front face
            if (_frontArmorShieldObj != null)
            {
                bool armored = state.Phase == 1 && !state.IsInvulnerable;
                _frontArmorShieldObj.SetActive(armored);
                if (armored)
                {
                    _frontArmorShieldObj.transform.position = bp + boss.transform.forward * 3.8f + Vector3.up * 0.6f;
                    _frontArmorShieldObj.transform.rotation = boss.transform.rotation;
                }
            }

            // Phase 2 Vacuum Pull: pulsing inward swirling vortex ring around The Shredder
            if (_vacuumRingObj != null)
            {
                bool vacuuming = state.Action == ScrapBossAction.VacuumPull;
                _vacuumRingObj.SetActive(vacuuming);
                if (vacuuming)
                {
                    float pulse = 12f + 4f * (1f - ((timeSec * 2.2f) % 1f));
                    _vacuumRingObj.transform.position = new Vector3(bp.x, arenaCenter.y + 0.16f, bp.z);
                    _vacuumRingObj.transform.localScale = new Vector3(pulse, 1f, pulse);
                    _vacuumRingObj.transform.rotation = Quaternion.Euler(0f, timeSec * 180f, 0f);
                }
            }

            // Phase 2 Stomp Telegraph: expanding crimson blast circle (radius 11m)
            if (_stompWarningObj != null)
            {
                bool stomping = state.Action == ScrapBossAction.StompTelegraph;
                _stompWarningObj.SetActive(stomping);
                if (stomping)
                {
                    float progress = 1f - Mathf.Clamp01(state.ActionTimer / ScrapBossState.Phase2StompTelegraphSec);
                    float r = Mathf.Lerp(ScrapBossState.Phase2StompRadius * 0.45f, ScrapBossState.Phase2StompRadius, progress);
                    _stompWarningObj.transform.position = new Vector3(bp.x, arenaCenter.y + 0.14f, bp.z);
                    _stompWarningObj.transform.localScale = new Vector3(r, 1f, r);
                }
            }
        }

        /// <summary>
        /// Checks whether The Shredder crashed into one of the 4 cardinal Derby arena bumpers during Phase 3 Meltdown
        /// (triggers 4s vulnerable stun per Plan Section 3.5!).
        /// </summary>
        public static bool IsNearArenaBumper(Vector3 bossPos, Vector3 arenaCenter)
        {
            const float bumperRingRadius = 30.8f;
            for (int i = 0; i < CardinalBumperDirs.Length; i++)
            {
                Vector3 bumperPos = arenaCenter + CardinalBumperDirs[i] * bumperRingRadius;
                Vector3 d = bossPos - bumperPos;
                d.y = 0f;
                if (d.sqrMagnitude <= 28.0f) // ~5.3m contact reach for 7m-wide boss
                    return true;
            }
            return false;
        }

        private Material MakeOverlayMat(string matName, Color col)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            var m = new Material(sh) { name = matName };
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            if (m.HasProperty("_Cull")) m.SetInt("_Cull", (int)CullMode.Off);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            m.renderQueue = (int)RenderQueue.Transparent;
            _ownedAssets.Add(m);
            return m;
        }

        private Mesh BuildRingMesh(string meshName, float innerR, float outerR, int segs)
        {
            var mesh = new Mesh { name = meshName };
            var verts = new Vector3[segs * 2];
            var norms = new Vector3[segs * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                norms[i * 2] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;
                int next = (i + 1) % segs;
                int t = i * 6;
                tris[t] = i * 2; tris[t + 1] = next * 2 + 1; tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2; tris[t + 4] = next * 2; tris[t + 5] = next * 2 + 1;
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            _ownedAssets.Add(mesh);
            return mesh;
        }

        private Mesh BuildShieldPlateMesh(string meshName, float width, float height, float depth)
        {
            float hw = width * 0.5f, hh = height * 0.5f, hd = depth * 0.5f;
            var mesh = new Mesh { name = meshName };
            mesh.vertices = new[]
            {
                new Vector3(-hw, -hh,  hd), new Vector3( hw, -hh,  hd), new Vector3( hw,  hh,  hd), new Vector3(-hw,  hh,  hd),
                new Vector3( hw, -hh, -hd), new Vector3(-hw, -hh, -hd), new Vector3(-hw,  hh, -hd), new Vector3( hw,  hh, -hd)
            };
            mesh.triangles = new[]
            {
                0, 2, 1, 0, 3, 2,
                4, 6, 5, 4, 7, 6,
                3, 7, 2, 3, 6, 7,
                5, 1, 4, 5, 0, 1,
                5, 3, 0, 5, 6, 3,
                1, 7, 4, 1, 2, 7
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedAssets.Add(mesh);
            return mesh;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null) Destroy(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
        }
    }
}
