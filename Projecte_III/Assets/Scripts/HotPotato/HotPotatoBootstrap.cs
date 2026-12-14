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
            if (scene.name == "Menu")
            {
                if (Object.FindObjectOfType<MainMenuModeSelectorUI>() == null)
                {
                    GameObject uiHost = new GameObject("MainMenuModeSelectorUI");
                    uiHost.AddComponent<MainMenuModeSelectorUI>();
                }
                if (Object.FindObjectOfType<MotorBrawl.Campaign.CampaignMenuUI>() == null)
                {
                    GameObject campUi = new GameObject("CampaignMenuUI");
                    campUi.AddComponent<MotorBrawl.Campaign.CampaignMenuUI>();
                }
            }
            else if (scene.name.Contains("Building Scene"))
            {
                if (Object.FindObjectOfType<MainMenuModeSelectorUI>() == null)
                {
                    GameObject uiHost = new GameObject("MainMenuModeSelectorUI");
                    uiHost.AddComponent<MainMenuModeSelectorUI>();
                }
                bool isOnlineActive = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                    && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsOnlineSessionActive;
                if (!isOnlineActive && CampaignSession.IsActive && CampaignSession.PendingAutoLaunch
                    && Object.FindObjectOfType<MotorBrawl.Campaign.CampaignRuntimeManager>() == null)
                {
                    GameObject campHost = new GameObject("CampaignRuntimeManager");
                    campHost.AddComponent<MotorBrawl.Campaign.CampaignRuntimeManager>();
                }
            }
            else if (scene.name.Contains("ProceduralMapScene"))
            {
                bool isOnlineActive = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                    && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsOnlineSessionActive;
                if (!isOnlineActive && CampaignSession.IsActive && Object.FindObjectOfType<MotorBrawl.Campaign.CampaignRuntimeManager>() == null)
                {
                    GameObject campHost = new GameObject("CampaignRuntimeManager");
                    campHost.AddComponent<MotorBrawl.Campaign.CampaignRuntimeManager>();
                }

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

                // F-084: When playing Multiplayer Random mode, show a brief bottom-center surprise roll banner!
                if (!CampaignSession.IsActive && GameModeConfig.IsRandomMatchEnabled
                    && Object.FindObjectOfType<RandomMatchToastUI>() == null)
                {
                    GameObject toastObj = new GameObject("RandomMatchToast");
                    toastObj.AddComponent<RandomMatchToastUI>();
                }
            }
        }
    }

    /// <summary>
    /// F-084: Self-destroying 3.8s bottom-center Cartoon Comic toast announcing the rolled Random Mode + Map.
    /// Zero custom GPU materials -> zero leaked assets.
    /// </summary>
    public sealed class RandomMatchToastUI : MonoBehaviour
    {
        private float _timer = 3.8f;
        private CanvasGroup _cg;

        private void Start()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 65;

            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject pill = new GameObject("RandomRollBanner", typeof(RectTransform));
            pill.transform.SetParent(transform, false);
            RectTransform rt = pill.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 22f);
            rt.sizeDelta = new Vector2(680f, 54f);

            _cg = pill.AddComponent<CanvasGroup>();
            var bg = pill.AddComponent<UnityEngine.UI.Image>();
            bg.raycastTarget = false;
            MotorBrawl.Visuals.CartoonUITheme.StyleComicBox(
                bg, new Color(0.86f, 0.22f, 0.66f, 1f), pill: true,
                shadowOffsetY: -5f, addInkBorder: true, borderColor: MotorBrawl.Visuals.CartoonUITheme.SunGold);

            string randomWord = LocalizationManager.TranslateText("RANDOM");
            string modeWord = LocalizationManager.TranslateText(GameModeConfig.GetModeDisplayName(GameModeConfig.CurrentMode));
            string mapWord = LocalizationManager.TranslateText(GameModeConfig.GetActiveConcreteMapDisplayName());
            var txt = MotorBrawl.Visuals.CartoonUITheme.CreateComicText(
                "RollText", pill.transform,
                Vector2.zero, Vector2.one, new Vector2(22f, 0f), new Vector2(-22f, 0f),
                $"{randomWord}:  {modeWord}  -  {mapWord}!",
                22f, Color.white, TMPro.TextAlignmentOptions.Center, bold: true, addShadow: true);
            txt.enableWordWrapping = false;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 14f;
            txt.fontSizeMax = 22f;
        }

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            if (_cg != null && _timer < 0.6f)
                _cg.alpha = Mathf.Clamp01(_timer / 0.6f);
        }
    }
}
