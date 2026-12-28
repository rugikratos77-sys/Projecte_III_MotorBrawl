using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    /// <summary>
    /// F-187 (M2): Shared team Rage meter (0..100) that automatically activates a 12-second FRENZY / FRENESÍ
    /// overdrive (permanent turbo, 2x impact force, zero knockback taken, 1.5x scrap; Rage never fills during Frenzy).
    /// </summary>
    public sealed class ScrapRageMeter
    {
        public const float MaxRage = 100f;
        public const float FrenzyDurationSec = 12.0f;
        public const float RagePerKill = 1.0f;
        public const float RagePerRevive = 12.0f;
        public const float FrenzyImpactForceMult = 2.0f;
        public const float FrenzyScrapMult = 1.5f;

        public float Rage { get; private set; }
        public bool IsFrenzyActive { get; private set; }
        public float FrenzyRemainingSec { get; private set; }
        public int FrenzyActivationsCount { get; private set; }

        public event Action OnFrenzyStarted;
        public event Action OnFrenzyEnded;

        public void Reset()
        {
            Rage = 0f;
            IsFrenzyActive = false;
            FrenzyRemainingSec = 0f;
            FrenzyActivationsCount = 0;
        }

        public void OnWaveRetry()
        {
            if (IsFrenzyActive)
            {
                IsFrenzyActive = false;
                FrenzyRemainingSec = 0f;
                OnFrenzyEnded?.Invoke();
            }
            Rage *= 0.5f;
        }

        public bool AddRage(float amount)
        {
            if (IsFrenzyActive || amount <= 0f) return false;
            Rage = Mathf.Min(MaxRage, Rage + amount);
            if (Rage >= MaxRage)
            {
                Rage = 0f;
                IsFrenzyActive = true;
                FrenzyRemainingSec = FrenzyDurationSec;
                FrenzyActivationsCount++;
                OnFrenzyStarted?.Invoke();
                return true;
            }
            return false;
        }

        public void Tick(float dt)
        {
            if (!IsFrenzyActive || dt <= 0f) return;
            FrenzyRemainingSec = Mathf.Max(0f, FrenzyRemainingSec - dt);
            if (FrenzyRemainingSec <= 0f)
            {
                IsFrenzyActive = false;
                OnFrenzyEnded?.Invoke();
            }
        }

        public void ApplyNetworkState(float rage, float frenzyRemaining)
        {
            Rage = Mathf.Clamp(rage, 0f, MaxRage);
            bool nextActive = frenzyRemaining > 0.05f;
            FrenzyRemainingSec = Mathf.Max(0f, frenzyRemaining);
            if (nextActive != IsFrenzyActive)
            {
                IsFrenzyActive = nextActive;
                if (IsFrenzyActive) OnFrenzyStarted?.Invoke();
                else OnFrenzyEnded?.Invoke();
            }
        }
    }
}
