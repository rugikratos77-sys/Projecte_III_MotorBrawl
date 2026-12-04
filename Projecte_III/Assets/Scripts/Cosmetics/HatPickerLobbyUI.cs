using System.Collections.Generic;
using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// Adds a per-player Hat Picker directly to Current Building Scene (the player/color selection screen),
    /// plus a bottom progress bar and unlock gallery modal showing how to unlock every hat.
    /// </summary>
    public class HatPickerLobbyUI : MonoBehaviour
    {
        private PlayersManager _playersManager;
        private GameObject _canvasObj;
        private readonly TextMeshProUGUI[] _hatLabels = new TextMeshProUGUI[4];
        private readonly CarHatAttachment[] _carHats = new CarHatAttachment[4];
        private TextMeshProUGUI _statsFooterText;
        private GameObject _galleryModal;
        private TextMeshProUGUI _galleryListText;

        private void Start()
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
                _playersManager = pmObj.GetComponent<PlayersManager>();

            AttachHatsToAllPlayers();
            BuildUI();
            RefreshUI();
            CosmeticProgressStore.Shared.OnProgressChanged += RefreshUI;
        }

        private void OnDestroy()
        {
            CosmeticProgressStore.Shared.OnProgressChanged -= RefreshUI;
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void AttachHatsToAllPlayers()
        {
            if (_playersManager == null || _playersManager.players == null) return;
            for (int i = 0; i < Mathf.Min(4, _playersManager.players.Length); i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;
                CarHatAttachment hat = p.GetComponent<CarHatAttachment>() ?? p.gameObject.AddComponent<CarHatAttachment>();
                _carHats[i] = hat;
                hat.EquipHat(CosmeticProgressStore.Shared.GetEquippedHat(i));
            }
        }

        public void CycleHatForPlayer(int playerIndex, int direction)
        {
            HatId nextHat = CosmeticProgressStore.Shared.CycleEquippedHat(playerIndex, direction);
            if (playerIndex >= 0 && playerIndex < _carHats.Length && _carHats[playerIndex] != null)
            {
                _carHats[playerIndex].EquipHat(nextHat);
            }
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
            RefreshUI();
        }

        public void ToggleGalleryModal()
        {
            if (_galleryModal == null) return;
            _galleryModal.SetActive(!_galleryModal.activeSelf);
            if (_galleryModal.activeSelf)
                RefreshGalleryText();
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        private void BuildUI()
        {
            _canvasObj = new GameObject("HatPickerLobbyCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _canvasObj.AddComponent<GraphicRaycaster>();

            // 4 quadrant positions matching the 4 player bays in Current Building Scene
            Vector2[] anchors =
            {
                new Vector2(0.25f, 0.56f), // P1 top-left
                new Vector2(0.75f, 0.56f), // P2 top-right
                new Vector2(0.25f, 0.08f), // P3 bottom-left
                new Vector2(0.75f, 0.08f)  // P4 bottom-right
            };

            for (int i = 0; i < 4; i++)
            {
                int playerIdx = i;
                GameObject bar = new GameObject($"HatPicker_P{i + 1}");
                bar.transform.SetParent(_canvasObj.transform, false);
                RectTransform barRt = bar.AddComponent<RectTransform>();
                barRt.anchorMin = anchors[i];
                barRt.anchorMax = anchors[i];
                barRt.pivot = new Vector2(0.5f, 0.5f);
                barRt.anchoredPosition = Vector2.zero;
                barRt.sizeDelta = new Vector2(310f, 44f);

                Image barBg = bar.AddComponent<Image>();
                barBg.color = new Color(0.08f, 0.10f, 0.15f, 0.82f);

                CreateArrowButton("PrevHatBtn", bar.transform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), "<", () => CycleHatForPlayer(playerIdx, -1));
                CreateArrowButton("NextHatBtn", bar.transform, new Vector2(1f, 0.5f), new Vector2(-26f, 0f), ">", () => CycleHatForPlayer(playerIdx, 1));

                GameObject lblObj = new GameObject("HatNameLabel");
                lblObj.transform.SetParent(bar.transform, false);
                RectTransform lblRt = lblObj.AddComponent<RectTransform>();
                lblRt.anchorMin = new Vector2(0f, 0f);
                lblRt.anchorMax = new Vector2(1f, 1f);
                lblRt.offsetMin = new Vector2(52f, 2f);
                lblRt.offsetMax = new Vector2(-52f, -2f);
                TextMeshProUGUI lbl = lblObj.AddComponent<TextMeshProUGUI>();
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.fontSize = 18f;
                lbl.fontStyle = FontStyles.Bold;
                lbl.color = new Color(1f, 0.92f, 0.45f, 1f);
                _hatLabels[i] = lbl;
            }

            // Bottom-center progression pill + Unlocks Gallery button
            GameObject footer = new GameObject("CosmeticsFooter");
            footer.transform.SetParent(_canvasObj.transform, false);
            RectTransform fRt = footer.AddComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0f);
            fRt.anchorMax = new Vector2(0.5f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0f, 8f);
            fRt.sizeDelta = new Vector2(680f, 38f);
            Image fBg = footer.AddComponent<Image>();
            fBg.color = new Color(0.07f, 0.08f, 0.12f, 0.88f);

            GameObject statsObj = new GameObject("StatsText");
            statsObj.transform.SetParent(footer.transform, false);
            RectTransform sRt = statsObj.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0.75f, 1f);
            sRt.offsetMin = new Vector2(14f, 0f);
            sRt.offsetMax = new Vector2(-6f, 0f);
            _statsFooterText = statsObj.AddComponent<TextMeshProUGUI>();
            _statsFooterText.alignment = TextAlignmentOptions.MidlineLeft;
            _statsFooterText.fontSize = 16f;
            _statsFooterText.color = new Color(0.88f, 0.92f, 0.98f, 1f);

            GameObject galleryBtnObj = new GameObject("HatsGalleryButton");
            galleryBtnObj.transform.SetParent(footer.transform, false);
            RectTransform gRt = galleryBtnObj.AddComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0.76f, 0.1f);
            gRt.anchorMax = new Vector2(0.99f, 0.9f);
            gRt.offsetMin = Vector2.zero;
            gRt.offsetMax = Vector2.zero;
            Image gBg = galleryBtnObj.AddComponent<Image>();
            gBg.color = new Color(0.24f, 0.50f, 0.85f, 0.95f);
            Button gBtn = galleryBtnObj.AddComponent<Button>();
            gBtn.targetGraphic = gBg;
            gBtn.onClick.AddListener(ToggleGalleryModal);

            GameObject gTxtObj = new GameObject("Label");
            gTxtObj.transform.SetParent(galleryBtnObj.transform, false);
            RectTransform gtRt = gTxtObj.AddComponent<RectTransform>();
            gtRt.anchorMin = Vector2.zero;
            gtRt.anchorMax = Vector2.one;
            gtRt.offsetMin = Vector2.zero;
            gtRt.offsetMax = Vector2.zero;
            TextMeshProUGUI gTxt = gTxtObj.AddComponent<TextMeshProUGUI>();
            gTxt.alignment = TextAlignmentOptions.Center;
            gTxt.fontSize = 15f;
            gTxt.fontStyle = FontStyles.Bold;
            gTxt.color = Color.white;
            gTxt.text = "HATS & UNLOCKS";

            BuildGalleryModal();
        }

        private void BuildGalleryModal()
        {
            _galleryModal = new GameObject("HatsGalleryModal");
            _galleryModal.transform.SetParent(_canvasObj.transform, false);
            RectTransform mRt = _galleryModal.AddComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0.5f, 0.5f);
            mRt.anchorMax = new Vector2(0.5f, 0.5f);
            mRt.pivot = new Vector2(0.5f, 0.5f);
            mRt.sizeDelta = new Vector2(640f, 440f);
            Image mBg = _galleryModal.AddComponent<Image>();
            mBg.color = new Color(0.07f, 0.08f, 0.13f, 0.96f);

            GameObject titleObj = new GameObject("Title");
            titleObj.transform.SetParent(_galleryModal.transform, false);
            RectTransform tRt = titleObj.AddComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -14f);
            tRt.sizeDelta = new Vector2(-32f, 36f);
            TextMeshProUGUI title = titleObj.AddComponent<TextMeshProUGUI>();
            title.alignment = TextAlignmentOptions.Center;
            title.fontSize = 24f;
            title.fontStyle = FontStyles.Bold;
            title.color = new Color(1f, 0.85f, 0.25f, 1f);
            title.text = "COSMETIC HATS & UNLOCKS";

            GameObject listObj = new GameObject("UnlockList");
            listObj.transform.SetParent(_galleryModal.transform, false);
            RectTransform lRt = listObj.AddComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(1f, 1f);
            lRt.offsetMin = new Vector2(28f, 66f);
            lRt.offsetMax = new Vector2(-28f, -58f);
            _galleryListText = listObj.AddComponent<TextMeshProUGUI>();
            _galleryListText.alignment = TextAlignmentOptions.TopLeft;
            _galleryListText.fontSize = 20f;
            _galleryListText.color = Color.white;

            GameObject closeObj = new GameObject("CloseButton");
            closeObj.transform.SetParent(_galleryModal.transform, false);
            RectTransform cRt = closeObj.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0f);
            cRt.anchorMax = new Vector2(0.5f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.anchoredPosition = new Vector2(0f, 14f);
            cRt.sizeDelta = new Vector2(180f, 40f);
            Image cBg = closeObj.AddComponent<Image>();
            cBg.color = new Color(0.8f, 0.22f, 0.22f, 0.95f);
            Button cBtn = closeObj.AddComponent<Button>();
            cBtn.targetGraphic = cBg;
            cBtn.onClick.AddListener(ToggleGalleryModal);

            GameObject ctObj = new GameObject("Label");
            ctObj.transform.SetParent(closeObj.transform, false);
            RectTransform ctRt = ctObj.AddComponent<RectTransform>();
            ctRt.anchorMin = Vector2.zero;
            ctRt.anchorMax = Vector2.one;
            ctRt.offsetMin = Vector2.zero;
            ctRt.offsetMax = Vector2.zero;
            TextMeshProUGUI ct = ctObj.AddComponent<TextMeshProUGUI>();
            ct.alignment = TextAlignmentOptions.Center;
            ct.fontSize = 18f;
            ct.fontStyle = FontStyles.Bold;
            ct.color = Color.white;
            ct.text = "CLOSE";

            _galleryModal.SetActive(false);
        }

        private static void CreateArrowButton(string name, Transform parent, Vector2 anchor, Vector2 pos, string symbol, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(40f, 34f);

            Image bg = btnObj.AddComponent<Image>();
            bg.color = new Color(0.95f, 0.78f, 0.16f, 0.95f);
            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(onClick);

            GameObject txtObj = new GameObject("Text");
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform tRt = txtObj.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 22f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.black;
            tmp.text = symbol;
        }

        private void RefreshUI()
        {
            var store = CosmeticProgressStore.Shared;
            for (int i = 0; i < 4; i++)
            {
                HatId equipped = store.GetEquippedHat(i);
                HatDefinition def = CosmeticProgressStore.GetDefinition(equipped);
                if (_hatLabels[i] != null)
                    _hatLabels[i].text = $"P{i + 1} Hat: {def.DisplayName}";
                if (_carHats[i] != null && _carHats[i].CurrentHat != equipped)
                    _carHats[i].EquipHat(equipped);
            }

            if (_statsFooterText != null)
            {
                int unlockedCount = store.GetUnlockedHats().Count;
                _statsFooterText.text =
                    $"Matches: {store.Data.matchesPlayed}  |  Wins: {store.Data.wins}  |  KOs: {store.Data.eliminations}  |  Hats: {unlockedCount}/{CosmeticProgressStore.Catalog.Length}";
            }

            if (_galleryModal != null && _galleryModal.activeSelf)
                RefreshGalleryText();
        }

        private void RefreshGalleryText()
        {
            if (_galleryListText == null) return;
            var store = CosmeticProgressStore.Shared;
            var lines = new List<string>();
            foreach (HatDefinition def in CosmeticProgressStore.Catalog)
            {
                bool unlocked = store.IsUnlocked(def.Id);
                if (unlocked)
                {
                    lines.Add($"<color=#55FF88>[UNLOCKED]</color>  <b>{def.DisplayName}</b>");
                }
                else
                {
                    int cur = store.GetCurrentMetricValue(def);
                    lines.Add($"<color=#FF7777>[LOCKED]</color>    <b>{def.DisplayName}</b> — {def.UnlockHint} ({cur}/{def.Threshold})");
                }
            }
            _galleryListText.text = string.Join("\n", lines);
        }
    }
}
