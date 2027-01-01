using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;

namespace MotorBrawl.Derby
{
    /// <summary>
    /// F-252: Live comedy mechanics for Soccer Stadium Derby Arena ("CAMP DE FUTBOL"):
    /// - Giant 6m Bouncing 3D Classic Black-and-White Soccer Ball at center kickoff!
    /// - Ram the ball across the pitch (full 3D bounce arcs, spin, rail/post rebounds & car impacts)!
    /// - Blast the ball into EITHER goal to trigger a massive Rocket-League-style GOOOOL!! explosion
    ///   (confetti/spark volcano, flashing stadium Jumbotron, fanfare SFX & 32m radial shockwave blasting rivals skyward!).
    /// </summary>
    public sealed class SoccerArenaBehaviour : MonoBehaviour
    {
        public static SoccerArenaBehaviour Instance { get; private set; }

        public const float PitchHalfX = 33.0f;
        public const float PitchHalfZ = 23.0f;
        public const float GoalHalfWidth = 8.2f;
        public const float BallRadius = 3.0f;

        public Transform SoccerBallRoot;
        public TextMeshPro JumbotronText;
        public Renderer WestGoalGlow;
        public Renderer EastGoalGlow;
        public Transform[] CornerFlags;

        public Vector3 BallPosition { get; private set; }
        public Vector3 BallVelocity { get; private set; }
        public int GoalsScored { get; private set; }

        private float _ballRespawnTimer;
        private float _goalCelebrationTimer;
        private readonly Dictionary<int, float> _carKickCooldowns = new Dictionary<int, float>();
        private readonly Dictionary<int, float> _padBoostCooldowns = new Dictionary<int, float>();

        private static readonly Vector3[] BoostPadPositions =
        {
            new Vector3(-14.5f, 0f,  15.5f),
            new Vector3( 14.5f, 0f,  15.5f),
            new Vector3(-14.5f, 0f, -15.5f),
            new Vector3( 14.5f, 0f, -15.5f)
        };

        private void Awake()
        {
            Instance = this;
            BallPosition = new Vector3(0f, BallRadius, 0f);
            BallVelocity = Vector3.zero;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static Vector3[] ComputeSoccerSpawnPositions(int count, Vector3 arenaCenter, float y = 1.35f)
        {
            int clamped = Mathf.Clamp(count, 1, 4);
            Vector3[] spots =
            {
                arenaCenter + new Vector3(-19.5f, y, -12.0f),
                arenaCenter + new Vector3( 19.5f, y,  12.0f),
                arenaCenter + new Vector3(-19.5f, y,  12.0f),
                arenaCenter + new Vector3( 19.5f, y, -12.0f)
            };
            Vector3[] res = new Vector3[clamped];
            for (int i = 0; i < clamped; i++) res[i] = spots[i];
            return res;
        }

        public static Vector3 SampleSafeSoccerPoint(Vector3 arenaCenter, float y, System.Random rng)
        {
            float rx = (float)((rng.NextDouble() * 2.0 - 1.0) * 23.0);
            float rz = (float)((rng.NextDouble() * 2.0 - 1.0) * 15.5);
            return arenaCenter + new Vector3(rx, y, rz);
        }

        public void KickBall(Vector3 impulseVelocity)
        {
            if (_ballRespawnTimer > 0f) return;
            BallVelocity = impulseVelocity;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            // Gently flutter corner flags
            if (CornerFlags != null)
            {
                float t = Time.time * 4.5f;
                for (int i = 0; i < CornerFlags.Length; i++)
                {
                    if (CornerFlags[i] != null)
                        CornerFlags[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(t + i * 1.3f) * 18f, 0f);
                }
            }

            if (_goalCelebrationTimer > 0f)
            {
                _goalCelebrationTimer = Mathf.Max(0f, _goalCelebrationTimer - dt);
                if (JumbotronText != null)
                {
                    bool flash = ((int)(Time.time * 10f) & 1) == 0;
                    JumbotronText.color = flash ? CartoonUITheme.SunGold : Color.white;
                    if (_goalCelebrationTimer <= 0f)
                    {
                        JumbotronText.text = LocalizationManager.TranslateText("SOCCER STADIUM");
                        JumbotronText.color = CartoonUITheme.SunGold;
                    }
                }
            }

            bool started = DerbyArenaManager.Instance != null && DerbyArenaManager.Instance.HasDerbyMatchStarted();
            if (!started)
            {
                if (SoccerBallRoot != null)
                    SoccerBallRoot.position = new Vector3(0f, BallRadius + Mathf.Sin(Time.time * 2.8f) * 0.14f, 0f);
                return;
            }

            var cars = FindObjectsOfType<PlayerVehicleScript>();
            float now = Time.time;

            // Flank sprint boost chevrons!
            for (int c = 0; c < cars.Length; c++)
            {
                PlayerVehicleScript car = cars[c];
                if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted)
                    continue;
                int id = car.GetInstanceID();
                if (_padBoostCooldowns.TryGetValue(id, out float nextPad) && now < nextPad) continue;
                for (int p = 0; p < BoostPadPositions.Length; p++)
                {
                    Vector3 d = car.transform.position - BoostPadPositions[p];
                    d.y = 0f;
                    if (d.sqrMagnitude <= 7.8f)
                    {
                        _padBoostCooldowns[id] = now + 0.90f;
                        Vector3 dir = car.transform.forward;
                        dir.y = 0f;
                        if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
                        dir.Normalize();
                        car.vehicleRB.velocity = new Vector3(dir.x * 23.5f, Mathf.Max(car.vehicleRB.velocity.y, 1.0f), dir.z * 23.5f);
                        DerbyArenaManager.SpawnDerbySparkBurst(car.transform.position + Vector3.up * 0.6f, CartoonUITheme.Emerald, CartoonUITheme.SunGold, 14, 11f);
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.Play_SFX("Boost_SFX", 1.15f);
                        break;
                    }
                }
            }

            if (SoccerBallRoot == null) return;

            if (_ballRespawnTimer > 0f)
            {
                _ballRespawnTimer -= dt;
                if (_ballRespawnTimer <= 0f)
                {
                    BallPosition = new Vector3(0f, 10.5f, 0f);
                    BallVelocity = Vector3.zero;
                    SoccerBallRoot.gameObject.SetActive(true);
                    SoccerBallRoot.position = BallPosition;
                    DerbyArenaManager.SpawnDerbySparkBurst(new Vector3(0f, 2.0f, 0f), Color.white, CartoonUITheme.SunGold, 22, 12f);
                }
                return;
            }

            // Integrate Giant Bouncing 3D Soccer Ball physics!
            Vector3 vel = BallVelocity;
            vel.y -= 28.0f * dt;
            vel.x *= Mathf.Exp(-0.46f * dt);
            vel.z *= Mathf.Exp(-0.46f * dt);

            Vector3 pos = BallPosition + vel * dt;

            // Pitch bounce
            if (pos.y < BallRadius)
            {
                pos.y = BallRadius;
                if (vel.y < -2.4f)
                {
                    vel.y = -vel.y * 0.72f;
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("HitCar_SFX", 0.85f);
                }
                else
                {
                    vel.y = 0f;
                }
            }

            // GOAL DETECTION!!
            if (Mathf.Abs(pos.x) >= PitchHalfX - 2.0f && Mathf.Abs(pos.z) <= GoalHalfWidth && pos.y <= 7.2f)
            {
                TriggerGoalExplosion(pos, pos.x > 0f, cars);
                return;
            }

            // Bounce off ad-board segments (keep midfield touchlines open so ball can bounce back or curve!)
            float maxX = PitchHalfX - BallRadius;
            float maxZ = PitchHalfZ - BallRadius;
            if (Mathf.Abs(pos.x) > maxX && Mathf.Abs(pos.z) > GoalHalfWidth)
            {
                pos.x = Mathf.Sign(pos.x) * maxX;
                vel.x = -vel.x * 0.86f;
            }
            if (Mathf.Abs(pos.z) > maxZ)
            {
                pos.z = Mathf.Sign(pos.z) * maxZ;
                vel.z = -vel.z * 0.86f;
            }

            // Car <-> Giant Soccer Ball lively arcade kicks & impacts!
            for (int c = 0; c < cars.Length; c++)
            {
                PlayerVehicleScript car = cars[c];
                if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                    continue;
                Vector3 diff = pos - car.transform.position;
                Vector3 flatDiff = new Vector3(diff.x, 0f, diff.z);
                float minDist = BallRadius + 2.15f;
                float dist = flatDiff.magnitude;
                if (dist < minDist && Mathf.Abs(pos.y - car.transform.position.y) < BallRadius + 2.2f)
                {
                    Vector3 n = dist > 0.01f ? (flatDiff / dist) : car.transform.forward;
                    Vector3 carVel = car.vehicleRB.velocity;
                    carVel.y = 0f;
                    int id = car.GetInstanceID();
                    if (!_carKickCooldowns.TryGetValue(id, out float nextOk) || now >= nextOk)
                    {
                        _carKickCooldowns[id] = now + 0.24f;
                        float carSpd = carVel.magnitude;
                        float ballSpd = new Vector3(vel.x, 0f, vel.z).magnitude;

                        Vector3 kick = n * Mathf.Max(18.5f, carSpd * 1.55f) + carVel * 0.55f;
                        kick.y = Mathf.Clamp(4.5f + carSpd * 0.28f, 4.5f, 12.5f);
                        if (new Vector3(kick.x, 0f, kick.z).magnitude > 42f)
                        {
                            Vector3 f = new Vector3(kick.x, 0f, kick.z).normalized * 42f;
                            kick.x = f.x;
                            kick.z = f.z;
                        }
                        vel = kick;

                        if (ballSpd > 10f)
                        {
                            Vector3 shove = (-n) * Mathf.Clamp(ballSpd * 0.72f, 8f, 22f);
                            car.vehicleRB.velocity = new Vector3(shove.x, 5.0f, shove.z);
                            car.ApplyDerbyKnockbackStun(0.24f);
                            DerbyArenaManager.TriggerCameraShake(0.45f, 0.18f);
                        }

                        DerbyArenaManager.SpawnDerbySparkBurst(pos - n * BallRadius, Color.white, CartoonUITheme.SunGold, 18, 13f);
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.Play_SFX("HitCar_SFX", 1.28f);
                    }
                    pos += n * (minDist - dist) * 0.65f;
                }
            }

            BallPosition = pos;
            BallVelocity = vel;
            SoccerBallRoot.position = pos;

            float planarSpd = new Vector3(vel.x, 0f, vel.z).magnitude;
            if (planarSpd > 0.12f)
            {
                Vector3 rollAxis = Vector3.Cross(Vector3.up, new Vector3(vel.x, 0f, vel.z) / planarSpd);
                SoccerBallRoot.Rotate(rollAxis, (planarSpd * dt / BallRadius) * Mathf.Rad2Deg, Space.World);
            }
        }

        private void TriggerGoalExplosion(Vector3 goalPos, bool eastGoal, PlayerVehicleScript[] cars)
        {
            GoalsScored++;
            _ballRespawnTimer = 2.4f;
            _goalCelebrationTimer = 2.4f;
            BallVelocity = Vector3.zero;
            if (SoccerBallRoot != null) SoccerBallRoot.gameObject.SetActive(false);

            Color teamCol = eastGoal ? CartoonUITheme.HotCrimson : CartoonUITheme.ArcadeBlue;
            Vector3 blastCenter = new Vector3(eastGoal ? PitchHalfX - 1.5f : -(PitchHalfX - 1.5f), 2.0f, 0f);

            DerbyArenaManager.SpawnDerbySparkBurst(blastCenter, teamCol, CartoonUITheme.SunGold, 56, 22f);
            DerbyArenaManager.SpawnDerbySparkBurst(blastCenter + Vector3.up * 2.5f, Color.white, CartoonUITheme.Emerald, 42, 18f);
            DerbyArenaManager.TriggerCameraShake(1.25f, 0.42f);

            if (JumbotronText != null)
                JumbotronText.text = $"GOOOOL!!  ({GoalsScored})";

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.45f);

            // Massive Rocket-League-style shockwave blasting cars away from the exploding goal!
            for (int i = 0; i < cars.Length; i++)
            {
                PlayerVehicleScript car = cars[i];
                if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                    continue;
                Vector3 away = car.transform.position - blastCenter;
                away.y = 0f;
                float dist = away.magnitude;
                if (dist <= 34.0f)
                {
                    Vector3 dir = dist > 0.05f ? (away / dist) : (eastGoal ? Vector3.left : Vector3.right);
                    float strength = Mathf.Lerp(29.0f, 11.0f, Mathf.Clamp01(dist / 34.0f));
                    car.vehicleRB.velocity = new Vector3(dir.x * strength, 14.5f, dir.z * strength);
                    car.vehicleRB.angularVelocity += new Vector3(0f, 9.0f, 0f);
                    car.ApplyDerbyKnockbackStun(0.42f);
                }
            }
        }
    }

    /// <summary>
    /// F-253: Live comedy mechanics for Nuclear Red-Phone War-Room Desk Arena ("DESPATX NUCLEAR"):
    /// - Ram the Giant Red Cold-War Hotline Phone (or Big Red Launch Button) on the desk!
    /// - Handset jumps & rings wildly, DEFCON red sirens spin, alarm klaxon blares, a glowing radioactive
    ///   reticle locks onto the desk, a Giant Cartoon Nuclear Missile plummets from the sky, and a HUGE 3D
    ///   CARTOON MUSHROOM CLOUD detonates blasting nearby cars flying off the executive desk!
    /// - Also features a Giant Spilling Coffee Mug creating a hilarious 0.38x slippery coffee slick!
    /// </summary>
    public sealed class NukeDeskArenaBehaviour : MonoBehaviour
    {
        public static NukeDeskArenaBehaviour Instance { get; private set; }

        public const float DeskHalfX = 34.0f;
        public const float DeskHalfZ = 24.0f;
        public static readonly Vector3 RedPhonePosition = new Vector3(0f, 0f, 8.5f);
        public static readonly Vector3 CoffeeSpillCenter = new Vector3(-20.5f, 0f, 11.5f);
        public const float CoffeeSpillRadius = 6.2f;

        public Transform PhoneHandsetTransform;
        public Vector3 HandsetRestLocalPos;
        public Renderer PhoneStatusRingRenderer;
        public Material PhoneReadyMat;
        public Material PhoneAlertMat;
        public Material PhoneCooldownMat;
        public Transform[] SirenRotors;
        public Transform TargetReticleRoot;
        public Transform MissileRoot;
        public Transform MushroomCloudRoot;
        public Transform ShockwaveRingTransform;
        public Transform GlobeSpinner;
        public AudioSource AlarmAudioSource;
        public AudioClip KlaxonClip;
        public AudioClip NukeBoomClip;

        public int NukesLaunched { get; private set; }
        public int StrikePhase => _phase; // 0=ready, 1=ringing/targeting, 2=missile falling, 3=mushroom cloud, 4=cooldown

        private int _phase;
        private float _phaseTimer;
        private float _idleRingClock;
        private Vector3 _targetPos;
        private int _callerCarId = -1;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static bool IsPointOnSpilledCoffee(Vector3 worldPos)
        {
            if (Instance == null) return false;
            float dx = worldPos.x - CoffeeSpillCenter.x;
            float dz = worldPos.z - CoffeeSpillCenter.z;
            return dx * dx + dz * dz <= CoffeeSpillRadius * CoffeeSpillRadius;
        }

        public static Vector3[] ComputeNukeDeskSpawnPositions(int count, Vector3 arenaCenter, float y = 1.35f)
        {
            int clamped = Mathf.Clamp(count, 1, 4);
            Vector3[] spots =
            {
                arenaCenter + new Vector3(-22.0f, y, -13.0f),
                arenaCenter + new Vector3( 22.0f, y,  12.5f),
                arenaCenter + new Vector3(-21.5f, y,  -2.5f),
                arenaCenter + new Vector3( 22.0f, y, -13.0f)
            };
            Vector3[] res = new Vector3[clamped];
            for (int i = 0; i < clamped; i++) res[i] = spots[i];
            return res;
        }

        public static Vector3 SampleSafeDeskPoint(Vector3 arenaCenter, float y, System.Random rng)
        {
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float rx = (float)((rng.NextDouble() * 2.0 - 1.0) * 25.0);
                float rz = (float)((rng.NextDouble() * 2.0 - 1.0) * 16.0);
                Vector3 c = arenaCenter + new Vector3(rx, y, rz);
                Vector3 dPhone = c - (arenaCenter + RedPhonePosition);
                dPhone.y = 0f;
                if (dPhone.sqrMagnitude > 36f) return c;
            }
            return arenaCenter + new Vector3(0f, y, -8f);
        }

        public void TriggerNuclearStrike(Vector3? explicitTarget = null, int callerId = -1)
        {
            if (_phase != 0) return;
            NukesLaunched++;
            _callerCarId = callerId;
            _phase = 1;
            _phaseTimer = 0f;
            _idleRingClock = 0f;

            if (explicitTarget.HasValue)
            {
                _targetPos = explicitTarget.Value;
            }
            else
            {
                _targetPos = PickStrikeTargetPos(callerId);
            }
            _targetPos.x = Mathf.Clamp(_targetPos.x, -(DeskHalfX - 8f), DeskHalfX - 8f);
            _targetPos.z = Mathf.Clamp(_targetPos.z, -(DeskHalfZ - 7f), DeskHalfZ - 7f);
            _targetPos.y = 0.14f;

            if (TargetReticleRoot != null)
            {
                TargetReticleRoot.position = _targetPos;
                TargetReticleRoot.gameObject.SetActive(true);
            }
            if (MissileRoot != null) MissileRoot.gameObject.SetActive(false);
            if (MushroomCloudRoot != null) MushroomCloudRoot.gameObject.SetActive(false);

            DerbyArenaManager.SpawnDerbySparkBurst(RedPhonePosition + Vector3.up * 2.4f, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, 24, 13f);
            DerbyArenaManager.TriggerCameraShake(0.42f, 0.18f);

            if (AlarmAudioSource != null && KlaxonClip != null)
            {
                float vol = Mathf.Clamp(PlayerPrefs.GetFloat("SFX_Volume", 0.88f), 0.2f, 1.0f);
                AlarmAudioSource.PlayOneShot(KlaxonClip, vol * 0.85f);
            }
        }

        private Vector3 PickStrikeTargetPos(int callerId)
        {
            var cars = FindObjectsOfType<PlayerVehicleScript>();
            Vector3 bestPos = new Vector3(0f, 0f, -6.5f);
            float bestDist = -1f;
            for (int i = 0; i < cars.Length; i++)
            {
                PlayerVehicleScript c = cars[i];
                if (c == null || !c.gameObject.activeInHierarchy || c.vehicleRB == null) continue;
                if (c.GetInstanceID() == callerId) continue;
                if (Mathf.Abs(c.transform.position.x) > DeskHalfX || Mathf.Abs(c.transform.position.z) > DeskHalfZ) continue;
                float d = Vector3.Distance(c.transform.position, RedPhonePosition);
                if (d > bestDist)
                {
                    bestDist = d;
                    bestPos = c.transform.position;
                }
            }
            return bestPos;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (GlobeSpinner != null)
                GlobeSpinner.Rotate(Vector3.up, 24f * dt, Space.World);

            bool started = DerbyArenaManager.Instance != null && DerbyArenaManager.Instance.HasDerbyMatchStarted();
            if (!started)
            {
                if (TargetReticleRoot != null) TargetReticleRoot.gameObject.SetActive(false);
                if (MissileRoot != null) MissileRoot.gameObject.SetActive(false);
                if (MushroomCloudRoot != null) MushroomCloudRoot.gameObject.SetActive(false);
                if (PhoneStatusRingRenderer != null && PhoneReadyMat != null)
                    PhoneStatusRingRenderer.sharedMaterial = PhoneReadyMat;
                return;
            }

            // Spin war-room sirens rapidly during active nuclear alert!
            if (SirenRotors != null)
            {
                float spinSpeed = (_phase == 1 || _phase == 2) ? 540f : 45f;
                for (int i = 0; i < SirenRotors.Length; i++)
                {
                    if (SirenRotors[i] != null)
                        SirenRotors[i].Rotate(Vector3.up, spinSpeed * dt, Space.World);
                }
            }

            if (_phase == 0)
            {
                // Ready! Listen for any car smashing the Giant Red Hotline Phone or Big Red Button!
                _idleRingClock += dt;
                if (PhoneStatusRingRenderer != null && PhoneReadyMat != null)
                    PhoneStatusRingRenderer.sharedMaterial = PhoneReadyMat;

                if (PhoneHandsetTransform != null)
                {
                    // Playful beckoning ring vibration every few seconds when idle!
                    bool beckonRing = (_idleRingClock % 6.0f) > 5.0f;
                    if (beckonRing)
                    {
                        float r = Mathf.Sin(Time.time * 48f);
                        PhoneHandsetTransform.localPosition = HandsetRestLocalPos + new Vector3(0f, 0.25f + Mathf.Abs(r) * 0.22f, 0f);
                        PhoneHandsetTransform.localRotation = Quaternion.Euler(0f, 0f, r * 14f);
                    }
                    else
                    {
                        PhoneHandsetTransform.localPosition = HandsetRestLocalPos;
                        PhoneHandsetTransform.localRotation = Quaternion.identity;
                    }
                }

                var cars = FindObjectsOfType<PlayerVehicleScript>();
                for (int i = 0; i < cars.Length; i++)
                {
                    PlayerVehicleScript car = cars[i];
                    if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted)
                        continue;
                    Vector3 d = car.transform.position - RedPhonePosition;
                    d.y = 0f;
                    if (d.magnitude <= 5.5f && car.transform.position.y < 4.5f)
                    {
                        TriggerNuclearStrike(null, car.GetInstanceID());
                        break;
                    }
                }
            }
            else if (_phase == 1)
            {
                // PHASE 1: RINGING PHONE + DEFCON 1 TARGETING RETICLE (1.75s)!
                _phaseTimer += dt;
                if (PhoneStatusRingRenderer != null)
                    PhoneStatusRingRenderer.sharedMaterial = (((int)(Time.time * 12f) & 1) == 0) ? PhoneAlertMat : PhoneCooldownMat;

                if (PhoneHandsetTransform != null)
                {
                    float r = Mathf.Sin(Time.time * 62f);
                    PhoneHandsetTransform.localPosition = HandsetRestLocalPos + new Vector3(0f, 1.35f + Mathf.Abs(r) * 0.45f, 0f);
                    PhoneHandsetTransform.localRotation = Quaternion.Euler(r * 18f, 0f, r * 26f);
                }

                if (TargetReticleRoot != null)
                {
                    float pulse = 1.0f + Mathf.Sin(_phaseTimer * 24f) * 0.14f;
                    TargetReticleRoot.localScale = new Vector3(pulse, 1f, pulse);
                    TargetReticleRoot.Rotate(Vector3.up, 110f * dt, Space.World);
                }

                if (_phaseTimer >= 1.75f)
                {
                    _phase = 2;
                    _phaseTimer = 0f;
                    if (MissileRoot != null)
                    {
                        MissileRoot.gameObject.SetActive(true);
                        MissileRoot.position = new Vector3(_targetPos.x, 68f, _targetPos.z);
                    }
                }
            }
            else if (_phase == 2)
            {
                // PHASE 2: GIANT CARTOON ACME NUCLEAR MISSILE PLUNGES FROM THE SKY (0.72s)!
                _phaseTimer += dt;
                float u = Mathf.Clamp01(_phaseTimer / 0.72f);
                if (MissileRoot != null)
                {
                    float y = Mathf.Lerp(68f, 2.2f, u * u);
                    MissileRoot.position = new Vector3(_targetPos.x, y, _targetPos.z);
                    MissileRoot.Rotate(Vector3.up, 340f * dt, Space.World);
                }

                if (u >= 1f)
                {
                    DetonateNuclearMissile();
                }
            }
            else if (_phase == 3)
            {
                // PHASE 3: MASSIVE CARTOON 3D MUSHROOM CLOUD SPECTACLE (2.5s)!
                _phaseTimer += dt;
                float u = Mathf.Clamp01(_phaseTimer / 2.5f);
                if (MushroomCloudRoot != null)
                {
                    float grow = u < 0.22f
                        ? Mathf.Lerp(0.18f, 1.25f, u / 0.22f)
                        : (u < 0.72f ? Mathf.Lerp(1.25f, 1.40f, (u - 0.22f) / 0.50f) : Mathf.Lerp(1.40f, 0.05f, (u - 0.72f) / 0.28f));
                    MushroomCloudRoot.localScale = Vector3.one * grow;
                    MushroomCloudRoot.Rotate(Vector3.up, 42f * dt, Space.World);
                }
                if (ShockwaveRingTransform != null)
                {
                    float ringScale = Mathf.Lerp(2.0f, 38.0f, Mathf.Clamp01(u * 2.2f));
                    ShockwaveRingTransform.localScale = new Vector3(ringScale, 0.45f, ringScale);
                    ShockwaveRingTransform.gameObject.SetActive(u < 0.52f);
                }
                if (PhoneHandsetTransform != null)
                {
                    PhoneHandsetTransform.localPosition = Vector3.Lerp(PhoneHandsetTransform.localPosition, HandsetRestLocalPos, dt * 6f);
                    PhoneHandsetTransform.localRotation = Quaternion.Slerp(PhoneHandsetTransform.localRotation, Quaternion.identity, dt * 6f);
                }

                if (_phaseTimer >= 2.5f)
                {
                    if (MushroomCloudRoot != null) MushroomCloudRoot.gameObject.SetActive(false);
                    if (TargetReticleRoot != null) TargetReticleRoot.gameObject.SetActive(false);
                    _phase = 4;
                    _phaseTimer = 0f;
                }
            }
            else if (_phase == 4)
            {
                // PHASE 4: BRIEF RE-ARM COOLDOWN (5.2s)!
                _phaseTimer += dt;
                if (PhoneStatusRingRenderer != null && PhoneCooldownMat != null)
                    PhoneStatusRingRenderer.sharedMaterial = PhoneCooldownMat;
                if (_phaseTimer >= 5.2f)
                {
                    _phase = 0;
                    _phaseTimer = 0f;
                }
            }
        }

        private void DetonateNuclearMissile()
        {
            _phase = 3;
            _phaseTimer = 0f;
            if (MissileRoot != null) MissileRoot.gameObject.SetActive(false);
            if (MushroomCloudRoot != null)
            {
                MushroomCloudRoot.position = new Vector3(_targetPos.x, 0.2f, _targetPos.z);
                MushroomCloudRoot.localScale = Vector3.one * 0.2f;
                MushroomCloudRoot.gameObject.SetActive(true);
            }
            if (ShockwaveRingTransform != null)
                ShockwaveRingTransform.gameObject.SetActive(true);

            DerbyArenaManager.SpawnDerbySparkBurst(_targetPos + Vector3.up * 2.4f, CartoonUITheme.HotOrange, CartoonUITheme.SunGold, 60, 24f);
            DerbyArenaManager.SpawnDerbySparkBurst(_targetPos + Vector3.up * 4.0f, new Color(0.55f, 1.0f, 0.20f, 1f), CartoonUITheme.CreamCard, 40, 19f);
            DerbyArenaManager.TriggerCameraShake(1.55f, 0.55f);

            if (AlarmAudioSource != null && NukeBoomClip != null)
            {
                float vol = Mathf.Clamp(PlayerPrefs.GetFloat("SFX_Volume", 0.88f), 0.2f, 1.0f);
                AlarmAudioSource.PlayOneShot(NukeBoomClip, vol * 0.95f);
            }

            // Massive cartoon nuclear blast sending nearby cars flying off the desk!
            var cars = FindObjectsOfType<PlayerVehicleScript>();
            for (int i = 0; i < cars.Length; i++)
            {
                PlayerVehicleScript car = cars[i];
                if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                    continue;
                Vector3 away = car.transform.position - _targetPos;
                away.y = 0f;
                float dist = away.magnitude;
                if (dist <= 21.5f)
                {
                    Vector3 dir = dist > 0.05f ? (away / dist) : Vector3.back;
                    float force = Mathf.Lerp(32.5f, 12.0f, Mathf.Clamp01(dist / 21.5f));
                    car.vehicleRB.velocity = new Vector3(dir.x * force, 17.5f, dir.z * force);
                    car.vehicleRB.angularVelocity += new Vector3(0f, 13.5f, 0f);
                    car.ApplyDerbyKnockbackStun(0.46f);
                }
            }
        }
    }

    /// <summary>
    /// F-252 & F-253: Procedural 3D builder for Soccer Stadium ("CAMP DE FUTBOL") & Presidential Nuclear
    /// War-Room Desk ("DESPATX NUCLEAR") Derby Arenas — 100% zero-leak asset tracking!
    /// </summary>
    public static class SoccerAndNukeArenasBuilder
    {
        public static void BuildArena(
            ArenaMapType mapType,
            GameObject arenaRoot,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentMat,
            Func<Texture2D, Material> createRoadTexturedMat)
        {
            if (mapType == ArenaMapType.SoccerArena)
                BuildSoccerStadiumArena(arenaRoot, ownedAssets, getSolidMat, createTransparentMat, createRoadTexturedMat);
            else if (mapType == ArenaMapType.NukeDeskArena)
                BuildNukeDeskArena(arenaRoot, ownedAssets, getSolidMat, createTransparentMat, createRoadTexturedMat);
        }

        // =========================================================================
        // F-252: SOCCER STADIUM DERBY ARENA ("CAMP DE FUTBOL")
        // =========================================================================
        private static void BuildSoccerStadiumArena(
            GameObject arenaRoot,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentMat,
            Func<Texture2D, Material> createRoadTexturedMat)
        {
            Material whitePostMat = getSolidMat("SoccerPostWhite", Color.white, 0.70f, false);
            Material netMat = createTransparentMat(new Color(0.95f, 0.98f, 1.00f, 0.36f));
            Material blueTeamMat = getSolidMat("SoccerBlueTeam", CartoonUITheme.ArcadeBlue, 0.85f, true);
            Material redTeamMat = getSolidMat("SoccerRedTeam", CartoonUITheme.HotCrimson, 0.85f, true);
            Material goldMat = getSolidMat("SoccerGold", CartoonUITheme.SunGold, 0.88f, true);
            Material emeraldMat = getSolidMat("SoccerEmerald", CartoonUITheme.Emerald, 0.85f, true);
            Material steelMat = getSolidMat("SoccerSteel", new Color(0.24f, 0.28f, 0.36f, 1f), 0.45f, false);
            Material lampGlowMat = getSolidMat("SoccerLampGlow", new Color(1.00f, 0.97f, 0.84f, 1f), 0.95f, true);
            Material concreteMat = getSolidMat("SoccerConcrete", new Color(0.32f, 0.36f, 0.44f, 1f), 0.22f, false);
            Material trackMat = getSolidMat("SoccerOuterTrack", new Color(0.68f, 0.28f, 0.20f, 1f), 0.20f, false);
            Material blackPatchMat = getSolidMat("SoccerBallBlack", new Color(0.08f, 0.09f, 0.12f, 1f), 0.55f, false);
            Material navyBoardMat = getSolidMat("SoccerBoardNavy", CartoonUITheme.NavyPanel, 0.30f, false);

            // 1. Solid drivable 66m x 46m Mowed Grass Pitch Deck (tagged "Road")
            Texture2D pitchTex = BuildSoccerPitchTexture(1024);
            ownedAssets.Add(pitchTex);
            Material pitchMat = createRoadTexturedMat(pitchTex);

            GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "DerbyArenaDeck";
            deck.tag = "Road";
            deck.transform.SetParent(arenaRoot.transform, false);
            deck.transform.localPosition = new Vector3(0f, -1.25f, 0f);
            deck.transform.localScale = new Vector3(SoccerArenaBehaviour.PitchHalfX * 2f, 2.5f, SoccerArenaBehaviour.PitchHalfZ * 2f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = concreteMat;

            // Crisp mowed grass surface top quad at y = +0.04f (zero Z-fighting!)
            GameObject turfVis = CreateDecoCube("SoccerTurfSurface", arenaRoot.transform,
                new Vector3(0f, 0.04f, 0f), Quaternion.identity,
                new Vector3(SoccerArenaBehaviour.PitchHalfX * 2f, 0.06f, SoccerArenaBehaviour.PitchHalfZ * 2f), pitchMat, false);
            turfVis.GetComponent<MeshRenderer>().receiveShadows = true;

            // 2. Twin 3D Football Goals (West = Blue, East = Red) with posts, crossbar, nets & goal-line glow strips!
            Renderer westGlow = BuildSoccerGoal(arenaRoot.transform, "SoccerGoalWest", -SoccerArenaBehaviour.PitchHalfX, -1f, whitePostMat, netMat, blueTeamMat);
            Renderer eastGlow = BuildSoccerGoal(arenaRoot.transform, "SoccerGoalEast",  SoccerArenaBehaviour.PitchHalfX,  1f, whitePostMat, netMat, redTeamMat);

            // 3. Bouncy Stadium Ad-Boards along flanks (leaving wide open midfield touchlines & corner drop-offs for Derby KOs!)
            BuildAdBoardWall(arenaRoot.transform, "AdBoard_NW", new Vector3(-20.5f, 1.0f,  23.4f), new Vector3(14.5f, 2.0f, 1.1f), navyBoardMat, blueTeamMat);
            BuildAdBoardWall(arenaRoot.transform, "AdBoard_NE", new Vector3( 20.5f, 1.0f,  23.4f), new Vector3(14.5f, 2.0f, 1.1f), navyBoardMat, redTeamMat);
            BuildAdBoardWall(arenaRoot.transform, "AdBoard_SW", new Vector3(-20.5f, 1.0f, -23.4f), new Vector3(14.5f, 2.0f, 1.1f), navyBoardMat, blueTeamMat);
            BuildAdBoardWall(arenaRoot.transform, "AdBoard_SE", new Vector3( 20.5f, 1.0f, -23.4f), new Vector3(14.5f, 2.0f, 1.1f), navyBoardMat, redTeamMat);

            // 4. 4 Flank Pitch Sprint Boost Chevrons (visual markers for SoccerArenaBehaviour!)
            Vector3[] pads =
            {
                new Vector3(-14.5f, 0.10f,  15.5f), new Vector3(14.5f, 0.10f,  15.5f),
                new Vector3(-14.5f, 0.10f, -15.5f), new Vector3(14.5f, 0.10f, -15.5f)
            };
            for (int p = 0; p < pads.Length; p++)
            {
                CreateDecoCyl($"PitchBoostRing_{p}", arenaRoot.transform, pads[p], new Vector3(5.0f, 0.05f, 5.0f), emeraldMat, false);
                CreateDecoCyl($"PitchBoostCore_{p}", arenaRoot.transform, pads[p] + Vector3.up * 0.04f, new Vector3(3.1f, 0.05f, 3.1f), goldMat, false);
            }

            // 5. 4 Animated Corner Flags + 4 Towering Stadium Corner Floodlight Masts (ZERO colliders!)
            Transform[] flags = new Transform[4];
            Vector3[] flagCorners =
            {
                new Vector3(-31.8f, 0f,  21.8f), new Vector3( 31.8f, 0f,  21.8f),
                new Vector3(-31.8f, 0f, -21.8f), new Vector3( 31.8f, 0f, -21.8f)
            };
            for (int f = 0; f < 4; f++)
            {
                CreateDecoCyl($"CornerPole_{f}", arenaRoot.transform, flagCorners[f] + Vector3.up * 1.9f, new Vector3(0.24f, 1.9f, 0.24f), whitePostMat, false);
                GameObject flagPivot = new GameObject($"CornerFlagPivot_{f}");
                flagPivot.transform.SetParent(arenaRoot.transform, false);
                flagPivot.transform.localPosition = flagCorners[f] + Vector3.up * 3.55f;
                CreateDecoCube("Pennant", flagPivot.transform, new Vector3(0.9f, 0f, 0f), Quaternion.identity, new Vector3(1.8f, 0.95f, 0.12f), (f % 2 == 0) ? goldMat : redTeamMat, false);
                flags[f] = flagPivot.transform;

                // Towering Stadium Floodlight Pylon far outside each corner!
                Vector3 towerPos = new Vector3(Mathf.Sign(flagCorners[f].x) * 46f, -15f, Mathf.Sign(flagCorners[f].z) * 35f);
                CreateDecoCyl($"FloodlightMast_{f}", arenaRoot.transform, towerPos + Vector3.up * 22f, new Vector3(1.8f, 22f, 1.8f), steelMat, false);
                GameObject bank = CreateDecoCube($"FloodlightBank_{f}", arenaRoot.transform, towerPos + Vector3.up * 44f,
                    Quaternion.LookRotation(-new Vector3(towerPos.x, 0f, towerPos.z), Vector3.up), new Vector3(9.5f, 4.2f, 1.6f), steelMat, false);
                CreateDecoCube("LampFace", bank.transform, new Vector3(0f, 0f, 0.56f), Quaternion.identity, new Vector3(0.88f, 0.78f, 0.14f), lampGlowMat, false);
            }

            // 6. North & South Stadium Grandstands + Animated Stadium Jumbotron + Running Track Floor below (ZERO colliders!)
            CreateDecoCube("StadiumOuterGround", arenaRoot.transform, new Vector3(0f, -15.5f, 0f), Quaternion.identity, new Vector3(380f, 0.5f, 380f), trackMat, false);
            BuildStadiumGrandstand(arenaRoot.transform, "NorthGrandstand", new Vector3(0f, -13f,  42f), 1f, concreteMat, blueTeamMat, redTeamMat, goldMat);
            BuildStadiumGrandstand(arenaRoot.transform, "SouthGrandstand", new Vector3(0f, -13f, -44f), -1f, concreteMat, blueTeamMat, redTeamMat, goldMat);

            // World-space Overhead Stadium Jumbotron above the North Stand!
            GameObject jumbo = CreateDecoCube("StadiumJumbotron", arenaRoot.transform, new Vector3(0f, 15.5f, 37.5f), Quaternion.Euler(22f, 0f, 0f), new Vector3(26f, 6.2f, 1.6f), navyBoardMat, false);
            CreateDecoCube("JumboBorder", jumbo.transform, new Vector3(0f, 0f, 0.12f), Quaternion.identity, new Vector3(1.03f, 1.08f, 0.85f), goldMat, false);
            GameObject jumboTxtObj = new GameObject("JumbotronScoreText");
            jumboTxtObj.transform.SetParent(jumbo.transform, false);
            jumboTxtObj.transform.localPosition = new Vector3(0f, 0f, -0.60f);
            jumboTxtObj.transform.localScale = new Vector3(1f / 26f, 1f / 6.2f, 1f);
            TextMeshPro jumboTmp = jumboTxtObj.AddComponent<TextMeshPro>();
            jumboTmp.text = LocalizationManager.TranslateText("SOCCER STADIUM");
            jumboTmp.fontSize = 30f;
            jumboTmp.fontStyle = FontStyles.Bold;
            jumboTmp.alignment = TextAlignmentOptions.Center;
            jumboTmp.color = CartoonUITheme.SunGold;

            // 7. GIANT 6m CLASSIC BLACK-AND-WHITE PENTAGON SOCCER BALL!
            GameObject ballRoot = new GameObject("GiantSoccerBall");
            ballRoot.transform.SetParent(arenaRoot.transform, false);
            ballRoot.transform.localPosition = new Vector3(0f, SoccerArenaBehaviour.BallRadius, 0f);
            CreateDecoSphere("BallWhiteSphere", ballRoot.transform, Vector3.zero, Vector3.one * (SoccerArenaBehaviour.BallRadius * 2f), whitePostMat);
            // 12 icosahedron-vertex classic black pentagon patches cleanly proud of the white surface!
            float phi = 1.6180339f;
            Vector3[] patchDirs =
            {
                new Vector3(0, 1, phi), new Vector3(0, -1, phi), new Vector3(0, 1, -phi), new Vector3(0, -1, -phi),
                new Vector3(1, phi, 0), new Vector3(-1, phi, 0), new Vector3(1, -phi, 0), new Vector3(-1, -phi, 0),
                new Vector3(phi, 0, 1), new Vector3(-phi, 0, 1), new Vector3(phi, 0, -1), new Vector3(-phi, 0, -1)
            };
            for (int i = 0; i < patchDirs.Length; i++)
            {
                Vector3 dir = patchDirs[i].normalized;
                GameObject patch = CreateDecoCyl($"BallPatch_{i}", ballRoot.transform, dir * (SoccerArenaBehaviour.BallRadius - 0.16f), new Vector3(1.95f, 0.28f, 1.95f), blackPatchMat, false);
                patch.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            }

            var behav = arenaRoot.AddComponent<SoccerArenaBehaviour>();
            behav.SoccerBallRoot = ballRoot.transform;
            behav.JumbotronText = jumboTmp;
            behav.WestGoalGlow = westGlow;
            behav.EastGoalGlow = eastGlow;
            behav.CornerFlags = flags;
        }

        private static Renderer BuildSoccerGoal(Transform parent, string name, float xPos, float dirSign, Material postMat, Material netMat, Material teamGlowMat)
        {
            GameObject goal = new GameObject(name);
            goal.transform.SetParent(parent, false);
            goal.transform.localPosition = new Vector3(xPos, 0f, 0f);

            float gw = SoccerArenaBehaviour.GoalHalfWidth;
            float gh = 6.6f;
            float gd = 4.6f;

            // Solid glossy white goalposts & crossbar
            CreateSolidBox("PostNorth", goal.transform, new Vector3(0f, gh * 0.5f,  gw), new Vector3(0.75f, gh, 0.75f), postMat);
            CreateSolidBox("PostSouth", goal.transform, new Vector3(0f, gh * 0.5f, -gw), new Vector3(0.75f, gh, 0.75f), postMat);
            CreateDecoCube("Crossbar", goal.transform, new Vector3(0f, gh, 0f), Quaternion.identity, new Vector3(0.85f, 0.85f, gw * 2f + 0.85f), postMat);

            // Rear steel frame + translucent mesh net panels + solid back net bumper
            float backX = dirSign * gd;
            CreateDecoCube("BackTopBar", goal.transform, new Vector3(backX, gh * 0.82f, 0f), Quaternion.identity, new Vector3(0.45f, 0.45f, gw * 2f), postMat, false);
            CreateDecoCube("NetBack", goal.transform, new Vector3(backX, gh * 0.42f, 0f), Quaternion.identity, new Vector3(0.25f, gh * 0.85f, gw * 2f), netMat, false);
            CreateDecoCube("NetNorth", goal.transform, new Vector3(backX * 0.5f, gh * 0.45f,  gw), Quaternion.identity, new Vector3(gd, gh * 0.90f, 0.22f), netMat, false);
            CreateDecoCube("NetSouth", goal.transform, new Vector3(backX * 0.5f, gh * 0.45f, -gw), Quaternion.identity, new Vector3(gd, gh * 0.90f, 0.22f), netMat, false);
            CreateDecoCube("NetRoof", goal.transform, new Vector3(backX * 0.5f, gh * 0.90f, 0f), Quaternion.identity, new Vector3(gd, 0.22f, gw * 2f), netMat, false);

            GameObject glowStrip = CreateDecoCube("GoalLineGlow", goal.transform, new Vector3(-dirSign * 0.55f, 0.11f, 0f), Quaternion.identity, new Vector3(1.1f, 0.08f, gw * 2f), teamGlowMat, false);
            return glowStrip.GetComponent<MeshRenderer>();
        }

        private static void BuildAdBoardWall(Transform parent, string name, Vector3 pos, Vector3 size, Material bodyMat, Material stripeMat)
        {
            GameObject wall = CreateSolidBox(name, parent, pos, size, bodyMat);
            wall.AddComponent<DerbyBumperBehaviour>().BounceForce = 12.0f;
            CreateDecoCube($"{name}_TopGlow", wall.transform, new Vector3(0f, 0.54f, 0f), Quaternion.identity, new Vector3(1.01f, 0.18f, 1.04f), stripeMat, false);
        }

        private static void BuildStadiumGrandstand(Transform parent, string name, Vector3 basePos, float zDir, Material concreteMat, Material blueMat, Material redMat, Material goldMat)
        {
            GameObject stand = new GameObject(name);
            stand.transform.SetParent(parent, false);
            stand.transform.localPosition = basePos;
            for (int tier = 0; tier < 4; tier++)
            {
                float y = 2.5f + tier * 3.8f;
                float z = zDir * tier * 4.5f;
                CreateDecoCube($"Tier_{tier}", stand.transform, new Vector3(0f, y, z), Quaternion.identity, new Vector3(74f, 3.6f, 4.4f), concreteMat, false);
                Material crowdCol = (tier % 3 == 0) ? blueMat : ((tier % 3 == 1) ? redMat : goldMat);
                CreateDecoCube($"Crowd_{tier}", stand.transform, new Vector3(0f, y + 2.3f, z), Quaternion.identity, new Vector3(70f, 1.2f, 2.2f), crowdCol, false);
            }
        }

        // =========================================================================
        // F-253: NUCLEAR RED-PHONE WAR-ROOM DESK ARENA ("DESPATX NUCLEAR")
        // =========================================================================
        private static void BuildNukeDeskArena(
            GameObject arenaRoot,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentMat,
            Func<Texture2D, Material> createRoadTexturedMat)
        {
            Material mahoganyMat = getSolidMat("NukeDeskMahogany", new Color(0.34f, 0.16f, 0.08f, 1f), 0.42f, false);
            Material brassMat = getSolidMat("NukeDeskBrass", CartoonUITheme.SunGold, 0.80f, false);
            Material phoneRedMat = getSolidMat("NukePhoneRed", new Color(0.94f, 0.10f, 0.10f, 1f), 0.78f, false);
            Material phoneGlowRedMat = getSolidMat("NukePhoneGlowRed", new Color(1.00f, 0.18f, 0.12f, 1f), 0.95f, true);
            Material readyGreenMat = getSolidMat("NukePhoneReady", CartoonUITheme.Emerald, 0.92f, true);
            Material coolAmberMat = getSolidMat("NukePhoneCool", CartoonUITheme.SunGold, 0.90f, true);
            Material darkMetalMat = getSolidMat("NukeDarkMetal", new Color(0.14f, 0.16f, 0.22f, 1f), 0.45f, false);
            Material creamPaperMat = getSolidMat("NukeManilaPaper", new Color(0.95f, 0.88f, 0.68f, 1f), 0.18f, false);
            Material ceramicMat = getSolidMat("NukeCoffeeMug", new Color(0.96f, 0.96f, 0.94f, 1f), 0.70f, false);
            Material coffeeMat = getSolidMat("NukeCoffeeLiquid", new Color(0.24f, 0.12f, 0.05f, 1f), 0.88f, false);
            Material coffeePoolMat = createTransparentMat(new Color(0.22f, 0.11f, 0.04f, 0.76f));
            Material bankerGreenMat = getSolidMat("NukeLampGreen", new Color(0.08f, 0.68f, 0.36f, 1f), 0.78f, true);
            Material globeSeaMat = getSolidMat("NukeGlobeSea", new Color(0.12f, 0.56f, 0.88f, 1f), 0.55f, false);
            Material globeLandMat = getSolidMat("NukeGlobeLand", new Color(0.24f, 0.74f, 0.32f, 1f), 0.35f, false);
            Material leatherChairMat = getSolidMat("NukeLeatherChair", new Color(0.20f, 0.12f, 0.10f, 1f), 0.35f, false);
            Material carpetMat = getSolidMat("NukeWarRoomFloor", new Color(0.10f, 0.14f, 0.22f, 1f), 0.18f, false);
            Material missileBodyMat = getSolidMat("NukeMissileOlive", new Color(0.18f, 0.22f, 0.18f, 1f), 0.42f, false);
            Material fireOrangeMat = getSolidMat("NukeFireOrange", CartoonUITheme.HotOrange, 0.95f, true);
            Material fireYellowMat = getSolidMat("NukeFireYellow", CartoonUITheme.SunGold, 0.95f, true);
            Material radGreenMat = getSolidMat("NukeRadGreen", new Color(0.56f, 1.00f, 0.18f, 1f), 0.95f, true);
            Material cloudCreamMat = getSolidMat("NukeCloudCream", new Color(1.00f, 0.92f, 0.74f, 1f), 0.30f, true);
            Material reticleRedMat = createTransparentMat(new Color(1.00f, 0.18f, 0.12f, 0.72f));
            Material shockRingMat = createTransparentMat(new Color(1.00f, 0.86f, 0.24f, 0.78f));
            Material glassDomeMat = createTransparentMat(new Color(0.84f, 0.96f, 1.00f, 0.36f));

            // 1. Solid Giant Presidential Mahogany Desk Deck (68m x 48m, tagged "Road", open cliff edges all around!)
            Texture2D deskTex = BuildPresidentialDeskTexture(1024);
            ownedAssets.Add(deskTex);
            Material deskMat = createRoadTexturedMat(deskTex);

            GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "DerbyArenaDeck";
            deck.tag = "Road";
            deck.transform.SetParent(arenaRoot.transform, false);
            deck.transform.localPosition = new Vector3(0f, -1.5f, 0f);
            deck.transform.localScale = new Vector3(NukeDeskArenaBehaviour.DeskHalfX * 2f, 3.0f, NukeDeskArenaBehaviour.DeskHalfZ * 2f);
            deck.GetComponent<MeshRenderer>().sharedMaterial = mahoganyMat;

            GameObject deskSurface = CreateDecoCube("PresidentialDeskSurface", arenaRoot.transform,
                new Vector3(0f, 0.05f, 0f), Quaternion.identity,
                new Vector3(NukeDeskArenaBehaviour.DeskHalfX * 2f, 0.08f, NukeDeskArenaBehaviour.DeskHalfZ * 2f), deskMat, false);
            deskSurface.GetComponent<MeshRenderer>().receiveShadows = true;

            // Giant Mahogany Desk Legs & War-Room Floor + Giant Executive Chair + Glowing DEFCON Radar Wall far below/behind!
            CreateDecoCube("WarRoomFloor", arenaRoot.transform, new Vector3(0f, -16.5f, 0f), Quaternion.identity, new Vector3(380f, 0.5f, 380f), carpetMat, false);
            Vector3[] legs = { new Vector3(-28f, -9f, -18f), new Vector3(28f, -9f, -18f), new Vector3(-28f, -9f, 18f), new Vector3(28f, -9f, 18f) };
            for (int l = 0; l < legs.Length; l++)
                CreateDecoCube($"DeskDrawerPedestal_{l}", arenaRoot.transform, legs[l], Quaternion.identity, new Vector3(11f, 15f, 11f), mahoganyMat, false);

            // Giant Tufted Executive Chair towering behind the North side of the desk!
            CreateDecoCube("ExecutiveChairBack", arenaRoot.transform, new Vector3(0f, 10f, 38f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(26f, 34f, 5.5f), leatherChairMat, false);
            CreateDecoCube("ExecutiveChairGoldTrim", arenaRoot.transform, new Vector3(0f, 26.8f, 35.5f), Quaternion.identity, new Vector3(24f, 1.4f, 4.5f), brassMat, false);

            // Giant War-Room DEFCON World Map Radar Screen hovering in the back!
            GameObject radarWall = CreateDecoCube("DefconRadarScreen", arenaRoot.transform, new Vector3(-36f, 14f, 44f), Quaternion.Euler(14f, 20f, 0f), new Vector3(30f, 16f, 1.8f), darkMetalMat, false);
            CreateDecoCube("RadarMapGlow", radarWall.transform, new Vector3(0f, 0f, -0.55f), Quaternion.identity, new Vector3(0.90f, 0.84f, 0.10f), bankerGreenMat, false);

            // 2. THE STAR OF THE SHOW: GIANT RED COLD-WAR HOTLINE PHONE + BIG RED NUKE BUTTON!
            GameObject phoneRoot = new GameObject("GiantRedNukePhone");
            phoneRoot.transform.SetParent(arenaRoot.transform, false);
            phoneRoot.transform.localPosition = NukeDeskArenaBehaviour.RedPhonePosition;

            // Glowing status ring cleanly staggered above desk surface (ZERO Z-fighting!)
            GameObject statusRing = CreateDecoCyl("PhoneStatusRing", phoneRoot.transform, new Vector3(0f, 0.12f, 0f), new Vector3(10.8f, 0.06f, 10.8f), readyGreenMat, false);
            CreateDecoCyl("PhonePedestal", phoneRoot.transform, new Vector3(0f, 0.30f, 0f), new Vector3(8.6f, 0.28f, 8.6f), darkMetalMat, false);

            // Sculpted Giant Red Retro Phone Body + Rotary Dial + Handset Cradle!
            GameObject phoneCore = CreateSolidBox("PhoneBaseBlock", phoneRoot.transform, new Vector3(-0.7f, 1.45f, 0f), new Vector3(4.6f, 1.9f, 4.4f), phoneRedMat);
            phoneCore.AddComponent<DerbyBumperBehaviour>().BounceForce = 11.5f;
            CreateDecoCube("PhoneSlantFace", phoneRoot.transform, new Vector3(-0.7f, 1.9f, -1.55f), Quaternion.Euler(32f, 0f, 0f), new Vector3(4.2f, 1.2f, 1.8f), phoneRedMat);
            CreateDecoCyl("RotaryDial", phoneRoot.transform, new Vector3(-0.7f, 2.25f, -1.95f), new Vector3(2.1f, 0.16f, 2.1f), darkMetalMat, false);
            CreateDecoCyl("RotaryCenter", phoneRoot.transform, new Vector3(-0.7f, 2.38f, -1.95f), new Vector3(0.95f, 0.16f, 0.95f), creamPaperMat, false);
            CreateDecoCube("CradleL", phoneRoot.transform, new Vector3(-2.1f, 2.65f, 0.45f), Quaternion.identity, new Vector3(0.65f, 0.85f, 1.1f), brassMat);
            CreateDecoCube("CradleR", phoneRoot.transform, new Vector3( 0.7f, 2.65f, 0.45f), Quaternion.identity, new Vector3(0.65f, 0.85f, 1.1f), brassMat);

            // Animated Giant Red Curved Handset (rattles & leaps when ringing!)
            GameObject handset = new GameObject("RedPhoneHandset");
            handset.transform.SetParent(phoneRoot.transform, false);
            Vector3 handsetRest = new Vector3(-0.7f, 3.25f, 0.45f);
            handset.transform.localPosition = handsetRest;
            CreateDecoCube("HandsetBridge", handset.transform, Vector3.zero, Quaternion.identity, new Vector3(5.6f, 0.82f, 1.05f), phoneRedMat);
            CreateDecoCyl("HandsetEarL", handset.transform, new Vector3(-2.85f, -0.35f, 0f), new Vector3(1.85f, 0.58f, 1.85f), phoneRedMat);
            CreateDecoCyl("HandsetEarR", handset.transform, new Vector3( 2.85f, -0.35f, 0f), new Vector3(1.85f, 0.58f, 1.85f), phoneRedMat);

            // BIG GLOWING RED LAUNCH BUTTON under a flip-open glass cover right beside the phone!
            CreateDecoCube("NukeButtonBox", phoneRoot.transform, new Vector3(3.15f, 0.95f, -0.2f), Quaternion.identity, new Vector3(2.4f, 1.1f, 2.4f), brassMat);
            CreateDecoCyl("BigRedButton", phoneRoot.transform, new Vector3(3.15f, 1.68f, -0.2f), new Vector3(1.85f, 0.42f, 1.85f), phoneGlowRedMat, false);
            CreateDecoCube("GlassFlipCover", phoneRoot.transform, new Vector3(3.15f, 2.45f, 0.95f), Quaternion.Euler(-55f, 0f, 0f), new Vector3(2.3f, 2.2f, 0.14f), glassDomeMat, false);

            // 3. Twin Rotating DEFCON Red Alert Siren Beacons on NW & NE desk corners!
            Transform[] sirens = new Transform[2];
            Vector3[] sirenSpots = { new Vector3(-29.5f, 0f, 19.5f), new Vector3(29.5f, 0f, 19.5f) };
            for (int s = 0; s < 2; s++)
            {
                GameObject sBase = new GameObject($"DefconSiren_{s}");
                sBase.transform.SetParent(arenaRoot.transform, false);
                sBase.transform.localPosition = sirenSpots[s];
                CreateDecoCyl("Base", sBase.transform, new Vector3(0f, 0.65f, 0f), new Vector3(3.4f, 0.65f, 3.4f), darkMetalMat, false);
                GameObject rotor = new GameObject("SirenRotor");
                rotor.transform.SetParent(sBase.transform, false);
                rotor.transform.localPosition = new Vector3(0f, 1.85f, 0f);
                CreateDecoSphere("RedDome", rotor.transform, Vector3.zero, new Vector3(2.4f, 2.4f, 2.4f), phoneGlowRedMat);
                CreateDecoCube("BeamA", rotor.transform, new Vector3(0f, 0f, 4.0f), Quaternion.identity, new Vector3(0.8f, 0.8f, 6.8f), reticleRedMat, false);
                CreateDecoCube("BeamB", rotor.transform, new Vector3(0f, 0f, -4.0f), Quaternion.identity, new Vector3(0.8f, 0.8f, 6.8f), reticleRedMat, false);
                sirens[s] = rotor.transform;
            }

            // 4. Giant Office Props on the Desk!
            // 4a. Spilling Giant Ceramic Coffee Mug + Slippery Coffee Puddle (West flank)
            GameObject coffeeRoot = new GameObject("GiantSpilledCoffee");
            coffeeRoot.transform.SetParent(arenaRoot.transform, false);
            coffeeRoot.transform.localPosition = NukeDeskArenaBehaviour.CoffeeSpillCenter;
            CreateDecoCyl("CoffeeSpillPuddle", coffeeRoot.transform, new Vector3(0f, 0.10f, 0f), new Vector3(12.2f, 0.05f, 10.6f), coffeePoolMat, false);
            GameObject mug = CreateSolidBox("CoffeeMugBody", coffeeRoot.transform, new Vector3(-2.6f, 1.85f, 1.8f), new Vector3(3.6f, 3.7f, 3.6f), ceramicMat);
            mug.AddComponent<DerbyBumperBehaviour>().BounceForce = 11.0f;
            CreateDecoCyl("CoffeeMugRim", coffeeRoot.transform, new Vector3(-2.6f, 3.72f, 1.8f), new Vector3(3.3f, 0.16f, 3.3f), coffeeMat, false);

            // 4b. Giant TOP SECRET Manila Dossier Folder (East flank, flat drivable!)
            GameObject dossier = new GameObject("TopSecretDossier");
            dossier.transform.SetParent(arenaRoot.transform, false);
            dossier.transform.localPosition = new Vector3(20.5f, 0.12f, 10.5f);
            dossier.transform.localRotation = Quaternion.Euler(0f, -14f, 0f);
            CreateDecoCube("FolderPage", dossier.transform, Vector3.zero, Quaternion.identity, new Vector3(9.8f, 0.14f, 12.6f), creamPaperMat, false);
            CreateDecoCube("RedStamp", dossier.transform, new Vector3(0f, 0.14f, 0.6f), Quaternion.Euler(0f, 18f, 0f), new Vector3(7.6f, 0.10f, 2.2f), phoneGlowRedMat, false);

            // 4c. Giant Brass Executive Nameplate (North center rim cover!)
            GameObject plate = CreateSolidBox("ExecutiveNameplate", arenaRoot.transform, new Vector3(0f, 1.15f, 22.0f), new Vector3(15.5f, 2.3f, 2.6f), brassMat);
            plate.AddComponent<DerbyBumperBehaviour>().BounceForce = 12.0f;

            // 4d. Giant Spinning World Globe (SW outer corner rim!) & Banker's Green Desk Lamp (NE rim!)
            GameObject globeStand = new GameObject("GiantWorldGlobe");
            globeStand.transform.SetParent(arenaRoot.transform, false);
            globeStand.transform.localPosition = new Vector3(-30.5f, 0f, -19.5f);
            CreateDecoCyl("GlobePedestal", globeStand.transform, new Vector3(0f, 1.1f, 0f), new Vector3(3.6f, 1.1f, 3.6f), brassMat, false);
            GameObject globeSpin = new GameObject("GlobeOrb");
            globeSpin.transform.SetParent(globeStand.transform, false);
            globeSpin.transform.localPosition = new Vector3(0f, 5.2f, 0f);
            CreateDecoSphere("Ocean", globeSpin.transform, Vector3.zero, Vector3.one * 6.4f, globeSeaMat);
            CreateDecoSphere("ContA", globeSpin.transform, new Vector3(1.4f, 0.8f, 1.8f), new Vector3(2.8f, 2.2f, 2.4f), globeLandMat);
            CreateDecoSphere("ContB", globeSpin.transform, new Vector3(-1.6f, -0.4f, -1.6f), new Vector3(2.6f, 2.4f, 2.6f), globeLandMat);

            GameObject lamp = new GameObject("BankersDeskLamp");
            lamp.transform.SetParent(arenaRoot.transform, false);
            lamp.transform.localPosition = new Vector3(30.5f, 0f, -19.5f);
            CreateDecoCyl("LampBase", lamp.transform, new Vector3(0f, 0.6f, 0f), new Vector3(4.2f, 0.6f, 4.2f), brassMat, false);
            CreateDecoCyl("LampNeck", lamp.transform, new Vector3(0f, 4.2f, 0f), new Vector3(0.65f, 4.2f, 0.65f), brassMat, false);
            CreateDecoCube("GreenShade", lamp.transform, new Vector3(-1.2f, 8.2f, 0f), Quaternion.Euler(0f, 0f, 20f), new Vector3(5.6f, 2.4f, 4.0f), bankerGreenMat, false);

            // 5. Radioactive Target Reticle, Giant Cartoon Nuclear Missile & 3D Mushroom Cloud!
            GameObject reticle = new GameObject("NukeTargetReticle");
            reticle.transform.SetParent(arenaRoot.transform, false);
            CreateDecoCyl("OuterRing", reticle.transform, new Vector3(0f, 0.04f, 0f), new Vector3(17.0f, 0.06f, 17.0f), reticleRedMat, false);
            CreateDecoCyl("InnerRing", reticle.transform, new Vector3(0f, 0.10f, 0f), new Vector3(9.5f, 0.06f, 9.5f), fireYellowMat, false);
            CreateDecoCube("CrossA", reticle.transform, new Vector3(0f, 0.16f, 0f), Quaternion.identity, new Vector3(18.5f, 0.06f, 1.1f), phoneGlowRedMat, false);
            CreateDecoCube("CrossB", reticle.transform, new Vector3(0f, 0.16f, 0f), Quaternion.identity, new Vector3(1.1f, 0.06f, 18.5f), phoneGlowRedMat, false);
            reticle.SetActive(false);

            GameObject missile = new GameObject("GiantNukeMissile");
            missile.transform.SetParent(arenaRoot.transform, false);
            CreateDecoCyl("Fuselage", missile.transform, new Vector3(0f, 6.0f, 0f), new Vector3(3.4f, 5.2f, 3.4f), missileBodyMat, false);
            CreateDecoSphere("NoseCone", missile.transform, new Vector3(0f, 0.8f, 0f), new Vector3(3.4f, 4.0f, 3.4f), phoneRedMat);
            CreateDecoCyl("RadBand", missile.transform, new Vector3(0f, 4.8f, 0f), new Vector3(3.55f, 1.1f, 3.55f), fireYellowMat, false);
            CreateDecoCube("FinX", missile.transform, new Vector3(0f, 10.2f, 0f), Quaternion.identity, new Vector3(7.4f, 3.4f, 0.55f), phoneRedMat, false);
            CreateDecoCube("FinZ", missile.transform, new Vector3(0f, 10.2f, 0f), Quaternion.identity, new Vector3(0.55f, 3.4f, 7.4f), phoneRedMat, false);
            CreateDecoSphere("ThrusterFlame", missile.transform, new Vector3(0f, 13.0f, 0f), new Vector3(2.8f, 4.8f, 2.8f), fireOrangeMat);
            missile.SetActive(false);

            GameObject cloud = new GameObject("NukeMushroomCloud");
            cloud.transform.SetParent(arenaRoot.transform, false);
            CreateDecoCyl("CloudStem", cloud.transform, new Vector3(0f, 6.8f, 0f), new Vector3(5.6f, 6.8f, 5.6f), fireOrangeMat, false);
            CreateDecoCyl("StemCollar", cloud.transform, new Vector3(0f, 6.5f, 0f), new Vector3(10.5f, 1.6f, 10.5f), cloudCreamMat, false);
            CreateDecoSphere("CapMain", cloud.transform, new Vector3(0f, 14.5f, 0f), new Vector3(19.5f, 9.5f, 19.5f), fireOrangeMat);
            CreateDecoSphere("CapTop", cloud.transform, new Vector3(0f, 18.0f, 0f), new Vector3(14.5f, 6.8f, 14.5f), fireYellowMat);
            CreateDecoSphere("CapGlow", cloud.transform, new Vector3(0f, 13.0f, 0f), new Vector3(21.0f, 5.2f, 21.0f), radGreenMat);
            GameObject shockRing = CreateDecoCyl("NukeShockwaveRing", cloud.transform, new Vector3(0f, 0.45f, 0f), new Vector3(14f, 0.45f, 14f), shockRingMat, false);
            cloud.SetActive(false);

            // Synthesized Klaxon + Nuclear Boom AudioClips (registered in ownedAssets -> 0 leaks!)
            AudioSource audioSrc = arenaRoot.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.loop = false;
            AudioManager.ConfigureExternalSfxSource(audioSrc, 0.25f);
            AudioClip klaxon = SynthesizeKlaxonClip();
            AudioClip boom = SynthesizeNukeBoomClip();
            ownedAssets.Add(klaxon);
            ownedAssets.Add(boom);

            var behav = arenaRoot.AddComponent<NukeDeskArenaBehaviour>();
            behav.PhoneHandsetTransform = handset.transform;
            behav.HandsetRestLocalPos = handsetRest;
            behav.PhoneStatusRingRenderer = statusRing.GetComponent<MeshRenderer>();
            behav.PhoneReadyMat = readyGreenMat;
            behav.PhoneAlertMat = phoneGlowRedMat;
            behav.PhoneCooldownMat = coolAmberMat;
            behav.SirenRotors = sirens;
            behav.TargetReticleRoot = reticle.transform;
            behav.MissileRoot = missile.transform;
            behav.MushroomCloudRoot = cloud.transform;
            behav.ShockwaveRingTransform = shockRing.transform;
            behav.GlobeSpinner = globeSpin.transform;
            behav.AlarmAudioSource = audioSrc;
            behav.KlaxonClip = klaxon;
            behav.NukeBoomClip = boom;
        }

        // =========================================================================
        // PROCEDURAL TEXTURES & SYNTHESIZED AUDIO CLIPS (ZERO LEAKS)
        // =========================================================================

        private static Texture2D BuildSoccerPitchTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "SoccerPitchTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color grassLight = new Color(0.18f, 0.68f, 0.24f, 1f);
            Color grassDark = new Color(0.12f, 0.56f, 0.19f, 1f);
            Color chalk = new Color(0.97f, 0.99f, 0.97f, 1f);

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    int stripe = (int)(u * 12f);
                    Color c = ((stripe & 1) == 0) ? grassLight : grassDark;

                    bool line = false;
                    // Outer touchlines & goal lines
                    if (u >= 0.03f && u <= 0.97f && v >= 0.04f && v <= 0.96f)
                    {
                        if (Mathf.Abs(u - 0.03f) < 0.006f || Mathf.Abs(u - 0.97f) < 0.006f
                            || Mathf.Abs(v - 0.04f) < 0.008f || Mathf.Abs(v - 0.96f) < 0.008f)
                            line = true;
                        // Halfway line
                        if (Mathf.Abs(u - 0.50f) < 0.0055f) line = true;
                        // Center circle & kickoff dot
                        float dx = (u - 0.50f) * 1.43f;
                        float dy = v - 0.50f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (Mathf.Abs(r - 0.19f) < 0.0065f || r < 0.016f) line = true;
                        // Left & right penalty boxes
                        bool inPenV = v >= 0.22f && v <= 0.78f;
                        if (inPenV && (Mathf.Abs(u - 0.18f) < 0.0055f || Mathf.Abs(u - 0.82f) < 0.0055f)) line = true;
                        if ((u <= 0.18f || u >= 0.82f) && (Mathf.Abs(v - 0.22f) < 0.007f || Mathf.Abs(v - 0.78f) < 0.007f)) line = true;
                        // 6-yard goal boxes
                        bool inSixV = v >= 0.34f && v <= 0.66f;
                        if (inSixV && (Mathf.Abs(u - 0.09f) < 0.005f || Mathf.Abs(u - 0.91f) < 0.005f)) line = true;
                        if ((u <= 0.09f || u >= 0.91f) && (Mathf.Abs(v - 0.34f) < 0.006f || Mathf.Abs(v - 0.66f) < 0.006f)) line = true;
                    }
                    px[y * size + x] = line ? chalk : c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildPresidentialDeskTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "PresidentialDeskTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color woodA = new Color(0.36f, 0.17f, 0.08f, 1f);
            Color woodB = new Color(0.45f, 0.22f, 0.10f, 1f);
            Color brass = new Color(0.92f, 0.74f, 0.22f, 1f);
            Color blotter = new Color(0.06f, 0.32f, 0.20f, 1f);
            Color blotterStitch = new Color(0.84f, 0.68f, 0.26f, 1f);

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float grain = Mathf.Sin(v * 58f + Mathf.Sin(u * 14f) * 2.5f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(woodA, woodB, grain * 0.55f);

                    // Outer brass desk trim border
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    if (edge >= 0.024f && edge <= 0.036f)
                        c = brass;

                    // Classic emerald leather executive blotter pad in center-south!
                    if (u >= 0.20f && u <= 0.80f && v >= 0.14f && v <= 0.68f)
                    {
                        c = blotter;
                        float bEdge = Mathf.Min(Mathf.Min(u - 0.20f, 0.80f - u), Mathf.Min(v - 0.14f, 0.68f - v));
                        if (bEdge >= 0.012f && bEdge <= 0.020f)
                            c = blotterStitch;
                    }
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static AudioClip SynthesizeKlaxonClip()
        {
            const int sr = 22050;
            const float dur = 1.45f;
            int count = Mathf.CeilToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                float cycle = (t % 0.45f) / 0.45f;
                float env = cycle < 0.78f ? Mathf.Sin((cycle / 0.78f) * Mathf.PI) : 0f;
                float freq = Mathf.Lerp(540f, 780f, cycle);
                float wave = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.25f;
                data[i] = wave * env * 0.45f;
            }
            AudioClip clip = AudioClip.Create("DefconKlaxonSfx", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeNukeBoomClip()
        {
            const int sr = 22050;
            const float dur = 1.35f;
            int count = Mathf.CeilToInt(sr * dur);
            float[] data = new float[count];
            var rng = new System.Random(20270101);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 3.0f);
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 34f, t / dur) * t) * 0.75f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.55f;
                data[i] = Mathf.Clamp((sub + noise) * env, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create("NukeBoomSfx", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static GameObject CreateSolidBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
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
            if (!castShadows)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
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
            if (!castShadows)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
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
