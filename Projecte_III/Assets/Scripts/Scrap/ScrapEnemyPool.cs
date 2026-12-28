using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187: Fixed-capacity zero-allocation enemy object pool (32 units max).
    /// Shares ONE ScrapEnemyMeshFactory and ONE zero-friction PhysicMaterial across all enemies -> 0 leaks.
    /// </summary>
    public sealed class ScrapEnemyPool
    {
        private readonly Transform _parent;
        private readonly ScrapEnemyMeshFactory _meshFactory;
        private readonly PhysicMaterial _slidePhysicMat;
        private readonly ScrapEnemyUnit[] _pool;
        private readonly List<ScrapEnemyUnit> _active = new List<ScrapEnemyUnit>(ScrapCatalog.EnemyPoolCapacity);
        private int _nextEnemyId = 1;

        public IReadOnlyList<ScrapEnemyUnit> ActiveUnits => _active;
        public int ActiveCount => _active.Count;
        public ScrapEnemyMeshFactory MeshFactory => _meshFactory;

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

            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _meshFactory.SharedMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.sharedMaterial = _slidePhysicMat;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            ScrapEnemyUnit unit = go.AddComponent<ScrapEnemyUnit>();
            unit.PoolIndex = index;
            unit.Rb = rb;
            unit.BoxCol = bc;
            unit.MeshFilterRef = mf;
            unit.MeshRendererRef = mr;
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
            Mesh mesh = _meshFactory.GetMesh(kind);
            Vector3 colSize = _meshFactory.GetColliderSize(kind);

            freeUnit.ResetForSpawn(
                _nextEnemyId++,
                kind,
                def,
                scaledHp,
                worldPos,
                worldRot,
                mesh,
                _meshFactory.SharedMaterial,
                colSize,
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
            if (_slidePhysicMat != null)
                Object.Destroy(_slidePhysicMat);
        }
    }
}
