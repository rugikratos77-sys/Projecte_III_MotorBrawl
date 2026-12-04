using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Online
{
    public static class OnlineMultiplayerBootstrap
    {
        private static bool _registered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            if (_registered) return;
            _registered = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Online Multiplayer lives exclusively inside the Players Lobby (Current Building Scene), never on Main Menu
            if (scene.name.Contains("Building Scene"))
            {
                if (Object.FindObjectOfType<OnlineMenuUI>() == null)
                {
                    GameObject go = new GameObject("OnlineMenuUI");
                    go.AddComponent<OnlineMenuUI>();
                }
            }
            else if (scene.name.Contains("ProceduralMapScene"))
            {
                if (OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.IsOnlineSessionActive)
                {
                    if (Object.FindObjectOfType<OnlineMatchSync>() == null)
                    {
                        GameObject go = new GameObject("OnlineMatchSync");
                        go.AddComponent<OnlineMatchSync>();
                    }
                }
            }
        }
    }
}
