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
    /// F-070: Online Mode in-game & lobby text chat overlay with silly cartoon TTS voice playback.
    /// - Visible ONLY while an Online Multiplayer session is active (both in Online Room & Arena matches).
    /// - Press T or Enter (or click CHAT) to type; Enter sends, Esc cancels.
    /// - Exposes static IsTypingChat so keyboard driving & item firing are safely paused while typing!
    /// - Plays SillyChatTtsSynthesizer on every incoming chat message when Host server option ChatTtsEnabled is ON.
    /// </summary>
    public class OnlineChatUI : MonoBehaviour
    {
        private const int MaxVisibleLines = 6;
        private const float FeedAutoDimDelay = 9.5f;

        public static OnlineChatUI Instance { get; private set; }
        public static bool IsTypingChat => Instance != null && Instance._isInputOpen;

        private OnlineMultiplayerManager _net;
        private SillyChatTtsSynthesizer _tts;

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private CanvasGroup _feedGroup;
        private GameObject _inputRow;
        private TMP_InputField _inputField;
        private TextMeshProUGUI _feedText;
        private TextMeshProUGUI _ttsBadgeText;
        private Image _ttsBadgeBg;
        private TextMeshProUGUI _hintPillText;
        private GameObject _hintPillObj;

        private readonly List<string> _formattedLines = new List<string>();
        private bool _isInputOpen;
        private float _lastActivityTime;
        private int _justClosedFrame = -1;

        public bool IsInputOpen => _isInputOpen;
        public int DisplayedMessageCount => _formattedLines.Count;
        public SillyChatTtsSynthesizer Tts => _tts;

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
            _tts = GetComponent<SillyChatTtsSynthesizer>() ?? gameObject.AddComponent<SillyChatTtsSynthesizer>();
            BuildUI();
            if (_net != null)
            {
                _net.OnChatMessageReceived += HandleChatReceived;
                _net.OnLobbyStateChanged += HandleLobbyStateChanged;
            }
            RefreshVisibilityAndBadges();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_net != null)
            {
                _net.OnChatMessageReceived -= HandleChatReceived;
                _net.OnLobbyStateChanged -= HandleLobbyStateChanged;
            }
            if (_canvasObj != null)
                Destroy(_canvasObj);
        }

        private void BuildUI()
        {
            CartoonUITheme.RefreshFontCache();

            _canvasObj = new GameObject("OnlineChatCanvas");
            DontDestroyOnLoad(_canvasObj);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 26;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Bottom-left compact cartoon chat dock (clear of top HUDs, right PlayersHUD & center modals!)
            _panelRoot = new GameObject("OnlineChatDock");
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rt = _panelRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(20f, 18f);
            rt.sizeDelta = new Vector2(460f, 244f);

            // Message feed card
            GameObject feedCard = new GameObject("ChatFeedCard");
            feedCard.transform.SetParent(_panelRoot.transform, false);
            RectTransform fcRt = feedCard.AddComponent<RectTransform>();
            fcRt.anchorMin = new Vector2(0f, 0f);
            fcRt.anchorMax = new Vector2(1f, 1f);
            fcRt.offsetMin = new Vector2(0f, 52f);
            fcRt.offsetMax = new Vector2(0f, -30f);
            Image fcBg = feedCard.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(fcBg, new Color(0.06f, 0.08f, 0.16f, 0.86f), pill: false, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
            _feedGroup = feedCard.AddComponent<CanvasGroup>();
            _feedGroup.blocksRaycasts = false;

            _feedText = CartoonUITheme.CreateComicText("ChatFeedText", feedCard.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 8f), new Vector2(-12f, -8f),
                "", 16f, CartoonUITheme.CreamCard, TextAlignmentOptions.BottomLeft, bold: true, addShadow: true);
            _feedText.richText = true;
            _feedText.enableWordWrapping = true;
            _feedText.overflowMode = TextOverflowModes.Truncate;

            // Top mini header strip: CHAT + Server TTS ON/OFF badge
            GameObject header = new GameObject("ChatHeaderRow");
            header.transform.SetParent(_panelRoot.transform, false);
            RectTransform hRt = header.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0f, 1f);
            hRt.anchoredPosition = Vector2.zero;
            hRt.sizeDelta = new Vector2(0f, 28f);

            Button chatOpenPill = CartoonUITheme.CreateComicButton("ChatOpenHintBtn", header.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(228f, 28f),
                CartoonUITheme.ArcadeBlue, "CHAT  (T)", 14.5f, Color.white,
                OpenChatInput, out _, out _hintPillText, pill: true, shadowY: -2f);
            _hintPillObj = chatOpenPill.gameObject;

            GameObject ttsBadge = new GameObject("ChatTtsBadge");
            ttsBadge.transform.SetParent(header.transform, false);
            RectTransform tbRt = ttsBadge.AddComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(1f, 0.5f);
            tbRt.anchorMax = new Vector2(1f, 0.5f);
            tbRt.pivot = new Vector2(1f, 0.5f);
            tbRt.anchoredPosition = Vector2.zero;
            tbRt.sizeDelta = new Vector2(138f, 28f);
            _ttsBadgeBg = ttsBadge.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_ttsBadgeBg, CartoonUITheme.Emerald, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _ttsBadgeText = CartoonUITheme.CreateComicText("TtsBadgeLabel", ttsBadge.transform,
                Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                "TTS: ON", 13.5f, Color.white, TextAlignmentOptions.Center, bold: true, addShadow: false);

            // Input bar row (hidden until player clicks CHAT or presses T / Enter)
            _inputRow = new GameObject("ChatInputRow");
            _inputRow.transform.SetParent(_panelRoot.transform, false);
            RectTransform irRt = _inputRow.AddComponent<RectTransform>();
            irRt.anchorMin = new Vector2(0f, 0f);
            irRt.anchorMax = new Vector2(1f, 0f);
            irRt.pivot = new Vector2(0f, 0f);
            irRt.anchoredPosition = Vector2.zero;
            irRt.sizeDelta = new Vector2(0f, 44f);

            // TMP_InputField box
            GameObject inputObj = new GameObject("ChatInputField");
            inputObj.transform.SetParent(_inputRow.transform, false);
            RectTransform inRt = inputObj.AddComponent<RectTransform>();
            inRt.anchorMin = new Vector2(0f, 0f);
            inRt.anchorMax = new Vector2(1f, 1f);
            inRt.offsetMin = Vector2.zero;
            inRt.offsetMax = new Vector2(-96f, 0f);
            Image inBg = inputObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(inBg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -3f, addInkBorder: true);

            GameObject textArea = new GameObject("TextArea");
            textArea.transform.SetParent(inputObj.transform, false);
            RectTransform taRt = textArea.AddComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(14f, 4f);
            taRt.offsetMax = new Vector2(-14f, -4f);
            textArea.AddComponent<RectMask2D>();

            TextMeshProUGUI txt = CartoonUITheme.CreateComicText("Text", textArea.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "", 16.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
            TextMeshProUGUI ph = CartoonUITheme.CreateComicText("Placeholder", textArea.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "TYPE A MESSAGE...", 15.5f, new Color(0.42f, 0.46f, 0.56f, 1f), TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);

            _inputField = inputObj.AddComponent<TMP_InputField>();
            _inputField.textViewport = taRt;
            _inputField.textComponent = txt;
            _inputField.placeholder = ph;
            _inputField.characterLimit = OnlineChatPacket.MaxMessageLength;
            _inputField.lineType = TMP_InputField.LineType.SingleLine;

            CartoonUITheme.CreateComicButton("ChatSendBtn", _inputRow.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(88f, 44f),
                CartoonUITheme.Emerald, "SEND", 16f, Color.white,
                SubmitCurrentInput, out _, out _, pill: true, shadowY: -3f);

            _inputRow.SetActive(false);
        }

        private void Update()
        {
            bool activeOnline = _net != null && _net.IsOnlineSessionActive;
            if (_panelRoot != null && _panelRoot.activeSelf != activeOnline)
                RefreshVisibilityAndBadges();

            if (!activeOnline)
            {
                if (_isInputOpen) CloseChatInput();
                return;
            }

            // Don't hijack 'T' if player is already typing inside another TMP_InputField (e.g. Room Name / Direct IP)
            bool otherInputFocused = IsAnotherInputFieldFocused();

            if (_isInputOpen)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    SubmitCurrentInput();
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

            // Gently dim old messages during gameplay while keeping them bright when new chat arrives or typing
            if (_feedGroup != null)
            {
                bool hasMsgs = _formattedLines.Count > 0;
                bool recent = (Time.unscaledTime - _lastActivityTime) < FeedAutoDimDelay;
                float targetAlpha = _isInputOpen ? 1f : (hasMsgs ? (recent ? 0.96f : 0.42f) : 0.0f);
                _feedGroup.alpha = Mathf.MoveTowards(_feedGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 3.5f);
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
            if (_net == null || !_net.IsOnlineSessionActive) return;
            _isInputOpen = true;
            _lastActivityTime = Time.unscaledTime;
            if (_inputRow != null) _inputRow.SetActive(true);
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
            if (_net != null && !_net.IsOnlineSessionActive)
            {
                _formattedLines.Clear();
                if (_feedText != null) _feedText.text = string.Empty;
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
            bool activeOnline = _net != null && _net.IsOnlineSessionActive;
            if (_panelRoot != null)
                _panelRoot.SetActive(activeOnline);

            bool ttsOn = _net != null ? _net.IsChatTtsEnabled : GameModeConfig.OnlineChatTtsEnabled;
            if (_ttsBadgeText != null)
                _ttsBadgeText.text = ttsOn ? "TTS: ON" : "TTS: OFF";
            if (_ttsBadgeBg != null)
                _ttsBadgeBg.color = ttsOn ? CartoonUITheme.Emerald : CartoonUITheme.CoralRed;
        }
    }
}
