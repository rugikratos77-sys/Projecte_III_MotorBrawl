using System.Collections.Generic;
using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// Tracks eliminations and match completions inside the arena, saves unlocked hats
    /// locally via CosmeticProgressStore, and displays an unlock notification toast.
    /// </summary>
    public class CosmeticProgressionTracker : MonoBehaviour
    {
        private int _matchEliminations;
        private bool _roundRecorded;
        private GameObject _toastCanvasObj;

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

        private void Start()
        {
            // Ensure all cars entering the arena have their equipped hats mounted
            // In online matches, preserve authoritative LobbyState hats (do not overwrite with local PlayerPrefs!)
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnline = onlineNet != null && onlineNet.IsOnlineSessionActive;

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
            {
                PlayersManager pm = pmObj.GetComponent<PlayersManager>();
                if (pm != null && pm.players != null)
                {
                    for (int i = 0; i < Mathf.Min(4, pm.players.Length); i++)
                    {
                        Transform p = pm.GetPlayer(i);
                        if (p == null) continue;
                        CarHatAttachment hat = p.GetComponent<CarHatAttachment>();
                        if (hat == null) hat = p.gameObject.AddComponent<CarHatAttachment>();
                        HatId targetHat = isOnline && onlineNet.LobbyState != null && i < onlineNet.LobbyState.Slots.Length
                            ? onlineNet.LobbyState.Slots[i].Hat
                            : CosmeticProgressStore.Shared.GetEquippedHat(i);
                        if (hat.CurrentHat != targetHat)
                            hat.EquipHat(targetHat);
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (_toastCanvasObj != null) Destroy(_toastCanvasObj);
        }

        public void HandlePlayerEliminated(int eliminatedPlayerId)
        {
            // Only credit KOs when a rival is eliminated (never credit a lone human player dying to themselves).
            if (!ShouldCreditElimination(eliminatedPlayerId))
                return;

            _matchEliminations++;
            List<HatId> unlocked = CosmeticProgressStore.Shared.RecordEliminations(1);
            if (unlocked.Count > 0)
            {
                ShowUnlockToast(unlocked);
            }
        }

        private static bool ShouldCreditElimination(int eliminatedPlayerId)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj == null) return true;
            PlayersManager pm = pmObj.GetComponent<PlayersManager>();
            if (pm == null || pm.players == null) return true;

            int activeCount = Mathf.Clamp(pm.numOfPlayers, 0, pm.players.Length);
            if (activeCount <= 1) return false;

            int humanCount = 0;
            bool eliminatedIsAi = false;
            for (int i = 0; i < pm.players.Length; i++)
            {
                Transform p = pm.GetPlayer(i);
                if (p == null) continue;
                bool isSlotActive = pm.IsSlotActiveForCurrentSession(i);
                if (!isSlotActive && i != eliminatedPlayerId) continue;
                PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
                bool isAi = v != null && v.iaEnabled;
                if (!isAi) humanCount++;
                if (i == eliminatedPlayerId) eliminatedIsAi = isAi;
            }

            // In 1-human vs AI matches, only count AI rivals being eliminated; in multi-human matches any KO counts.
            return eliminatedIsAi || humanCount >= 2;
        }

        public void HandleRoundFinished(int winnerPlayerId)
        {
            if (_roundRecorded) return;
            _roundRecorded = true;

            bool humanWon = true;
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
            {
                PlayersManager pm = pmObj.GetComponent<PlayersManager>();
                if (pm != null && pm.players != null && winnerPlayerId >= 0 && winnerPlayerId < pm.players.Length)
                {
                    Transform winner = pm.GetPlayer(winnerPlayerId);
                    if (winner != null)
                    {
                        PlayerVehicleScript v = winner.GetComponent<PlayerVehicleScript>();
                        if (v != null && v.iaEnabled)
                            humanWon = false;
                    }
                }
            }

            List<HatId> unlocked = CosmeticProgressStore.Shared.RecordMatchResult(humanWon, 0);
            if (unlocked.Count > 0)
            {
                ShowUnlockToast(unlocked);
            }
        }

        private void ShowUnlockToast(List<HatId> unlockedHats)
        {
            if (unlockedHats == null || unlockedHats.Count == 0) return;
            if (_toastCanvasObj != null) Destroy(_toastCanvasObj);

            var names = new List<string>();
            foreach (HatId id in unlockedHats)
                names.Add(CosmeticProgressStore.GetDefinition(id).DisplayName.ToUpperInvariant());

            _toastCanvasObj = new GameObject("HatUnlockToastCanvas");
            Canvas canvas = _toastCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;
            CanvasScaler scaler = _toastCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject panel = new GameObject("UnlockToast");
            panel.transform.SetParent(_toastCanvasObj.transform, false);
            RectTransform rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 44f);
            rt.sizeDelta = new Vector2(680f, 88f);

            CanvasGroup cg = panel.AddComponent<CanvasGroup>();
            cg.alpha = 0f;

            Image bg = panel.AddComponent<Image>();
            bg.raycastTarget = false;
            MotorBrawl.Visuals.CartoonUITheme.StyleComicBox(
                bg, MotorBrawl.Visuals.CartoonUITheme.NavyPanel, pill: true,
                shadowOffsetY: -6f, addInkBorder: true, borderColor: MotorBrawl.Visuals.CartoonUITheme.SunGold);

            // F-085: Framed Hat Icon medallion on the left side of the in-game unlock toast
            GameObject iconFrame = new GameObject("ToastHatIconFrame", typeof(RectTransform));
            iconFrame.transform.SetParent(panel.transform, false);
            RectTransform ifRt = iconFrame.GetComponent<RectTransform>();
            ifRt.anchorMin = new Vector2(0f, 0.5f);
            ifRt.anchorMax = new Vector2(0f, 0.5f);
            ifRt.pivot = new Vector2(0f, 0.5f);
            ifRt.anchoredPosition = new Vector2(14f, 0f);
            ifRt.sizeDelta = new Vector2(64f, 64f);
            Image ifBg = iconFrame.AddComponent<Image>();
            ifBg.raycastTarget = false;
            MotorBrawl.Visuals.CartoonUITheme.StyleComicCircle(ifBg, MotorBrawl.Visuals.CartoonUITheme.CreamCard, -3f, true, MotorBrawl.Visuals.CartoonUITheme.SunGold);

            GameObject iconObj = new GameObject("ToastHatIcon", typeof(RectTransform));
            iconObj.transform.SetParent(iconFrame.transform, false);
            RectTransform icRt = iconObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.10f, 0.10f);
            icRt.anchorMax = new Vector2(0.90f, 0.90f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;
            Image icImg = iconObj.AddComponent<Image>();
            icImg.sprite = HatIconFactory.GetIcon(unlockedHats[unlockedHats.Count - 1]);
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            TextMeshProUGUI tmp = MotorBrawl.Visuals.CartoonUITheme.CreateComicText(
                "Text", panel.transform,
                Vector2.zero, Vector2.one, new Vector2(92f, 6f), new Vector2(-24f, -6f),
                "NEW HAT UNLOCKED: " + string.Join(", ", names) + "!",
                23f, MotorBrawl.Visuals.CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: true);
            tmp.enableWordWrapping = false;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 15f;
            tmp.fontSizeMax = 23f;

            Transform border = panel.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();

            // F-091: Smooth fade-in, playful pulse, and smooth fade-out before destroying
            UnlockToastAnimator anim = _toastCanvasObj.AddComponent<UnlockToastAnimator>();
            anim.Initialize(cg, rt, ifRt, 44f, 4.4f);
        }
    }

    /// <summary>
    /// F-091: Drives smooth fade-in (slide + spring pop), lively icon bounce, and smooth fade-out on in-game unlock toasts.
    /// </summary>
    public sealed class UnlockToastAnimator : MonoBehaviour
    {
        private CanvasGroup _cg;
        private RectTransform _panelRt;
        private RectTransform _iconRt;
        private float _baseY;
        private float _duration;
        private float _elapsed;

        public void Initialize(CanvasGroup cg, RectTransform panelRt, RectTransform iconRt, float baseY, float duration)
        {
            _cg = cg;
            _panelRt = panelRt;
            _iconRt = iconRt;
            _baseY = baseY;
            _duration = Mathf.Max(1.5f, duration);
            _elapsed = 0f;
            if (_cg != null) _cg.alpha = 0f;
            if (_panelRt != null)
            {
                _panelRt.anchoredPosition = new Vector2(0f, _baseY - 34f);
                _panelRt.localScale = Vector3.one * 0.84f;
            }
        }

        private void Update()
        {
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= _duration)
            {
                Destroy(gameObject);
                return;
            }

            const float fadeInDur = 0.30f;
            const float fadeOutDur = 0.55f;
            float fadeIn = Mathf.Clamp01(_elapsed / fadeInDur);
            float easeIn = 1f - Mathf.Pow(1f - fadeIn, 3f);
            float remaining = _duration - _elapsed;
            float fadeOut = remaining < fadeOutDur ? Mathf.Clamp01(remaining / fadeOutDur) : 1f;
            float easeOut = fadeOut * fadeOut;

            if (_cg != null)
                _cg.alpha = Mathf.Min(easeIn, easeOut);

            if (_panelRt != null)
            {
                float popScale = fadeIn < 0.72f
                    ? Mathf.Lerp(0.84f, 1.05f, fadeIn / 0.72f)
                    : Mathf.Lerp(1.05f, 1.0f, (fadeIn - 0.72f) / 0.28f);
                float exitLift = remaining < fadeOutDur ? (1f - easeOut) * 24f : 0f;
                float exitScale = remaining < fadeOutDur ? Mathf.Lerp(0.93f, 1f, easeOut) : 1f;
                _panelRt.anchoredPosition = new Vector2(0f, _baseY - 34f * (1f - easeIn) + exitLift);
                _panelRt.localScale = Vector3.one * (popScale * exitScale);
            }

            if (_iconRt != null)
            {
                float s = 1f + Mathf.Sin(_elapsed * 5.2f) * 0.06f;
                float r = Mathf.Sin(_elapsed * 3.4f) * 6f;
                _iconRt.localScale = Vector3.one * s;
                _iconRt.localRotation = Quaternion.Euler(0f, 0f, r);
            }
        }
    }
}
