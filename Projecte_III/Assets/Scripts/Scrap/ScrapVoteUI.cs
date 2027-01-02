using System;
using MotorBrawl.Core;
using MotorBrawl.Online;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Theme = MotorBrawl.Visuals.CartoonUITheme;

namespace MotorBrawl.Scrap
{
    public sealed class ScrapVoteUI : MonoBehaviour
    {
        public struct MutatorOptionView
        {
            public int MutatorBit;
            public string NameKey;
            public string GainKey;
            public string CostKey;
            public string NameFallback;
            public string GainFallback;
            public string CostFallback;
        }

        public struct PlayerVoteView
        {
            public bool Active;
            public bool IsCpu;
            public string Label;
            public Color AccentColor;
            public int ChosenOption;
        }

        private const int OptionCount = 3;
        private const float CardY = -30;
        private readonly Card[] _cards = new Card[OptionCount];
        private readonly Voter[] _voters = new Voter[ScrapMatchEngine.MaxPlayers];
        private Action<int, int> _cast;
        private PlayerInputs[] _inputs;
        private RectTransform _layout;
        private TextMeshProUGUI _title, _subtitle, _clock, _hint;
        private int _wave, _seconds;

        public bool IsOpen { get; private set; }

        private static bool IsOnlineClientSession =>
            OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.IsClientOnly;

        private static int LocalPointerSlot => IsOnlineClientSession
            ? Mathf.Clamp(OnlineMultiplayerManager.Instance.LocalSlotIndex, 0, ScrapMatchEngine.MaxPlayers - 1)
            : 0;

        public static ScrapVoteUI Create(Action<int, int> onPlayerCastVote)
        {
            Canvas canvas = ScrapUi.Overlay("Scrap Vote", 67);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var ui = canvas.gameObject.AddComponent<ScrapVoteUI>();
            ui._cast = onPlayerCastVote;
            ui.Build();
            LocalizationManager.OnLanguageChanged += ui.OnLanguageChanged;
            ui.Close();
            return ui;
        }

        private static float CardX(int option) => (option - 1) * 616f;

        private void Build()
        {
            Image shade = ScrapUi.Graphic("Dimmer", transform, 0, 0, 0, 0);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.color = new Color(.025f, .005f, .07f, .86f);
            shade.raycastTarget = true;

            _layout = new GameObject("Vote", typeof(RectTransform)).GetComponent<RectTransform>();
            _layout.SetParent(transform, false);
            _layout.sizeDelta = new Vector2(1920, 1080);
            _title = ScrapUi.Text("Title", _layout, 0, 451, 1260, 106, 92, Theme.SunGold);
            _subtitle = ScrapUi.Text("Wave", _layout, 0, 369, 1260, 58, 44, Color.white);
            Image timer = ScrapUi.Panel("Countdown", _layout, -720, 418, 196, 100, Theme.SunGold, true);
            _clock = ScrapUi.Text("Seconds", timer.transform, 0, 0, 164, 90, 76, Theme.InkNavy, false);
            _hint = ScrapUi.Text("Hint", _layout, 0, -427, 1680, 68, 42, Theme.CreamCard);

            for (int i = 0; i < _cards.Length; i++) _cards[i] = new Card(this, i);
            for (int i = 0; i < _voters.Length; i++) _voters[i] = new Voter(this, i);
        }

        public void Open(int completedWave, MutatorOptionView[] options, float timeRemainingSec,
            PlayerVoteView[] players, PlayerInputs[] playerInputs)
        {
            _wave = completedWave;
            _inputs = playerInputs;
            _seconds = -1;
            for (int i = 0; i < _cards.Length; i++)
                _cards[i].Option = i < (options?.Length ?? 0) ? options[i] : default;
            foreach (Voter voter in _voters) voter.Reset();
            IsOpen = true;
            gameObject.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            FitScreen();
            LoadLanguage();
            Refresh(timeRemainingSec, players);
        }

        public void Refresh(float timeRemainingSec, PlayerVoteView[] players)
        {
            if (!IsOpen) return;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(timeRemainingSec));
            if (seconds != _seconds)
            {
                _seconds = seconds;
                _clock.SetText("{0}s", seconds);
                _clock.color = seconds <= 3 ? Theme.HotCrimson : Theme.InkNavy;
            }

            bool votesChanged = false;
            for (int i = 0; i < _voters.Length; i++)
                votesChanged |= _voters[i].Draw(i < (players?.Length ?? 0) ? players[i] : default);
            if (!votesChanged) return;

            // Centre the confirmed votes independently of where each player is browsing.
            for (int option = 0; option < OptionCount; option++)
            {
                int count = 0;
                foreach (Voter voter in _voters) if (voter.Choice == option) count++;
                int column = 0;
                foreach (Voter voter in _voters)
                    if (voter.Choice == option) voter.PlaceVote(column++, count);
            }
        }

        public void Close()
        {
            IsOpen = false;
            _inputs = null;
            gameObject.SetActive(false);
        }

        private void FitScreen()
        {
            Vector2 size = ((RectTransform)transform).rect.size;
            float scale = Mathf.Min(size.x / 1920f, size.y / 1080f);
            if (_layout.localScale.x != scale) _layout.localScale = Vector3.one * scale;
        }

        private void LateUpdate()
        {
            if (!IsOpen || InGameMenu.IsPauseOpenStatic) return;
            FitScreen();
            // PlayerInputs updates held controls in Update. A vote can close the panel immediately.
            for (int i = 0; i < _voters.Length && IsOpen; i++) _voters[i].Poll();
        }

        private void LoadLanguage()
        {
            _title.text = LocalizationManager.Get("scrap.vote.title", "CHOOSE A MUTATOR!");
            _subtitle.SetText(LocalizationManager.Get("scrap.vote.subtitle", "WAVE {0} CLEARED  |  RISK & REWARD"), _wave);
            _hint.text = LocalizationManager.Get("scrap.vote.hint", "LEFT / RIGHT TO SELECT  -  ACCEPT OR CLICK TO VOTE");
            string gain = "+ " + LocalizationManager.Get("scrap.vote.gain", "GAIN");
            string cost = "- " + LocalizationManager.Get("scrap.vote.cost", "COST");
            foreach (Card card in _cards) card.Relabel(gain, cost);
        }

        private void OnLanguageChanged(GameLanguage language)
        {
            if (IsOpen) LoadLanguage();
        }

        private void OnDestroy() => LocalizationManager.OnLanguageChanged -= OnLanguageChanged;

        private sealed class Card
        {
            internal MutatorOptionView Option;
            private readonly TextMeshProUGUI _name, _gainTitle, _gain, _costTitle, _cost;
            private readonly Image _icon;

            internal Card(ScrapVoteUI ui, int index)
            {
                Image face = ScrapUi.Panel("Option " + (index + 1), ui._layout, CardX(index), CardY, 540, 540, Theme.NavyPanel);
                Transform root = face.transform;
                // F-214: Prominent framed Mutator Artwork Medallion with crisp option number pip!
                Image iconFrame = ScrapUi.Panel("MutatorIconFrame", root, -198, 211, 90, 90, Theme.CreamCard, true);
                _icon = ScrapUi.Graphic("MutatorIcon", iconFrame.transform, 0, 0, 74, 74);
                _icon.preserveAspect = true;
                _icon.color = Color.white;

                Image number = ScrapUi.Graphic("Badge", iconFrame.transform, -36, 36, 34, 34);
                Theme.StyleComicCircle(number, Theme.SunGold);
                ScrapUi.Text("Number", number.transform, 0, 0, 28, 30, 24, Theme.InkNavy, false).SetText("{0}", index + 1);

                _name = ScrapUi.Text("Mutator", root, 50, 211, 384, 82, 48, Theme.SunGold);
                _name.enableWordWrapping = true;
                _gain = Effect(root, "Gain", 87, Theme.Emerald, out _gainTitle);
                _cost = Effect(root, "Cost", -77, Theme.HotCrimson, out _costTitle);
                ScrapUi.Panel("Votes", root, 0, -207, 488, 68, Theme.NavyDeep, true);

                face.raycastTarget = true;
                var button = face.gameObject.AddComponent<Button>();
                button.targetGraphic = face;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => ui._voters[LocalPointerSlot].Cast(index));
            }

            private static TextMeshProUGUI Effect(Transform root, string name, float y, Color color,
                out TextMeshProUGUI title)
            {
                Image box = ScrapUi.Panel(name, root, 0, y, 488, 146, color);
                title = ScrapUi.Text("Heading", box.transform, 0, 43, 448, 42, 37, Theme.InkNavy, false);
                var detail = ScrapUi.Text("Effect", box.transform, 0, -21, 448, 84, 35, Color.white);
                detail.enableWordWrapping = true;
                return detail;
            }

            internal void Relabel(string gain, string cost)
            {
                _name.text = LocalizationManager.Get(Option.NameKey, Option.NameFallback);
                _gainTitle.text = gain;
                _costTitle.text = cost;
                _gain.text = LocalizationManager.Get(Option.GainKey, Option.GainFallback);
                _cost.text = LocalizationManager.Get(Option.CostKey, Option.CostFallback);
                if (_icon != null)
                {
                    int bit = Mathf.Clamp(Option.MutatorBit, 0, ScrapMutatorState.TotalMutatorCount - 1);
                    _icon.sprite = ScrapIconFactory.GetMutatorIcon((ScrapMutator)bit);
                }
            }
        }

        [Flags]
        private enum Keys { Left = 1, Right = 2, Accept = 4 }

        private sealed class Voter
        {
            private readonly ScrapVoteUI _ui;
            private readonly int _slot;
            private readonly string _defaultLabel;
            private readonly Image _frame, _tab, _vote;
            private readonly TextMeshProUGUI _cursorLabel, _voteLabel;
            private PlayerVoteView _last;
            private Keys _held;
            private int _selected, _actionFrame;
            internal int Choice { get; private set; }

            internal Voter(ScrapVoteUI ui, int slot)
            {
                _ui = ui;
                _slot = slot;
                _defaultLabel = "P" + (slot + 1);
                // Concentric borders and separate tabs stay readable even with four cursors on one card.
                float size = 558 + slot * 14;
                _frame = ScrapUi.Graphic(_defaultLabel + " Selection", ui._layout, 0, 0, size, size);
                _frame.sprite = Theme.CardBorderSprite;
                _frame.type = Image.Type.Sliced;
                _tab = ScrapUi.Panel("Cursor", _frame.transform, (slot - 1.5f) * 104, 324, 98, 44, Theme.ArcadeBlue, true);
                _cursorLabel = ScrapUi.Text("Player", _tab.transform, 0, 0, 84, 40, 32, Color.white);
                _vote = ScrapUi.Panel(_defaultLabel + " Vote", ui._layout, 0, 0, 104, 48, Theme.ArcadeBlue, true);
                _voteLabel = ScrapUi.Text("Player", _vote.transform, 0, 0, 90, 44, 34, Color.white);
                _cursorLabel.richText = _voteLabel.richText = false;
            }

            internal void Reset()
            {
                _last = default;
                Choice = -1;
                _frame.gameObject.SetActive(false);
                _vote.gameObject.SetActive(false);
            }

            internal bool Draw(PlayerVoteView player)
            {
                int choice = player.Active && player.ChosenOption >= 0 && player.ChosenOption < OptionCount
                    ? player.ChosenOption : -1;
                bool changed = choice != Choice;
                Choice = choice;
                if (changed) _vote.gameObject.SetActive(choice >= 0);
                if (player.Active != _last.Active || player.IsCpu != _last.IsCpu)
                {
                    bool human = player.Active && !player.IsCpu;
                    _frame.gameObject.SetActive(human);
                    if (human)
                    {
                        Select(choice >= 0 ? choice : 0);
                        _held = ReadKeys();
                        _actionFrame = Time.frameCount;
                    }
                }
                if (player.Active && (!_last.Active || player.AccentColor != _last.AccentColor))
                    _frame.color = _tab.color = _vote.color = player.AccentColor.a > 0
                        ? player.AccentColor : Theme.GetPlayerAccentColor(_slot);
                if (player.Active && (!_last.Active || player.Label != _last.Label))
                    _cursorLabel.text = _voteLabel.text = string.IsNullOrEmpty(player.Label) ? _defaultLabel : player.Label;
                _last = player;
                return changed;
            }

            internal void PlaceVote(int column, int count)
            {
                float x = CardX(Choice) + (column - (count - 1) * .5f) * 114;
                _vote.rectTransform.anchoredPosition = new Vector2(x, CardY - 207);
            }

            private void Select(int option)
            {
                _selected = option;
                _frame.rectTransform.anchoredPosition = new Vector2(CardX(option), CardY);
            }

            private Keys ReadKeys()
            {
                bool isOnlineClient = IsOnlineClientSession;
                if (isOnlineClient && _slot != LocalPointerSlot)
                    return 0;

                PlayerInputs input = _slot < (_ui._inputs?.Length ?? 0) ? _ui._inputs[_slot] : null;
                bool useDirectLocalDevice = isOnlineClient
                    || (OnlineMultiplayerManager.Instance != null
                        && OnlineMultiplayerManager.Instance.IsHost
                        && _slot == 0
                        && (input == null || !input.Inited()));

                if (useDirectLocalDevice)
                    return ReadDirectLocalKeys();

                if (input == null) return 0;
                Keys held = 0;
                if (input.MenuLeft) held |= Keys.Left;
                if (input.MenuRight) held |= Keys.Right;
                if (input.MenuAccept) held |= Keys.Accept;
                return held;
            }

            private static Keys ReadDirectLocalKeys()
            {
                if (OnlineChatUI.IsTypingChat || OnlineChatUI.WasClosedThisFrame)
                    return 0;
                Keys held = 0;
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) held |= Keys.Left;
                    if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) held |= Keys.Right;
                    if (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed) held |= Keys.Accept;
                }
                var pads = Gamepad.all;
                for (int i = 0; i < pads.Count; i++)
                {
                    Gamepad pad = pads[i];
                    if (pad == null) continue;
                    float x = pad.leftStick.x.ReadValue();
                    if (pad.dpad.left.isPressed || x < -0.55f) held |= Keys.Left;
                    if (pad.dpad.right.isPressed || x > 0.55f) held |= Keys.Right;
                    if (pad.buttonSouth.isPressed) held |= Keys.Accept;
                }
                return held;
            }

            private bool CanAct => _ui.IsOpen && _ui._seconds > 0 && _last.Active && !_last.IsCpu
                && Time.timeScale > 0 && _actionFrame != Time.frameCount
                && (!IsOnlineClientSession || _slot == LocalPointerSlot);

            internal void Poll()
            {
                if (!_last.Active || _last.IsCpu) return;
                Keys held = ReadKeys();
                Keys pressed = held & ~_held;
                _held = held;
                if (pressed == 0 || !CanAct) return;
                int dx = ((pressed & Keys.Right) != 0 ? 1 : 0) - ((pressed & Keys.Left) != 0 ? 1 : 0);
                if (dx != 0) Select((_selected + dx + OptionCount) % OptionCount);
                if ((pressed & Keys.Accept) != 0) Cast(_selected);
            }

            internal void Cast(int option)
            {
                if (!CanAct) return;
                _actionFrame = Time.frameCount;
                Select(option);
                if (option != Choice) _ui._cast?.Invoke(_slot, option);
            }
        }
    }
}
