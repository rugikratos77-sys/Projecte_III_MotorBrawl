using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Cosmetics
{
    public static class CosmeticsBootstrap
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
            if (scene.name.Contains("Building Scene"))
            {
                if (Object.FindObjectOfType<HatPickerLobbyUI>() == null)
                {
                    GameObject go = new GameObject("HatPickerLobbyUI");
                    go.AddComponent<HatPickerLobbyUI>();
                }
            }
            else if (scene.name.Contains("ProceduralMapScene"))
            {
                if (Object.FindObjectOfType<CosmeticProgressionTracker>() == null)
                {
                    GameObject go = new GameObject("CosmeticProgressionTracker");
                    go.AddComponent<CosmeticProgressionTracker>();
                }
            }
        }
    }
}
