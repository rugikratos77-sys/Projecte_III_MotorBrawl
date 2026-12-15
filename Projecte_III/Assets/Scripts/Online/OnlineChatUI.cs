using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MotorBrawl.Online
{
    /// <summary>
    /// F-070 / F-071: Compact, zero-overlap Online Mode text chat dock with Moonbase Alpha meme TTS.
    /// - Visible ONLY while an Online Multiplayer session is active (Online Room & live matches).
    /// - Compact 332px-wide bottom-left dock (x = 18..350) that stays strictly outside the centered
    ///   Online Room modal (x = 370..1550), Pause modal, and right-side PlayersHUD.
    /// - Unified bottom comic tray groups [CHAT (T)] + [TTS: ON/OFF] tightly with zero detached floating pills.
    /// - Feed card grows cleanly upward above the tray only when messages exist or while typing.
    /// </summary>
    public class OnlineChatUI : MonoBehaviour
    {
        public const float DockLeftX = 14f;
        public const float DockBottomY = 14f;
        public const float DockWidth = 332f;
        public const float DockTotalHeight = 248f;
        private const float BottomBarHeight = 46f;
        private const int MaxVisibleLines = 6;
        private const float FeedAutoDimDelay = 9.5f;

        public static OnlineChatUI Instance { get; private set; }
        public static bool IsTypingChat => Instance != null && Instance._isInputOpen;
        public static bool WasClosedThisFrame => Instance != null && Instance._justClosedFrame == Time.frameCount;

        private OnlineMultiplayerManager _net;
        private SillyChatTtsSynthesizer _tts;

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private RectTransform _dockRect;
        private GameObject _feedCardObj;
        private CanvasGroup _feedGroup;
        private GameObject _collapsedBar;
        private GameObject _inputRow;
        private TMP_InputField _inputField;
        private TextMeshProUGUI _placeholderText;
        private TextMeshProUGUI _sendBtnText;
        private TextMeshProUGUI _feedText;
        private TextMeshProUGUI _ttsBadgeText;
        private Image _ttsBadgeBg;
        private TextMeshProUGUI _hintPillText;

        private readonly List<string> _formattedLines = new List<string>();
        private bool _isInputOpen;
        private float _lastActivityTime;
        private int _justClosedFrame = -1;

        public bool IsInputOpen => _isInputOpen;
        public int DisplayedMessageCount => _formattedLines.Count;
        public SillyChatTtsSynthesizer Tts => _tts;
        public RectTransform DockRect => _dockRect;

        public static OnlineChatUI EnsureAttached(OnlineMultiplayerManager manager)
        {
            if (manager == null) return null;
            OnlineChatUI existing = manager.GetComponent<OnlineChatUI>();
            if (existing != null) return existing;
            return manager.gameObject.AddComponent<OnlineChatUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _net = GetComponent<OnlineMultiplayerManager>();
            _tts = GetComponent<SillyChatTtsSynthesizer>();
            if (_tts == null) _tts = gameObject.AddComponent<SillyChatTtsSynthesizer>();
            BuildUI();
            if (_net != null)
            {
                _net.OnChatMessageReceived += HandleChatReceived;
                _net.OnLobbyStateChanged += HandleLobbyStateChanged;
            }
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            RefreshVisibilityAndBadges();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            if (_net != null)
            {
                _net.OnChatMessageReceived -= HandleChatReceived;
                _net.OnLobbyStateChanged -= HandleLobbyStateChanged;
            }
            if (_canvasObj != null)
                Destroy(_canvasObj);
        }

        private void HandleLanguageChanged(GameLanguage _)
        {
            RefreshVisibilityAndBadges();
        }

        private void BuildUI()
        {
            CartoonUITheme.RefreshFontCache();

            _canvasObj = new GameObject("OnlineChatCanvas");
            DontDestroyOnLoad(_canvasObj);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // F-141: Sit cleanly above OnlineMultiplayerCanvas (32) so chat stays bright & clickable
            // in the bottom-left margin (x=14..346, clear of the centered modal x=370..1550) while in the room!
            canvas.sortingOrder = 36;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Compact bottom-left dock (x = 18..350): strictly clear of Online Room modal (left edge x = 370)!
            _panelRoot = new GameObject("OnlineChatDock");
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            _dockRect = _panelRoot.AddComponent<RectTransform>();
            _dockRect.anchorMin = new Vector2(0f, 0f);
            _dockRect.anchorMax = new Vector2(0f, 0f);
            _dockRect.pivot = new Vector2(0f, 0f);
            _dockRect.anchoredPosition = new Vector2(DockLeftX, DockBottomY);
            _dockRect.sizeDelta = new Vector2(DockWidth, DockTotalHeight);

            // Message feed card (sits cleanly ABOVE the bottom tray; hidden when empty and not typing)
            _feedCardObj = new GameObject("ChatFeedCard");
            _feedCardObj.transform.SetParent(_panelRoot.transform, false);
            RectTransform fcRt = _feedCardObj.AddComponent<RectTransform>();
            fcRt.anchorMin = new Vector2(0f, 0f);
            fcRt.anchorMax = new Vector2(1f, 1f);
            fcRt.offsetMin = new Vector2(0f, BottomBarHeight + 6f);
            fcRt.offsetMax = Vector2.zero;
            Image fcBg = _feedCardObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(fcBg, new Color(0.06f, 0.08f, 0.16f, 0.90f), pill: false, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
            _feedGroup = _feedCardObj.AddComponent<CanvasGroup>();
            _feedGroup.blocksRaycasts = false;
            _feedGroup.alpha = 0f;

            _feedText = CartoonUITheme.CreateComicText("ChatFeedText", _feedCardObj.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 8f), new Vector2(-10f, -8f),
                "", 15f, CartoonUITheme.CreamCard, TextAlignmentOptions.BottomLeft, bold: true, addShadow: true);
            _feedText.richText = true;
            _feedText.enableWordWrapping = true;
            _feedText.overflowMode = TextOverflowModes.Truncate;
            Transform fcBorder = _feedCardObj.transform.Find("MB_ComicBorder");
            if (fcBorder != null) fcBorder.SetAsLastSibling();

            // Unified bottom control tray (always anchored cleanly at bottom-left, zero floating gaps!)
            GameObject bottomBar = new GameObject("ChatBottomBar");
            bottomBar.transform.SetParent(_panelRoot.transform, false);
            RectTransform bbRt = bottomBar.AddComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0f, 0f);
            bbRt.anchorMax = new Vector2(1f, 0f);
            bbRt.pivot = new Vector2(0f, 0f);
            bbRt.anchoredPosition = Vector2.zero;
            bbRt.sizeDelta = new Vector2(0f, BottomBarHeight);
            Image bbBg = bottomBar.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bbBg, new Color(0.08f, 0.11f, 0.22f, 0.95f), pill: false, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Collapsed bar content: [CHAT (T)] + [TTS: ON] neatly side-by-side inside the tray
            _collapsedBar = new GameObject("ChatCollapsedRow");
            _collapsedBar.transform.SetParent(bottomBar.transform, false);
            RectTransform crRt = _collapsedBar.AddComponent<RectTransform>();
            crRt.anchorMin = Vector2.zero;
            crRt.anchorMax = Vector2.one;
            crRt.offsetMin = Vector2.zero;
            crRt.offsetMax = Vector2.zero;

            CartoonUITheme.CreateComicButton("ChatOpenHintBtn", _collapsedBar.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(6f, 0f), new Vector2(194f, 34f),
                CartoonUITheme.ArcadeBlue, "CHAT  (T)", 14.5f, Color.white,
                OpenChatInput, out _, out _hintPillText, pill: true, shadowY: -2f);

            GameObject ttsBadge = new GameObject("ChatTtsBadge");
            ttsBadge.transform.SetParent(_collapsedBar.transform, false);
            RectTransform tbRt = ttsBadge.AddComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(1f, 0.5f);
            tbRt.anchorMax = new Vector2(1f, 0.5f);
            tbRt.pivot = new Vector2(1f, 0.5f);
            tbRt.anchoredPosition = new Vector2(-6f, 0f);
            tbRt.sizeDelta = new Vector2(118f, 34f);
            _ttsBadgeBg = ttsBadge.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_ttsBadgeBg, CartoonUITheme.Emerald, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _ttsBadgeText = CartoonUITheme.CreateComicText("TtsBadgeLabel", ttsBadge.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                "TTS: ON", 13.5f, Color.white, TextAlignmentOptions.Center, bold: true, addShadow: false);

            // Active input row content (swaps into the same neat bottom tray while typing)
            _inputRow = new GameObject("ChatInputRow");
            _inputRow.transform.SetParent(bottomBar.transform, false);
            RectTransform irRt = _inputRow.AddComponent<RectTransform>();
            irRt.anchorMin = Vector2.zero;
            irRt.anchorMax = Vector2.one;
            irRt.offsetMin = Vector2.zero;
            irRt.offsetMax = Vector2.zero;

            GameObject inputObj = new GameObject("ChatInputField");
            inputObj.transform.SetParent(_inputRow.transform, false);
            RectTransform inRt = inputObj.AddComponent<RectTransform>();
            inRt.anchorMin = new Vector2(0f, 0f);
            inRt.anchorMax = new Vector2(1f, 1f);
            inRt.offsetMin = new Vector2(6f, 6f);
            inRt.offsetMax = new Vector2(-94f, -6f);
            Image inBg = inputObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(inBg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -2f, addInkBorder: true);

            GameObject textArea = new GameObject("TextArea");
            textArea.transform.SetParent(inputObj.transform, false);
            RectTransform taRt = textArea.AddComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(12f, 2f);
            taRt.offsetMax = new Vector2(-12f, -2f);
            textArea.AddComponent<RectMask2D>();

            TextMeshProUGUI txt = CartoonUITheme.CreateComicText("Text", textArea.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "", 15f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
            _placeholderText = CartoonUITheme.CreateComicText("Placeholder", textArea.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "TYPE A MESSAGE...", 13.5f, new Color(0.42f, 0.46f, 0.56f, 1f), TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);

            _inputField = inputObj.AddComponent<TMP_InputField>();
            _inputField.textViewport = taRt;
            _inputField.textComponent = txt;
            _inputField.placeholder = _placeholderText;
            _inputField.characterLimit = OnlineChatPacket.MaxMessageLength;
            _inputField.lineType = TMP_InputField.LineType.SingleLine;

            CartoonUITheme.CreateComicButton("ChatSendBtn", _inputRow.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-6f, 0f), new Vector2(82f, 34f),
                CartoonUITheme.Emerald, "SEND", 14.5f, Color.white,
                SubmitCurrentInput, out _, out _sendBtnText, pill: true, shadowY: -2f);

            Transform bbBorder = bottomBar.transform.Find("MB_ComicBorder");
            if (bbBorder != null) bbBorder.SetAsLastSibling();

            _inputRow.SetActive(false);
            _collapsedBar.SetActive(true);
            _feedCardObj.SetActive(false);
        }

        private void Update()
        {
            bool activeOnline = _net != null && _net.IsConnectedToRoom;
            if (_panelRoot != null && _panelRoot.activeSelf != activeOnline)
                RefreshVisibilityAndBadges();

            if (!activeOnline)
            {
                if (_isInputOpen) CloseChatInput();
                return;
            }

            bool otherInputFocused = IsAnotherInputFieldFocused();

            if (_isInputOpen)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    SubmitCurrentInput();
                    CloseChatInput();
                }
                else if (Input.GetKeyDown(KeyCode.Escape))
                {
                    CloseChatInput();
                }
            }
            else if (!otherInputFocused && Time.frameCount != _justClosedFrame)
            {
                if (Input.GetKeyDown(KeyCode.T))
                {
                    OpenChatInput();
                }
            }

            // Show feed card strictly when typing or when messages exist; smoothly dim old messages
            if (_feedGroup != null && _feedCardObj != null)
            {
                bool hasMsgs = _formattedLines.Count > 0;
                bool shouldExist = _isInputOpen || hasMsgs;
                if (!shouldExist)
                {
                    _feedGroup.alpha = 0f;
                    if (_feedCardObj.activeSelf) _feedCardObj.SetActive(false);
                }
                else
                {
                    if (!_feedCardObj.activeSelf) _feedCardObj.SetActive(true);
                    bool recent = (Time.unscaledTime - _lastActivityTime) < FeedAutoDimDelay;
                    float targetAlpha = _isInputOpen ? 1f : (recent ? 0.96f : 0.42f);
                    _feedGroup.alpha = Mathf.MoveTowards(_feedGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 4.5f);
                }
            }
        }

        private bool IsAnotherInputFieldFocused()
        {
            if (EventSystem.current == null) return false;
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null) return false;
            if (_inputField != null && (sel == _inputField.gameObject || sel.transform.IsChildOf(_inputField.transform)))
                return false;
            TMP_InputField otherTmp = sel.GetComponent<TMP_InputField>();
            if (otherTmp != null && otherTmp.isFocused) return true;
            InputField legacyIn = sel.GetComponent<InputField>();
            return legacyIn != null && legacyIn.isFocused;
        }

        public void OpenChatInput()
        {
            if (_net == null || !_net.IsConnectedToRoom) return;
            _isInputOpen = true;
            _lastActivityTime = Time.unscaledTime;
            if (_collapsedBar != null) _collapsedBar.SetActive(false);
            if (_inputRow != null) _inputRow.SetActive(true);
            if (_feedCardObj != null) _feedCardObj.SetActive(true);
            if (_inputField != null)
            {
                _inputField.text = string.Empty;
                _inputField.ActivateInputField();
                _inputField.Select();
            }
        }

        public void CloseChatInput()
        {
            _isInputOpen = false;
            _justClosedFrame = Time.frameCount;
            if (_inputField != null)
            {
                _inputField.DeactivateInputField();
                _inputField.text = string.Empty;
            }
            if (_inputRow != null) _inputRow.SetActive(false);
            if (_collapsedBar != null) _collapsedBar.SetActive(true);
            if (_feedCardObj != null && _formattedLines.Count == 0)
                _feedCardObj.SetActive(false);
            if (EventSystem.current != null && _inputField != null
                && EventSystem.current.currentSelectedGameObject == _inputField.gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        public void SubmitCurrentInput()
        {
            if (_inputField == null || _net == null)
            {
                CloseChatInput();
                return;
            }

            string text = _inputField.text;
            CloseChatInput();

            if (!string.IsNullOrWhiteSpace(text))
                _net.SendChatMessage(text);
        }

        private void HandleLobbyStateChanged()
        {
            RefreshVisibilityAndBadges();
            if (_net != null && !_net.IsConnectedToRoom)
            {
                _formattedLines.Clear();
                if (_feedText != null) _feedText.text = string.Empty;
                if (_feedCardObj != null) _feedCardObj.SetActive(false);
                if (_tts != null) _tts.StopSpeaking();
            }
            else if (_net != null && !_net.IsChatTtsEnabled && _tts != null)
            {
                _tts.StopSpeaking();
            }
        }

        private void HandleChatReceived(OnlineChatPacket pkt)
        {
            string clean = OnlineChatPacket.SanitizeMessage(pkt.Message);
            if (string.IsNullOrEmpty(clean)) return;

            int slot = Mathf.Clamp(pkt.SenderSlot, 0, OnlineLobbyState.MaxSlots - 1);
            Color badgeCol = CartoonUITheme.SunGold;
            if (_net != null && _net.LobbyState != null && slot < _net.LobbyState.Slots.Length)
                badgeCol = OnlineCarColorUtility.GetSwatchColor(_net.LobbyState.Slots[slot].ColorIndex);

            string hex = ColorUtility.ToHtmlStringRGB(badgeCol);
            string safeSender = EscapeRichText(pkt.SenderName);
            string safeMsg = EscapeRichText(clean);

            _formattedLines.Add($"<color=#{hex}><b>[P{slot + 1} {safeSender}]</b></color> {safeMsg}");
            while (_formattedLines.Count > MaxVisibleLines)
                _formattedLines.RemoveAt(0);

            if (_feedText != null)
                _feedText.text = string.Join("\n", _formattedLines);
            if (_feedCardObj != null)
                _feedCardObj.SetActive(true);

            _lastActivityTime = Time.unscaledTime;

            bool ttsOn = _net != null && _net.IsChatTtsEnabled;
            if (_tts != null)
                _tts.SpeakIfEnabled(clean, pkt.VoiceStyle, ttsOn);
        }

        private static string EscapeRichText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            return raw.Replace("<", "&lt;").Replace(">", "&gt;");
        }

        public void RefreshVisibilityAndBadges()
        {
            bool activeOnline = _net != null && _net.IsConnectedToRoom;
            if (_panelRoot != null)
                _panelRoot.SetActive(activeOnline);

            bool ttsOn = _net != null ? _net.IsChatTtsEnabled : GameModeConfig.OnlineChatTtsEnabled;
            if (_ttsBadgeText != null)
                _ttsBadgeText.text = LocalizationManager.TranslateText(ttsOn ? "TTS: ON" : "TTS: OFF");
            if (_ttsBadgeBg != null)
                _ttsBadgeBg.color = ttsOn ? CartoonUITheme.Emerald : CartoonUITheme.CoralRed;
            if (_hintPillText != null)
                _hintPillText.text = LocalizationManager.TranslateText("CHAT  (T)");
            if (_sendBtnText != null)
                _sendBtnText.text = LocalizationManager.TranslateText("SEND");
            if (_placeholderText != null)
                _placeholderText.text = LocalizationManager.TranslateText("TYPE A MESSAGE...");
        }
    }
}
