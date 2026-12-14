using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Campaign
{
    /// <summary>
    /// F-074: Drives Single-Player Campaign runtime across Lobby auto-setup and Arena gameplay:
    /// - In Current Building Scene (when PendingAutoLaunch is true): sets up 1 Human Player (P1 with
    ///   all local keyboard/gamepad controllers bound + saved hat) vs stage.AiCount CPU AI bots and
    ///   transitions seamlessly into ProceduralMapSceneTest.
    /// - In ProceduralMapSceneTest (when CampaignSession.IsActive):
    ///   * Shows a compact top-left Campaign stage pill.
    ///   * Attaches CampaignUnusualHatEasterEgg on Road Mode stages (Levels 1 & 2).
    ///   * Immediately fails the level if Player 1 dies (OnPlayerEliminated(0)) or an AI wins the match,
    ///     presenting a clear LEVEL FAILED screen with RETRY LEVEL & CAMPAIGN MAP buttons.
    ///   * When Player 1 wins, unlocks the stage's cosmetic hat (or Golden Hat on Level 6!) and presents
    ///     a LEVEL CLEARED celebration screen with EQUIP HAT, NEXT LEVEL & CAMPAIGN MAP buttons.
    /// </summary>
    public class CampaignRuntimeManager : MonoBehaviour
    {
        public static CampaignRuntimeManager Instance { get; private set; }

        public bool IsResultModalOpen => _resultModal != null && _resultModal.activeSelf;
        public bool LastOutcomeWasVictory { get; private set; }
        public bool LastOutcomeWasFailure { get; private set; }
        public HatId LastRewardHat { get; private set; } = HatId.None;

        private GameObject _hudCanvas;
        private GameObject _stagePill;
        private GameObject _resultModal;
        private TextMeshProUGUI _equipBtnText;
        private bool _outcomeHandled;
        private bool _transitioning;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            VehicleTriggerAndCollisionEvents.OnPlayerEliminated += HandlePlayerEliminated;
            RoundManager.OnRoundFinished += HandleRoundFinished;
        }

        private void OnDisable()
        {
            VehicleTriggerAndCollisionEvents.OnPlayerEliminated -= HandlePlayerEliminated;
            RoundManager.OnRoundFinished -= HandleRoundFinished;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_hudCanvas != null) Destroy(_hudCanvas);
        }

        private void Start()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName.Contains("Building Scene"))
            {
                if (CampaignSession.IsActive && CampaignSession.PendingAutoLaunch)
                    StartCoroutine(AutoLaunchFromLobbyCoroutine());
                return;
            }

            if (sceneName.Contains("ProceduralMapScene") && CampaignSession.IsActive)
            {
                CampaignLevelDefinition stage = CampaignSession.CurrentLevel;
                if (stage == null) return;

                EnsurePlayer1SinglePlayerBinding();
                BuildStageHudPill(stage);

                if (CampaignEngine.IsRoadCampaignEasterEggEligible(stage)
                    && GetComponent<CampaignUnusualHatEasterEgg>() == null)
                {
                    gameObject.AddComponent<CampaignUnusualHatEasterEgg>();
                }
            }
        }

        private IEnumerator AutoLaunchFromLobbyCoroutine()
        {
            CampaignSession.PendingAutoLaunch = false;
            yield return null;

            CampaignLevelDefinition stage = CampaignSession.CurrentLevel;
            if (stage == null) yield break;

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            if (pm != null && pm.players != null)
            {
                int totalPlayers = Mathf.Clamp(1 + stage.AiCount, 2, pm.players.Length);
                pm.numOfPlayers = totalPlayers;

                for (int i = 0; i < pm.players.Length; i++)
                {
                    Transform car = pm.GetPlayer(i);
                    if (car == null) continue;
                    PlayerVehicleScript pv = car.GetComponent<PlayerVehicleScript>();
                    GameObject slotRoot = car.parent != null ? car.parent.gameObject : car.gameObject;

                    if (i == 0)
                    {
                        slotRoot.SetActive(true);
                        if (pv != null) pv.iaEnabled = false;
                        PlayerInputs pi = car.GetComponent<PlayerInputs>();
                        if (pi != null) pi.BindAllLocalControllersForSinglePlayer();
                        CarHatAttachment hat = car.GetComponent<CarHatAttachment>() ?? car.gameObject.AddComponent<CarHatAttachment>();
                        hat.EquipHat(CosmeticProgressStore.Shared.GetEquippedHat(0));
                    }
                    else if (i < totalPlayers)
                    {
                        slotRoot.SetActive(true);
                        if (pv != null) pv.iaEnabled = true;
                        Transform chasis = car.Find("vehicleChasis");
                        Transform numTxt = chasis != null ? chasis.Find("PlayerNumText") : null;
                        TextMeshPro tmPro = numTxt != null ? numTxt.GetComponent<TextMeshPro>() : null;
                        if (tmPro != null)
                        {
                            tmPro.text = "CPU";
                            tmPro.fontSize = 22;
                        }
                    }
                    else
                    {
                        if (pv != null) pv.iaEnabled = false;
                        slotRoot.SetActive(false);
                    }
                }
            }

            GameObject sm = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = sm != null ? sm.GetComponent<LoadSceneManager>() : null;
            if (lsm != null) lsm.ChangeScene("ProceduralMapSceneTest");
            else SceneManager.LoadScene("ProceduralMapSceneTest");
        }

        private static void EnsurePlayer1SinglePlayerBinding()
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            if (pm == null || pm.players == null || pm.players.Length == 0) return;

            Transform p0 = pm.GetPlayer(0);
            if (p0 == null) return;
            PlayerVehicleScript pv = p0.GetComponent<PlayerVehicleScript>();
            if (pv != null) pv.iaEnabled = false;
            PlayerInputs pi = p0.GetComponent<PlayerInputs>();
            if (pi != null && !pi.Inited())
                pi.BindAllLocalControllersForSinglePlayer();
        }

        private void BuildStageHudPill(CampaignLevelDefinition stage)
        {
            CartoonUITheme.RefreshFontCache();
            _hudCanvas = new GameObject("CampaignHudCanvas");
            Canvas canvas = _hudCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 28;
            CanvasScaler scaler = _hudCanvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _hudCanvas.AddComponent<GraphicRaycaster>();

            _stagePill = new GameObject("CampaignStagePill");
            _stagePill.transform.SetParent(_hudCanvas.transform, false);
            RectTransform rt = _stagePill.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(18f, -14f);
            rt.sizeDelta = new Vector2(360f, 44f);
            Image bg = _stagePill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -3f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            string lvLabel = LocalizationManager.TranslateText("CAMPAIGN");
            string titleTr = LocalizationManager.TranslateText(stage.Title);
            TextMeshProUGUI txt = CartoonUITheme.CreateComicText("StageLabel", _stagePill.transform,
                Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f),
                $"{lvLabel} {stage.LevelNumber}/{CampaignEngine.TotalLevels}: {titleTr}",
                15.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            txt.enableWordWrapping = false;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 11.5f;
            txt.fontSizeMax = 15.5f;
        }

        public void HandlePlayerEliminated(int eliminatedPlayerId)
        {
            if (!CampaignSession.IsActive || _outcomeHandled) return;
            if (eliminatedPlayerId != 0) return;

            // F-074: In Campaign Mode, the instant Player 1 dies, the level is failed and must be retried!
            TriggerCampaignFailure(knockedOut: true);
        }

        public void HandleRoundFinished(int winnerPlayerId)
        {
            if (!CampaignSession.IsActive || _outcomeHandled) return;

            if (winnerPlayerId == 0)
                TriggerCampaignVictory();
            else
                TriggerCampaignFailure(knockedOut: false);
        }

        private void TriggerCampaignFailure(bool knockedOut)
        {
            if (_outcomeHandled) return;
            _outcomeHandled = true;
            LastOutcomeWasFailure = true;
            LastOutcomeWasVictory = false;
            LastRewardHat = HatId.None;

            SuppressLegacyWinnerUiAndFreeze();
            BuildResultModal(victory: false, knockedOut: knockedOut, rewardHat: HatId.None, newlyUnlocked: false);
        }

        private void TriggerCampaignVictory()
        {
            if (_outcomeHandled) return;
            _outcomeHandled = true;
            LastOutcomeWasVictory = true;
            LastOutcomeWasFailure = false;

            CampaignLevelDefinition stage = CampaignSession.CurrentLevel;
            HatId reward = stage != null ? stage.RewardHat : HatId.TopHat;
            LastRewardHat = reward;

            List<HatId> unlocked = stage != null
                ? CosmeticProgressStore.Shared.RecordCampaignLevelCleared(stage.LevelNumber)
                : new List<HatId>();
            bool isNew = unlocked.Contains(reward);

            SuppressLegacyWinnerUiAndFreeze();
            BuildResultModal(victory: true, knockedOut: false, rewardHat: reward, newlyUnlocked: isNew);
        }

        private void SuppressLegacyWinnerUiAndFreeze()
        {
            RoundManager rm = FindObjectOfType<RoundManager>();
            if (rm != null)
            {
                rm.roundFinished = true;
                rm.StopTimescale();
                if (rm.WinnerUI != null)
                    rm.WinnerUI.SetActive(false);
            }
            Time.timeScale = 0f;
            if (_stagePill != null) _stagePill.SetActive(false);
        }

        private void BuildResultModal(bool victory, bool knockedOut, HatId rewardHat, bool newlyUnlocked)
        {
            if (_hudCanvas == null)
            {
                CampaignLevelDefinition fallback = CampaignSession.CurrentLevel ?? CampaignEngine.GetLevel(1);
                BuildStageHudPill(fallback);
                if (_stagePill != null) _stagePill.SetActive(false);
            }

            if (_resultModal != null) Destroy(_resultModal);

            CampaignLevelDefinition stage = CampaignSession.CurrentLevel ?? CampaignEngine.GetLevel(1);

            _resultModal = new GameObject(victory ? "CampaignVictoryModal" : "CampaignFailedModal");
            _resultModal.transform.SetParent(_hudCanvas.transform, false);
            RectTransform bdRt = _resultModal.AddComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            Image bdImg = _resultModal.AddComponent<Image>();
            bdImg.color = new Color(0.03f, 0.04f, 0.10f, 0.84f);

            GameObject win = new GameObject("ResultCard");
            win.transform.SetParent(_resultModal.transform, false);
            RectTransform wRt = win.AddComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0.5f, 0.5f);
            wRt.anchorMax = new Vector2(0.5f, 0.5f);
            wRt.pivot = new Vector2(0.5f, 0.5f);
            wRt.sizeDelta = new Vector2(820f, victory ? 480f : 390f);
            Image wBg = win.AddComponent<Image>();
            Color borderCol = victory ? CartoonUITheme.SunGold : CartoonUITheme.HotCrimson;
            CartoonUITheme.StyleComicBox(wBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: borderCol);

            // Top Ribbon
            GameObject ribbon = new GameObject("ResultRibbon");
            ribbon.transform.SetParent(win.transform, false);
            RectTransform rRt = ribbon.AddComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 1f);
            rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.pivot = new Vector2(0.5f, 0.5f);
            rRt.anchoredPosition = new Vector2(0f, 4f);
            rRt.sizeDelta = new Vector2(580f, 64f);
            Image rBg = ribbon.AddComponent<Image>();
            Color ribCol = victory ? (stage.IsFinalLevel ? CartoonUITheme.SunGold : CartoonUITheme.Emerald) : CartoonUITheme.HotCrimson;
            CartoonUITheme.StyleComicBox(rBg, ribCol, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            string headline = victory
                ? (stage.IsFinalLevel
                    ? LocalizationManager.TranslateText("CAMPAIGN COMPLETE!!")
                    : LocalizationManager.TranslateText("LEVEL CLEARED!"))
                : LocalizationManager.TranslateText("LEVEL FAILED!");

            Color headlineCol = (victory && stage.IsFinalLevel) ? CartoonUITheme.InkNavy : Color.white;
            TextMeshProUGUI hTxt = CartoonUITheme.CreateComicText("Headline", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f),
                headline, 28f, headlineCol, TextAlignmentOptions.Center, true, false);
            hTxt.enableWordWrapping = false;
            hTxt.enableAutoSizing = true;
            hTxt.fontSizeMin = 18f;
            hTxt.fontSizeMax = 28f;

            // Body copy
            string stageTitleTr = LocalizationManager.TranslateText(stage.Title);
            string bodyText;
            if (victory)
            {
                string hatName = LocalizationManager.TranslateText(CosmeticProgressStore.GetDefinition(rewardHat).DisplayName).ToUpperInvariant();
                string unlockedLine = newlyUnlocked
                    ? $"{LocalizationManager.TranslateText("HAT UNLOCKED")}: <color=#FFD02E>{hatName}</color>!"
                    : $"{LocalizationManager.TranslateText("STAGE REWARD")}: <color=#FFD02E>{hatName}</color>";
                bodyText = $"{LocalizationManager.TranslateText("LV")} {stage.LevelNumber}: {stageTitleTr}\n\n{unlockedLine}";
            }
            else
            {
                string failReason = knockedOut
                    ? LocalizationManager.TranslateText("You were knocked out! Retry the level to claim the hat.")
                    : LocalizationManager.TranslateText("A rival won the level! Retry to advance.");
                bodyText = $"{LocalizationManager.TranslateText("LV")} {stage.LevelNumber}: {stageTitleTr}\n\n{failReason}";
            }

            CartoonUITheme.CreateComicText("BodyText", win.transform,
                new Vector2(0f, 0.34f), new Vector2(1f, 0.86f),
                new Vector2(36f, 0f), new Vector2(-36f, 0f),
                bodyText, 24f, CartoonUITheme.CreamCard, TextAlignmentOptions.Center, true, true);

            if (victory)
            {
                // Optional one-click EQUIP HAT button
                CartoonUITheme.CreateComicButton("CampaignEquipRewardBtn", win.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 108f), new Vector2(360f, 52f),
                    CartoonUITheme.SunGold, LocalizationManager.TranslateText("EQUIP REWARD HAT"), 19f, CartoonUITheme.InkNavy,
                    EquipLastRewardHat, out _, out _equipBtnText, pill: true, shadowY: -4f);

                if (!stage.IsFinalLevel)
                {
                    CartoonUITheme.CreateComicButton("CampaignNextLevelBtn", win.transform,
                        new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                        new Vector2(-36f, 26f), new Vector2(350f, 58f),
                        CartoonUITheme.Emerald, LocalizationManager.TranslateText("NEXT LEVEL  >"), 22f, Color.white,
                        GoToNextCampaignLevel, out _, out _, pill: true, shadowY: -5f);
                }
                else
                {
                    CartoonUITheme.CreateComicButton("CampaignFinishBtn", win.transform,
                        new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                        new Vector2(-36f, 26f), new Vector2(350f, 58f),
                        CartoonUITheme.Emerald, LocalizationManager.TranslateText("FINISH CAMPAIGN"), 21f, Color.white,
                        ReturnToCampaignMap, out _, out _, pill: true, shadowY: -5f);
                }

                CartoonUITheme.CreateComicButton("CampaignMapBtn", win.transform,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(36f, 26f), new Vector2(320f, 58f),
                    CartoonUITheme.CreamCard, LocalizationManager.TranslateText("CAMPAIGN MAP"), 20f, CartoonUITheme.InkNavy,
                    ReturnToCampaignMap, out _, out _, pill: true, shadowY: -5f);
            }
            else
            {
                CartoonUITheme.CreateComicButton("CampaignRetryBtn", win.transform,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-36f, 26f), new Vector2(350f, 60f),
                    CartoonUITheme.Emerald, LocalizationManager.TranslateText("RETRY LEVEL"), 23f, Color.white,
                    RetryCurrentLevel, out _, out _, pill: true, shadowY: -5f);

                CartoonUITheme.CreateComicButton("CampaignMapBtn", win.transform,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(36f, 26f), new Vector2(320f, 60f),
                    CartoonUITheme.CreamCard, LocalizationManager.TranslateText("CAMPAIGN MAP"), 20f, CartoonUITheme.InkNavy,
                    ReturnToCampaignMap, out _, out _, pill: true, shadowY: -5f);
            }

            Transform wBorder = win.transform.Find("MB_ComicBorder");
            if (wBorder != null) wBorder.SetAsLastSibling();
            ribbon.transform.SetAsLastSibling();
        }

        public void EquipLastRewardHat()
        {
            if (LastRewardHat == HatId.None) return;
            if (CosmeticProgressStore.Shared.SetEquippedHat(0, LastRewardHat))
            {
                if (_equipBtnText != null)
                    _equipBtnText.text = LocalizationManager.TranslateText("EQUIPPED!");
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Click_SFX");
            }
        }

        public void RetryCurrentLevel()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            int lv = CampaignSession.CurrentLevelNumber;
            CleanupPlayersAndReloadLevel(lv);
        }

        public void GoToNextCampaignLevel()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            int nextLv = Mathf.Clamp(CampaignSession.CurrentLevelNumber + 1, 1, CampaignEngine.TotalLevels);
            CleanupPlayersAndReloadLevel(nextLv);
        }

        public void ReturnToCampaignMap()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");

            CampaignSession.ExitCampaign(openCampaignModalNext: true);
            foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                if (oldPm != null) Destroy(oldPm);

            GameObject sm = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = sm != null ? sm.GetComponent<LoadSceneManager>() : null;
            if (lsm != null) lsm.ChangeScene("Menu");
            else SceneManager.LoadScene("Menu");
        }

        private void CleanupPlayersAndReloadLevel(int levelNumber)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");

            foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                if (oldPm != null) Destroy(oldPm);

            CampaignSession.PrepareLevel(levelNumber, pendingAutoLaunch: true);

            GameObject sm = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = sm != null ? sm.GetComponent<LoadSceneManager>() : null;
            if (lsm != null) lsm.ChangeScene("Current Building Scene");
            else SceneManager.LoadScene("Current Building Scene");
        }
    }
}
