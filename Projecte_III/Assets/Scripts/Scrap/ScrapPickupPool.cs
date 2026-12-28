using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    public sealed class ScrapPickupPool : MonoBehaviour
    {
        private const float RestHeight = .85f;
        private const float FlightTime = .58f;
        private const float Lifetime = 28f;
        private const float PullSpeed = 14f;

        private struct Pickup
        {
            public Transform Transform;
            public float Age, StartY;
            public int Value;
        }

        private readonly ScrapAssets _assets = new ScrapAssets();
        private Pickup[] _slots;
        public int ActiveCount { get; private set; }

        public static ScrapPickupPool Create(Transform parent, int capacity = 48)
        {
            var root = new GameObject("Scrap Pickups");
            root.transform.SetParent(parent, false);
            var pool = root.AddComponent<ScrapPickupPool>();
            pool.Warm(Mathf.Max(0, capacity));
            return pool;
        }

        private void Warm(int capacity)
        {
            var g = new ScrapGeometry();
            g.Drum(0, 0, 0, 0, .66f, .66f, .36f, 6, bore: .31f);
            for (int i = 0; i < 6; i++)
            {
                var yaw = Quaternion.Euler(0, i * 60, 0);
                Vector3 p = yaw * (Vector3.forward * .68f);
                g.Box(0, p.x, 0, p.z, .34f, .31f, .35f, yaw);
            }
            Mesh gear = _assets.Own(g.Finish("Scrap Hex Gear"));
            Material gold = _assets.Paint("Scrap Gold", Color.Lerp(CartoonUITheme.SunGoldDark, CartoonUITheme.SunGold, .53f));
            if (gold.HasProperty("_OutlinePixels")) gold.SetFloat("_OutlinePixels", 1.25f);

            _slots = new Pickup[capacity];
            for (int i = 0; i < capacity; i++)
            {
                var go = new GameObject("Scrap Gear " + i);
                go.SetActive(false);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = gear;
                go.AddComponent<MeshRenderer>().sharedMaterial = gold;
                _slots[i].Transform = go.transform;
            }
        }

        public Vector3? FindNearestPickup(Vector3 fromPos, float maxRadius = 18f)
        {
            if (_slots == null || ActiveCount <= 0) return null;
            float bestSq = maxRadius * maxRadius;
            Vector3? best = null;
            for (int i = 0; i < ActiveCount; i++)
            {
                Transform t = _slots[i].Transform;
                if (t == null) continue;
                Vector3 d = t.position - fromPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = t.position;
                }
            }
            return best;
        }

        public void Spawn(Vector3 worldPos, int scrapValue)
        {
            if (scrapValue <= 0 || _slots.Length == 0) return;
            if (ActiveCount == _slots.Length)
            {
                // Keep the payout at capacity without evicting an uncollected drop or growing the pool.
                int nearest = 0;
                float best = float.PositiveInfinity;
                for (int i = 0; i < ActiveCount; i++)
                {
                    float d = (_slots[i].Transform.position - worldPos).sqrMagnitude;
                    if (d >= best) continue;
                    nearest = i;
                    best = d;
                }
                _slots[nearest].Value += scrapValue;
                return;
            }

            ref Pickup drop = ref _slots[ActiveCount++];
            drop.Age = 0;
            drop.Value = scrapValue;
            drop.StartY = Mathf.Max(.35f, worldPos.y);
            worldPos.y = drop.StartY;
            drop.Transform.SetPositionAndRotation(worldPos, Quaternion.Euler(26, 0, 0));
            drop.Transform.gameObject.SetActive(true);
        }

        public int TickAndCollect(float dt, Vector3[] carPositions, bool[] canCollect,
            float magnetRadius = 5.5f, float collectRadius = 2.4f)
        {
            dt = Mathf.Max(0, dt);
            int cars = Mathf.Min(carPositions?.Length ?? 0, canCollect?.Length ?? 0);
            float collectSq = collectRadius * collectRadius;
            float magnetSq = magnetRadius * magnetRadius;
            int collected = 0;
            for (int i = ActiveCount - 1; i >= 0; i--)
            {
                ref Pickup drop = ref _slots[i];
                drop.Age += dt;
                if (drop.Age >= Lifetime)
                {
                    Release(i);
                    continue;
                }

                // Deck distance ignores the cosmetic flight arc and the height of the car pivot.
                Vector3 pos = drop.Transform.position;
                Vector3 towards = Vector3.zero;
                float nearestSq = float.PositiveInfinity;
                for (int j = 0; j < cars; j++)
                {
                    if (!canCollect[j]) continue;
                    Vector3 delta = carPositions[j] - pos;
                    delta.y = 0;
                    float sq = delta.sqrMagnitude;
                    if (sq >= nearestSq) continue;
                    nearestSq = sq;
                    towards = delta;
                }

                if (nearestSq <= magnetSq)
                {
                    Vector3 step = Vector3.ClampMagnitude(towards, PullSpeed * dt);
                    pos += step;
                    nearestSq = (towards - step).sqrMagnitude;
                }
                if (nearestSq <= collectSq)
                {
                    collected += drop.Value;
                    Release(i);
                    continue;
                }

                float t = Mathf.Clamp01(drop.Age / FlightTime);
                pos.y = Mathf.Lerp(drop.StartY, RestHeight, t) + 4f * t * (1 - t);
                drop.Transform.SetPositionAndRotation(pos, Quaternion.Euler(26f, drop.Age * 155f, 0));
            }
            return collected;
        }

        // Active slots stay contiguous. Reverse iteration visits a swapped-in drop exactly once per tick.
        private void Release(int index)
        {
            Pickup drop = _slots[index];
            drop.Transform.gameObject.SetActive(false);
            _slots[index] = _slots[--ActiveCount];
            _slots[ActiveCount] = drop;
        }

        public void ClearAll()
        {
            while (ActiveCount > 0) Release(ActiveCount - 1);
        }

        private void OnDestroy() => _assets.Dispose();
    }
}
