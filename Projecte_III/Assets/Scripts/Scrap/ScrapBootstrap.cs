using MotorBrawl.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187: Auto-attaches ScrapGameManager when entering ProceduralMapSceneTest in FERRALLA / SCRAP mode.
    /// Does nothing during Campaign, Tournament, or any non-Scrap mode.
    /// </summary>
    public static class ScrapBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == null || !scene.name.Contains("ProceduralMapScene")) return;
            if (!GameModeConfig.IsScrapMode) return;
            if (TournamentSession.IsActive) return;
            if (CampaignSession.IsActive && (CampaignSession.CurrentLevel == null || CampaignSession.CurrentLevel.Mode != MatchMode.Scrap))
                return;

            if (Object.FindObjectOfType<ScrapGameManager>() == null)
            {
                GameObject host = new GameObject("ScrapGameManager");
                host.AddComponent<ScrapGameManager>();
            }
        }
    }
}
