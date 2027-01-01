using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;

namespace MotorBrawl.Derby
{
    /// <summary>
    /// F-249: Live comedy mechanics for Giant Frying Pan Arena ("PAELLA GEGANT"):
    /// - Giant jiggly Sunny-Side-Up Fried Egg Yolk trampoline in the center!
    /// - 3 sizzling melting Butter Pats granting hilarious buttery powerslide drift!
    /// - 4 Popcorn Kernels that swell, rumble, and EXPLODE into giant fluffy popcorn puffs launching nearby cars!
    /// - Giant Chef's Wooden Stirring Spoon sweeping playfully around the skillet!
    /// </summary>
    public sealed class FryingPanArenaBehaviour : MonoBehaviour
    {
        public static FryingPanArenaBehaviour Instance { get; private set; }

        public Transform EggYolkTransform;
        public Transform StirringSpoonPivot;
        public Vector3[] ButterCenters;
        public float ButterRadius = 5.0f;

        public sealed class PopcornKernelNode
        {
            public Transform Root;
            public GameObject KernelVisual;
            public GameObject PuffVisual;
            public float PhaseOffset;
            public bool WasPopped;
            public float LastBlastTime;
        }

        public readonly List<PopcornKernelNode> PopcornNodes = new List<PopcornKernelNode>(4);

        private float _yolkSquashTimer;
        private readonly Dictionary<int, float> _yolkCooldowns = new Dictionary<int, float>();
        private float _spoonAngle;

        private const float PopCycle = 7.4f;
        private const float PopWarnStart = 4.6f;
        private const float PopExplodeStart = 5.9f;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static bool IsPointOnMeltingButter(Vector3 worldPos)
        {
            if (Instance == null || Instance.ButterCenters == null) return false;
            float rSq = Instance.ButterRadius * Instance.ButterRadius;
            for (int i = 0; i < Instance.ButterCenters.Length; i++)
            {
                Vector3 bc = Instance.ButterCenters[i];
                float dx = worldPos.x - bc.x;
                float dz = worldPos.z - bc.z;
                if (dx * dx + dz * dz <= rSq) return true;
            }
            return false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool started = DerbyArenaManager.Instance != null && DerbyArenaManager.Instance.HasDerbyMatchStarted();

            // 1. Animate jiggly fried-egg yolk squash-and-stretch!
            if (EggYolkTransform != null)
            {
                if (_yolkSquashTimer > 0f)
                {
                    _yolkSquashTimer = Mathf.Max(0f, _yolkSquashTimer - dt);
                    float u = _yolkSquashTimer / 0.38f;
                    float wob = Mathf.Sin(u * Mathf.PI * 3f) * 0.28f * u;
                    EggYolkTransform.localScale = new Vector3(7.6f * (1f + wob), 1.95f * (1f - wob * 0.85f), 7.6f * (1f + wob));
                }
                else
                {
                    float idle = Mathf.Sin(Time.time * 3.8f) * 0.03f;
                    EggYolkTransform.localScale = new Vector3(7.6f * (1f + idle), 1.95f * (1f - idle), 7.6f * (1f + idle));
                }
            }

            if (!started)
            {
                for (int i = 0; i < PopcornNodes.Count; i++)
                {
                    var p = PopcornNodes[i];
                    if (p.KernelVisual != null) { p.KernelVisual.SetActive(true); p.KernelVisual.transform.localScale = Vector3.one; }
                    if (p.PuffVisual != null) p.PuffVisual.SetActive(false);
                }
                return;
            }

            // 2. Gently stir the giant wooden chef's spoon around the outer skillet!
            if (StirringSpoonPivot != null)
            {
                _spoonAngle = (_spoonAngle + 30f * dt) % 360f;
                StirringSpoonPivot.localRotation = Quaternion.Euler(0f, _spoonAngle, 0f);
            }

            var cars = FindObjectsOfType<PlayerVehicleScript>();
            float now = Time.time;

            // 3. Fried Egg Yolk Trampoline bounce!
            if (EggYolkTransform != null)
            {
                Vector3 yolkCenter = EggYolkTransform.position;
                for (int i = 0; i < cars.Length; i++)
                {
                    PlayerVehicleScript car = cars[i];
                    if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                        continue;
                    Vector3 d = car.transform.position - yolkCenter;
                    d.y = 0f;
                    if (d.magnitude <= 4.1f && car.transform.position.y < 3.5f)
                    {
                        int id = car.GetInstanceID();
                        if (_yolkCooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed) continue;
                        _yolkCooldowns[id] = now + 0.72f;

                        Vector3 push = d.sqrMagnitude > 0.04f ? d.normalized : car.transform.forward;
                        push.y = 0f;
                        if (push.sqrMagnitude < 0.01f) push = Vector3.forward;
                        push.Normalize();
                        car.vehicleRB.velocity = new Vector3(push.x * 13.5f, 15.2f, push.z * 13.5f);
                        _yolkSquashTimer = 0.38f;
                        DerbyArenaManager.SpawnDerbySparkBurst(yolkCenter + Vector3.up * 1.4f, CartoonUITheme.SunGold, CartoonUITheme.CreamCard, 22, 13f);
                        DerbyArenaManager.TriggerCameraShake(0.45f, 0.18f);
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.Play_SFX("JumpSpring_SFX", 1.12f);
                    }
                }
            }

            // 4. Sizzling Exploding Popcorn Kernels!
            for (int k = 0; k < PopcornNodes.Count; k++)
            {
                var node = PopcornNodes[k];
                if (node.Root == null) continue;
                float clock = (Time.time + node.PhaseOffset) % PopCycle;
                bool warning = clock >= PopWarnStart && clock < PopExplodeStart;
                bool popped = clock >= PopExplodeStart;

                if (node.KernelVisual != null)
                {
                    node.KernelVisual.SetActive(!popped);
                    if (warning)
                    {
                        float t = (clock - PopWarnStart) / (PopExplodeStart - PopWarnStart);
                        float swell = 1.0f + t * 0.65f + Mathf.Sin(clock * 38f) * 0.14f;
                        node.KernelVisual.transform.localScale = Vector3.one * swell;
                    }
                    else
                    {
                        node.KernelVisual.transform.localScale = Vector3.one;
                    }
                }

                if (node.PuffVisual != null)
                {
                    node.PuffVisual.SetActive(popped);
                    if (popped)
                    {
                        float pt = Mathf.Clamp01((clock - PopExplodeStart) / (PopCycle - PopExplodeStart));
                        float s = pt < 0.25f
                            ? Mathf.Lerp(0.3f, 1.35f, pt / 0.25f)
                            : Mathf.Lerp(1.35f, 0.05f, (pt - 0.25f) / 0.75f);
                        node.PuffVisual.transform.localScale = Vector3.one * s;
                        node.PuffVisual.transform.localPosition = new Vector3(0f, 1.2f + Mathf.Sin(pt * Mathf.PI) * 3.8f, 0f);
                        node.PuffVisual.transform.Rotate(Vector3.up, 220f * dt, Space.World);
                    }
                }

                if (popped && !node.WasPopped)
                {
                    node.WasPopped = true;
                    Vector3 popPos = node.Root.position;
                    DerbyArenaManager.SpawnDerbySparkBurst(popPos + Vector3.up * 1.4f, CartoonUITheme.CreamCard, CartoonUITheme.SunGold, 28, 16f);
                    DerbyArenaManager.TriggerCameraShake(0.55f, 0.22f);
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("HitCar_SFX", 1.45f);

                    for (int c = 0; c < cars.Length; c++)
                    {
                        PlayerVehicleScript car = cars[c];
                        if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                            continue;
                        Vector3 d = car.transform.position - popPos;
                        d.y = 0f;
                        if (d.magnitude <= 7.2f)
                        {
                            Vector3 dir = d.sqrMagnitude > 0.04f ? d.normalized : Vector3.forward;
                            car.vehicleRB.velocity = new Vector3(dir.x * 18.5f, 14.5f, dir.z * 18.5f);
                            car.ApplyDerbyKnockbackStun(0.36f);
                        }
                    }
                }
                else if (!popped)
                {
                    node.WasPopped = false;
                }
            }
        }
    }

    /// <summary>
    /// F-249: Live comedy mechanics for Giant Pool Table Arena ("TAULA DE BILLAR"):
    /// - 5 Giant Rolling 3D Numbered Billiard Balls (8-Ball, #1, #2, #3, White Cue Ball) with real elastic
    ///   rail/ball/car billiard collisions — ram the 8-Ball into rivals to sink them into one of the 6 open pockets!
    /// - Animated 34m Giant Wooden Pool Cue that aims with a glowing chalk laser, pulls back, and WHACKS the Cue Ball!
    /// </summary>
    public sealed class PoolTableArenaBehaviour : MonoBehaviour
    {
        public static PoolTableArenaBehaviour Instance { get; private set; }

        public const float TableHalfX = 33.5f;
        public const float TableHalfZ = 23.5f;
        public const float PocketRadius = 5.0f;

        public static readonly Vector3[] PocketCenters =
        {
            new Vector3(-31.8f, 0f,  21.8f), // NW Corner
            new Vector3(  0.0f, 0f,  23.4f), // N Side
            new Vector3( 31.8f, 0f,  21.8f), // NE Corner
            new Vector3(-31.8f, 0f, -21.8f), // SW Corner
            new Vector3(  0.0f, 0f, -23.4f), // S Side
            new Vector3( 31.8f, 0f, -21.8f)  // SE Corner
        };

        public sealed class BilliardBallState
        {
            public Transform Root;
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 HomePosition;
            public float Radius = 2.45f;
            public bool IsCueBall;
            public float RespawnTimer;
        }

        public readonly List<BilliardBallState> Balls = new List<BilliardBallState>(5);
        public Transform GiantCuePivot;
        public Transform GiantCueStick;
        public GameObject CueAimLaser;

        private float _cueCycleTimer = 4.2f;
        private int _cuePhase; // 0=hidden/waiting, 1=aiming/pullback, 2=striking
        private float _cuePhaseElapsed;
        private Vector3 _cueStrikeOrigin;
        private Vector3 _cueStrikeDir;
        private bool _cueImpactFired;
        private readonly Dictionary<int, float> _ballCarHitCooldowns = new Dictionary<int, float>();

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static bool IsPointInsideAnyPocket(Vector3 worldPos, float extraMargin = 0f)
        {
            float r = PocketRadius + extraMargin;
            float rSq = r * r;
            for (int i = 0; i < PocketCenters.Length; i++)
            {
                float dx = worldPos.x - PocketCenters[i].x;
                float dz = worldPos.z - PocketCenters[i].z;
                if (dx * dx + dz * dz <= rSq) return true;
            }
            return false;
        }

        public static Vector3[] ComputePoolSpawnPositions(int count, Vector3 arenaCenter, float y = 1.35f)
        {
            int clamped = Mathf.Clamp(count, 1, 4);
            Vector3[] spots =
            {
                arenaCenter + new Vector3(-21.5f, y, -12.0f),
                arenaCenter + new Vector3( 21.5f, y,  12.0f),
                arenaCenter + new Vector3(-21.5f, y,  12.0f),
                arenaCenter + new Vector3( 21.5f, y, -12.0f)
            };
            Vector3[] res = new Vector3[clamped];
            for (int i = 0; i < clamped; i++) res[i] = spots[i];
            return res;
        }

        public static Vector3 SampleSafePoolPoint(Vector3 arenaCenter, float y, System.Random rng)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                float rx = (float)((rng.NextDouble() * 2.0 - 1.0) * 23.0);
                float rz = (float)((rng.NextDouble() * 2.0 - 1.0) * 14.5);
                Vector3 candidate = arenaCenter + new Vector3(rx, y, rz);
                if (!IsPointInsideAnyPocket(candidate, 3.0f))
                    return candidate;
            }
            return arenaCenter + new Vector3(0f, y, 0f);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            bool started = DerbyArenaManager.Instance != null && DerbyArenaManager.Instance.HasDerbyMatchStarted();

            if (!started)
            {
                if (GiantCuePivot != null) GiantCuePivot.gameObject.SetActive(false);
                if (CueAimLaser != null) CueAimLaser.SetActive(false);
                return;
            }

            UpdateBilliardBalls(dt);
            UpdateGiantPoolCue(dt);
        }

        private void UpdateBilliardBalls(float dt)
        {
            var cars = FindObjectsOfType<PlayerVehicleScript>();
            float now = Time.time;

            // 1. Integrate ball motion, rolling rotation, rail bounce, and pocket drops!
            for (int i = 0; i < Balls.Count; i++)
            {
                var b = Balls[i];
                if (b.Root == null) continue;

                if (b.RespawnTimer > 0f)
                {
                    b.RespawnTimer -= dt;
                    if (b.RespawnTimer <= 0f)
                    {
                        b.Position = b.HomePosition;
                        b.Velocity = Vector3.zero;
                        b.Root.gameObject.SetActive(true);
                        b.Root.position = b.Position;
                        DerbyArenaManager.SpawnDerbySparkBurst(b.Position, Color.white, CartoonUITheme.Emerald, 14, 9f);
                    }
                    continue;
                }

                // Gentle felt friction
                b.Velocity *= Mathf.Exp(-0.42f * dt);
                if (b.Velocity.sqrMagnitude < 0.04f) b.Velocity = Vector3.zero;

                b.Position += b.Velocity * dt;
                b.Position.y = b.Radius;

                // Pocket drop check!
                if (IsPointInsideAnyPocket(b.Position, -0.35f))
                {
                    b.RespawnTimer = 3.2f;
                    b.Velocity = Vector3.zero;
                    b.Root.gameObject.SetActive(false);
                    DerbyArenaManager.SpawnDerbySparkBurst(b.Position, CartoonUITheme.SunGold, Color.white, 20, 12f);
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("HitCar_SFX", 0.72f);
                    continue;
                }

                // Elastic cushion rail bounce (leaving pocket gaps open!)
                float maxX = TableHalfX - b.Radius - 0.6f;
                float maxZ = TableHalfZ - b.Radius - 0.6f;
                if (Mathf.Abs(b.Position.x) > maxX)
                {
                    b.Position.x = Mathf.Sign(b.Position.x) * maxX;
                    b.Velocity.x = -b.Velocity.x * 0.88f;
                }
                if (Mathf.Abs(b.Position.z) > maxZ)
                {
                    b.Position.z = Mathf.Sign(b.Position.z) * maxZ;
                    b.Velocity.z = -b.Velocity.z * 0.88f;
                }

                b.Root.position = b.Position;
                float speed = b.Velocity.magnitude;
                if (speed > 0.1f)
                {
                    Vector3 rollAxis = Vector3.Cross(Vector3.up, b.Velocity / speed);
                    b.Root.Rotate(rollAxis, (speed * dt / b.Radius) * Mathf.Rad2Deg, Space.World);
                }

                // Car <-> Billiard Ball lively collisions!
                for (int c = 0; c < cars.Length; c++)
                {
                    PlayerVehicleScript car = cars[c];
                    if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                        continue;
                    Vector3 diff = car.transform.position - b.Position;
                    diff.y = 0f;
                    float minDist = b.Radius + 1.95f;
                    float dist = diff.magnitude;
                    if (dist < minDist && car.transform.position.y < 4.5f)
                    {
                        Vector3 n = dist > 0.01f ? (diff / dist) : Vector3.forward;
                        Vector3 carVel = car.vehicleRB.velocity;
                        carVel.y = 0f;

                        // Transfer momentum both ways: fast car smashes ball like a pool cue; fast ball smashes car toward a pocket!
                        int pairKey = (i << 16) ^ car.GetInstanceID();
                        if (!_ballCarHitCooldowns.TryGetValue(pairKey, out float nextOk) || now >= nextOk)
                        {
                            _ballCarHitCooldowns[pairKey] = now + 0.28f;
                            float ballSpd = b.Velocity.magnitude;
                            float carSpd = carVel.magnitude;

                            // Ball shoots away from car
                            Vector3 ballKick = (-n) * Mathf.Max(14f, carSpd * 1.45f) + carVel * 0.45f;
                            ballKick.y = 0f;
                            if (ballKick.magnitude > 36f) ballKick = ballKick.normalized * 36f;
                            b.Velocity = ballKick;

                            // Car gets billiard-smacked if ball had real momentum!
                            if (ballSpd > 6.5f)
                            {
                                Vector3 carLaunch = n * Mathf.Clamp(ballSpd * 0.92f, 10f, 26f);
                                car.vehicleRB.velocity = new Vector3(carLaunch.x, 4.5f, carLaunch.z);
                                car.ApplyDerbyKnockbackStun(0.26f);
                                DerbyArenaManager.TriggerCameraShake(0.55f, 0.20f);
                            }

                            DerbyArenaManager.SpawnDerbySparkBurst(b.Position + n * b.Radius, Color.white, CartoonUITheme.SunGold, 16, 12f);
                            if (AudioManager.Instance != null)
                                AudioManager.Instance.Play_SFX("HitCar_SFX", 1.55f);
                        }
                        // Separate overlap cleanly
                        b.Position -= n * (minDist - dist) * 0.55f;
                    }
                }
            }

            // 2. Ball <-> Ball elastic clacks!
            for (int i = 0; i < Balls.Count; i++)
            {
                if (Balls[i].RespawnTimer > 0f) continue;
                for (int j = i + 1; j < Balls.Count; j++)
                {
                    if (Balls[j].RespawnTimer > 0f) continue;
                    Vector3 d = Balls[j].Position - Balls[i].Position;
                    d.y = 0f;
                    float minD = Balls[i].Radius + Balls[j].Radius;
                    float dist = d.magnitude;
                    if (dist < minD && dist > 0.001f)
                    {
                        Vector3 n = d / dist;
                        float overlap = (minD - dist) * 0.5f;
                        Balls[i].Position -= n * overlap;
                        Balls[j].Position += n * overlap;

                        float vn = Vector3.Dot(Balls[j].Velocity - Balls[i].Velocity, n);
                        if (vn < 0f)
                        {
                            Vector3 impulse = n * (-vn * 0.94f);
                            Balls[i].Velocity -= impulse;
                            Balls[j].Velocity += impulse;
                            DerbyArenaManager.SpawnDerbySparkBurst((Balls[i].Position + Balls[j].Position) * 0.5f, Color.white, CartoonUITheme.SunGold, 10, 9f);
                            if (AudioManager.Instance != null)
                                AudioManager.Instance.Play_SFX("HitCar_SFX", 1.68f);
                        }
                    }
                }
            }
        }

        private void UpdateGiantPoolCue(float dt)
        {
            if (GiantCuePivot == null || GiantCueStick == null) return;

            if (_cuePhase == 0)
            {
                GiantCuePivot.gameObject.SetActive(false);
                if (CueAimLaser != null) CueAimLaser.SetActive(false);
                _cueCycleTimer -= dt;
                if (_cueCycleTimer <= 0f)
                {
                    // Pick White Cue Ball (or first active ball) and aim toward the nearest car or 8-Ball!
                    BilliardBallState cueBall = Balls.Count > 0 ? Balls[0] : null;
                    if (cueBall == null || cueBall.RespawnTimer > 0f)
                    {
                        _cueCycleTimer = 1.5f;
                        return;
                    }
                    _cueStrikeOrigin = cueBall.Position;
                    Vector3 target = Vector3.zero;
                    var cars = FindObjectsOfType<PlayerVehicleScript>();
                    float bestD = float.MaxValue;
                    for (int i = 0; i < cars.Length; i++)
                    {
                        if (cars[i] == null || !cars[i].gameObject.activeInHierarchy) continue;
                        float d = Vector3.Distance(cars[i].transform.position, _cueStrikeOrigin);
                        if (d < bestD && d > 2.5f) { bestD = d; target = cars[i].transform.position; }
                    }
                    Vector3 dir = target - _cueStrikeOrigin;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.04f) dir = Vector3.right;
                    _cueStrikeDir = dir.normalized;

                    GiantCuePivot.position = new Vector3(_cueStrikeOrigin.x, 2.5f, _cueStrikeOrigin.z);
                    GiantCuePivot.rotation = Quaternion.LookRotation(_cueStrikeDir, Vector3.up);
                    GiantCuePivot.gameObject.SetActive(true);
                    if (CueAimLaser != null) CueAimLaser.SetActive(true);
                    _cuePhase = 1;
                    _cuePhaseElapsed = 0f;
                    _cueImpactFired = false;
                }
            }
            else if (_cuePhase == 1)
            {
                // Dramatic comedic pullback wind-up (1.4s)!
                _cuePhaseElapsed += dt;
                float t = Mathf.Clamp01(_cuePhaseElapsed / 1.4f);
                float pullback = Mathf.Lerp(-4.5f, -15.5f, Mathf.Sin(t * Mathf.PI * 0.5f));
                GiantCueStick.localPosition = new Vector3(0f, 0f, pullback);
                if (_cuePhaseElapsed >= 1.4f)
                {
                    _cuePhase = 2;
                    _cuePhaseElapsed = 0f;
                }
            }
            else if (_cuePhase == 2)
            {
                // THUNDEROUS BILLIARD BREAK STRIKE!!
                _cuePhaseElapsed += dt;
                float t = Mathf.Clamp01(_cuePhaseElapsed / 0.16f);
                float thrust = Mathf.Lerp(-15.5f, -2.2f, t * t);
                GiantCueStick.localPosition = new Vector3(0f, 0f, thrust);

                if (t >= 0.85f && !_cueImpactFired)
                {
                    _cueImpactFired = true;
                    if (CueAimLaser != null) CueAimLaser.SetActive(false);
                    if (Balls.Count > 0 && Balls[0].RespawnTimer <= 0f)
                        Balls[0].Velocity = _cueStrikeDir * 35.0f;

                    // Also smack any car standing right in front of the Giant Pool Cue tip!
                    var cars = FindObjectsOfType<PlayerVehicleScript>();
                    for (int i = 0; i < cars.Length; i++)
                    {
                        var car = cars[i];
                        if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                            continue;
                        if (Vector3.Distance(car.transform.position, _cueStrikeOrigin) <= 6.2f)
                        {
                            car.vehicleRB.velocity = new Vector3(_cueStrikeDir.x * 26f, 8.5f, _cueStrikeDir.z * 26f);
                            car.ApplyDerbyKnockbackStun(0.35f);
                        }
                    }

                    DerbyArenaManager.SpawnDerbySparkBurst(_cueStrikeOrigin, Color.white, CartoonUITheme.ArcadeBlue, 30, 16f);
                    DerbyArenaManager.TriggerCameraShake(0.85f, 0.28f);
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("HitCar_SFX", 1.75f);
                }

                if (_cuePhaseElapsed >= 0.85f)
                {
                    _cuePhase = 0;
                    _cueCycleTimer = 7.2f;
                }
            }
        }
    }

    /// <summary>
    /// F-249: Procedural 3D builder for 2 hilarious Absurd Comedy Arenas:
    /// 1) GIANT FRYING PAN ("PAELLA GEGANT") — sizzling cast-iron skillet on a giant gas stove, bouncy fried-egg
    ///    trampoline, melting slippery butter pats, exploding popcorn kernels, stirring wooden spoon & giant kitchen props!
    /// 2) GIANT POOL TABLE ("TAULA DE BILLAR") — emerald felt billiard table with 6 real open drop pockets,
    ///    mahogany cushion rails, 5 rolling giant numbered billiard balls (8-Ball!) & animated 34m Giant Pool Cue!
    /// Registers 100% of generated Meshes, Texture2Ds & Materials in ownedAssets -> guaranteed 0 leaked materials!
    /// </summary>
    public static class AbsurdArenasBuilder
    {
        public static void BuildAbsurdArena(
            ArenaMapType mapType,
            GameObject arenaRoot,
            Vector3 arenaCenter,
            float arenaRadius,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentMat,
            Func<Texture2D, Material> createRoadTexturedMat,
            Func<float, float, int, bool, Mesh> createCylinderMesh,
            Func<float, int, Mesh> createFlatDiscMesh)
        {
            if (mapType == ArenaMapType.FryingPanArena)
                BuildFryingPanArena(arenaRoot, arenaRadius, ownedAssets, getSolidMat, createTransparentMat, createRoadTexturedMat, createCylinderMesh, createFlatDiscMesh);
            else if (mapType == ArenaMapType.PoolTableArena)
                BuildPoolTableArena(arenaRoot, ownedAssets, getSolidMat, createTransparentMat, createRoadTexturedMat);
        }

        // =========================================================================
        // 1. GIANT FRYING PAN ARENA ("PAELLA GEGANT")
        // =========================================================================
        private static void BuildFryingPanArena(
            GameObject arenaRoot,
            float radius,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentMat,
            Func<Texture2D, Material> createRoadTexturedMat,
            Func<float, float, int, bool, Mesh> createCylinderMesh,
            Func<float, int, Mesh> createFlatDiscMesh)
        {
            Material ironMat = getSolidMat("PanCastIron", new Color(0.14f, 0.14f, 0.17f, 1f), 0.42f, false);
            Material ironRimMat = getSolidMat("PanIronRim", new Color(0.22f, 0.22f, 0.27f, 1f), 0.50f, false);
            Material flameBlueMat = getSolidMat("StoveFlameBlue", new Color(0.10f, 0.72f, 1.00f, 1f), 0.95f, true);
            Material flameOrangeMat = getSolidMat("StoveFlameOrange", new Color(1.00f, 0.48f, 0.06f, 1f), 0.95f, true);
            Material eggWhiteMat = getSolidMat("PanEggWhite", new Color(0.99f, 0.98f, 0.93f, 1f), 0.32f, false);
            Material eggCrispMat = getSolidMat("PanEggCrisp", new Color(0.86f, 0.64f, 0.30f, 1f), 0.24f, false);
            Material eggYolkMat = getSolidMat("PanEggYolk", new Color(1.00f, 0.76f, 0.04f, 1f), 0.78f, false);
            Material butterMat = getSolidMat("PanButter", new Color(1.00f, 0.90f, 0.32f, 1f), 0.65f, false);
            Material butterPoolMat = createTransparentMat(new Color(1.00f, 0.86f, 0.16f, 0.62f));
            Material woodSpoonMat = getSolidMat("PanWoodSpoon", new Color(0.76f, 0.52f, 0.26f, 1f), 0.25f, false);
            Material cornMat = getSolidMat("PanCornKernel", new Color(0.98f, 0.74f, 0.12f, 1f), 0.45f, false);
            Material popcornMat = getSolidMat("PanPopcornPuff", new Color(0.99f, 0.97f, 0.88f, 1f), 0.20f, false);

            // 1. Solid circular cast-iron pan deck (tagged "Road") + sizzling cast-iron surface overlay
            GameObject deck = new GameObject("DerbyArenaDeck");
            deck.transform.SetParent(arenaRoot.transform, false);
            deck.tag = "Road";
            Mesh colMesh = createCylinderMesh(radius, 2.8f, 48, true);
            Mesh visMesh = createCylinderMesh(radius, 2.8f, 48, false);
            ownedAssets.Add(colMesh);
            ownedAssets.Add(visMesh);
            deck.AddComponent<MeshFilter>().sharedMesh = visMesh;
            deck.AddComponent<MeshRenderer>().sharedMaterial = ironMat;
            MeshCollider mc = deck.AddComponent<MeshCollider>();
            mc.sharedMesh = colMesh;
            mc.convex = true;

            GameObject overlay = new GameObject("DerbyArenaSurfaceOverlay");
            overlay.transform.SetParent(arenaRoot.transform, false);
            overlay.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            Mesh discMesh = createFlatDiscMesh(radius + 0.06f, 64);
            Texture2D panTex = BuildCastIronPanTexture(512);
            ownedAssets.Add(discMesh);
            ownedAssets.Add(panTex);
            overlay.AddComponent<MeshFilter>().sharedMesh = discMesh;
            overlay.AddComponent<MeshRenderer>().sharedMaterial = createRoadTexturedMat(panTex);

            // 2. Dramatic Giant Cast-Iron Skillet Handle extending South (real drivable narrow duel ramp!)
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = "SkilletHandleBridge";
            handle.tag = "Road";
            handle.transform.SetParent(arenaRoot.transform, false);
            handle.transform.localPosition = new Vector3(0f, -1.2f, -(radius + 11.0f));
            handle.transform.localScale = new Vector3(8.5f, 2.4f, 24.0f);
            handle.GetComponent<MeshRenderer>().sharedMaterial = ironRimMat;
            // Decorative brass rivet studs on the skillet handle
            Material brassMat = getSolidMat("PanBrass", CartoonUITheme.SunGold, 0.72f, false);
            CreateDecoCyl("HandleRivetL", arenaRoot.transform, new Vector3(-2.2f, 0.08f, -(radius + 3.5f)), new Vector3(1.1f, 0.12f, 1.1f), brassMat);
            CreateDecoCyl("HandleRivetR", arenaRoot.transform, new Vector3( 2.2f, 0.08f, -(radius + 3.5f)), new Vector3(1.1f, 0.12f, 1.1f), brassMat);

            // 3. Curved Cast-Iron Skillet Rim Walls at 4 cardinals (leaving 4 wide diagonal POUR-SPOUT drop-offs!)
            float[] wallAnglesDeg = { 0f, 90f, 180f, 270f };
            for (int w = 0; w < wallAnglesDeg.Length; w++)
            {
                if (w == 2) continue; // Keep South open onto the Skillet Handle bridge!
                for (int s = -2; s <= 2; s++)
                {
                    float ang = (wallAnglesDeg[w] + s * 11f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                    GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    seg.name = $"SkilletRimWall_{w}_{s}";
                    seg.transform.SetParent(arenaRoot.transform, false);
                    seg.transform.localPosition = dir * (radius - 0.5f) + Vector3.up * 0.95f;
                    seg.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(-16f, 0f, 0f);
                    seg.transform.localScale = new Vector3(6.8f, 2.2f, 1.25f);
                    seg.GetComponent<MeshRenderer>().sharedMaterial = ironRimMat;
                }
            }

            // 4. Giant Gas Stove Burner & Red-White Checkered Kitchen Tablecloth far below (ZERO colliders!)
            Texture2D clothTex = BuildKitchenTableclothTexture(512);
            ownedAssets.Add(clothTex);
            GameObject kitchenFloor = CreateDecoCube("KitchenTableclothFloor", arenaRoot.transform,
                new Vector3(0f, -12.5f, 0f), Quaternion.identity, new Vector3(360f, 0.5f, 360f), createRoadTexturedMat(clothTex), false);
            kitchenFloor.GetComponent<MeshRenderer>().receiveShadows = false;

            // Glowing Gas Stove Burner Ring + 16 Blue/Orange Gas Flames ringing underneath the pan!
            CreateDecoCyl("StoveBurnerGrate", arenaRoot.transform, new Vector3(0f, -4.5f, 0f), new Vector3(radius * 2.18f, 1.2f, radius * 2.18f), ironMat);
            for (int f = 0; f < 16; f++)
            {
                float rad = f * (Mathf.PI * 2f / 16f);
                Vector3 fp = new Vector3(Mathf.Cos(rad) * (radius + 1.8f), -2.5f, Mathf.Sin(rad) * (radius + 1.8f));
                CreateDecoSphere($"GasFlameOuter_{f}", arenaRoot.transform, fp, new Vector3(2.8f, 4.2f, 2.8f), (f % 2 == 0) ? flameBlueMat : flameOrangeMat);
            }

            // 5. Giant Kitchen Skyline Props (Salt & Pepper Shakers, Ketchup/Mustard Bottles, Butter Block — ZERO colliders!)
            BuildKitchenCondimentShaker(arenaRoot.transform, "GiantSaltShaker", new Vector3(-60f, -12f, 44f), Color.white, "S", getSolidMat);
            BuildKitchenCondimentShaker(arenaRoot.transform, "GiantPepperShaker", new Vector3(62f, -12f, 42f), new Color(0.22f, 0.16f, 0.14f, 1f), "P", getSolidMat);
            BuildKitchenSqueezeBottle(arenaRoot.transform, "GiantKetchupBottle", new Vector3(-64f, -12f, -38f), CartoonUITheme.HotCrimson, getSolidMat);
            BuildKitchenSqueezeBottle(arenaRoot.transform, "GiantMustardBottle", new Vector3(64f, -12f, -38f), CartoonUITheme.SunGold, getSolidMat);

            // 6. GIANT SUNNY-SIDE-UP FRIED EGG TRAMPOLINE in the exact center of the skillet (staggered Y -> ZERO Z-fighting!)
            GameObject eggRoot = new GameObject("GiantFriedEgg");
            eggRoot.transform.SetParent(arenaRoot.transform, false);
            CreateDecoCyl("EggCrispEdge", eggRoot.transform, new Vector3(0f, 0.08f, 0f), new Vector3(16.8f, 0.04f, 15.4f), eggCrispMat, false);
            CreateDecoCyl("EggWhiteLobeA", eggRoot.transform, new Vector3(4.2f, 0.15f, 2.8f), new Vector3(9.0f, 0.04f, 8.2f), eggWhiteMat, false);
            CreateDecoCyl("EggWhiteLobeB", eggRoot.transform, new Vector3(-4.5f, 0.21f, -2.2f), new Vector3(8.6f, 0.04f, 7.8f), eggWhiteMat, false);
            CreateDecoCyl("EggWhiteMain", eggRoot.transform, new Vector3(0f, 0.28f, 0f), new Vector3(15.2f, 0.05f, 13.8f), eggWhiteMat, false);
            GameObject eggYolk = CreateDecoSphere("GiantFriedEggYolk", eggRoot.transform, new Vector3(0f, 0.65f, 0f), new Vector3(7.6f, 2.15f, 7.6f), eggYolkMat);
            // Glossy cartoon specular dot on the yolk!
            CreateDecoSphere("YolkGloss", eggYolk.transform, new Vector3(-0.22f, 0.36f, 0.22f), new Vector3(0.24f, 0.14f, 0.18f), eggWhiteMat);

            // 7. 3 Sizzling Melting Golden Butter Pats (super-slippery butter drift zones!)
            Vector3[] butterSpots =
            {
                new Vector3( 16.5f, 0f,   2.0f),
                new Vector3(-16.5f, 0f,   2.0f),
                new Vector3(  0.0f, 0f,  17.5f)
            };
            for (int b = 0; b < butterSpots.Length; b++)
            {
                GameObject bp = new GameObject($"MeltingButterPat_{b}");
                bp.transform.SetParent(arenaRoot.transform, false);
                bp.transform.localPosition = butterSpots[b];
                CreateDecoCyl("ButterPool", bp.transform, new Vector3(0f, 0.07f, 0f), new Vector3(9.6f, 0.05f, 8.6f), butterPoolMat, false);
                CreateDecoCube("ButterCube", bp.transform, new Vector3(0f, 0.32f, 0f), Quaternion.Euler(0f, b * 35f, 0f), new Vector3(3.2f, 0.55f, 2.6f), butterMat);
            }

            // 8. Giant Stirring Wooden Chef's Spoon sweeping around the skillet!
            GameObject spoonPivot = new GameObject("GiantWoodenSpoonPivot");
            spoonPivot.transform.SetParent(arenaRoot.transform, false);
            spoonPivot.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            GameObject spoonHead = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spoonHead.name = "WoodenSpoonPaddle";
            spoonHead.transform.SetParent(spoonPivot.transform, false);
            spoonHead.transform.localPosition = new Vector3(23.5f, 0.1f, 0f);
            spoonHead.transform.localScale = new Vector3(4.2f, 0.9f, 6.2f);
            spoonHead.GetComponent<MeshRenderer>().sharedMaterial = woodSpoonMat;
            spoonHead.AddComponent<DerbyBumperBehaviour>().BounceForce = 15.0f;
            CreateDecoCube("WoodenSpoonShaft", spoonPivot.transform, new Vector3(30.5f, 7.5f, 0f), Quaternion.Euler(0f, 0f, -45f), new Vector3(1.6f, 22f, 1.4f), woodSpoonMat);

            // 9. Attach FryingPanArenaBehaviour + 4 Sizzling Exploding Popcorn Kernels!
            var panBehav = arenaRoot.AddComponent<FryingPanArenaBehaviour>();
            panBehav.EggYolkTransform = eggYolk.transform;
            panBehav.StirringSpoonPivot = spoonPivot.transform;
            panBehav.ButterCenters = butterSpots;

            Vector3[] popcornSpots =
            {
                new Vector3( 11.5f, 0f,  11.5f),
                new Vector3(-11.5f, 0f,  11.5f),
                new Vector3( 11.5f, 0f, -11.5f),
                new Vector3(-11.5f, 0f, -11.5f)
            };
            for (int p = 0; p < popcornSpots.Length; p++)
            {
                GameObject kRoot = new GameObject($"PopcornKernel_{p}");
                kRoot.transform.SetParent(arenaRoot.transform, false);
                kRoot.transform.localPosition = popcornSpots[p];

                GameObject kVis = CreateDecoSphere("Kernel", kRoot.transform, new Vector3(0f, 0.72f, 0f), new Vector3(1.65f, 1.25f, 2.0f), cornMat);
                GameObject puff = new GameObject("PopcornCloud");
                puff.transform.SetParent(kRoot.transform, false);
                CreateDecoSphere("CloudA", puff.transform, Vector3.zero, Vector3.one * 3.8f, popcornMat);
                CreateDecoSphere("CloudB", puff.transform, new Vector3(1.4f, 0.8f, 0.6f), Vector3.one * 2.9f, popcornMat);
                CreateDecoSphere("CloudC", puff.transform, new Vector3(-1.3f, 0.6f, -0.8f), Vector3.one * 3.0f, popcornMat);
                CreateDecoSphere("CloudD", puff.transform, new Vector3(0.2f, 1.6f, -0.4f), Vector3.one * 2.6f, cornMat);
                puff.SetActive(false);

                panBehav.PopcornNodes.Add(new FryingPanArenaBehaviour.PopcornKernelNode
                {
                    Root = kRoot.transform,
                    KernelVisual = kVis,
                    PuffVisual = puff,
                    PhaseOffset = p * 1.85f
                });
            }
        }

        // =========================================================================
        // 2. GIANT POOL TABLE ARENA ("TAULA DE BILLAR")
        // =========================================================================
        private static void BuildPoolTableArena(
            GameObject arenaRoot,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentMat,
            Func<Texture2D, Material> createRoadTexturedMat)
        {
            Material mahoganyMat = getSolidMat("PoolMahogany", new Color(0.38f, 0.17f, 0.08f, 1f), 0.45f, false);
            Material cushionMat = getSolidMat("PoolCushionFelt", new Color(0.06f, 0.56f, 0.28f, 1f), 0.25f, false);
            Material brassMat = getSolidMat("PoolBrassCorner", CartoonUITheme.SunGold, 0.78f, false);
            Material pocketVoidMat = getSolidMat("PoolPocketVoid", new Color(0.03f, 0.03f, 0.06f, 1f), 0.10f, true);
            Material roomFloorMat = getSolidMat("PoolHallCarpet", new Color(0.26f, 0.09f, 0.14f, 1f), 0.15f, false);
            Material cueWoodMat = getSolidMat("PoolCueMaple", new Color(0.92f, 0.78f, 0.54f, 1f), 0.42f, false);
            Material chalkBlueMat = getSolidMat("PoolChalkBlue", new Color(0.14f, 0.62f, 0.98f, 1f), 0.30f, false);
            Material laserMat = createTransparentMat(new Color(0.86f, 0.96f, 1.00f, 0.62f));

            // 1. Playable Felt Deck with 6 REAL OPEN BILLIARD POCKETS (non-overlapping BoxCollider slabs tagged "Road")!
            //    Center main slab covers x in [-26.2..+26.2], z in [-17.8..+17.8] -> wide open billiard arena!
            //    4 Side bridges between the 6 pockets cover up to the mahogany rails while leaving 6 huge open corner/side pockets!
            GameObject deckRoot = new GameObject("DerbyArenaDeck");
            deckRoot.transform.SetParent(arenaRoot.transform, false);
            deckRoot.tag = "Road";

            Texture2D feltTex = BuildPoolTableFeltTexture(1024);
            ownedAssets.Add(feltTex);
            Material feltMat = createRoadTexturedMat(feltTex);

            // Visual seamless felt plane (no collider — colliders below leave exact open pocket drop holes!)
            GameObject feltVisual = CreateDecoCube("PoolFeltSurfaceVisual", arenaRoot.transform,
                new Vector3(0f, -0.02f, 0f), Quaternion.identity, new Vector3(67.2f, 0.08f, 47.2f), feltMat, false);
            feltVisual.GetComponent<MeshRenderer>().receiveShadows = true;

            // Exact solid Road slabs framing all 6 open pockets!
            AddRoadColliderSlab(deckRoot.transform, "FeltCenterSlab",   new Vector3(  0.0f, -1.2f,   0.0f), new Vector3(53.0f, 2.4f, 35.6f));
            AddRoadColliderSlab(deckRoot.transform, "FeltWestStrip",    new Vector3(-29.8f, -1.2f,   0.0f), new Vector3( 7.2f, 2.4f, 32.0f));
            AddRoadColliderSlab(deckRoot.transform, "FeltEastStrip",    new Vector3( 29.8f, -1.2f,   0.0f), new Vector3( 7.2f, 2.4f, 32.0f));
            AddRoadColliderSlab(deckRoot.transform, "FeltNorthWestRow", new Vector3(-16.0f, -1.2f,  20.6f), new Vector3(20.5f, 2.4f,  6.2f));
            AddRoadColliderSlab(deckRoot.transform, "FeltNorthEastRow", new Vector3( 16.0f, -1.2f,  20.6f), new Vector3(20.5f, 2.4f,  6.2f));
            AddRoadColliderSlab(deckRoot.transform, "FeltSouthWestRow", new Vector3(-16.0f, -1.2f, -20.6f), new Vector3(20.5f, 2.4f,  6.2f));
            AddRoadColliderSlab(deckRoot.transform, "FeltSouthEastRow", new Vector3( 16.0f, -1.2f, -20.6f), new Vector3(20.5f, 2.4f,  6.2f));

            // 2. 6 Visual Deep Jet-Black Open Pocket Mouths & Brass Pocket Collars (strictly staggered Y -> ZERO Z-fighting!)
            for (int p = 0; p < PoolTableArenaBehaviour.PocketCenters.Length; p++)
            {
                Vector3 pc = PoolTableArenaBehaviour.PocketCenters[p];
                CreateDecoCyl($"PoolPocketCollar_{p}", arenaRoot.transform, pc + Vector3.up * 0.10f, new Vector3(11.4f, 0.05f, 11.4f), brassMat, false);
                CreateDecoCyl($"PoolPocketHole_{p}", arenaRoot.transform, pc + Vector3.up * 0.28f, new Vector3(9.4f, 0.06f, 9.4f), pocketVoidMat, false);
                // Hanging mesh net tube under the pocket (visual only!)
                CreateDecoCyl($"PoolPocketNet_{p}", arenaRoot.transform, pc + Vector3.up * -3.5f, new Vector3(7.5f, 3.2f, 7.5f), pocketVoidMat, false);
            }

            // 3. 6 Mahogany & Green-Felt Bouncy Cushion Rails BETWEEN the 6 Pockets!
            BuildPoolCushionRail(arenaRoot.transform, "Rail_NW", new Vector3(-15.8f, 0f,  24.6f), new Vector3(20.2f, 2.4f, 2.4f), mahoganyMat, cushionMat, brassMat);
            BuildPoolCushionRail(arenaRoot.transform, "Rail_NE", new Vector3( 15.8f, 0f,  24.6f), new Vector3(20.2f, 2.4f, 2.4f), mahoganyMat, cushionMat, brassMat);
            BuildPoolCushionRail(arenaRoot.transform, "Rail_SW", new Vector3(-15.8f, 0f, -24.6f), new Vector3(20.2f, 2.4f, 2.4f), mahoganyMat, cushionMat, brassMat);
            BuildPoolCushionRail(arenaRoot.transform, "Rail_SE", new Vector3( 15.8f, 0f, -24.6f), new Vector3(20.2f, 2.4f, 2.4f), mahoganyMat, cushionMat, brassMat);
            BuildPoolCushionRail(arenaRoot.transform, "Rail_W",  new Vector3(-34.6f, 0f,   0.0f), new Vector3( 2.4f, 2.4f, 31.2f), mahoganyMat, cushionMat, brassMat);
            BuildPoolCushionRail(arenaRoot.transform, "Rail_E",  new Vector3( 34.6f, 0f,   0.0f), new Vector3( 2.4f, 2.4f, 31.2f), mahoganyMat, cushionMat, brassMat);

            // Outer mahogany wooden table apron & giant chalk cubes on the rails!
            CreateDecoCube("PoolUnderApron", arenaRoot.transform, new Vector3(0f, -3.5f, 0f), Quaternion.identity, new Vector3(71f, 4.2f, 51f), mahoganyMat);
            CreateDecoCube("PoolChalkCubeA", arenaRoot.transform, new Vector3(-16f, 2.75f, 24.6f), Quaternion.Euler(0f, 18f, 0f), Vector3.one * 2.2f, chalkBlueMat);
            CreateDecoCube("PoolChalkCubeB", arenaRoot.transform, new Vector3( 16f, 2.75f, -24.6f), Quaternion.Euler(0f, -22f, 0f), Vector3.one * 2.2f, chalkBlueMat);
            // Warm burgundy pool-hall floor far below (ZERO collider!)
            CreateDecoCube("PoolHallFloor", arenaRoot.transform, new Vector3(0f, -15.5f, 0f), Quaternion.identity, new Vector3(380f, 0.5f, 380f), roomFloorMat, false);

            // 4. Attach PoolTableArenaBehaviour + 5 Giant Rolling 3D Billiard Balls (Cue Ball, 8-Ball, #1, #2, #3)!
            var poolBehav = arenaRoot.AddComponent<PoolTableArenaBehaviour>();
            var ballSpecs = new (string Name, Vector3 Pos, Color Col, bool IsCue, string Num)[]
            {
                ("GiantCueBall",  new Vector3(-12.5f, 2.45f,  0.0f), Color.white, true, ""),
                ("Giant8Ball",    new Vector3(  8.0f, 2.45f,  0.0f), new Color(0.08f, 0.09f, 0.12f, 1f), false, "8"),
                ("GiantBall1",    new Vector3( 13.5f, 2.45f,  4.8f), CartoonUITheme.SunGold, false, "1"),
                ("GiantBall3",    new Vector3( 13.5f, 2.45f, -4.8f), CartoonUITheme.HotCrimson, false, "3"),
                ("GiantBall2",    new Vector3(  0.0f, 2.45f,  7.5f), CartoonUITheme.ArcadeBlue, false, "2"),
            };
            Material whiteDiscMat = getSolidMat("PoolBallWhiteSpot", Color.white, 0.65f, false);
            for (int b = 0; b < ballSpecs.Length; b++)
            {
                var sp = ballSpecs[b];
                GameObject ballRoot = new GameObject(sp.Name);
                ballRoot.transform.SetParent(arenaRoot.transform, false);
                ballRoot.transform.localPosition = sp.Pos;
                Material bMat = getSolidMat($"PoolBallMat_{b}", sp.Col, 0.85f, false);
                CreateDecoSphere("Sphere", ballRoot.transform, Vector3.zero, Vector3.one * 4.9f, bMat);
                if (!sp.IsCue)
                {
                    CreateDecoSphere("NumberSpotTop", ballRoot.transform, new Vector3(0f, 2.02f, 0f), new Vector3(2.1f, 0.65f, 2.1f), whiteDiscMat);
                    CreateDecoSphere("NumberSpotBot", ballRoot.transform, new Vector3(0f, -2.02f, 0f), new Vector3(2.1f, 0.65f, 2.1f), whiteDiscMat);
                }
                poolBehav.Balls.Add(new PoolTableArenaBehaviour.BilliardBallState
                {
                    Root = ballRoot.transform,
                    Position = sp.Pos,
                    HomePosition = sp.Pos,
                    Velocity = Vector3.zero,
                    Radius = 2.45f,
                    IsCueBall = sp.IsCue
                });
            }

            // 5. Giant 34-Meter Animated Wooden Pool Cue + Glowing Aiming Laser!
            GameObject cuePivot = new GameObject("GiantPoolCuePivot");
            cuePivot.transform.SetParent(arenaRoot.transform, false);
            GameObject cueStick = new GameObject("GiantPoolCueStick");
            cueStick.transform.SetParent(cuePivot.transform, false);
            // Tapered maple cue shaft + dark mahogany butt + blue chalk tip!
            CreateDecoCube("CueShaft", cueStick.transform, new Vector3(0f, 0f, -9.0f), Quaternion.identity, new Vector3(0.85f, 0.85f, 18.0f), cueWoodMat);
            CreateDecoCube("CueButt", cueStick.transform, new Vector3(0f, 0f, -25.0f), Quaternion.identity, new Vector3(1.55f, 1.55f, 16.0f), mahoganyMat);
            CreateDecoCube("CueTipChalk", cueStick.transform, new Vector3(0f, 0f, 0.3f), Quaternion.identity, new Vector3(0.92f, 0.92f, 0.85f), chalkBlueMat);

            GameObject aimLaser = CreateDecoCube("CueAimLaser", cuePivot.transform, new Vector3(0f, -1.6f, 14.0f), Quaternion.identity, new Vector3(0.65f, 0.12f, 28.0f), laserMat, false);
            cuePivot.SetActive(false);

            poolBehav.GiantCuePivot = cuePivot.transform;
            poolBehav.GiantCueStick = cueStick.transform;
            poolBehav.CueAimLaser = aimLaser;
        }

        private static void AddRoadColliderSlab(Transform parent, string name, Vector3 localPos, Vector3 size)
        {
            GameObject slab = new GameObject(name);
            slab.tag = "Road";
            slab.transform.SetParent(parent, false);
            slab.transform.localPosition = localPos;
            BoxCollider bc = slab.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static void BuildPoolCushionRail(Transform parent, string name, Vector3 localPos, Vector3 size, Material woodMat, Material cushionMat, Material brassMat)
        {
            // Crisp warm mahogany rail + vibrant emerald inner cushion lip & brass diamond sight dots!
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = name;
            rail.transform.SetParent(parent, false);
            rail.transform.localPosition = localPos + Vector3.up * 1.15f;
            rail.transform.localScale = size;
            rail.GetComponent<MeshRenderer>().sharedMaterial = woodMat;
            rail.AddComponent<DerbyBumperBehaviour>().BounceForce = 12.5f;

            bool horiz = size.x > size.z;
            Vector3 cSize = horiz ? new Vector3(size.x - 0.6f, 1.5f, 0.75f) : new Vector3(0.75f, 1.5f, size.z - 0.6f);
            Vector3 inward = horiz ? new Vector3(0f, 0.75f, -Mathf.Sign(localPos.z) * 1.25f) : new Vector3(-Mathf.Sign(localPos.x) * 1.25f, 0.75f, 0f);
            CreateDecoCube($"{name}_Cushion", parent, localPos + inward, Quaternion.identity, cSize, cushionMat);

            for (int d = -1; d <= 1; d++)
            {
                Vector3 dotOff = horiz ? new Vector3(d * 6.5f, 2.42f, 0f) : new Vector3(0f, 2.42f, d * 9.5f);
                CreateDecoCyl($"{name}_Sight_{d}", parent, localPos + dotOff, new Vector3(0.85f, 0.08f, 0.85f), brassMat, false);
            }
        }

        private static void BuildKitchenCondimentShaker(Transform parent, string name, Vector3 pos, Color fillColor, string letter, Func<string, Color, float, bool, Material> getSolidMat)
        {
            Material glassMat = getSolidMat($"ShakerBody_{letter}", fillColor, 0.55f, false);
            Material chromeMat = getSolidMat("ShakerChrome", new Color(0.86f, 0.89f, 0.94f, 1f), 0.85f, false);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            CreateDecoCyl("Body", root.transform, new Vector3(0f, 14f, 0f), new Vector3(11f, 14f, 11f), glassMat);
            CreateDecoSphere("ChromeCap", root.transform, new Vector3(0f, 28.5f, 0f), new Vector3(10.5f, 7.2f, 10.5f), chromeMat);
        }

        private static void BuildKitchenSqueezeBottle(Transform parent, string name, Vector3 pos, Color col, Func<string, Color, float, bool, Material> getSolidMat)
        {
            Material mat = getSolidMat($"Bottle_{name}", col, 0.55f, false);
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            CreateDecoCyl("Body", root.transform, new Vector3(0f, 13f, 0f), new Vector3(9.5f, 13f, 9.5f), mat);
            CreateDecoCyl("Nozzle", root.transform, new Vector3(0f, 28.5f, 0f), new Vector3(3.2f, 5.5f, 3.2f), mat);
        }

        private static Texture2D BuildCastIronPanTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FryingPanIronTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color ironDark = new Color(0.15f, 0.15f, 0.18f, 1f);
            Color ironSheen = new Color(0.24f, 0.23f, 0.26f, 1f);
            Color heatGlow = new Color(0.55f, 0.22f, 0.08f, 1f);
            Color oilDot = new Color(0.45f, 0.34f, 0.12f, 1f);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ring = Mathf.Sin(r * 28f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(ironDark, ironSheen, ring * 0.55f);
                    if (Mathf.Abs(r - 0.52f) < 0.045f || Mathf.Abs(r - 0.26f) < 0.035f)
                        c = Color.Lerp(c, heatGlow, 0.42f);
                    if (Mathf.Sin(nx * 23f) * Mathf.Cos(ny * 21f) > 0.92f)
                        c = Color.Lerp(c, oilDot, 0.55f);
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildKitchenTableclothTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "KitchenTableclothTex", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            Color cream = new Color(0.98f, 0.95f, 0.88f, 1f);
            Color red = new Color(0.84f, 0.18f, 0.18f, 1f);
            Color pink = new Color(0.92f, 0.54f, 0.50f, 1f);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int gy = (y * 12) / size;
                for (int x = 0; x < size; x++)
                {
                    int gx = (x * 12) / size;
                    bool rx = (gx & 1) == 0;
                    bool ry = (gy & 1) == 0;
                    px[y * size + x] = (rx && ry) ? red : ((rx || ry) ? pink : cream);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildPoolTableFeltTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "PoolTableFeltTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color feltA = new Color(0.06f, 0.48f, 0.26f, 1f);
            Color feltB = new Color(0.08f, 0.54f, 0.30f, 1f);
            Color chalkLine = new Color(0.88f, 0.96f, 0.90f, 1f);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float grain = (((x + y) & 3) == 0) ? 0.35f : 0f;
                    Color c = Color.Lerp(feltA, feltB, grain + 0.25f * (1f - Mathf.Abs(u - 0.5f) * 1.4f));
                    // Crisp white chalk baulk line & center spot!
                    if (Mathf.Abs(u - 0.24f) < 0.0045f && v > 0.08f && v < 0.92f)
                        c = chalkLine;
                    float dxC = (u - 0.5f) * 1.4f;
                    float dyC = v - 0.5f;
                    if (Mathf.Abs(Mathf.Sqrt(dxC * dxC + dyC * dyC) - 0.14f) < 0.005f)
                        c = chalkLine;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static GameObject CreateDecoCube(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!castShadows) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static GameObject CreateDecoCyl(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!castShadows) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static GameObject CreateDecoSphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
