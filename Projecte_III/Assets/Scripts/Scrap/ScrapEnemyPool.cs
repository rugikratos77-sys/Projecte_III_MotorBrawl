using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187: Fixed-capacity zero-allocation enemy object pool (32 units max).
    /// Shares ONE ScrapEnemyMeshFactory, ONE zero-friction PhysicMaterial, and shared indicator meshes/materials
    /// across all enemies -> 0 runtime allocations and 0 leaks on unload.
    /// </summary>
    public sealed class ScrapEnemyPool
    {
        private readonly Transform _parent;
        private readonly ScrapEnemyMeshFactory _meshFactory;
        private readonly PhysicMaterial _slidePhysicMat;
        private readonly Mesh _telegraphStripeMesh;
        private readonly Mesh _guardianRingMesh;
        private readonly Material _telegraphMat;
        private readonly Material _guardianAuraMat;
        private readonly ScrapEnemyUnit[] _pool;
        private readonly List<ScrapEnemyUnit> _active = new List<ScrapEnemyUnit>(ScrapCatalog.EnemyPoolCapacity);
        private int _nextEnemyId = 1;

        public IReadOnlyList<ScrapEnemyUnit> ActiveUnits => _active;
        public int ActiveCount => _active.Count;
        public int Capacity => _pool.Length;
        public int FreeSlotsCount => _pool.Length - _active.Count;
        public ScrapEnemyMeshFactory MeshFactory => _meshFactory;

        public ScrapEnemyUnit GetUnitByPoolIndex(int poolIndex)
        {
            if (poolIndex < 0 || poolIndex >= _pool.Length) return null;
            return _pool[poolIndex];
        }

        /// <summary>
        /// F-187 (M4): Client-only mirror spawn/activate at an exact Host PoolIndex (kinematic, zero physics drift).
        /// </summary>
        public ScrapEnemyUnit ActivateClientMirrorSlot(int poolIndex, ScrapEnemyKind kind, byte generation, Vector3 pos, Quaternion rot)
        {
            if (poolIndex < 0 || poolIndex >= _pool.Length) return null;
            ScrapEnemyUnit u = _pool[poolIndex];
            ScrapEnemyDef def = ScrapCatalog.GetEnemy(kind);
            ScrapVehicleSpec spec = _meshFactory.GetSpec(kind);

            u.ResetForSpawn(poolIndex + 1, kind, def, def.Hp, pos, rot, spec, false);
            u.Generation = generation;
            if (u.Rb != null)
            {
                u.Rb.isKinematic = true;
                u.Rb.useGravity = false;
            }
            if (!_active.Contains(u))
                _active.Add(u);
            return u;
        }

        public ScrapEnemyPool(Transform parent, int capacity = ScrapCatalog.EnemyPoolCapacity)
        {
            _parent = parent;
            _meshFactory = new ScrapEnemyMeshFactory();
            _slidePhysicMat = new PhysicMaterial("ScrapEnemyZeroFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0.2f,
                frictionCombine = PhysicMaterialCombine.Minimum,
                bounceCombine = PhysicMaterialCombine.Average
            };

            _telegraphStripeMesh = BuildTelegraphStripeMesh(1.8f, 14.5f);
            _guardianRingMesh = BuildRingMesh(ScrapEnemyBrain.GuardianAuraRadius - 0.55f, ScrapEnemyBrain.GuardianAuraRadius, 28);
            _telegraphMat = CreateTransparentOverlayMaterial("ScrapRammerTelegraphMat", new Color(1f, 0.22f, 0.14f, 0.62f));
            _guardianAuraMat = CreateTransparentOverlayMaterial("ScrapGuardianAuraMat", new Color(0.05f, 0.85f, 1f, 0.34f));

            int cap = Mathf.Clamp(capacity, 8, ScrapCatalog.EnemyPoolCapacity);
            _pool = new ScrapEnemyUnit[cap];
            for (int i = 0; i < cap; i++)
                _pool[i] = CreatePooledUnit(i);
        }

        private ScrapEnemyUnit CreatePooledUnit(int index)
        {
            GameObject go = new GameObject($"ScrapEnemy_{index:00}");
            go.transform.SetParent(_parent, false);
            go.tag = "vehicleElement";
            go.layer = 3; // Layer 3 ("Player") so immune respawning cars on layer 9 pass cleanly

            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.sharedMaterial = _slidePhysicMat;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            // F-202: Visual-only MotorBrawl vehicle rig (Body + 4 Wheels + Role Attachment, zero child colliders!)
            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(go.transform, false);

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(visualRoot.transform, false);
            MeshFilter mf = bodyGo.AddComponent<MeshFilter>();
            MeshRenderer mr = bodyGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _meshFactory.SharedMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;

            var wheelFilters = new MeshFilter[4];
            var wheelRenderers = new MeshRenderer[4];
            var wheelTransforms = new Transform[4];
            for (int w = 0; w < 4; w++)
            {
                GameObject wGo = new GameObject($"Wheel_{w}");
                wGo.transform.SetParent(visualRoot.transform, false);
                wheelFilters[w] = wGo.AddComponent<MeshFilter>();
                MeshRenderer wMr = wGo.AddComponent<MeshRenderer>();
                wMr.sharedMaterial = _meshFactory.SharedMaterial;
                wMr.shadowCastingMode = ShadowCastingMode.On;
                wheelRenderers[w] = wMr;
                wheelTransforms[w] = wGo.transform;
                wGo.SetActive(false);
            }

            GameObject attachGo = new GameObject("RoleAttachment");
            attachGo.transform.SetParent(visualRoot.transform, false);
            MeshFilter attachMf = attachGo.AddComponent<MeshFilter>();
            MeshRenderer attachMr = attachGo.AddComponent<MeshRenderer>();
            attachMr.sharedMaterial = _meshFactory.AttachmentMaterial;
            attachMr.shadowCastingMode = ShadowCastingMode.On;
            attachGo.SetActive(false);

            // Pooled Rammer ground telegraph stripe (inactive unless Rammer is telegraphing)
            GameObject stripe = new GameObject("TelegraphStripe");
            stripe.transform.SetParent(go.transform, false);
            stripe.AddComponent<MeshFilter>().sharedMesh = _telegraphStripeMesh;
            MeshRenderer stripeMr = stripe.AddComponent<MeshRenderer>();
            stripeMr.sharedMaterial = _telegraphMat;
            stripeMr.shadowCastingMode = ShadowCastingMode.Off;
            stripeMr.receiveShadows = false;
            stripe.SetActive(false);

            // Pooled Guardian 6m aura ring (inactive unless this unit is a Guardian)
            GameObject aura = new GameObject("GuardianAuraRing");
            aura.transform.SetParent(go.transform, false);
            aura.AddComponent<MeshFilter>().sharedMesh = _guardianRingMesh;
            MeshRenderer auraMr = aura.AddComponent<MeshRenderer>();
            auraMr.sharedMaterial = _guardianAuraMat;
            auraMr.shadowCastingMode = ShadowCastingMode.Off;
            auraMr.receiveShadows = false;
            aura.SetActive(false);

            ScrapEnemyUnit unit = go.AddComponent<ScrapEnemyUnit>();
            unit.PoolIndex = index;
            unit.Rb = rb;
            unit.BoxCol = bc;
            unit.VisualRoot = visualRoot.transform;
            unit.MeshFilterRef = mf;
            unit.MeshRendererRef = mr;
            unit.WheelFilters = wheelFilters;
            unit.WheelRenderers = wheelRenderers;
            unit.WheelTransforms = wheelTransforms;
            unit.AttachmentFilter = attachMf;
            unit.AttachmentRenderer = attachMr;
            unit.TelegraphStripeObj = stripe;
            unit.GuardianAuraRingObj = aura;
            unit.Deactivate();
            return unit;
        }

        public ScrapEnemyUnit Spawn(
            ScrapEnemyKind kind,
            float scaledHp,
            Vector3 worldPos,
            Quaternion worldRot,
            bool forceTargetReactor)
        {
            ScrapEnemyUnit freeUnit = null;
            for (int i = 0; i < _pool.Length; i++)
            {
                if (!_pool[i].IsActive)
                {
                    freeUnit = _pool[i];
                    break;
                }
            }
            if (freeUnit == null) return null;

            ScrapEnemyDef def = ScrapCatalog.GetEnemy(kind);
            ScrapVehicleSpec spec = _meshFactory.GetSpec(kind);

            freeUnit.ResetForSpawn(
                _nextEnemyId++,
                kind,
                def,
                scaledHp,
                worldPos,
                worldRot,
                spec,
                forceTargetReactor);
            _active.Add(freeUnit);
            return freeUnit;
        }

        public void Despawn(ScrapEnemyUnit unit)
        {
            if (unit == null) return;
            unit.Deactivate();
            _active.Remove(unit);
        }

        public void ClearAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null)
                    _active[i].Deactivate();
            }
            _active.Clear();
        }

        public int CountActiveSplitters()
        {
            int count = 0;
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i] != null && _active[i].IsActive && _active[i].Kind == ScrapEnemyKind.Splitter)
                    count++;
            }
            return count;
        }

        public ScrapEnemyUnit FindNearestEnemy(Vector3 fromPos, float maxRadius = float.MaxValue)
        {
            ScrapEnemyUnit best = null;
            float bestSq = maxRadius < float.MaxValue ? maxRadius * maxRadius : float.MaxValue;
            for (int i = 0; i < _active.Count; i++)
            {
                ScrapEnemyUnit u = _active[i];
                if (u == null || !u.IsActive || ScrapCatalog.IsAlliedActor(u.Kind)) continue;
                Vector3 d = u.transform.position - fromPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = u;
                }
            }
            return best;
        }

        public ScrapEnemyUnit FindReactorThreat(Vector3 arenaCenter, float maxReactorDist = 14.5f)
        {
            ScrapEnemyUnit best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _active.Count; i++)
            {
                ScrapEnemyUnit u = _active[i];
                if (u == null || !u.IsActive || ScrapCatalog.IsAlliedActor(u.Kind)) continue;
                float dist = DerbyArenaEngine.DistanceFromCenterXZ(u.transform.position, arenaCenter);
                bool isKamikaze = u.Kind == ScrapEnemyKind.Kamikaze;
                if (dist > maxReactorDist && !isKamikaze) continue;
                float score = isKamikaze ? dist * 0.55f : dist;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = u;
                }
            }
            return best;
        }

        public int CountEnemiesWithin(Vector3 origin, float radius)
        {
            int count = 0;
            float rSq = radius * radius;
            for (int i = 0; i < _active.Count; i++)
            {
                ScrapEnemyUnit u = _active[i];
                if (u == null || !u.IsActive || ScrapCatalog.IsAlliedActor(u.Kind)) continue;
                Vector3 d = u.transform.position - origin;
                d.y = 0f;
                if (d.sqrMagnitude <= rSq) count++;
            }
            return count;
        }

        public ScrapEnemyUnit FindBestTargetForAiBot(
            int botSlot,
            Vector3 botPos,
            Vector3 arenaCenter,
            int[] claimedEnemyIds,
            Vector3[] humanPositions,
            int humanCount,
            bool reactorThreatsOnly)
        {
            ScrapEnemyUnit best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _active.Count; i++)
            {
                ScrapEnemyUnit u = _active[i];
                if (u == null || !u.IsActive || ScrapCatalog.IsAlliedActor(u.Kind)) continue;

                float distReactor = DerbyArenaEngine.DistanceFromCenterXZ(u.transform.position, arenaCenter);
                bool isKamikaze = u.Kind == ScrapEnemyKind.Kamikaze;
                if (reactorThreatsOnly && distReactor > 14.5f && !isKamikaze) continue;

                float distBot = Vector3.Distance(botPos, u.transform.position);
                float score = reactorThreatsOnly
                    ? (isKamikaze ? distReactor * 0.55f : distReactor) + distBot * 0.35f
                    : distBot;

                // De-duplicate across AI bots so teammates fan out instead of clumping on one enemy!
                if (claimedEnemyIds != null)
                {
                    for (int s = 0; s < claimedEnemyIds.Length; s++)
                    {
                        if (s != botSlot && claimedEnemyIds[s] == u.EnemyId)
                            score += 14f;
                    }
                }

                // Prefer enemies that an alive human player isn't already right on top of (covers flanks!)
                if (humanPositions != null)
                {
                    for (int h = 0; h < humanCount; h++)
                    {
                        if (Vector3.Distance(humanPositions[h], u.transform.position) < 5.5f)
                            score += 10f;
                    }
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    best = u;
                }
            }
            return best;
        }

        public void FillActiveEnemyRigidbodies(List<Rigidbody> targetList)
        {
            if (targetList == null) return;
            for (int i = 0; i < _active.Count; i++)
            {
                ScrapEnemyUnit u = _active[i];
                if (u == null || !u.IsActive || ScrapCatalog.IsAlliedActor(u.Kind)) continue;
                if (u.Rb != null && !u.Rb.isKinematic)
                    targetList.Add(u.Rb);
            }
        }

        public void DisposeOwnedAssets()
        {
            ClearAll();
            _meshFactory.Dispose();
            if (_slidePhysicMat != null) Object.Destroy(_slidePhysicMat);
            if (_telegraphStripeMesh != null) Object.Destroy(_telegraphStripeMesh);
            if (_guardianRingMesh != null) Object.Destroy(_guardianRingMesh);
            if (_telegraphMat != null) Object.Destroy(_telegraphMat);
            if (_guardianAuraMat != null) Object.Destroy(_guardianAuraMat);
        }

        private static Mesh BuildTelegraphStripeMesh(float width, float length)
        {
            float hw = width * 0.5f;
            var mesh = new Mesh { name = "ScrapTelegraphStripe" };
            mesh.vertices = new[]
            {
                new Vector3(-hw, 0f, 0.8f),
                new Vector3( hw, 0f, 0.8f),
                new Vector3( hw, 0f, 0.8f + length),
                new Vector3(-hw, 0f, 0.8f + length)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildRingMesh(float innerR, float outerR, int segments)
        {
            var mesh = new Mesh { name = "ScrapGuardianRing" };
            var verts = new Vector3[segments * 2];
            var norms = new Vector3[segments * 2];
            var tris = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                norms[i * 2] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;

                int next = (i + 1) % segments;
                int t = i * 6;
                tris[t] = i * 2;
                tris[t + 1] = next * 2 + 1;
                tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = next * 2;
                tris[t + 5] = next * 2 + 1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateTransparentOverlayMaterial(string name, Color color)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            var mat = new Material(sh) { name = name };
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // URP Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }
    }
}
