using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Visuals
{
    public static class VisualPolishBootstrap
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
            if (Object.FindObjectOfType<VisualPolishManager>() == null)
            {
                GameObject host = new GameObject("VisualPolishManager");
                host.AddComponent<VisualPolishManager>();
            }
        }
    }
}
