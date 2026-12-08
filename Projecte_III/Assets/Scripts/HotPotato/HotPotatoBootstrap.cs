using MotorBrawl.Core;
using MotorBrawl.CrownRush;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.HotPotato
{
    /// <summary>
    /// Automatically attaches the Menu/Lobby Game Mode Selector UI and the in-arena HotPotatoManager
    /// when relevant scenes load, keeping scene YAML untouched and resilient.
    /// </summary>
    public static class HotPotatoBootstrap
    {
        private static bool _registered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (_registered) return;
            _registered = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Menu" || scene.name.Contains("Building Scene"))
            {
                if (Object.FindObjectOfType<MainMenuModeSelectorUI>() == null)
                {
                    GameObject uiHost = new GameObject("MainMenuModeSelectorUI");
                    uiHost.AddComponent<MainMenuModeSelectorUI>();
                }
            }
            else if (scene.name.Contains("ProceduralMapScene"))
            {
                if (GameModeConfig.IsRaceMode && Object.FindObjectOfType<MotorBrawl.Race.RaceCircuitManager>() == null)
                {
                    GameObject raceObj = new GameObject("RaceCircuitManager");
                    raceObj.AddComponent<MotorBrawl.Race.RaceCircuitManager>();
                }
                else if (GameModeConfig.IsDerbyArenaMapOnly && Object.FindObjectOfType<MotorBrawl.Derby.DerbyArenaManager>() == null)
                {
                    GameObject derbyObj = new GameObject("DerbyArenaManager");
                    derbyObj.AddComponent<MotorBrawl.Derby.DerbyArenaManager>();
                }

                if (GameModeConfig.IsHotPotato && Object.FindObjectOfType<HotPotatoManager>() == null)
                {
                    GameObject mgrObj = new GameObject("HotPotatoManager");
                    mgrObj.AddComponent<HotPotatoManager>();
                }
                else if (GameModeConfig.IsCrownRush && Object.FindObjectOfType<CrownRushManager>() == null)
                {
                    GameObject mgrObj = new GameObject("CrownRushManager");
                    mgrObj.AddComponent<CrownRushManager>();
                }
            }
        }
    }
}
