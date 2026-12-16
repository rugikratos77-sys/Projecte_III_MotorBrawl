using UnityEngine;

namespace MotorBrawl.Core
{
    public enum StartBoostZone
    {
        Cold = 0,
        Warm = 1,
        SweetSpot = 2,
        Overheat = 3
    }

    public enum StartBoostResult
    {
        None = 0,
        SmallTurbo = 1,
        BigTurbo = 2,
        OverheatStall = 3
    }

    /// <summary>
    /// F-032: Pure deterministic Mario-Kart-style 3-2-1 countdown engine-heat start turbo state machine
    /// for Road Mode. Holding Accelerate heats the engine up; releasing cools it down so players can
    /// feather the throttle to hit the golden Sweet Spot right as GO triggers without overheating!
    /// </summary>
    public class StartBoostEngine
    {
        public const float WarmThreshold = 0.34f;
        public const float SweetSpotMin = 0.65f;
        public const float OverheatThreshold = 0.90f;

        public const float HeatRisePerSecond = 0.46f;
        public const float HeatCoolPerSecond = 0.34f;

        public float Heat { get; private set; }
        public bool IsRevving { get; private set; }
        public bool Launched { get; private set; }
        public StartBoostResult LastResult { get; private set; } = StartBoostResult.None;

        public StartBoostZone CurrentZone => ClassifyZone(Heat);

        public void Reset()
        {
            Heat = 0f;
            IsRevving = false;
            Launched = false;
            LastResult = StartBoostResult.None;
        }

        public void Step(bool holdingGas, float dt)
        {
            if (Launched || float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;

            IsRevving = holdingGas;
            if (holdingGas)
                Heat = Mathf.Clamp01(Heat + HeatRisePerSecond * dt);
            else
                Heat = Mathf.Clamp01(Heat - HeatCoolPerSecond * dt);
        }

        public StartBoostResult EvaluateLaunch()
        {
            if (Launched) return LastResult;
            Launched = true;
            IsRevving = false;

            StartBoostZone zone = ClassifyZone(Heat);
            switch (zone)
            {
                case StartBoostZone.Overheat:
                    LastResult = StartBoostResult.OverheatStall;
                    break;
                case StartBoostZone.SweetSpot:
                    LastResult = StartBoostResult.BigTurbo;
                    break;
                case StartBoostZone.Warm:
                    LastResult = StartBoostResult.SmallTurbo;
                    break;
                default:
                    LastResult = StartBoostResult.None;
                    break;
            }
            return LastResult;
        }

        public static StartBoostZone ClassifyZone(float heat)
        {
            if (heat >= OverheatThreshold) return StartBoostZone.Overheat;
            if (heat >= SweetSpotMin) return StartBoostZone.SweetSpot;
            if (heat >= WarmThreshold) return StartBoostZone.Warm;
            return StartBoostZone.Cold;
        }
    }
}
