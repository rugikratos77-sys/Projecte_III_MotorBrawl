using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// Seamless Cartoon Arcade Hat Customization integrated directly into the 4 vertical player bays
    /// of Current Building Scene (right underneath each player's < PLAYER X > color selector),
    /// supporting mouse clicks AND per-player controller/keyboard Up/Down hat cycling,
    /// plus a stylized bottom progression ribbon and visual 2-column Unlocks Gallery modal.
    /// </summary>
    public class HatPickerLobbyUI : MonoBehaviour
    {
        private PlayersManager _playersManager;
        private GameObject _canvasObj;
        private readonly TextMeshProUGUI[] _hatLabels = new TextMeshProUGUI[4];
        private readonly Image[] _hatTagBadges = new Image[4];
        private readonly CarHatAttachment[] _carHats = new CarHatAttachment[4];
        private readonly PlayerMenuInputsPressed[] _playerMenuInputs = new PlayerMenuInputsPressed[4];

        private TextMeshProUGUI _statsFooterText;
        private GameObject _galleryModal;
        private Transform _galleryGridContainer;

        private void Start()
        {
            CartoonUITheme.RefreshFontCache();
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
                _playersManager = pmObj.GetComponent<PlayersManager>();

            FindPlayerMenuInputs();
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

        private void Update()
        {
            // Allow joined players in the lobby to cycle their hat directly with Up/Down on gamepad or keyboard!
            for (int i = 0; i < 4; i++)
            {
                PlayerMenuInputsPressed inp = _playerMenuInputs[i];
                if (inp == null || !inp.Inited()) continue;
                if (inp.MenuUpPressed)
                    CycleHatForPlayer(i, 1);
                else if (inp.MenuDownPressed)
                    CycleHatForPlayer(i, -1);
            }

            if (_galleryModal != null && _galleryModal.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            {
                ToggleGalleryModal();
            }
        }

        private void FindPlayerMenuInputs()
        {
            PlayerMenuInputsPressed[] all = FindObjectsOfType<PlayerMenuInputsPressed>(true);
            for (int i = 0; i < all.Length; i++)
            {
                int id = all[i].playerId;
                if (id >= 0 && id < 4)
                    _playerMenuInputs[id] = all[i];
            }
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
                RebuildGalleryCards();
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
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Align dead-center inside the 4 VERTICAL car columns (0..25%, 25..50%, 50..75%, 75..100%)
            // Sitting snugly below < PLAYER 1..4 > color bars and cleanly above READY buttons!
            float[] columnCentersX = { 0.125f, 0.375f, 0.625f, 0.875f };
            const float hatRowAnchorY = 0.305f;

            for (int i = 0; i < 4; i++)
            {
                int playerIdx = i;
                GameObject bar = new GameObject($"HatPicker_P{i + 1}");
                bar.transform.SetParent(_canvasObj.transform, false);
                RectTransform barRt = bar.AddComponent<RectTransform>();
                barRt.anchorMin = new Vector2(columnCentersX[i], hatRowAnchorY);
                barRt.anchorMax = new Vector2(columnCentersX[i], hatRowAnchorY);
                barRt.pivot = new Vector2(0.5f, 0.5f);
                barRt.anchoredPosition = Vector2.zero;
                barRt.sizeDelta = new Vector2(396f, 60f);

                Image barBg = bar.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(barBg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -6f, addInkBorder: true);

                // Small floating "HAT  ▲/▼" pill tag perched cleanly on top edge
                GameObject tagObj = new GameObject("HatMiniTag");
                tagObj.transform.SetParent(bar.transform, false);
                RectTransform tagRt = tagObj.AddComponent<RectTransform>();
                tagRt.anchorMin = new Vector2(0.5f, 1f);
                tagRt.anchorMax = new Vector2(0.5f, 1f);
                tagRt.pivot = new Vector2(0.5f, 0.5f);
                tagRt.anchoredPosition = new Vector2(0f, 2f);
                tagRt.sizeDelta = new Vector2(124f, 24f);
                Image tagBg = tagObj.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(tagBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                _hatTagBadges[i] = tagBg;

                CartoonUITheme.CreateComicText("TagLabel", tagObj.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    "HAT  (UP/DN)", 12f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);

                // Juicy gold comic left/right arrows matching the lobby aesthetic
                CartoonUITheme.CreateComicButton(
                    "PrevHatBtn", bar.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(10f, 0f), new Vector2(44f, 42f),
                    CartoonUITheme.SunGold, "<", 24f, CartoonUITheme.InkNavy,
                    () => CycleHatForPlayer(playerIdx, -1), out _, out _, pill: true, shadowY: -3f);

                CartoonUITheme.CreateComicButton(
                    "NextHatBtn", bar.transform,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-10f, 0f), new Vector2(44f, 42f),
                    CartoonUITheme.SunGold, ">", 24f, CartoonUITheme.InkNavy,
                    () => CycleHatForPlayer(playerIdx, 1), out _, out _, pill: true, shadowY: -3f);

                _hatLabels[i] = CartoonUITheme.CreateComicText(
                    "HatNameLabel", bar.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 1f),
                    new Vector2(58f, 2f), new Vector2(-58f, -6f),
                    "No Hat", 21f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);

                Transform border = bar.transform.Find("MB_ComicBorder");
                if (border != null) border.SetAsLastSibling();
                tagObj.transform.SetAsLastSibling();
            }

            // Sleek bottom-center comic progression ribbon + Unlocks Gallery button
            GameObject footer = new GameObject("CosmeticsFooter");
            footer.transform.SetParent(_canvasObj.transform, false);
            RectTransform fRt = footer.AddComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0f);
            fRt.anchorMax = new Vector2(0.5f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0f, 14f);
            fRt.sizeDelta = new Vector2(780f, 48f);
            Image fBg = footer.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(fBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            _statsFooterText = CartoonUITheme.CreateComicText(
                "StatsText", footer.transform,
                new Vector2(0f, 0f), new Vector2(0.72f, 1f),
                new Vector2(22f, 0f), new Vector2(-8f, 0f),
                "", 18f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);

            CartoonUITheme.CreateComicButton(
                "HatsGalleryButton", footer.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-8f, 0f), new Vector2(210f, 36f),
                CartoonUITheme.SunGold, "HATS & UNLOCKS", 16f, CartoonUITheme.InkNavy,
                ToggleGalleryModal, out _, out _, pill: true, shadowY: -3f);

            Transform fBorder = footer.transform.Find("MB_ComicBorder");
            if (fBorder != null) fBorder.SetAsLastSibling();

            BuildGalleryModal();
        }

        private void BuildGalleryModal()
        {
            _galleryModal = new GameObject("HatsGalleryModal");
            _galleryModal.transform.SetParent(_canvasObj.transform, false);
            RectTransform backdropRt = _galleryModal.AddComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            Image backdrop = _galleryModal.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.04f, 0.09f, 0.80f);

            GameObject window = new GameObject("GalleryWindow");
            window.transform.SetParent(_galleryModal.transform, false);
            RectTransform wRt = window.AddComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0.5f, 0.5f);
            wRt.anchorMax = new Vector2(0.5f, 0.5f);
            wRt.pivot = new Vector2(0.5f, 0.5f);
            wRt.sizeDelta = new Vector2(920f, 600f);
            Image wBg = window.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(wBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -10f, addInkBorder: true);

            // Golden top ribbon header
            GameObject headerBar = new GameObject("HeaderRibbon");
            headerBar.transform.SetParent(window.transform, false);
            RectTransform hRt = headerBar.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 1f);
            hRt.anchorMax = new Vector2(0.5f, 1f);
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.anchoredPosition = new Vector2(0f, 0f);
            hRt.sizeDelta = new Vector2(460f, 56f);
            Image hBg = headerBar.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(hBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            CartoonUITheme.CreateComicText("Title", headerBar.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                "COSMETIC HATS & UNLOCKS", 24f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);

            // 2-column visual card grid
            GameObject gridObj = new GameObject("HatCardsGrid");
            gridObj.transform.SetParent(window.transform, false);
            RectTransform gRt = gridObj.AddComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero;
            gRt.anchorMax = Vector2.one;
            gRt.offsetMin = new Vector2(30f, 84f);
            gRt.offsetMax = new Vector2(-30f, -48f);

            GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(416f, 96f);
            grid.spacing = new Vector2(24f, 16f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;
            _galleryGridContainer = gridObj.transform;

            CartoonUITheme.CreateComicButton(
                "CloseButton", window.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(220f, 50f),
                CartoonUITheme.CoralRed, "CLOSE", 22f, Color.white,
                ToggleGalleryModal, out _, out _, pill: true, shadowY: -5f);

            Transform wBorder = window.transform.Find("MB_ComicBorder");
            if (wBorder != null) wBorder.SetAsLastSibling();
            headerBar.transform.SetAsLastSibling();

            _galleryModal.SetActive(false);
        }

        private void RefreshUI()
        {
            var store = CosmeticProgressStore.Shared;
            for (int i = 0; i < 4; i++)
            {
                HatId equipped = store.GetEquippedHat(i);
                HatDefinition def = CosmeticProgressStore.GetDefinition(equipped);
                if (_hatLabels[i] != null)
                    _hatLabels[i].text = def.DisplayName.ToUpperInvariant();
                if (_carHats[i] != null && _carHats[i].CurrentHat != equipped)
                    _carHats[i].EquipHat(equipped);
            }

            if (_statsFooterText != null)
            {
                int unlockedCount = store.GetUnlockedHats().Count;
                _statsFooterText.text =
                    $"<color=#FFD02E>MATCHES:</color> {store.Data.matchesPlayed}    <color=#FFD02E>WINS:</color> {store.Data.wins}    <color=#FFD02E>KOs:</color> {store.Data.eliminations}    <color=#28C96A>HATS:</color> {unlockedCount}/{CosmeticProgressStore.Catalog.Length}";
            }

            if (_galleryModal != null && _galleryModal.activeSelf)
                RebuildGalleryCards();
        }

        private void RebuildGalleryCards()
        {
            if (_galleryGridContainer == null) return;
            for (int i = _galleryGridContainer.childCount - 1; i >= 0; i--)
                Destroy(_galleryGridContainer.GetChild(i).gameObject);

            var store = CosmeticProgressStore.Shared;
            Color[] swatchPalette =
            {
                CartoonUITheme.SoftSlate,
                CartoonUITheme.ArcadeBlue,
                CartoonUITheme.SunGold,
                CartoonUITheme.HotOrange,
                CartoonUITheme.CoralRed,
                CartoonUITheme.NavyPanelMid,
                CartoonUITheme.Emerald,
            };

            for (int i = 0; i < CosmeticProgressStore.Catalog.Length; i++)
            {
                HatDefinition def = CosmeticProgressStore.Catalog[i];
                bool unlocked = store.IsUnlocked(def.Id);
                int cur = store.GetCurrentMetricValue(def);

                GameObject card = new GameObject($"HatCard_{def.Id}");
                card.transform.SetParent(_galleryGridContainer, false);
                Image cardBg = card.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(cardBg, unlocked ? CartoonUITheme.CreamCard : CartoonUITheme.NavyPanelMid,
                    pill: false, shadowOffsetY: -4f, addInkBorder: true);

                // Left circular badge swatch
                GameObject dot = new GameObject("Swatch");
                dot.transform.SetParent(card.transform, false);
                RectTransform dRt = dot.AddComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0f, 0.5f);
                dRt.anchorMax = new Vector2(0f, 0.5f);
                dRt.pivot = new Vector2(0f, 0.5f);
                dRt.anchoredPosition = new Vector2(14f, 0f);
                dRt.sizeDelta = new Vector2(54f, 54f);
                Image dImg = dot.AddComponent<Image>();
                Color swatch = swatchPalette[i % swatchPalette.Length];
                CartoonUITheme.StyleComicCircle(dImg, unlocked ? swatch : new Color(0.22f, 0.25f, 0.34f, 1f), -3f, true);
                CartoonUITheme.CreateComicText("IconTxt", dot.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    unlocked ? $"#{i + 1}" : "?", 21f, unlocked ? Color.white : CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, true);

                // Hat name + hint
                CartoonUITheme.CreateComicText("HatName", card.transform,
                    new Vector2(0f, 0.5f), new Vector2(0.72f, 1f),
                    new Vector2(80f, -4f), new Vector2(-4f, -8f),
                    def.DisplayName.ToUpperInvariant(), 19f,
                    unlocked ? CartoonUITheme.InkNavy : CartoonUITheme.CreamCard,
                    TextAlignmentOptions.BottomLeft, bold: true, addShadow: false);

                string hintStr = unlocked ? "Ready to equip in Lobby" : $"{def.UnlockHint} ({cur}/{def.Threshold})";
                CartoonUITheme.CreateComicText("HatHint", card.transform,
                    new Vector2(0f, 0f), new Vector2(0.75f, 0.5f),
                    new Vector2(80f, 8f), new Vector2(-4f, 2f),
                    hintStr, 14f,
                    unlocked ? CartoonUITheme.NavyPanelMid : CartoonUITheme.SoftSlate,
                    TextAlignmentOptions.TopLeft, bold: false, addShadow: false);

                // Status pill on right
                GameObject pill = new GameObject("StatusPill");
                pill.transform.SetParent(card.transform, false);
                RectTransform pRt = pill.AddComponent<RectTransform>();
                pRt.anchorMin = new Vector2(1f, 0.5f);
                pRt.anchorMax = new Vector2(1f, 0.5f);
                pRt.pivot = new Vector2(1f, 0.5f);
                pRt.anchoredPosition = new Vector2(-12f, 0f);
                pRt.sizeDelta = new Vector2(104f, 34f);
                Image pImg = pill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(pImg, unlocked ? CartoonUITheme.Emerald : CartoonUITheme.HotOrange,
                    pill: true, shadowOffsetY: -2f, addInkBorder: true);
                CartoonUITheme.CreateComicText("StatusTxt", pill.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    unlocked ? "OWNED" : $"{cur}/{def.Threshold}", 14f, Color.white,
                    TextAlignmentOptions.Center, bold: true, addShadow: true);

                Transform cBorder = card.transform.Find("MB_ComicBorder");
                if (cBorder != null) cBorder.SetAsLastSibling();
            }
        }
    }
}
