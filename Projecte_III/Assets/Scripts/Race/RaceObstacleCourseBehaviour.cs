using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Derby;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Race
{
    /// <summary>
    /// F-259: Live comedic obstacle-course hazard controller for chaotic Race Mode circuits
    /// (Desert Canyon, Alpine Snow Pass, Neon Speedway, Wipeout Carnival, Kitchen Chaos, Pinball Madness).
    /// NEVER attached to Coastal Circuit or Construction Yard so the first 2 circuits stay pure normal races!
    /// All physics impacts stay safely gated on RaceCircuitManager.HasRaceMatchStarted() so cars sit
    /// undisturbed on the 3-2-1 starting grid, and every synthesized AudioClip is registered in ownedAssets
    /// for guaranteed 0 leaked runtime assets.
    /// </summary>
    public sealed class RaceObstacleCourseBehaviour : MonoBehaviour
    {
        public static RaceObstacleCourseBehaviour ActiveInstance { get; private set; }

        private sealed class RollerHazard
        {
            public Transform Root;
            public Transform SpinMesh;
            public float Progress01;
            public float SpeedProgressPerSec; // negative = rolling against traffic!
            public float BaseLaneOffset;
            public float LaneSwayAmp;
            public float LaneSwayFreq;
            public float Phase;
            public float Radius;
            public float HeightOffset;
            public float Impulse;
            public float UpPop;
            public bool BounceHop;
            public Color SparkA;
            public Color SparkB;
            public readonly float[] CarCooldowns = new float[4];
        }

        private sealed class SweeperArmHazard
        {
            public Transform Pivot;
            public Vector3 WorldCenter;
            public float ArmHalfLength;
            public float AngularSpeedDeg;
            public float AngleDeg;
            public float Impulse;
            public float UpPop;
            public bool OscillateSweep;
            public float SweepBaseDeg;
            public float SweepAmpDeg;
            public float Phase;
            public Color SparkA;
            public Color SparkB;
            public readonly float[] CarCooldowns = new float[4];
        }

        private sealed class PunchWallHazard
        {
            public Transform GloveArm;
            public Transform WarningBeacon;
            public Vector3 AnchorPos;
            public Vector3 PunchDir;
            public float SideSign;
            public float CycleDuration;
            public float Phase;
            public float Reach;
            public float Impulse;
            public float UpPop;
            public bool WasExtended;
            public readonly float[] CarCooldowns = new float[4];
        }

        private sealed class PopUpLauncherHazard
        {
            public Transform PopMesh;
            public Transform GlowRing;
            public Vector3 WorldPos;
            public float Radius;
            public float BaseY;
            public float PeakY;
            public float CycleDuration;
            public float Phase;
            public float UpImpulse;
            public float OutwardImpulse;
            public bool FiredThisCycle;
            public Color SparkA;
            public Color SparkB;
            public bool UseToastAudio;
            public readonly float[] CarCooldowns = new float[4];
        }

        private sealed class BumperHazard
        {
            public Transform Root;
            public Vector3 WorldPos;
            public Vector3 BaseScale;
            public float Radius;
            public float Impulse;
            public float UpPop;
            public float PulseTimer;
            public bool BobVertically;
            public float Phase;
            public Color SparkA;
            public Color SparkB;
            public bool UsePinballBell;
            public readonly float[] CarCooldowns = new float[4];
        }

        private sealed class FlipperHazard
        {
            public Transform Pivot;
            public Vector3 AnchorPos;
            public Vector3 RestDir;
            public float Length;
            public float SideSign;
            public float CycleDuration;
            public float Phase;
            public float SnapTimer;
            public float RestYaw;
            public float SnapDeltaYaw;
            public float Impulse;
            public float UpPop;
            public readonly float[] CarCooldowns = new float[4];
        }

        private sealed class TntCrateHazard
        {
            public GameObject CrateObj;
            public Vector3 WorldPos;
            public float Radius;
            public float RespawnTimer;
            public float BaseScale;
        }

        private sealed class TrollTurboHazard
        {
            public Vector3 WorldPos;
            public Vector3 BoostDir;
            public float Radius;
            public float BoostSpeed;
            public readonly float[] CarCooldowns = new float[4];
        }

        private struct SlipZoneHazard
        {
            public Vector3 WorldPos;
            public float Radius;
            public float GripMultiplier;
        }

        private RaceMapType _mapType;
        private RaceTrackSample[] _samples;
        private PlayersManager _playersManager;
        private readonly PlayerVehicleScript[] _cachedVehicles = new PlayerVehicleScript[4];
        private readonly Rigidbody[] _cachedBodies = new Rigidbody[4];
        private AudioSource _sfxSource;
        private AudioClip _boingClip;
        private AudioClip _whackClip;
        private AudioClip _toastDingClip;
        private AudioClip _boomClip;

        private readonly List<RollerHazard> _rollers = new List<RollerHazard>();
        private readonly List<SweeperArmHazard> _sweepers = new List<SweeperArmHazard>();
        private readonly List<PunchWallHazard> _punchWalls = new List<PunchWallHazard>();
        private readonly List<PopUpLauncherHazard> _popUps = new List<PopUpLauncherHazard>();
        private readonly List<BumperHazard> _bumpers = new List<BumperHazard>();
        private readonly List<FlipperHazard> _flippers = new List<FlipperHazard>();
        private readonly List<TntCrateHazard> _tntCrates = new List<TntCrateHazard>();
        private readonly List<TrollTurboHazard> _trollTurbos = new List<TrollTurboHazard>();
        private readonly List<SlipZoneHazard> _slipZones = new List<SlipZoneHazard>();

        public int TotalHazardCount =>
            _rollers.Count + _sweepers.Count + _punchWalls.Count + _popUps.Count
            + _bumpers.Count + _flippers.Count + _tntCrates.Count + _trollTurbos.Count + _slipZones.Count;

        public void Initialize(RaceMapType mapType, RaceTrackSample[] samples, List<Object> ownedAssets)
        {
            _mapType = mapType;
            _samples = samples;
            ActiveInstance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 0.62f;

            _boingClip = BuildBoingClip();
            _whackClip = BuildWhackClip();
            _toastDingClip = BuildToastDingClip();
            _boomClip = BuildBoomClip();
            if (ownedAssets != null)
            {
                if (_boingClip != null) ownedAssets.Add(_boingClip);
                if (_whackClip != null) ownedAssets.Add(_whackClip);
                if (_toastDingClip != null) ownedAssets.Add(_toastDingClip);
                if (_boomClip != null) ownedAssets.Add(_boomClip);
            }
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this)
                ActiveInstance = null;
        }

        public static bool IsPointOnSlipperyHazard(Vector3 worldPos, out float gripMultiplier)
        {
            gripMultiplier = 1f;
            if (ActiveInstance == null || !RaceCircuitManager.IsRaceActive)
                return false;
            var zones = ActiveInstance._slipZones;
            for (int i = 0; i < zones.Count; i++)
            {
                float dx = worldPos.x - zones[i].WorldPos.x;
                float dz = worldPos.z - zones[i].WorldPos.z;
                float r = zones[i].Radius;
                if (dx * dx + dz * dz <= r * r)
                {
                    gripMultiplier = zones[i].GripMultiplier;
                    return true;
                }
            }
            return false;
        }

        // =========================================================================
        // REGISTRATION API FOR CIRCUIT BUILDERS
        // =========================================================================
        public void AddRoller(
            Transform root, Transform spinMesh, float startProgress01, float speedProgressPerSec,
            float baseLaneOffset, float laneSwayAmp, float laneSwayFreq, float phase,
            float radius, float heightOffset, float impulse, float upPop, bool bounceHop,
            Color sparkA, Color sparkB)
        {
            _rollers.Add(new RollerHazard
            {
                Root = root,
                SpinMesh = spinMesh,
                Progress01 = startProgress01,
                SpeedProgressPerSec = speedProgressPerSec,
                BaseLaneOffset = baseLaneOffset,
                LaneSwayAmp = laneSwayAmp,
                LaneSwayFreq = laneSwayFreq,
                Phase = phase,
                Radius = radius,
                HeightOffset = heightOffset,
                Impulse = impulse,
                UpPop = upPop,
                BounceHop = bounceHop,
                SparkA = sparkA,
                SparkB = sparkB
            });
        }

        public void AddSweeper(
            Transform pivot, Vector3 worldCenter, float armHalfLength, float angularSpeedDeg,
            float startAngleDeg, float impulse, float upPop, Color sparkA, Color sparkB,
            bool oscillateSweep = false, float sweepAmpDeg = 55f, float phase = 0f)
        {
            _sweepers.Add(new SweeperArmHazard
            {
                Pivot = pivot,
                WorldCenter = worldCenter,
                ArmHalfLength = armHalfLength,
                AngularSpeedDeg = angularSpeedDeg,
                AngleDeg = startAngleDeg,
                SweepBaseDeg = startAngleDeg,
                OscillateSweep = oscillateSweep,
                SweepAmpDeg = sweepAmpDeg,
                Phase = phase,
                Impulse = impulse,
                UpPop = upPop,
                SparkA = sparkA,
                SparkB = sparkB
            });
        }

        public void AddPunchWall(
            Transform gloveArm, Transform warningBeacon, Vector3 anchorPos, Vector3 punchDir,
            float sideSign, float cycleDuration, float phase, float reach, float impulse, float upPop)
        {
            _punchWalls.Add(new PunchWallHazard
            {
                GloveArm = gloveArm,
                WarningBeacon = warningBeacon,
                AnchorPos = anchorPos,
                PunchDir = punchDir.normalized,
                SideSign = sideSign,
                CycleDuration = Mathf.Max(2.2f, cycleDuration),
                Phase = phase,
                Reach = reach,
                Impulse = impulse,
                UpPop = upPop
            });
        }

        public void AddPopUpLauncher(
            Transform popMesh, Transform glowRing, Vector3 worldPos, float radius,
            float baseY, float peakY, float cycleDuration, float phase,
            float upImpulse, float outwardImpulse, Color sparkA, Color sparkB, bool useToastAudio = false)
        {
            _popUps.Add(new PopUpLauncherHazard
            {
                PopMesh = popMesh,
                GlowRing = glowRing,
                WorldPos = worldPos,
                Radius = radius,
                BaseY = baseY,
                PeakY = peakY,
                CycleDuration = Mathf.Max(2.5f, cycleDuration),
                Phase = phase,
                UpImpulse = upImpulse,
                OutwardImpulse = outwardImpulse,
                SparkA = sparkA,
                SparkB = sparkB,
                UseToastAudio = useToastAudio
            });
        }

        public void AddBumper(
            Transform root, Vector3 worldPos, float radius, float impulse, float upPop,
            Color sparkA, Color sparkB, bool bobVertically = false, float phase = 0f, bool usePinballBell = false)
        {
            _bumpers.Add(new BumperHazard
            {
                Root = root,
                WorldPos = worldPos,
                BaseScale = root != null ? root.localScale : Vector3.one,
                Radius = radius,
                Impulse = impulse,
                UpPop = upPop,
                BobVertically = bobVertically,
                Phase = phase,
                SparkA = sparkA,
                SparkB = sparkB,
                UsePinballBell = usePinballBell
            });
        }

        public void AddFlipper(
            Transform pivot, Vector3 anchorPos, Vector3 restDir, float length, float sideSign,
            float restYaw, float snapDeltaYaw, float cycleDuration, float phase, float impulse, float upPop)
        {
            _flippers.Add(new FlipperHazard
            {
                Pivot = pivot,
                AnchorPos = anchorPos,
                RestDir = restDir.normalized,
                Length = length,
                SideSign = sideSign,
                RestYaw = restYaw,
                SnapDeltaYaw = snapDeltaYaw,
                CycleDuration = Mathf.Max(1.8f, cycleDuration),
                Phase = phase,
                Impulse = impulse,
                UpPop = upPop
            });
        }

        public void AddTntCrate(GameObject crateObj, Vector3 worldPos, float radius = 2.6f)
        {
            _tntCrates.Add(new TntCrateHazard
            {
                CrateObj = crateObj,
                WorldPos = worldPos,
                Radius = radius,
                BaseScale = crateObj != null ? crateObj.transform.localScale.x : 1f
            });
        }

        public void AddTrollTurbo(Vector3 worldPos, Vector3 boostDir, float radius = 3.2f, float boostSpeed = 36f)
        {
            Vector3 d = new Vector3(boostDir.x, 0f, boostDir.z);
            if (d.sqrMagnitude < 0.001f) d = Vector3.forward;
            _trollTurbos.Add(new TrollTurboHazard
            {
                WorldPos = worldPos,
                BoostDir = d.normalized,
                Radius = radius,
                BoostSpeed = boostSpeed
            });
        }

        public void AddSlipZone(Vector3 worldPos, float radius, float gripMultiplier = 0.58f)
        {
            _slipZones.Add(new SlipZoneHazard
            {
                WorldPos = worldPos,
                Radius = radius,
                // F-271: Keep rally slides playful & super-controllable (and supercharging Drift Mini-Turbo!)
                GripMultiplier = Mathf.Clamp(gripMultiplier, 0.56f, 0.78f)
            });
        }

        // =========================================================================
        // RUNTIME SIMULATION
        // =========================================================================
        private void Update()
        {
            if (_samples == null || _samples.Length == 0) return;

            float dt = Time.deltaTime;
            float t = Time.time;
            bool raceLive = RaceCircuitManager.Instance != null && RaceCircuitManager.Instance.HasRaceMatchStarted();

            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsOnlineSessionActive
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;

            bool applyPhysics = raceLive && !isOnlineClient;
            if (applyPhysics) EnsurePlayersCached();

            UpdateRollers(dt, t, applyPhysics);
            UpdateSweepers(dt, t, applyPhysics);
            UpdatePunchWalls(dt, t, applyPhysics);
            UpdatePopUpLaunchers(dt, t, applyPhysics);
            UpdateBumpers(dt, t, applyPhysics);
            UpdateFlippers(dt, t, applyPhysics);
            UpdateTntCrates(dt, t, applyPhysics);
            UpdateTrollTurbos(dt, applyPhysics);
        }

        private void EnsurePlayersCached()
        {
            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            if (_playersManager == null || _playersManager.players == null) return;
            int n = Mathf.Min(4, _playersManager.players.Length);
            for (int i = 0; i < n; i++)
            {
                Transform tr = _playersManager.GetPlayer(i);
                if (tr == null) continue;
                if (_cachedVehicles[i] == null) _cachedVehicles[i] = tr.GetComponent<PlayerVehicleScript>();
                if (_cachedBodies[i] == null) _cachedBodies[i] = tr.GetComponent<Rigidbody>();
            }
        }

        private void UpdateRollers(float dt, float t, bool applyPhysics)
        {
            for (int i = 0; i < _rollers.Count; i++)
            {
                var r = _rollers[i];
                if (r.Root == null) continue;

                r.Progress01 = Mathf.Repeat(r.Progress01 + r.SpeedProgressPerSec * dt, 1f);
                // Keep rollers safely gliding smoothly past the Start/Finish grid if race hasn't started yet
                if (!applyPhysics && (r.Progress01 < 0.08f || r.Progress01 > 0.94f))
                    r.Progress01 = 0.50f;

                RaceTrackSample s = RaceCircuitEngine.SampleAtProgress(r.Progress01, _mapType);
                float maxLane = RaceCircuitEngine.GetTrackHalfWidth(_mapType) - 3.0f;
                float lane = r.BaseLaneOffset + Mathf.Sin(t * r.LaneSwayFreq + r.Phase) * r.LaneSwayAmp;
                lane = Mathf.Clamp(lane, -maxLane, maxLane);
                float hop = r.BounceHop ? Mathf.Abs(Mathf.Sin(t * 4.4f + r.Phase)) * 1.45f : 0f;
                Vector3 pos = s.Position + s.Right * lane + Vector3.up * (r.HeightOffset + hop);

                r.Root.position = pos;
                r.Root.rotation = Quaternion.LookRotation(s.Forward, Vector3.up);
                if (r.SpinMesh != null)
                {
                    float spinDir = r.SpeedProgressPerSec >= 0f ? 1f : -1f;
                    r.SpinMesh.Rotate(Vector3.right, spinDir * 240f * dt, Space.Self);
                }

                if (!applyPhysics) continue;
                TickCooldowns(r.CarCooldowns, dt);
                for (int p = 0; p < 4; p++)
                {
                    if (r.CarCooldowns[p] > 0f || !TryGetActiveCar(p, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb))
                        continue;
                    Vector3 delta = car.position - pos;
                    delta.y = 0f;
                    float hitDist = r.Radius + 1.15f;
                    if (delta.sqrMagnitude <= hitDist * hitDist && Mathf.Abs(car.position.y - pos.y) < 3.4f)
                    {
                        r.CarCooldowns[p] = 1.15f;
                        Vector3 push = delta.sqrMagnitude > 0.01f ? delta.normalized : (s.Right * (lane >= 0f ? -1f : 1f));
                        // F-271: Preserve forward racing flow & bias inward near edge (ZERO frustrating stun-lock!)
                        Vector3 horiz = ComputeSafeComedyVelocity(car.position, rb.velocity, push, lateralKick: 8.5f, forwardBonus: 2.0f);
                        ApplyComedyKnock(pv, rb, horiz, Mathf.Min(r.UpPop, 4.8f), 0f, 1.8f);
                        DerbyArenaManager.SpawnDerbySparkBurst(pos + Vector3.up * 1.0f, r.SparkA, r.SparkB, 20, 13f);
                        RaceCircuitManager.TriggerCameraShake(0.45f, 0.14f);
                        PlaySfx(_whackClip, 0.92f + (i % 3) * 0.09f);
                    }
                }
            }
        }

        private void UpdateSweepers(float dt, float t, bool applyPhysics)
        {
            for (int i = 0; i < _sweepers.Count; i++)
            {
                var sw = _sweepers[i];
                if (sw.Pivot == null) continue;

                if (sw.OscillateSweep)
                {
                    sw.AngleDeg = sw.SweepBaseDeg + Mathf.Sin(t * sw.AngularSpeedDeg * Mathf.Deg2Rad + sw.Phase) * sw.SweepAmpDeg;
                }
                else
                {
                    sw.AngleDeg = Mathf.Repeat(sw.AngleDeg + sw.AngularSpeedDeg * dt, 360f);
                }
                sw.Pivot.localRotation = Quaternion.Euler(0f, sw.AngleDeg, 0f);

                if (!applyPhysics) continue;
                TickCooldowns(sw.CarCooldowns, dt);

                Vector3 armDir = sw.Pivot.forward;
                armDir.y = 0f;
                if (armDir.sqrMagnitude < 0.001f) armDir = Vector3.forward;
                armDir.Normalize();
                Vector3 sweepNormal = Vector3.Cross(Vector3.up, armDir).normalized;
                if (sw.AngularSpeedDeg < 0f) sweepNormal = -sweepNormal;

                for (int p = 0; p < 4; p++)
                {
                    if (sw.CarCooldowns[p] > 0f || !TryGetActiveCar(p, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb))
                        continue;
                    if (car.position.y > 3.2f || car.position.y < -1.5f) continue; // Jumping over a sweeper works!!

                    Vector3 rel = car.position - sw.WorldCenter;
                    rel.y = 0f;
                    float along = Vector3.Dot(rel, armDir);
                    if (Mathf.Abs(along) > sw.ArmHalfLength + 0.9f) continue;
                    float perp = Mathf.Abs(Vector3.Dot(rel, sweepNormal));
                    if (perp <= 1.50f)
                    {
                        sw.CarCooldowns[p] = 1.05f;
                        float sign = along >= 0f ? 1f : -1f;
                        Vector3 kick = (sweepNormal * sign + rel.normalized * 0.35f).normalized;
                        // F-271: Keep forward racing flow & bias inward near edge (ZERO stun-lock!)
                        Vector3 horiz = ComputeSafeComedyVelocity(car.position, rb.velocity, kick, lateralKick: 9.0f, forwardBonus: 3.0f);
                        ApplyComedyKnock(pv, rb, horiz, Mathf.Min(sw.UpPop, 4.8f), 0f, 2.0f);
                        DerbyArenaManager.SpawnDerbySparkBurst(car.position + Vector3.up * 1.1f, sw.SparkA, sw.SparkB, 18, 13f);
                        RaceCircuitManager.TriggerCameraShake(0.45f, 0.14f);
                        PlaySfx(_whackClip, 1.05f);
                    }
                }
            }
        }

        private void UpdatePunchWalls(float dt, float t, bool applyPhysics)
        {
            for (int i = 0; i < _punchWalls.Count; i++)
            {
                var pw = _punchWalls[i];
                if (pw.GloveArm == null) continue;

                float cyc = Mathf.Repeat(t + pw.Phase, pw.CycleDuration) / pw.CycleDuration;
                float ext = 0f;
                bool warning = false;
                bool striking = false;

                if (cyc >= 0.48f && cyc < 0.72f)
                {
                    // Blinking yellow warning light + tense coil pullback!
                    warning = true;
                    ext = -0.35f * Mathf.Sin((cyc - 0.48f) / 0.24f * Mathf.PI);
                }
                else if (cyc >= 0.72f && cyc < 0.79f)
                {
                    // POW!! Explosive boxing glove punch straight across the road!
                    float u = (cyc - 0.72f) / 0.07f;
                    ext = Mathf.Lerp(0f, pw.Reach, u * u);
                    striking = true;
                }
                else if (cyc >= 0.79f && cyc < 0.89f)
                {
                    ext = pw.Reach;
                    striking = true;
                }
                else if (cyc >= 0.89f)
                {
                    float u = (cyc - 0.89f) / 0.11f;
                    ext = Mathf.Lerp(pw.Reach, 0f, u);
                }

                Vector3 gloveTip = pw.AnchorPos + pw.PunchDir * ext + Vector3.up * 1.45f;
                pw.GloveArm.position = gloveTip;

                if (pw.WarningBeacon != null)
                {
                    float pulse = warning ? (1.0f + 0.45f * Mathf.Abs(Mathf.Sin(t * 24f))) : (striking ? 1.5f : 0.72f);
                    pw.WarningBeacon.localScale = Vector3.one * pulse;
                }

                if (striking && !pw.WasExtended)
                {
                    pw.WasExtended = true;
                    if (applyPhysics) PlaySfx(_whackClip, 0.84f);
                }
                else if (!striking)
                {
                    pw.WasExtended = false;
                }

                if (!applyPhysics) continue;
                TickCooldowns(pw.CarCooldowns, dt);
                if (!striking) continue;

                for (int p = 0; p < 4; p++)
                {
                    if (pw.CarCooldowns[p] > 0f || !TryGetActiveCar(p, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb))
                        continue;
                    if (car.position.y > 4.2f || car.position.y < -1.5f) continue;

                    // Check distance to the punching glove shaft segment (anchor -> gloveTip)
                    Vector3 rel = car.position - pw.AnchorPos;
                    rel.y = 0f;
                    float along = Vector3.Dot(rel, pw.PunchDir);
                    if (along < -0.5f || along > ext + 2.2f) continue;
                    Vector3 closest = pw.AnchorPos + pw.PunchDir * Mathf.Clamp(along, 0f, ext + 1.2f);
                    float dx = car.position.x - closest.x;
                    float dz = car.position.z - closest.z;
                    if (dx * dx + dz * dz <= 2.10f * 2.10f)
                    {
                        pw.CarCooldowns[p] = 1.20f;
                        // F-271: Playful comedic jab across the road while preserving forward speed & zero stun-lock!
                        Vector3 horiz = ComputeSafeComedyVelocity(car.position, rb.velocity, pw.PunchDir, lateralKick: 10.0f, forwardBonus: 2.5f);
                        ApplyComedyKnock(pv, rb, horiz, Mathf.Min(pw.UpPop, 5.0f), 0f, 2.2f);
                        DerbyArenaManager.SpawnDerbySparkBurst(gloveTip, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, 22, 14f);
                        RaceCircuitManager.TriggerCameraShake(0.55f, 0.16f);
                        PlaySfx(_whackClip, 0.78f);
                    }
                }
            }
        }

        private void UpdatePopUpLaunchers(float dt, float t, bool applyPhysics)
        {
            for (int i = 0; i < _popUps.Count; i++)
            {
                var pu = _popUps[i];
                if (pu.PopMesh == null) continue;

                float cyc = Mathf.Repeat(t + pu.Phase, pu.CycleDuration) / pu.CycleDuration;
                bool warning = cyc >= 0.46f && cyc < 0.74f;
                bool erupting = cyc >= 0.74f && cyc < 0.89f;

                float y = pu.BaseY;
                if (warning)
                {
                    y = pu.BaseY + Mathf.Sin(t * 36f) * 0.14f;
                    pu.FiredThisCycle = false;
                }
                else if (erupting)
                {
                    float u = (cyc - 0.74f) / 0.15f;
                    y = Mathf.Lerp(pu.BaseY, pu.PeakY, Mathf.Sin(u * Mathf.PI));
                    if (!pu.FiredThisCycle)
                    {
                        pu.FiredThisCycle = true;
                        if (applyPhysics)
                        {
                            DerbyArenaManager.SpawnDerbySparkBurst(pu.WorldPos + Vector3.up * 0.9f, pu.SparkA, pu.SparkB, 22, 14f);
                            PlaySfx(pu.UseToastAudio ? _toastDingClip : _boomClip, 1.0f + (i % 3) * 0.08f);
                        }
                    }
                }
                else
                {
                    pu.FiredThisCycle = false;
                }

                Vector3 lp = pu.PopMesh.localPosition;
                pu.PopMesh.localPosition = new Vector3(lp.x, y, lp.z);

                if (pu.GlowRing != null)
                {
                    float s = warning ? (1.05f + 0.25f * Mathf.Abs(Mathf.Sin(t * 20f))) : (erupting ? 1.35f : 0.85f);
                    pu.GlowRing.localScale = new Vector3(s, 1f, s);
                }

                if (!applyPhysics) continue;
                TickCooldowns(pu.CarCooldowns, dt);
                if (!erupting) continue;

                for (int p = 0; p < 4; p++)
                {
                    if (pu.CarCooldowns[p] > 0f || !TryGetActiveCar(p, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb))
                        continue;
                    float dx = car.position.x - pu.WorldPos.x;
                    float dz = car.position.z - pu.WorldPos.z;
                    if (dx * dx + dz * dz <= (pu.Radius + 0.85f) * (pu.Radius + 0.85f) && car.position.y < 5.0f)
                    {
                        pu.CarCooldowns[p] = 1.25f;
                        // F-271: Turn Trampolines & Geysers into exhilarating FORWARD SUPER-JUMP LAUNCHES
                        // that soar down the track and trigger an automatic AIRTIME BOOST upon landing!
                        RaceTrackSample proj = RaceCircuitEngine.ProjectPosition(car.position, -1f, out _, _mapType);
                        Vector3 forwardLaunch = proj.Forward * Mathf.Max(rb.velocity.magnitude * 1.15f, 32f);
                        ApplyComedyKnock(pv, rb, forwardLaunch, Mathf.Max(pu.UpImpulse, 13.0f), 0f, 0f);
                        DerbyArenaManager.SpawnDerbySparkBurst(car.position + Vector3.up * 0.8f, pu.SparkA, pu.SparkB, 22, 14f);
                        RaceCircuitManager.TriggerCameraShake(0.50f, 0.16f);
                        PlaySfx(pu.UseToastAudio ? _toastDingClip : _boingClip, 1.12f);
                    }
                }
            }
        }

        private void UpdateBumpers(float dt, float t, bool applyPhysics)
        {
            for (int i = 0; i < _bumpers.Count; i++)
            {
                var b = _bumpers[i];
                if (b.Root == null) continue;

                if (b.PulseTimer > 0f)
                {
                    b.PulseTimer = Mathf.Max(0f, b.PulseTimer - dt);
                    float p01 = b.PulseTimer / 0.28f;
                    float squash = 1f + Mathf.Sin(p01 * Mathf.PI) * 0.38f;
                    b.Root.localScale = new Vector3(b.BaseScale.x * squash, b.BaseScale.y * (1f / Mathf.Sqrt(squash)), b.BaseScale.z * squash);
                }
                else
                {
                    b.Root.localScale = b.BaseScale;
                }

                if (b.BobVertically)
                {
                    Vector3 wp = b.WorldPos + Vector3.up * (Mathf.Sin(t * 3.8f + b.Phase) * 0.45f);
                    b.Root.position = wp;
                }

                if (!applyPhysics) continue;
                TickCooldowns(b.CarCooldowns, dt);

                for (int p = 0; p < 4; p++)
                {
                    if (b.CarCooldowns[p] > 0f || !TryGetActiveCar(p, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb))
                        continue;
                    Vector3 delta = car.position - b.WorldPos;
                    delta.y = 0f;
                    float hitR = b.Radius + 1.15f;
                    if (delta.sqrMagnitude <= hitR * hitR && Mathf.Abs(car.position.y - b.WorldPos.y) < 3.6f)
                    {
                        b.CarCooldowns[p] = 0.85f;
                        b.PulseTimer = 0.28f;
                        Vector3 pushDir = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.forward;
                        // F-271: Risk-reward PINBALL BOOST! Banking off Big Red Balls / Snowmen / Pop Bumpers
                        // ricochets you playfully FORWARD down the track with a crisp speed burst!
                        Vector3 horiz = ComputeSafeComedyVelocity(car.position, rb.velocity, pushDir, lateralKick: 8.0f, forwardBonus: 7.5f);
                        ApplyComedyKnock(pv, rb, horiz, Mathf.Min(b.UpPop, 4.5f), 0f, 1.2f);
                        pv.TriggerRaceArcadeBoost(1.22f, 0.85f, "race.callout.pinball_boost", "PINBALL BOOST!", b.SparkA, b.SparkB);
                        DerbyArenaManager.SpawnDerbySparkBurst(b.WorldPos + Vector3.up * 1.4f, b.SparkA, b.SparkB, 18, 13f);
                        RaceCircuitManager.TriggerCameraShake(0.42f, 0.14f);
                        PlaySfx(b.UsePinballBell ? _toastDingClip : _boingClip, 0.96f + (i % 4) * 0.09f);
                    }
                }
            }
        }

        private void UpdateFlippers(float dt, float t, bool applyPhysics)
        {
            for (int i = 0; i < _flippers.Count; i++)
            {
                var fl = _flippers[i];
                if (fl.Pivot == null) continue;

                float cyc = Mathf.Repeat(t + fl.Phase, fl.CycleDuration);
                bool autoSnap = cyc < 0.22f;

                if (applyPhysics)
                {
                    TickCooldowns(fl.CarCooldowns, dt);
                    // Trigger snappy pinball slap the instant any car drives into the flipper zone too!
                    for (int p = 0; p < 4; p++)
                    {
                        if (fl.CarCooldowns[p] > 0f || !TryGetActiveCar(p, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb))
                            continue;
                        Vector3 rel = car.position - fl.AnchorPos;
                        rel.y = 0f;
                        if (rel.sqrMagnitude <= (fl.Length + 1.6f) * (fl.Length + 1.6f) && car.position.y < 3.8f && car.position.y > -1.5f)
                        {
                            Vector3 fDir = fl.Pivot.forward;
                            fDir.y = 0f;
                            fDir.Normalize();
                            float along = Vector3.Dot(rel, fDir);
                            if (along >= 0.4f && along <= fl.Length + 1.2f)
                            {
                                Vector3 perpVec = Vector3.Cross(Vector3.up, fDir).normalized;
                                if (Mathf.Abs(Vector3.Dot(rel, perpVec)) <= 2.00f)
                                {
                                    fl.CarCooldowns[p] = 1.10f;
                                    fl.SnapTimer = 0.26f;
                                    // F-271: Pinball Flipper SLINGSHOTS cars thrillingly FORWARD down the track!
                                    Vector3 crossDir = perpVec * (fl.SnapDeltaYaw >= 0f ? 1f : -1f);
                                    Vector3 horiz = ComputeSafeComedyVelocity(car.position, rb.velocity, crossDir, lateralKick: 8.5f, forwardBonus: 11.0f);
                                    ApplyComedyKnock(pv, rb, horiz, Mathf.Min(fl.UpPop, 5.2f), 0f, 1.5f);
                                    pv.TriggerRaceArcadeBoost(1.28f, 0.95f, "race.callout.flipper_shot", "FLIPPER SHOT!", CartoonUITheme.SunGold, new Color(0.14f, 0.96f, 1.0f, 1f));
                                    DerbyArenaManager.SpawnDerbySparkBurst(car.position + Vector3.up * 1.0f, CartoonUITheme.SunGold, new Color(0.14f, 0.96f, 1.0f, 1f), 20, 14f);
                                    RaceCircuitManager.TriggerCameraShake(0.50f, 0.15f);
                                    PlaySfx(_toastDingClip, 1.22f);
                                }
                            }
                        }
                    }
                }

                if (fl.SnapTimer > 0f)
                    fl.SnapTimer = Mathf.Max(0f, fl.SnapTimer - dt);

                float snap01 = fl.SnapTimer > 0f
                    ? Mathf.Sin((fl.SnapTimer / 0.26f) * Mathf.PI)
                    : (autoSnap ? Mathf.Sin((cyc / 0.22f) * Mathf.PI) : 0f);
                fl.Pivot.localRotation = Quaternion.Euler(0f, fl.RestYaw + fl.SnapDeltaYaw * snap01, 0f);
            }
        }

        private void UpdateTntCrates(float dt, float t, bool applyPhysics)
        {
            for (int i = 0; i < _tntCrates.Count; i++)
            {
                var c = _tntCrates[i];
                if (c.CrateObj == null) continue;

                if (c.RespawnTimer > 0f)
                {
                    c.RespawnTimer -= dt;
                    if (c.RespawnTimer <= 0f)
                        c.CrateObj.SetActive(true);
                    continue;
                }

                float pulse = 1f + 0.08f * Mathf.Sin(t * 7.5f + i);
                c.CrateObj.transform.localScale = Vector3.one * (c.BaseScale * pulse);

                if (!applyPhysics) continue;
                for (int p = 0; p < 4; p++)
                {
                    if (!TryGetActiveCar(p, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb))
                        continue;
                    float dx = car.position.x - c.WorldPos.x;
                    float dz = car.position.z - c.WorldPos.z;
                    if (dx * dx + dz * dz <= c.Radius * c.Radius && Mathf.Abs(car.position.y - c.WorldPos.y) < 3.2f)
                    {
                        c.CrateObj.SetActive(false);
                        c.RespawnTimer = 4.2f;
                        // F-271: Risk-reward TNT! Smashing an ACME TNT crate gives YOU a thrilling BOOM BOOST
                        // while blasting nearby RIVALS within 13m sky-high with Derby comedy!
                        pv.TriggerRaceArcadeBoost(1.26f, 1.00f, "race.callout.boom_boost", "BOOM BOOST!", CartoonUITheme.HotOrange, CartoonUITheme.SunGold);
                        for (int rival = 0; rival < 4; rival++)
                        {
                            if (rival == p || !TryGetActiveCar(rival, out Transform rCar, out PlayerVehicleScript rPv, out Rigidbody rRb))
                                continue;
                            Vector3 rDelta = rCar.position - c.WorldPos;
                            rDelta.y = 0f;
                            if (rDelta.sqrMagnitude <= 13f * 13f)
                            {
                                Vector3 rPush = rDelta.sqrMagnitude > 0.01f ? rDelta.normalized : Vector3.right;
                                Vector3 rHoriz = ComputeSafeComedyVelocity(rCar.position, rRb.velocity, rPush, lateralKick: 10.5f, forwardBonus: 0f);
                                ApplyComedyKnock(rPv, rRb, rHoriz, 9.5f, 0f, 4.5f);
                            }
                        }
                        DerbyArenaManager.SpawnDerbySparkBurst(c.WorldPos + Vector3.up * 1.2f, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, 28, 15f);
                        RaceCircuitManager.TriggerCameraShake(0.75f, 0.20f);
                        PlaySfx(_boomClip, 0.95f + (i % 3) * 0.08f);
                        break;
                    }
                }
            }
        }

        private void UpdateTrollTurbos(float dt, bool applyPhysics)
        {
            if (!applyPhysics) return;
            for (int i = 0; i < _trollTurbos.Count; i++)
            {
                var tb = _trollTurbos[i];
                TickCooldowns(tb.CarCooldowns, dt);
                for (int p = 0; p < 4; p++)
                {
                    if (tb.CarCooldowns[p] > 0f || !TryGetActiveCar(p, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb))
                        continue;
                    float dx = car.position.x - tb.WorldPos.x;
                    float dz = car.position.z - tb.WorldPos.z;
                    if (dx * dx + dz * dz <= tb.Radius * tb.Radius && car.position.y < 2.8f && car.position.y > -1.0f)
                    {
                        tb.CarCooldowns[p] = 0.85f;
                        rb.WakeUp();
                        float launchSpd = Mathf.Max(tb.BoostSpeed, 37.5f);
                        rb.velocity = new Vector3(tb.BoostDir.x * launchSpd, Mathf.Max(rb.velocity.y, 1.2f), tb.BoostDir.z * launchSpd);
                        pv.TriggerRaceArcadeBoost(1.32f, 1.05f, "race.callout.turbo_pad", "TURBO PAD!", new Color(0.14f, 0.96f, 1.0f, 1f), CartoonUITheme.SunGold);
                        DerbyArenaManager.SpawnDerbySparkBurst(car.position + Vector3.up * 0.6f, new Color(0.14f, 0.96f, 1.0f, 1f), CartoonUITheme.SunGold, 18, 12f);
                        PlaySfx(_boingClip, 1.38f);
                    }
                }
            }
        }

        private bool TryGetActiveCar(int slot, out Transform car, out PlayerVehicleScript pv, out Rigidbody rb)
        {
            car = null;
            pv = null;
            rb = null;
            if (_playersManager == null || _playersManager.players == null || slot >= _playersManager.players.Length)
                return false;
            car = _playersManager.GetPlayer(slot);
            if (car == null || !car.gameObject.activeInHierarchy) return false;
            pv = _cachedVehicles[slot];
            rb = _cachedBodies[slot];
            if (pv == null || rb == null || rb.isKinematic || !pv.raceStarted) return false;
            return true;
        }

        private Vector3 ComputeSafeComedyVelocity(Vector3 carPos, Vector3 curVel, Vector3 rawPushDir, float lateralKick, float forwardBonus)
        {
            RaceTrackSample proj = RaceCircuitEngine.ProjectPosition(carPos, -1f, out _, _mapType);
            float signedLat = Vector3.Dot(carPos - proj.Position, proj.Right);
            float halfW = RaceCircuitEngine.GetTrackHalfWidth(_mapType);
            return RaceCircuitEngine.ComputeRiskRewardObstacleVelocity(
                curVel, proj.Forward, proj.Right, signedLat, halfW, rawPushDir, lateralKick, forwardBonus);
        }

        private static void ApplyComedyKnock(PlayerVehicleScript pv, Rigidbody rb, Vector3 horizVel, float upVel, float stunSec, float spinYaw)
        {
            rb.WakeUp();
            rb.velocity = new Vector3(horizVel.x, Mathf.Max(rb.velocity.y, upVel), horizVel.z);
            rb.angularVelocity = new Vector3(rb.angularVelocity.x, spinYaw, rb.angularVelocity.z);
            if (stunSec > 0.001f)
                pv.ApplyDerbyKnockbackStun(stunSec);
        }

        private static void TickCooldowns(float[] cds, float dt)
        {
            for (int i = 0; i < cds.Length; i++)
                if (cds[i] > 0f) cds[i] = Mathf.Max(0f, cds[i] - dt);
        }

        private void PlaySfx(AudioClip clip, float pitch = 1f)
        {
            if (_sfxSource == null || clip == null) return;
            _sfxSource.pitch = Mathf.Clamp(pitch, 0.6f, 1.6f);
            _sfxSource.PlayOneShot(clip, 0.72f);
        }

        // =========================================================================
        // ZERO-LEAK PROCEDURAL COMEDY AUDIO CLIPS
        // =========================================================================
        private static AudioClip BuildBoingClip()
        {
            const int sr = 22050;
            int len = sr / 3;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float freq = 180f + 420f * Mathf.Sin(u * Mathf.PI * 1.4f) + 95f * Mathf.Sin(u * 42f);
                float env = (1f - u) * Mathf.Min(1f, u * 18f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * ((float)i / sr)) * env * 0.65f;
            }
            AudioClip c = AudioClip.Create("MB_RaceComedyBoing", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildWhackClip()
        {
            const int sr = 22050;
            int len = sr / 4;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 68f, u) * ((float)i / sr));
                float noise = Mathf.Sin(i * 19.37f) * Mathf.Cos(i * 7.13f);
                float env = Mathf.Exp(-u * 10f);
                data[i] = (tone * 0.72f + noise * 0.28f) * env * 0.78f;
            }
            AudioClip c = AudioClip.Create("MB_RaceComedyWhack", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildToastDingClip()
        {
            const int sr = 22050;
            int len = sr / 3;
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float sec = (float)i / sr;
                float bell = Mathf.Sin(2f * Mathf.PI * 1320f * sec) * 0.55f + Mathf.Sin(2f * Mathf.PI * 2640f * sec) * 0.30f;
                float env = Mathf.Exp(-u * 6.5f);
                data[i] = bell * env * 0.68f;
            }
            AudioClip c = AudioClip.Create("MB_RaceComedyDing", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        private static AudioClip BuildBoomClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.38f);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float u = (float)i / len;
                float sec = (float)i / sr;
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(135f, 34f, u) * sec);
                float grit = Mathf.Sin(i * 31.7f) * Mathf.Cos(i * 13.1f);
                float env = Mathf.Exp(-u * 5.8f);
                data[i] = (sub * 0.65f + grit * 0.35f) * env * 0.80f;
            }
            AudioClip c = AudioClip.Create("MB_RaceComedyBoom", len, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
