using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Online;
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

        private static readonly string[] CampaignCarColorNames =
        {
            "Cars_Red",
            "Cars_Blue",
            "Cars_Green",
            "Cars_Yellow"
        };

        private GameObject _hudCanvas;
        private GameObject _stagePill;
        private GameObject _resultModal;
        private CampaignResultPopupAnimator _activeAnimator;
        private TextMeshProUGUI _equipBtnText;
        private readonly List<Button> _modalActionButtons = new List<Button>();
        private int _focusedActionIndex;
        private bool _prevStickLeft;
        private bool _prevStickRight;
        private bool _prevStickUp;
        private bool _prevStickDown;
        private float _stageStartUnscaledTime;
        private int _stagePlayerKOs;
        private int _scrapWaveReached;
        private string _scrapDefeatReasonKey;
        private bool _outcomeHandled;
        private bool _transitioning;
        private float _modalShownUnscaledTime;

        private static int _trackedAttemptLevel = -1;
        private static int _trackedAttemptCount = 1;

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
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            if (_hudCanvas != null) Destroy(_hudCanvas);
        }

        private void Start()
        {
            if (OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.IsOnlineSessionActive)
            {
                CampaignSession.ExitCampaign(openCampaignModalNext: false);
                Destroy(gameObject);
                return;
            }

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

                _stageStartUnscaledTime = Time.unscaledTime;
                _stagePlayerKOs = 0;
                if (_trackedAttemptLevel != stage.LevelNumber)
                {
                    _trackedAttemptLevel = stage.LevelNumber;
                    _trackedAttemptCount = 1;
                }

                EnsurePlayer1SinglePlayerBinding();
                ApplyCampaignCarColorsToActivePlayers();
                StartCoroutine(SyncCampaignHudColorsCoroutine());
                BuildStageHudPill(stage);

                if (CampaignEngine.IsRoadCampaignEasterEggEligible(stage)
                    && GetComponent<CampaignUnusualHatEasterEgg>() == null)
                {
                    gameObject.AddComponent<CampaignUnusualHatEasterEgg>();
                }

                CampaignTransitionCurtain.FadeOutAndDestroy();
            }
        }

        private void Update()
        {
            if (!_outcomeHandled || !IsResultModalOpen || _transitioning) return;
            if (Time.unscaledTime - _modalShownUnscaledTime < 0.45f) return;

            bool navLeft = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            bool navRight = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            bool navUp = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            bool navDown = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            bool accept = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
            bool back = Input.GetKeyDown(KeyCode.Escape);
            bool quickEquip = Input.GetKeyDown(KeyCode.E);

            bool stickLeftHeld = false, stickRightHeld = false, stickUpHeld = false, stickDownHeld = false;
            var pads = UnityEngine.InputSystem.Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                var g = pads[i];
                if (g == null) continue;
                if (g.dpad.left.wasPressedThisFrame) navLeft = true;
                if (g.dpad.right.wasPressedThisFrame) navRight = true;
                if (g.dpad.up.wasPressedThisFrame) navUp = true;
                if (g.dpad.down.wasPressedThisFrame) navDown = true;
                if (g.buttonSouth.wasPressedThisFrame) accept = true;
                if (g.buttonEast.wasPressedThisFrame) back = true;
                if (g.buttonNorth.wasPressedThisFrame) quickEquip = true;
                Vector2 ls = g.leftStick.ReadValue();
                if (ls.x < -0.55f) stickLeftHeld = true;
                if (ls.x > 0.55f) stickRightHeld = true;
                if (ls.y > 0.55f) stickUpHeld = true;
                if (ls.y < -0.55f) stickDownHeld = true;
            }

            if (stickLeftHeld && !_prevStickLeft) navLeft = true;
            if (stickRightHeld && !_prevStickRight) navRight = true;
            if (stickUpHeld && !_prevStickUp) navUp = true;
            if (stickDownHeld && !_prevStickDown) navDown = true;
            _prevStickLeft = stickLeftHeld;
            _prevStickRight = stickRightHeld;
            _prevStickUp = stickUpHeld;
            _prevStickDown = stickDownHeld;

            if (back)
            {
                ReturnToCampaignMap();
                return;
            }
            if (quickEquip && LastOutcomeWasVictory)
            {
                EquipLastRewardHat();
                return;
            }

            int count = _modalActionButtons.Count;
            if (count > 0)
            {
                int prevIdx = _focusedActionIndex;
                if (navLeft || navUp)
                    _focusedActionIndex = (_focusedActionIndex - 1 + count) % count;
                else if (navRight || navDown)
                    _focusedActionIndex = (_focusedActionIndex + 1) % count;

                if (_focusedActionIndex != prevIdx)
                {
                    RefreshResultFocusVisuals();
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
                }

                if (accept)
                {
                    Button activeBtn = _modalActionButtons[_focusedActionIndex];
                    if (activeBtn != null)
                        activeBtn.onClick.Invoke();
                }
            }
            else if (accept)
            {
                if (LastOutcomeWasVictory)
                {
                    CampaignLevelDefinition stage = CampaignSession.CurrentLevel;
                    if (stage != null && !stage.IsFinalLevel) GoToNextCampaignLevel();
                    else ReturnToCampaignMap();
                }
                else
                {
                    RetryCurrentLevel();
                }
            }
        }

        private void RefreshResultFocusVisuals()
        {
            for (int i = 0; i < _modalActionButtons.Count; i++)
            {
                Button btn = _modalActionButtons[i];
                if (btn == null) continue;
                bool isSel = (i == _focusedActionIndex);
                btn.transform.localScale = isSel ? Vector3.one * 1.07f : Vector3.one;
                Transform border = btn.transform.Find("MB_ComicBorder");
                Image bImg = border != null ? border.GetComponent<Image>() : null;
                if (bImg != null)
                    bImg.color = isSel ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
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
                        CarHatAttachment hat = car.GetComponent<CarHatAttachment>();
                        if (hat == null) hat = car.gameObject.AddComponent<CarHatAttachment>();
                        hat.EquipHat(CosmeticProgressStore.Shared.GetEquippedHat(0));

                        Transform chasis = car.Find("vehicleChasis");
                        Transform numTxt = chasis != null ? chasis.Find("PlayerNumText") : null;
                        TextMeshPro tmPro = numTxt != null ? numTxt.GetComponent<TextMeshPro>() : null;
                        if (tmPro != null)
                        {
                            tmPro.text = "P1";
                        }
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

                // F-076: Assign distinct vibrant car paint materials to all active Campaign cars so
                // they never carry the unjoined Lobby black silhouette into ProceduralMapSceneTest!
                ApplyCampaignCarColors(pm);
            }

            GameObject sm = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = sm != null ? sm.GetComponent<LoadSceneManager>() : null;
            if (lsm != null) lsm.ChangeScene("ProceduralMapSceneTest");
            else SceneManager.LoadScene("ProceduralMapSceneTest");
        }

        private static void ApplyCampaignCarColorsToActivePlayers()
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            if (pm != null)
                ApplyCampaignCarColors(pm);
        }

        /// <summary>
        /// F-076: Applies bright distinct car paint materials (Red, Blue, Green, Yellow) via
        /// OnlineCarColorUtility to every active Campaign vehicle, updating both MeshRenderer.sharedMaterial
        /// and VehicleTriggerAndCollisionEvents.DefaultMaterial + matching PlayersHUD cards.
        /// </summary>
        public static void ApplyCampaignCarColors(PlayersManager pm)
        {
            if (pm == null || pm.players == null) return;

            for (int i = 0; i < pm.players.Length; i++)
            {
                Transform car = pm.GetPlayer(i);
                if (car == null) continue;
                GameObject slotRoot = car.parent != null ? car.parent.gameObject : car.gameObject;
                if (!slotRoot.activeInHierarchy) continue;

                int colorIdx = OnlineCarColorUtility.ResolveColorIndex(CampaignCarColorNames[i % CampaignCarColorNames.Length]);
                OnlineCarColorUtility.ApplyColorToCar(car, colorIdx, applyToonIfEnabled: true);
            }

            ApplyCampaignHudColors();
        }

        private static void ApplyCampaignHudColors()
        {
            PlayersHUD[] huds = FindObjectsOfType<PlayersHUD>(true);
            for (int i = 0; i < huds.Length; i++)
            {
                PlayersHUD pHud = huds[i];
                if (pHud == null) continue;
                int slot = Mathf.Clamp(pHud.id, 0, CampaignCarColorNames.Length - 1);
                int colorIdx = OnlineCarColorUtility.ResolveColorIndex(CampaignCarColorNames[slot]);
                pHud.ApplyPlayerColor(OnlineCarColorUtility.GetSwatchColor(colorIdx));
            }
        }

        private IEnumerator SyncCampaignHudColorsCoroutine()
        {
            ApplyCampaignHudColors();
            yield return null;
            ApplyCampaignCarColorsToActivePlayers();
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
            // F-211: In Stage 9 SCRAP co-op finale, getting downed once lets your AI ally revive you;
            // ScrapGameManager routes final Victory / Defeat cleanly via HandleScrapCampaignOutcome!
            CampaignLevelDefinition stage = CampaignSession.CurrentLevel;
            if (stage != null && stage.Mode == MatchMode.Scrap) return;

            if (eliminatedPlayerId != 0)
            {
                _stagePlayerKOs++;
                return;
            }

            // F-074: In Campaign Mode, the instant Player 1 dies, the level is failed and must be retried!
            TriggerCampaignFailure(knockedOut: true);
        }

        public void HandleRoundFinished(int winnerPlayerId)
        {
            if (!CampaignSession.IsActive || _outcomeHandled) return;
            CampaignLevelDefinition stage = CampaignSession.CurrentLevel;
            if (stage != null && stage.Mode == MatchMode.Scrap) return;

            if (winnerPlayerId == 0)
                TriggerCampaignVictory();
            else
                TriggerCampaignFailure(knockedOut: false);
        }

        /// <summary>
        /// F-211: Single authority outcome hook for Campaign Stage 9 (SCRAP / FERRALLA 3-wave Boss Siege).
        /// </summary>
        public void HandleScrapCampaignOutcome(bool victory, int waveReached, int totalKills, string defeatReasonKey)
        {
            if (!CampaignSession.IsActive || _outcomeHandled) return;
            _scrapWaveReached = Mathf.Max(1, waveReached);
            _stagePlayerKOs = Mathf.Max(_stagePlayerKOs, totalKills);
            _scrapDefeatReasonKey = defeatReasonKey ?? string.Empty;
            if (victory)
                TriggerCampaignVictory();
            else
                TriggerCampaignFailure(knockedOut: true);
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
            _modalShownUnscaledTime = Time.unscaledTime;

            CampaignLevelDefinition stage = CampaignSession.CurrentLevel ?? CampaignEngine.GetLevel(1);
            bool grandFinale = victory && stage.IsFinalLevel;
            int clearedCount = Mathf.Clamp(CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared, 0, CampaignEngine.TotalLevels);

            _resultModal = new GameObject(victory ? "CampaignVictoryModal" : "CampaignFailedModal");
            _resultModal.transform.SetParent(_hudCanvas.transform, false);
            RectTransform bdRt = _resultModal.AddComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            Image bdImg = _resultModal.AddComponent<Image>();
            bdImg.color = victory
                ? new Color(0.03f, 0.05f, 0.13f, 0.84f)
                : new Color(0.10f, 0.025f, 0.045f, 0.87f);

            // 1. Rotating Sunburst / Spotlight Rays behind the card (F-077)
            GameObject sunburstObj = new GameObject("CampaignSunburst");
            sunburstObj.transform.SetParent(_resultModal.transform, false);
            RectTransform sunburstRt = sunburstObj.AddComponent<RectTransform>();
            sunburstRt.anchorMin = new Vector2(0.5f, 0.5f);
            sunburstRt.anchorMax = new Vector2(0.5f, 0.5f);
            sunburstRt.sizeDelta = victory ? new Vector2(1260f, 1260f) : new Vector2(1060f, 1060f);
            Image sunburstImg = sunburstObj.AddComponent<Image>();
            sunburstImg.sprite = CampaignResultAssets.SunburstSprite;
            sunburstImg.color = victory
                ? (grandFinale ? new Color(1.00f, 0.85f, 0.22f, 0.50f) : new Color(1.00f, 0.82f, 0.24f, 0.36f))
                : new Color(0.95f, 0.18f, 0.24f, 0.24f);
            sunburstImg.raycastTarget = false;

            // 2. Animated Particle Layer (confetti cannons on win / cartoon smoke & sparks on loss)
            GameObject particleLayerObj = new GameObject("CampaignParticleLayer");
            particleLayerObj.transform.SetParent(_resultModal.transform, false);
            RectTransform particleLayerRt = particleLayerObj.AddComponent<RectTransform>();
            particleLayerRt.anchorMin = Vector2.zero;
            particleLayerRt.anchorMax = Vector2.one;
            particleLayerRt.offsetMin = Vector2.zero;
            particleLayerRt.offsetMax = Vector2.zero;

            // 3. Main Framed Comic Card (F-151: cleaner, roomier retro PSX '98 result layout with stats & next-stage preview)
            GameObject win = new GameObject("ResultCard");
            win.transform.SetParent(_resultModal.transform, false);
            RectTransform wRt = win.AddComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0.5f, 0.5f);
            wRt.anchorMax = new Vector2(0.5f, 0.5f);
            wRt.pivot = new Vector2(0.5f, 0.5f);
            wRt.anchoredPosition = new Vector2(0f, -4f);
            wRt.sizeDelta = new Vector2(victory ? 940f : 880f, victory ? 648f : 532f);
            Image wBg = win.AddComponent<Image>();
            Color borderCol = victory ? CartoonUITheme.SunGold : CartoonUITheme.HotCrimson;
            CartoonUITheme.StyleComicBox(wBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -14f, addInkBorder: true, borderColor: borderCol);

            _modalActionButtons.Clear();
            _focusedActionIndex = 0;

            float elapsedSec = Mathf.Max(0f, Time.unscaledTime - _stageStartUnscaledTime);
            int mins = Mathf.FloorToInt(elapsedSec / 60f);
            int secs = Mathf.FloorToInt(elapsedSec % 60f);
            string timeFormatted = $"{mins:00}:{secs:00}";
            int p1Lives = ResolvePlayer1RemainingLives();
            string timeWord = LocalizationManager.TranslateText("TIME");
            string livesWord = LocalizationManager.TranslateText("LIVES");
            string attemptWord = LocalizationManager.TranslateText("ATTEMPT");

            // Defeat animated diagonal hazard caution stripes along top & bottom inner strips
            RectTransform hazardTopRt = null;
            RectTransform hazardBotRt = null;
            if (!victory)
            {
                hazardTopRt = BuildHazardTrimStrip(win.transform, "HazardStripTop", topEdge: true);
                hazardBotRt = BuildHazardTrimStrip(win.transform, "HazardStripBot", topEdge: false);
            }

            // 4. Floating Top Header Ribbon
            GameObject ribbon = new GameObject("ResultRibbon");
            ribbon.transform.SetParent(win.transform, false);
            RectTransform rRt = ribbon.AddComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 1f);
            rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.pivot = new Vector2(0.5f, 0.5f);
            rRt.anchoredPosition = new Vector2(0f, 8f);
            rRt.sizeDelta = new Vector2(610f, 70f);
            Image rBg = ribbon.AddComponent<Image>();
            Color ribCol = victory ? (grandFinale ? CartoonUITheme.SunGold : CartoonUITheme.Emerald) : CartoonUITheme.HotCrimson;
            CartoonUITheme.StyleComicBox(rBg, ribCol, pill: true, shadowOffsetY: -6f, addInkBorder: true);

            string headline = victory
                ? (grandFinale
                    ? LocalizationManager.TranslateText("CAMPAIGN COMPLETE!!")
                    : LocalizationManager.TranslateText("LEVEL CLEARED!"))
                : LocalizationManager.TranslateText("LEVEL FAILED!");

            Color headlineCol = grandFinale ? CartoonUITheme.InkNavy : Color.white;
            TextMeshProUGUI hTxt = CartoonUITheme.CreateComicText("Headline", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(22f, 0f), new Vector2(-22f, 0f),
                headline, 31f, headlineCol, TextAlignmentOptions.Center, true, false);
            hTxt.enableWordWrapping = false;
            hTxt.enableAutoSizing = true;
            hTxt.fontSizeMin = 20f;
            hTxt.fontSizeMax = 31f;

            string stageTitleTr = LocalizationManager.TranslateText(stage.Title);
            List<RectTransform> starRects = new List<RectTransform>();
            RectTransform emblemRt = null;
            RectTransform rewardPlaqueRt = null;
            Image rewardGlowImg = null;
            RectTransform primaryBtnPulseWrapRt = null;

            if (victory)
            {
                // 5A. Three Big Arching Golden Victory Stars!
                float[] starXs = { -104f, 0f, 104f };
                float[] starYs = { -84f, -68f, -84f };
                for (int s = 0; s < 3; s++)
                {
                    GameObject starObj = new GameObject($"VictoryStar_{s}");
                    starObj.transform.SetParent(win.transform, false);
                    RectTransform sRt = starObj.AddComponent<RectTransform>();
                    sRt.anchorMin = new Vector2(0.5f, 1f);
                    sRt.anchorMax = new Vector2(0.5f, 1f);
                    sRt.pivot = new Vector2(0.5f, 0.5f);
                    sRt.anchoredPosition = new Vector2(starXs[s], starYs[s]);
                    sRt.sizeDelta = new Vector2(78f, 78f);
                    Image sImg = starObj.AddComponent<Image>();
                    sImg.sprite = CampaignResultAssets.StarSprite;
                    sImg.color = grandFinale ? new Color(1.00f, 0.88f, 0.20f, 1f) : CartoonUITheme.SunGold;
                    sImg.raycastTarget = false;
                    Shadow sSh = starObj.AddComponent<Shadow>();
                    sSh.effectColor = CartoonUITheme.InkShadow;
                    sSh.effectDistance = new Vector2(0f, -5f);
                    starRects.Add(sRt);
                }

                // Stage title sub-header + F-151 Performance Stats Pill
                TextMeshProUGUI stageTxt = CartoonUITheme.CreateComicText("StageSubHeader", win.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(40f, -158f), new Vector2(-40f, -124f),
                    $"{LocalizationManager.TranslateText("LV")} {stage.LevelNumber} / {CampaignEngine.TotalLevels}  -  {stageTitleTr}",
                    24f, CartoonUITheme.CreamCard, TextAlignmentOptions.Center, true, true);
                stageTxt.enableWordWrapping = false;
                stageTxt.enableAutoSizing = true;
                stageTxt.fontSizeMin = 16f;
                stageTxt.fontSizeMax = 24f;

                GameObject statsPill = new GameObject("CampaignMatchStatsPill", typeof(RectTransform));
                statsPill.transform.SetParent(win.transform, false);
                RectTransform spRt = statsPill.GetComponent<RectTransform>();
                spRt.anchorMin = new Vector2(0.5f, 1f);
                spRt.anchorMax = new Vector2(0.5f, 1f);
                spRt.pivot = new Vector2(0.5f, 1f);
                spRt.anchoredPosition = new Vector2(0f, -162f);
                spRt.sizeDelta = new Vector2(620f, 36f);
                Image spBg = statsPill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(spBg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: -2f, addInkBorder: true, borderColor: CartoonUITheme.ArcadeBlue);
                string statsLine = stage.Mode == MatchMode.Scrap
                    ? $"{timeWord}: {timeFormatted}   |   KOs: {_stagePlayerKOs}   |   {ScrapCatalog.FormatWaveLabel(LocalizationManager.Get("scrap.hud.wave", "WAVE {0} / {1}"), Mathf.Max(1, _scrapWaveReached), stage.ScrapTotalWaves)}"
                    : $"{timeWord}: {timeFormatted}   |   KOs: {_stagePlayerKOs}   |   {livesWord}: {p1Lives}/3";
                TextMeshProUGUI spTxt = CartoonUITheme.CreateComicText("StatsText", statsPill.transform,
                    Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                    statsLine,
                    18.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
                spTxt.enableWordWrapping = false;

                // 5B. Glowing Hat Reward Showcase Plaque!
                GameObject plaque = new GameObject("CampaignRewardPlaque");
                plaque.transform.SetParent(win.transform, false);
                rewardPlaqueRt = plaque.AddComponent<RectTransform>();
                rewardPlaqueRt.anchorMin = new Vector2(0.5f, 0.5f);
                rewardPlaqueRt.anchorMax = new Vector2(0.5f, 0.5f);
                rewardPlaqueRt.pivot = new Vector2(0.5f, 0.5f);
                rewardPlaqueRt.anchoredPosition = new Vector2(0f, 6f);
                rewardPlaqueRt.sizeDelta = new Vector2(780f, 198f);
                Image plaqueBg = plaque.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(plaqueBg,
                    grandFinale ? new Color(1.00f, 0.94f, 0.72f, 1f) : CartoonUITheme.CreamCard,
                    pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

                // Pulsing golden shimmer highlight inside plaque
                GameObject glowObj = new GameObject("RewardGlowShimmer");
                glowObj.transform.SetParent(plaque.transform, false);
                RectTransform gRt = glowObj.AddComponent<RectTransform>();
                gRt.anchorMin = Vector2.zero;
                gRt.anchorMax = Vector2.one;
                gRt.offsetMin = new Vector2(6f, 6f);
                gRt.offsetMax = new Vector2(-6f, -6f);
                rewardGlowImg = glowObj.AddComponent<Image>();
                rewardGlowImg.sprite = CartoonUITheme.CardFillSprite;
                rewardGlowImg.type = Image.Type.Sliced;
                rewardGlowImg.color = new Color(1.00f, 0.85f, 0.22f, 0.24f);
                rewardGlowImg.raycastTarget = false;

                // Badge pill ("NEW HAT UNLOCKED!" or "STAGE REWARD")
                GameObject badgeObj = new GameObject("RewardBadgePill");
                badgeObj.transform.SetParent(plaque.transform, false);
                RectTransform badgeRt = badgeObj.AddComponent<RectTransform>();
                badgeRt.anchorMin = new Vector2(0.5f, 1f);
                badgeRt.anchorMax = new Vector2(0.5f, 1f);
                badgeRt.pivot = new Vector2(0.5f, 1f);
                badgeRt.anchoredPosition = new Vector2(0f, -14f);
                badgeRt.sizeDelta = new Vector2(360f, 38f);
                Image badgeImg = badgeObj.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(badgeImg,
                    newlyUnlocked ? CartoonUITheme.HotOrange : CartoonUITheme.ArcadeBlue,
                    pill: true, shadowOffsetY: -3f, addInkBorder: true);

                string badgeLabel = newlyUnlocked
                    ? LocalizationManager.TranslateText("NEW HAT UNLOCKED!")
                    : LocalizationManager.TranslateText("STAGE REWARD");
                TextMeshProUGUI badgeTxt = CartoonUITheme.CreateComicText("BadgeText", badgeObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f),
                    badgeLabel, 17f, Color.white, TextAlignmentOptions.Center, true, false);
                badgeTxt.enableWordWrapping = false;
                badgeTxt.enableAutoSizing = true;
                badgeTxt.fontSizeMin = 12f;
                badgeTxt.fontSizeMax = 17f;

                // F-085: Prominent framed Hat Reward Icon right inside the Victory Showcase Plaque!
                GameObject hatIconFrame = new GameObject("VictoryHatIconFrame", typeof(RectTransform));
                hatIconFrame.transform.SetParent(plaque.transform, false);
                RectTransform hiFrRt = hatIconFrame.GetComponent<RectTransform>();
                hiFrRt.anchorMin = new Vector2(0f, 0.5f);
                hiFrRt.anchorMax = new Vector2(0f, 0.5f);
                hiFrRt.pivot = new Vector2(0f, 0.5f);
                hiFrRt.anchoredPosition = new Vector2(28f, -6f);
                hiFrRt.sizeDelta = new Vector2(108f, 108f);
                Image hiFrBg = hatIconFrame.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(hiFrBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

                GameObject hatIconObj = new GameObject("VictoryHatIcon", typeof(RectTransform));
                hatIconObj.transform.SetParent(hatIconFrame.transform, false);
                RectTransform hiRt = hatIconObj.GetComponent<RectTransform>();
                hiRt.anchorMin = new Vector2(0.08f, 0.08f);
                hiRt.anchorMax = new Vector2(0.92f, 0.92f);
                hiRt.offsetMin = Vector2.zero;
                hiRt.offsetMax = Vector2.zero;
                Image hiImg = hatIconObj.AddComponent<Image>();
                hiImg.sprite = HatIconFactory.GetIcon(rewardHat);
                hiImg.preserveAspect = true;
                hiImg.raycastTarget = false;

                // Bold Hat Name + Flavor
                HatDefinition hatDef = CosmeticProgressStore.GetDefinition(rewardHat);
                string hatName = LocalizationManager.TranslateText(hatDef.DisplayName).ToUpperInvariant();
                TextMeshProUGUI hatTitleTxt = CartoonUITheme.CreateComicText("HatName", plaque.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(150f, -104f), new Vector2(-24f, -54f),
                    hatName, 34f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
                hatTitleTxt.enableWordWrapping = false;
                hatTitleTxt.enableAutoSizing = true;
                hatTitleTxt.fontSizeMin = 22f;
                hatTitleTxt.fontSizeMax = 34f;

                // Integrated gleaming EQUIP REWARD HAT button right inside the showcase plaque!
                Button equipBtn = CartoonUITheme.CreateComicButton("CampaignEquipRewardBtn", plaque.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(56f, 14f), new Vector2(380f, 50f),
                    CartoonUITheme.SunGold, LocalizationManager.TranslateText("EQUIP REWARD HAT"), 20f, CartoonUITheme.InkNavy,
                    EquipLastRewardHat, out _, out _equipBtnText, pill: true, shadowY: -4f);

                Transform pBorder = plaque.transform.Find("MB_ComicBorder");
                if (pBorder != null) pBorder.SetAsLastSibling();

                // F-151: Next-stage preview strip so the Campaign loop feels exciting & clear!
                if (!stage.IsFinalLevel)
                {
                    CampaignLevelDefinition nextDef = CampaignEngine.GetLevel(stage.LevelNumber + 1);
                    if (nextDef != null)
                    {
                        string nextUpWord = LocalizationManager.TranslateText("NEXT UP");
                        string nextTitleTr = LocalizationManager.TranslateText(nextDef.Title);
                        TextMeshProUGUI nextPrevTxt = CartoonUITheme.CreateComicText("NextStagePreview", win.transform,
                            new Vector2(0f, 0f), new Vector2(1f, 0f),
                            new Vector2(40f, 162f), new Vector2(-40f, 194f),
                            $"{nextUpWord}:  {LocalizationManager.TranslateText("LV")} {nextDef.LevelNumber} - {nextTitleTr}",
                            20f, CartoonUITheme.ArcadeBlue, TextAlignmentOptions.Center, true, false);
                        nextPrevTxt.enableWordWrapping = false;
                    }
                }

                // 5C. Campaign 6-stage progress pips bar
                BuildCampaignProgressPips(win.transform, clearedCount, stage.LevelNumber, victory: true);

                // 5D. Bottom Navigation Row: CAMPAIGN MAP | REPLAY | NEXT LEVEL / FINISH CAMPAIGN
                Button mapBtn = CartoonUITheme.CreateComicButton("CampaignMapBtn", win.transform,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(36f, 44f), new Vector2(268f, 58f),
                    CartoonUITheme.CreamCard, LocalizationManager.TranslateText("CAMPAIGN MAP"), 20f, CartoonUITheme.InkNavy,
                    ReturnToCampaignMap, out _, out _, pill: true, shadowY: -5f);

                Button replayBtn = CartoonUITheme.CreateComicButton("CampaignReplayBtn", win.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(-40f, 44f), new Vector2(216f, 58f),
                    CartoonUITheme.ArcadeBlue, LocalizationManager.TranslateText("REPLAY"), 20.5f, Color.white,
                    RetryCurrentLevel, out _, out _, pill: true, shadowY: -5f);

                primaryBtnPulseWrapRt = CreatePulseWrapper(win.transform, "PrimaryActionPulseWrap",
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
                    new Vector2(-196f, 73f), new Vector2(320f, 58f));

                Button primaryBtn;
                if (!stage.IsFinalLevel)
                {
                    primaryBtn = CartoonUITheme.CreateComicButton("CampaignNextLevelBtn", primaryBtnPulseWrapRt,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(320f, 58f),
                        CartoonUITheme.Emerald, LocalizationManager.TranslateText("NEXT LEVEL  >"), 22.5f, Color.white,
                        GoToNextCampaignLevel, out _, out _, pill: true, shadowY: -5f);
                }
                else
                {
                    primaryBtn = CartoonUITheme.CreateComicButton("CampaignFinishBtn", primaryBtnPulseWrapRt,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(320f, 58f),
                        CartoonUITheme.SunGold, LocalizationManager.TranslateText("FINISH CAMPAIGN"), 21.5f, CartoonUITheme.InkNavy,
                        ReturnToCampaignMap, out _, out _, pill: true, shadowY: -5f);
                }

                _modalActionButtons.Add(mapBtn);
                _modalActionButtons.Add(replayBtn);
                _modalActionButtons.Add(primaryBtn);
                _modalActionButtons.Add(equipBtn);
                _focusedActionIndex = 2; // Pre-focus NEXT LEVEL / FINISH CAMPAIGN!
            }
            else
            {
                // 6A. Dramatic Comic Starburst Impact Emblem ("WRECKED!!" or "OUTRACED!")
                GameObject emblemObj = new GameObject("CampaignDefeatEmblem");
                emblemObj.transform.SetParent(win.transform, false);
                emblemRt = emblemObj.AddComponent<RectTransform>();
                emblemRt.anchorMin = new Vector2(0.5f, 1f);
                emblemRt.anchorMax = new Vector2(0.5f, 1f);
                emblemRt.pivot = new Vector2(0.5f, 0.5f);
                emblemRt.anchoredPosition = new Vector2(0f, -104f);
                emblemRt.sizeDelta = new Vector2(364f, 122f);
                Image emImg = emblemObj.AddComponent<Image>();
                emImg.sprite = CampaignResultAssets.JaggedBurstSprite;
                emImg.color = knockedOut ? CartoonUITheme.HotOrange : CartoonUITheme.SunGold;
                emImg.raycastTarget = false;
                Shadow emSh = emblemObj.AddComponent<Shadow>();
                emSh.effectColor = CartoonUITheme.InkShadow;
                emSh.effectDistance = new Vector2(0f, -6f);

                string stampText = knockedOut
                    ? LocalizationManager.TranslateText("WRECKED!!")
                    : LocalizationManager.TranslateText("OUTRACED!");
                TextMeshProUGUI emTxt = CartoonUITheme.CreateComicText("EmblemText", emblemObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(54f, 20f), new Vector2(-54f, -20f),
                    stampText, 24f, knockedOut ? Color.white : CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, true);
                emTxt.enableWordWrapping = false;
                emTxt.enableAutoSizing = true;
                emTxt.fontSizeMin = 14f;
                emTxt.fontSizeMax = 24f;

                // 6B. Stage Info + F-151 Attempt/Stats Pill + Crisp Retry Card
                GameObject failStatsPill = new GameObject("CampaignFailStatsPill", typeof(RectTransform));
                failStatsPill.transform.SetParent(win.transform, false);
                RectTransform fspRt = failStatsPill.GetComponent<RectTransform>();
                fspRt.anchorMin = new Vector2(0.5f, 1f);
                fspRt.anchorMax = new Vector2(0.5f, 1f);
                fspRt.pivot = new Vector2(0.5f, 1f);
                fspRt.anchoredPosition = new Vector2(0f, -172f);
                fspRt.sizeDelta = new Vector2(620f, 36f);
                Image fspBg = failStatsPill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(fspBg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: -2f, addInkBorder: true, borderColor: CartoonUITheme.HotCrimson);
                TextMeshProUGUI fspTxt = CartoonUITheme.CreateComicText("FailStatsText", failStatsPill.transform,
                    Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                    $"{attemptWord} #{_trackedAttemptCount}   |   {timeWord}: {timeFormatted}   |   KOs: {_stagePlayerKOs}",
                    18.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
                fspTxt.enableWordWrapping = false;

                GameObject infoBox = new GameObject("DefeatInfoPanel");
                infoBox.transform.SetParent(win.transform, false);
                RectTransform iRt = infoBox.AddComponent<RectTransform>();
                iRt.anchorMin = new Vector2(0.5f, 0.5f);
                iRt.anchorMax = new Vector2(0.5f, 0.5f);
                iRt.pivot = new Vector2(0.5f, 0.5f);
                iRt.anchoredPosition = new Vector2(0f, -34f);
                iRt.sizeDelta = new Vector2(746f, 128f);
                Image iBg = infoBox.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(iBg, CartoonUITheme.NavyPanelMid, pill: false, shadowOffsetY: -5f, addInkBorder: true, borderColor: CartoonUITheme.HotCrimson);

                string failReason = stage.Mode == MatchMode.Scrap && !string.IsNullOrEmpty(_scrapDefeatReasonKey)
                    ? LocalizationManager.Get(_scrapDefeatReasonKey, LocalizationManager.TranslateText("You were knocked out! Retry the level to claim the hat."))
                    : (knockedOut
                        ? LocalizationManager.TranslateText("You were knocked out! Retry the level to claim the hat.")
                        : LocalizationManager.TranslateText("A rival won the level! Retry to advance."));
                string pepLine = LocalizationManager.TranslateText("SHAKE IT OFF AND HIT RETRY!");
                string bodyText =
                    $"<color=#FFD02E>{LocalizationManager.TranslateText("LV")} {stage.LevelNumber}: {stageTitleTr}</color>\n" +
                    $"{failReason}\n<size=18><color=#FF9E64>{pepLine}</color></size>";

                TextMeshProUGUI bodyTmp = CartoonUITheme.CreateComicText("BodyText", infoBox.transform,
                    Vector2.zero, Vector2.one, new Vector2(28f, 12f), new Vector2(-28f, -12f),
                    bodyText, 21f, CartoonUITheme.CreamCard, TextAlignmentOptions.Center, true, false);
                bodyTmp.enableWordWrapping = true;
                bodyTmp.enableAutoSizing = true;
                bodyTmp.fontSizeMin = 15f;
                bodyTmp.fontSizeMax = 21f;
                bodyTmp.lineSpacing = 10f;

                Transform iBorder = infoBox.transform.Find("MB_ComicBorder");
                if (iBorder != null) iBorder.SetAsLastSibling();

                // 6C. Campaign 6-stage progress pips bar
                BuildCampaignProgressPips(win.transform, clearedCount, stage.LevelNumber, victory: false);

                // 6D. Bottom Navigation Row: CAMPAIGN MAP | Pulsing RETRY LEVEL!
                Button failMapBtn = CartoonUITheme.CreateComicButton("CampaignMapBtn", win.transform,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(44f, 58f), new Vector2(320f, 58f),
                    CartoonUITheme.CreamCard, LocalizationManager.TranslateText("CAMPAIGN MAP"), 21f, CartoonUITheme.InkNavy,
                    ReturnToCampaignMap, out _, out _, pill: true, shadowY: -5f);

                primaryBtnPulseWrapRt = CreatePulseWrapper(win.transform, "PrimaryActionPulseWrap",
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
                    new Vector2(-224f, 87f), new Vector2(360f, 58f));

                Button retryBtn = CartoonUITheme.CreateComicButton("CampaignRetryBtn", primaryBtnPulseWrapRt,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(360f, 58f),
                    CartoonUITheme.Emerald, LocalizationManager.TranslateText("RETRY LEVEL"), 24f, Color.white,
                    RetryCurrentLevel, out _, out _, pill: true, shadowY: -5f);

                _modalActionButtons.Add(failMapBtn);
                _modalActionButtons.Add(retryBtn);
                _focusedActionIndex = 1; // Pre-focus RETRY LEVEL!
            }

            // Crisp gamepad/keyboard controls hint cleanly tucked ABOVE the bottom hazard trim!
            TextMeshProUGUI hintTxt = CartoonUITheme.CreateComicText("ResultControlsHint", win.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(28f, victory ? 12f : 24f), new Vector2(-28f, victory ? 40f : 52f),
                LocalizationManager.TranslateText("D-PAD / ARROWS: Move  |  A / ENTER: Select  |  B / ESC: Map"),
                17f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            hintTxt.enableWordWrapping = false;
            hintTxt.enableAutoSizing = true;
            hintTxt.fontSizeMin = 13f;
            hintTxt.fontSizeMax = 17f;

            RefreshResultFocusVisuals();

            Transform wBorder = win.transform.Find("MB_ComicBorder");
            if (wBorder != null) wBorder.SetAsLastSibling();
            ribbon.transform.SetAsLastSibling();

            // 7. Full-Screen Impact / Celebration Flash Overlay (on top, fades rapidly)
            GameObject flashObj = new GameObject("CampaignFlashOverlay");
            flashObj.transform.SetParent(_resultModal.transform, false);
            RectTransform fRt = flashObj.AddComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            Image flashImg = flashObj.AddComponent<Image>();
            flashImg.color = victory
                ? new Color(1.00f, 0.94f, 0.65f, 0.40f)
                : new Color(1.00f, 0.22f, 0.20f, 0.36f);
            flashImg.raycastTarget = false;

            // 8. Drive unscaled-time celebration/defeat choreography + procedural fanfare/trombone SFX!
            _activeAnimator = _resultModal.AddComponent<CampaignResultPopupAnimator>();
            _activeAnimator.Initialize(
                victory,
                grandFinale,
                bdImg,
                flashImg,
                wRt,
                rRt,
                sunburstRt,
                emblemRt,
                rewardPlaqueRt,
                rewardGlowImg,
                primaryBtnPulseWrapRt,
                starRects,
                particleLayerRt,
                hazardTopRt,
                hazardBotRt);
        }

        private static RectTransform CreatePulseWrapper(
            Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 size)
        {
            GameObject wrap = new GameObject(name);
            wrap.transform.SetParent(parent, false);
            RectTransform rt = wrap.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform BuildHazardTrimStrip(Transform cardTransform, string name, bool topEdge)
        {
            GameObject maskObj = new GameObject(name + "_Mask");
            maskObj.transform.SetParent(cardTransform, false);
            RectTransform mRt = maskObj.AddComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0f, topEdge ? 1f : 0f);
            mRt.anchorMax = new Vector2(1f, topEdge ? 1f : 0f);
            mRt.pivot = new Vector2(0.5f, topEdge ? 1f : 0f);
            mRt.anchoredPosition = new Vector2(0f, topEdge ? -12f : 8f);
            mRt.sizeDelta = new Vector2(-28f, 14f);
            maskObj.AddComponent<RectMask2D>();

            GameObject stripObj = new GameObject(name);
            stripObj.transform.SetParent(maskObj.transform, false);
            RectTransform sRt = stripObj.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.5f, 0.5f);
            sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.sizeDelta = new Vector2(980f, 14f);
            Image sImg = stripObj.AddComponent<Image>();
            sImg.sprite = CartoonUITheme.HazardStripeSprite;
            sImg.type = Image.Type.Tiled;
            sImg.color = new Color(1f, 0.78f, 0.16f, 0.78f);
            sImg.raycastTarget = false;
            return sRt;
        }

        private static void BuildCampaignProgressPips(Transform cardTransform, int clearedCount, int currentLevel, bool victory)
        {
            GameObject row = new GameObject("CampaignProgressPips");
            row.transform.SetParent(cardTransform, false);
            RectTransform rRt = row.AddComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 0f);
            rRt.anchorMax = new Vector2(0.5f, 0f);
            rRt.pivot = new Vector2(0.5f, 0f);
            rRt.anchoredPosition = new Vector2(0f, victory ? 120f : 128f);
            rRt.sizeDelta = new Vector2(520f, 34f);

            float spacing = CampaignEngine.TotalLevels > 7 ? 52f : 68f;
            float startX = -((CampaignEngine.TotalLevels - 1) * spacing * 0.5f);
            for (int lv = 1; lv <= CampaignEngine.TotalLevels; lv++)
            {
                bool isCleared = lv <= clearedCount;
                bool isCurrent = lv == currentLevel;
                GameObject pip = new GameObject($"StagePip_{lv}");
                pip.transform.SetParent(row.transform, false);
                RectTransform pRt = pip.AddComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.5f, 0.5f);
                pRt.anchorMax = new Vector2(0.5f, 0.5f);
                pRt.anchoredPosition = new Vector2(startX + (lv - 1) * spacing, 0f);
                pRt.sizeDelta = isCurrent ? new Vector2(42f, 32f) : new Vector2(36f, 28f);

                Image pImg = pip.AddComponent<Image>();
                Color pipCol;
                if (isCleared)
                    pipCol = (lv == CampaignEngine.TotalLevels) ? CartoonUITheme.SunGold : CartoonUITheme.Emerald;
                else if (isCurrent && !victory)
                    pipCol = CartoonUITheme.HotCrimson;
                else
                    pipCol = new Color(0.22f, 0.27f, 0.40f, 1f);

                CartoonUITheme.StyleComicBox(pImg, pipCol, pill: true, shadowOffsetY: -2f, addInkBorder: true,
                    borderColor: isCurrent ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy);

                Color txtCol = (isCleared && lv == CampaignEngine.TotalLevels) ? CartoonUITheme.InkNavy : Color.white;
                CartoonUITheme.CreateComicText("Num", pip.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    lv.ToString(), 15f, txtCol, TextAlignmentOptions.Center, true, false);
            }
        }

        public void EquipLastRewardHat()
        {
            if (LastRewardHat == HatId.None) return;
            if (CosmeticProgressStore.Shared.SetEquippedHat(0, LastRewardHat))
            {
                if (_equipBtnText != null)
                    _equipBtnText.text = LocalizationManager.TranslateText("EQUIPPED!");
                if (_activeAnimator != null)
                    _activeAnimator.PlayEquipChime();
                else if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Click_SFX");
            }
        }

        public void RetryCurrentLevel()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            int lv = CampaignSession.CurrentLevelNumber;
            if (_trackedAttemptLevel == lv) _trackedAttemptCount++;
            else { _trackedAttemptLevel = lv; _trackedAttemptCount = 1; }
            CleanupPlayersAndReloadLevel(lv);
        }

        public void GoToNextCampaignLevel()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            int nextLv = Mathf.Clamp(CampaignSession.CurrentLevelNumber + 1, 1, CampaignEngine.TotalLevels);
            _trackedAttemptLevel = nextLv;
            _trackedAttemptCount = 1;
            CleanupPlayersAndReloadLevel(nextLv);
        }

        private static int ResolvePlayer1RemainingLives()
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            Transform p0 = pm != null ? pm.GetPlayer(0) : null;
            PlayerVehicleScript pv = p0 != null ? p0.GetComponent<PlayerVehicleScript>() : null;
            return pv != null ? Mathf.Clamp(pv.lifes, 0, 3) : 0;
        }

        public void ReturnToCampaignMap()
        {
            if (_transitioning) return;
            _transitioning = true;
            Time.timeScale = 1f;
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");

            CampaignSession.ExitCampaign(openCampaignModalNext: true);

            GameObject sm = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = sm != null ? sm.GetComponent<LoadSceneManager>() : null;
            if (lsm != null)
            {
                // LoadSceneManager.ChangeSceneCoroutine cleanly untags, unsubscribes, deactivates,
                // and destroys PlayersManager after the fade completes (zero mid-fade MissingReferenceExceptions).
                lsm.ChangeScene("Menu");
            }
            else
            {
                DestroyAllPlayersManagersSafely();
                SceneManager.LoadScene("Menu");
            }
        }

        private void CleanupPlayersAndReloadLevel(int levelNumber)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");

            // F-151: Show retro stage-intro curtain across the Lobby setup hop so there is zero jarring Lobby flash!
            CampaignTransitionCurtain.ShowForStage(levelNumber);
            CampaignSession.PrepareLevel(levelNumber, pendingAutoLaunch: true);

            GameObject sm = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = sm != null ? sm.GetComponent<LoadSceneManager>() : null;
            if (lsm != null)
            {
                lsm.ChangeScene("Current Building Scene");
            }
            else
            {
                DestroyAllPlayersManagersSafely();
                SceneManager.LoadScene("Current Building Scene");
            }
        }

        private static void DestroyAllPlayersManagersSafely()
        {
            GameObject[] oldManagers = GameObject.FindGameObjectsWithTag("PlayersManager");
            for (int m = 0; m < oldManagers.Length; m++)
            {
                GameObject pmObj = oldManagers[m];
                if (pmObj == null) continue;
                pmObj.tag = "Untagged";
                for (int i = 0; i < pmObj.transform.childCount; i++)
                {
                    PlayerData pd = pmObj.transform.GetChild(i).GetComponent<PlayerData>();
                    if (pd != null) SceneManager.sceneLoaded -= pd.OnSceneLoaded;
                }
                PlayersManager pmComp = pmObj.GetComponent<PlayersManager>();
                if (pmComp != null) SceneManager.sceneLoaded -= pmComp.OnSceneLoaded;
                pmObj.SetActive(false);
                Destroy(pmObj);
            }
        }
    }
}
