using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187 (M3): Zero-leak procedural 3D indicators for special SCRAP wave objectives:
    /// - Territory: 3 glowing 5m-radius capture rings at r=14m (dynamically tinted Neutral / Held / Contested / Enemy)
    /// - Escort: subtle glowing orbital guide ring at r=20m for the allied Escort Truck's 2-lap route
    /// - Hunt: spinning golden target beacon hovering above the Fugitive so players track it effortlessly at max zoom
    /// All meshes and materials are registered in _ownedAssets and destroyed cleanly in OnDestroy().
    /// </summary>
    public sealed class ScrapObjectiveActors : MonoBehaviour
    {
        private readonly List<Object> _ownedAssets = new List<Object>(12);
        private readonly MeshRenderer[] _zoneRings = new MeshRenderer[ScrapObjectiveTracker.TerritoryZoneCount];
        private readonly MeshRenderer[] _zoneDiamonds = new MeshRenderer[ScrapObjectiveTracker.TerritoryZoneCount];
        private readonly GameObject[] _rescueRoots = new GameObject[ScrapMatchEngine.MaxPlayers];
        private readonly MeshRenderer[] _rescueRings = new MeshRenderer[ScrapMatchEngine.MaxPlayers];
        private readonly MeshRenderer[] _rescueBeacons = new MeshRenderer[ScrapMatchEngine.MaxPlayers];
        private GameObject _territoryRoot;
        private GameObject _escortTrackObj;
        private GameObject _huntBeaconObj;

        private Material _neutralMat;
        private Material _playerHeldMat;
        private Material _contestedMat;
        private Material _enemyHeldMat;
        private Material _escortMat;
        private Material _huntBeaconMat;

        public static ScrapObjectiveActors Create(Transform parent, Vector3 arenaCenter)
        {
            var root = new GameObject("ScrapObjectiveActors");
            root.transform.SetParent(parent, false);
            root.transform.position = arenaCenter;
            var actors = root.AddComponent<ScrapObjectiveActors>();
            actors.Build(arenaCenter);
            return actors;
        }

        private void Build(Vector3 arenaCenter)
        {
            _neutralMat = MakeOverlayMat("ScrapZoneNeutral", new Color(0.65f, 0.72f, 0.85f, 0.36f));
            _playerHeldMat = MakeOverlayMat("ScrapZoneHeld", new Color(0.16f, 0.96f, 0.35f, 0.56f));
            _contestedMat = MakeOverlayMat("ScrapZoneContested", new Color(1.0f, 0.84f, 0.12f, 0.58f));
            _enemyHeldMat = MakeOverlayMat("ScrapZoneEnemy", new Color(1.0f, 0.20f, 0.24f, 0.54f));
            _escortMat = MakeOverlayMat("ScrapEscortTrack", new Color(0.12f, 0.88f, 0.96f, 0.28f));
            _huntBeaconMat = MakeOverlayMat("ScrapHuntBeacon", new Color(1.0f, 0.86f, 0.12f, 0.85f));

            Mesh zoneRingMesh = BuildRingMesh("ScrapZoneRingMesh", ScrapObjectiveTracker.TerritoryZoneRadius - 0.55f, ScrapObjectiveTracker.TerritoryZoneRadius, 32);
            Mesh diamondMesh = BuildDiamondMesh("ScrapZoneDiamondMesh", 0.55f, 1.15f);
            Mesh escortTrackMesh = BuildRingMesh("ScrapEscortRingMesh", ScrapObjectiveTracker.EscortOrbitRadius - 0.45f, ScrapObjectiveTracker.EscortOrbitRadius + 0.45f, 56);
            Mesh huntRingMesh = BuildRingMesh("ScrapHuntBeaconMesh", 1.5f, 2.0f, 20);
            Mesh rescueRingMesh = BuildRingMesh("ScrapRescueRingMesh", ScrapCatalog.ReviveRadius - 0.50f, ScrapCatalog.ReviveRadius, 32);

            // 4. F-197: 4 pooled 3D Rescue Rings (exact 3.6m ReviveRadius) + SOS Beacons for downed players
            for (int p = 0; p < ScrapMatchEngine.MaxPlayers; p++)
            {
                var rRoot = new GameObject($"RescueZone_P{p + 1}");
                rRoot.transform.SetParent(transform, false);

                var rRing = new GameObject("Ring");
                rRing.transform.SetParent(rRoot.transform, false);
                rRing.AddComponent<MeshFilter>().sharedMesh = rescueRingMesh;
                var rMr = rRing.AddComponent<MeshRenderer>();
                rMr.sharedMaterial = _enemyHeldMat;
                rMr.shadowCastingMode = ShadowCastingMode.Off;
                rMr.receiveShadows = false;

                var rBeacon = new GameObject("SosBeacon");
                rBeacon.transform.SetParent(rRoot.transform, false);
                rBeacon.transform.localPosition = new Vector3(0f, 2.5f, 0f);
                rBeacon.AddComponent<MeshFilter>().sharedMesh = diamondMesh;
                var bMr = rBeacon.AddComponent<MeshRenderer>();
                bMr.sharedMaterial = _enemyHeldMat;
                bMr.shadowCastingMode = ShadowCastingMode.Off;
                bMr.receiveShadows = false;

                rRoot.SetActive(false);
                _rescueRoots[p] = rRoot;
                _rescueRings[p] = rMr;
                _rescueBeacons[p] = bMr;
            }

            // 1. Territory 3 capture zones (r = 14m, radius 5m)
            _territoryRoot = new GameObject("TerritoryZones");
            _territoryRoot.transform.SetParent(transform, false);
            for (int z = 0; z < ScrapObjectiveTracker.TerritoryZoneCount; z++)
            {
                Vector3 worldPos = ScrapObjectiveTracker.GetTerritoryZoneCenter(z, arenaCenter);
                var zoneGo = new GameObject($"Zone_{z + 1}");
                zoneGo.transform.SetParent(_territoryRoot.transform, false);
                zoneGo.transform.localPosition = new Vector3(worldPos.x - arenaCenter.x, 0.10f, worldPos.z - arenaCenter.z);

                var ring = new GameObject("Ring");
                ring.transform.SetParent(zoneGo.transform, false);
                ring.AddComponent<MeshFilter>().sharedMesh = zoneRingMesh;
                var rmr = ring.AddComponent<MeshRenderer>();
                rmr.sharedMaterial = _neutralMat;
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                rmr.receiveShadows = false;
                _zoneRings[z] = rmr;

                var dia = new GameObject("Beacon");
                dia.transform.SetParent(zoneGo.transform, false);
                dia.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                dia.AddComponent<MeshFilter>().sharedMesh = diamondMesh;
                var dmr = dia.AddComponent<MeshRenderer>();
                dmr.sharedMaterial = _neutralMat;
                dmr.shadowCastingMode = ShadowCastingMode.Off;
                dmr.receiveShadows = false;
                _zoneDiamonds[z] = dmr;
            }
            _territoryRoot.SetActive(false);

            // 2. Escort 2-lap track guide ring
            _escortTrackObj = new GameObject("EscortTrackRing");
            _escortTrackObj.transform.SetParent(transform, false);
            _escortTrackObj.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            _escortTrackObj.AddComponent<MeshFilter>().sharedMesh = escortTrackMesh;
            var emr = _escortTrackObj.AddComponent<MeshRenderer>();
            emr.sharedMaterial = _escortMat;
            emr.shadowCastingMode = ShadowCastingMode.Off;
            emr.receiveShadows = false;
            _escortTrackObj.SetActive(false);

            // 3. Hunt Fugitive overhead spinning target ring
            _huntBeaconObj = new GameObject("HuntFugitiveBeacon");
            _huntBeaconObj.transform.SetParent(transform, false);
            _huntBeaconObj.AddComponent<MeshFilter>().sharedMesh = huntRingMesh;
            var hmr = _huntBeaconObj.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = _huntBeaconMat;
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;
            _huntBeaconObj.SetActive(false);
        }

        public void SetActiveObjective(ScrapObjective objective, bool combatVisible)
        {
            if (_territoryRoot != null) _territoryRoot.SetActive(combatVisible && objective == ScrapObjective.Territory);
            if (_escortTrackObj != null) _escortTrackObj.SetActive(combatVisible && objective == ScrapObjective.Escort);
            if (_huntBeaconObj != null && (!combatVisible || objective != ScrapObjective.Hunt))
                _huntBeaconObj.SetActive(false);
        }

        public void UpdateTerritoryVisuals(int zoneMask, float timeSec)
        {
            if (_territoryRoot == null || !_territoryRoot.activeSelf) return;
            for (int z = 0; z < ScrapObjectiveTracker.TerritoryZoneCount; z++)
            {
                var ctrl = (ScrapZoneControl)((zoneMask >> (z * 2)) & 0x3);
                Material mat = _neutralMat;
                if (ctrl == ScrapZoneControl.Players) mat = _playerHeldMat;
                else if (ctrl == ScrapZoneControl.Contested) mat = _contestedMat;
                else if (ctrl == ScrapZoneControl.Enemies) mat = _enemyHeldMat;

                if (_zoneRings[z] != null) _zoneRings[z].sharedMaterial = mat;
                if (_zoneDiamonds[z] != null)
                {
                    _zoneDiamonds[z].sharedMaterial = mat;
                    _zoneDiamonds[z].transform.localPosition = new Vector3(0f, 2.2f + Mathf.Sin(timeSec * 3.5f + z) * 0.25f, 0f);
                    _zoneDiamonds[z].transform.localRotation = Quaternion.Euler(0f, timeSec * 110f + z * 45f, 0f);
                }
            }
        }

        public void UpdateDownedRescueRings(
            Vector3[] carPositions,
            bool[] isDowned,
            float[] reviveProgress01,
            Vector3 arenaCenter,
            float timeSec,
            bool combatActive)
        {
            for (int p = 0; p < ScrapMatchEngine.MaxPlayers; p++)
            {
                GameObject root = _rescueRoots[p];
                if (root == null) continue;
                bool show = combatActive && isDowned != null && p < isDowned.Length && isDowned[p]
                    && carPositions != null && p < carPositions.Length;
                if (root.activeSelf != show) root.SetActive(show);
                if (!show) continue;

                Vector3 pos = carPositions[p];
                root.transform.position = new Vector3(pos.x, arenaCenter.y + 0.14f, pos.z);

                float prog = (reviveProgress01 != null && p < reviveProgress01.Length) ? reviveProgress01[p] : 0f;
                bool activelyReviving = prog > 0.01f;
                bool flashGold = !activelyReviving && ((((int)(timeSec * 4.5f)) & 1) == 0);
                Material mat = activelyReviving ? _playerHeldMat : (flashGold ? _contestedMat : _enemyHeldMat);

                if (_rescueRings[p] != null)
                {
                    _rescueRings[p].sharedMaterial = mat;
                    float ringPulse = activelyReviving
                        ? (1.0f - prog * 0.12f)
                        : (1.0f + 0.05f * Mathf.Sin(timeSec * 6.5f));
                    _rescueRings[p].transform.localScale = new Vector3(ringPulse, 1f, ringPulse);
                }
                if (_rescueBeacons[p] != null)
                {
                    _rescueBeacons[p].sharedMaterial = mat;
                    _rescueBeacons[p].transform.localPosition = new Vector3(0f, 2.5f + Mathf.Sin(timeSec * 5.0f + p) * 0.35f, 0f);
                    _rescueBeacons[p].transform.localRotation = Quaternion.Euler(0f, timeSec * (activelyReviving ? 220f : 120f), 0f);
                }
            }
        }

        public void UpdateHuntBeacon(Vector3? fugitiveWorldPos, float timeSec)
        {
            if (_huntBeaconObj == null) return;
            if (!fugitiveWorldPos.HasValue)
            {
                if (_huntBeaconObj.activeSelf) _huntBeaconObj.SetActive(false);
                return;
            }
            if (!_huntBeaconObj.activeSelf) _huntBeaconObj.SetActive(true);
            Vector3 p = fugitiveWorldPos.Value;
            _huntBeaconObj.transform.position = new Vector3(p.x, p.y + 0.15f, p.z);
            float pulse = 1f + 0.14f * Mathf.Sin(timeSec * 8f);
            _huntBeaconObj.transform.localScale = new Vector3(pulse, 1f, pulse);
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

        private Mesh BuildDiamondMesh(string meshName, float radius, float halfHeight)
        {
            var mesh = new Mesh { name = meshName };
            mesh.vertices = new[]
            {
                new Vector3(0f, halfHeight, 0f),
                new Vector3(radius, 0f, 0f),
                new Vector3(0f, 0f, radius),
                new Vector3(-radius, 0f, 0f),
                new Vector3(0f, 0f, -radius),
                new Vector3(0f, -halfHeight, 0f)
            };
            mesh.triangles = new[]
            {
                0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4,
                5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1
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
