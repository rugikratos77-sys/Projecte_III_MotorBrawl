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
            for (int i = 0; i < activeCount; i++)
            {
                Transform p = pm.GetPlayer(i);
                if (p == null) continue;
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
                if (pm != null && winnerPlayerId >= 0 && winnerPlayerId < pm.players.Length)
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
            if (_toastCanvasObj != null) Destroy(_toastCanvasObj);

            var names = new List<string>();
            foreach (HatId id in unlockedHats)
                names.Add(CosmeticProgressStore.GetDefinition(id).DisplayName);

            _toastCanvasObj = new GameObject("HatUnlockToastCanvas");
            Canvas canvas = _toastCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 25;
            CanvasScaler scaler = _toastCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            GameObject panel = new GameObject("UnlockToast");
            panel.transform.SetParent(_toastCanvasObj.transform, false);
            RectTransform rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 44f);
            rt.sizeDelta = new Vector2(620f, 76f);

            Image bg = panel.AddComponent<Image>();
            bg.color = new Color(0.10f, 0.24f, 0.14f, 0.94f);

            GameObject txtObj = new GameObject("Text");
            txtObj.transform.SetParent(panel.transform, false);
            RectTransform tRt = txtObj.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(16f, 6f);
            tRt.offsetMax = new Vector2(-16f, -6f);

            TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 24f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(1f, 0.92f, 0.35f, 1f);
            tmp.text = "NEW HAT UNLOCKED: " + string.Join(", ", names) + "!";
        }
    }
}
