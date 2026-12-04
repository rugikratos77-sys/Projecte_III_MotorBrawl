using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum MatchMode
    {
        Deathmatch = 0,
        HotPotato = 1
    }

    public enum HotPotatoExplosionRule
    {
        EliminateHolder = 0,
        LoseLife = 1
    }

    /// <summary>
    /// Persistent match configuration shared between Menu, Lobby, Arena, and Tests.
    /// </summary>
    public static class GameModeConfig
    {
        private const string PrefMatchMode = "MotorBrawl_MatchMode";
        private const string PrefHotPotatoRule = "MotorBrawl_HotPotatoRule";
        private const string PrefHotPotatoDuration = "MotorBrawl_HotPotatoDuration";

        public const float DefaultBombDuration = 15f;
        public const float DefaultPassCooldown = 0.75f;

        private static bool _loaded;
        private static MatchMode _currentMode = MatchMode.Deathmatch;
        private static HotPotatoExplosionRule _hotPotatoRule = HotPotatoExplosionRule.EliminateHolder;
        private static float _bombDuration = DefaultBombDuration;
        private static float _passCooldown = DefaultPassCooldown;

        public static event Action OnConfigChanged;

        public static MatchMode CurrentMode
        {
            get
            {
                EnsureLoaded();
                return _currentMode;
            }
            set
            {
                EnsureLoaded();
                if (_currentMode == value) return;
                _currentMode = value;
                PlayerPrefs.SetInt(PrefMatchMode, (int)_currentMode);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static HotPotatoExplosionRule HotPotatoRule
        {
            get
            {
                EnsureLoaded();
                return _hotPotatoRule;
            }
            set
            {
                EnsureLoaded();
                if (_hotPotatoRule == value) return;
                _hotPotatoRule = value;
                PlayerPrefs.SetInt(PrefHotPotatoRule, (int)_hotPotatoRule);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static float HotPotatoBombDuration
        {
            get
            {
                EnsureLoaded();
                return _bombDuration;
            }
            set
            {
                EnsureLoaded();
                float clamped = Mathf.Clamp(value, 5f, 45f);
                if (Mathf.Approximately(_bombDuration, clamped)) return;
                _bombDuration = clamped;
                PlayerPrefs.SetFloat(PrefHotPotatoDuration, _bombDuration);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static float HotPotatoPassCooldown
        {
            get => _passCooldown;
            set => _passCooldown = Mathf.Clamp(value, 0.1f, 5f);
        }

        public static bool IsHotPotato => CurrentMode == MatchMode.HotPotato;

        public static void ToggleMatchMode()
        {
            CurrentMode = CurrentMode == MatchMode.Deathmatch ? MatchMode.HotPotato : MatchMode.Deathmatch;
        }

        public static void ToggleHotPotatoRule()
        {
            HotPotatoRule = HotPotatoRule == HotPotatoExplosionRule.EliminateHolder
                ? HotPotatoExplosionRule.LoseLife
                : HotPotatoExplosionRule.EliminateHolder;
        }

        public static void CycleBombDuration()
        {
            if (HotPotatoBombDuration < 12f) HotPotatoBombDuration = 15f;
            else if (HotPotatoBombDuration < 18f) HotPotatoBombDuration = 20f;
            else HotPotatoBombDuration = 10f;
        }

        public static void ResetToDefaults()
        {
            _loaded = true;
            _currentMode = MatchMode.Deathmatch;
            _hotPotatoRule = HotPotatoExplosionRule.EliminateHolder;
            _bombDuration = DefaultBombDuration;
            _passCooldown = DefaultPassCooldown;
            PlayerPrefs.SetInt(PrefMatchMode, (int)_currentMode);
            PlayerPrefs.SetInt(PrefHotPotatoRule, (int)_hotPotatoRule);
            PlayerPrefs.SetFloat(PrefHotPotatoDuration, _bombDuration);
            PlayerPrefs.Save();
            OnConfigChanged?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _currentMode = (MatchMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefMatchMode, (int)MatchMode.Deathmatch), 0, 1);
            _hotPotatoRule = (HotPotatoExplosionRule)Mathf.Clamp(
                PlayerPrefs.GetInt(PrefHotPotatoRule, (int)HotPotatoExplosionRule.EliminateHolder), 0, 1);
            _bombDuration = Mathf.Clamp(PlayerPrefs.GetFloat(PrefHotPotatoDuration, DefaultBombDuration), 5f, 45f);
        }
    }
}
