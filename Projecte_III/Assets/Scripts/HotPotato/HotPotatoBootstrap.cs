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
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            _registered = true;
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

                // F-088: Floating overhead P1/P2/P3/P4 car identifiers in ALL non-Road modes!
                if (GameModeConfig.IsDerbyArena && Object.FindObjectOfType<MotorBrawl.Visuals.OverheadPlayerTagHUD>() == null)
                {
                    GameObject tagHud = new GameObject("OverheadPlayerTagHUD");
                    tagHud.AddComponent<MotorBrawl.Visuals.OverheadPlayerTagHUD>();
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

                // F-084 / F-241: When playing Random mode OR per-mode Random Map, show a brief surprise roll banner!
                if (!CampaignSession.IsActive && (GameModeConfig.IsRandomMatchEnabled || (GameModeConfig.IsRandomMapEnabled && !GameModeConfig.IsScrapMode))
                    && Object.FindObjectOfType<RandomMatchToastUI>() == null)
                {
                    GameObject toastObj = new GameObject("RandomMatchToast");
                    toastObj.AddComponent<RandomMatchToastUI>();
                }
            }
        }
    }

    /// <summary>
    /// F-084 / F-091: Self-destroying bottom-center Cartoon Comic toast announcing the rolled Random Mode + Map
    /// with smooth fade-in, elastic slide-up pop, and smooth fade-out.
    /// Zero custom GPU materials -> zero leaked assets.
    /// </summary>
    public sealed class RandomMatchToastUI : MonoBehaviour
    {
        private const float TotalDuration = 3.8f;
        private float _elapsed;
        private CanvasGroup _cg;
        private RectTransform _pillRt;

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
            _pillRt = pill.GetComponent<RectTransform>();
            _pillRt.anchorMin = new Vector2(0.5f, 0f);
            _pillRt.anchorMax = new Vector2(0.5f, 0f);
            _pillRt.pivot = new Vector2(0.5f, 0f);
            _pillRt.anchoredPosition = new Vector2(0f, -8f);
            _pillRt.sizeDelta = new Vector2(680f, 54f);
            _pillRt.localScale = Vector3.one * 0.88f;

            _cg = pill.AddComponent<CanvasGroup>();
            _cg.alpha = 0f;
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
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= TotalDuration)
            {
                Destroy(gameObject);
                return;
            }

            float fadeIn = Mathf.Clamp01(_elapsed / 0.28f);
            float easeIn = 1f - Mathf.Pow(1f - fadeIn, 3f);
            float remaining = TotalDuration - _elapsed;
            float fadeOut = remaining < 0.60f ? Mathf.Clamp01(remaining / 0.60f) : 1f;
            float easeOut = fadeOut * fadeOut;

            if (_cg != null)
                _cg.alpha = Mathf.Min(easeIn, easeOut);
            if (_pillRt != null)
            {
                float pop = fadeIn < 0.72f
                    ? Mathf.Lerp(0.88f, 1.04f, fadeIn / 0.72f)
                    : Mathf.Lerp(1.04f, 1.0f, (fadeIn - 0.72f) / 0.28f);
                _pillRt.anchoredPosition = new Vector2(0f, 22f - 30f * (1f - easeIn) + (1f - easeOut) * 18f);
                _pillRt.localScale = Vector3.one * pop;
            }
        }
    }
}
