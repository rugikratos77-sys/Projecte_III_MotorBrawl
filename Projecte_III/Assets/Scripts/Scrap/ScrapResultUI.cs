using System;
using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Theme = MotorBrawl.Visuals.CartoonUITheme;

namespace MotorBrawl.Scrap
{
    public sealed class ScrapResultUI : MonoBehaviour
    {
        private readonly Button[] _buttons = new Button[3];
        private readonly Image[] _buttonFaces = new Image[3];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[3];
        private Action[] _actions;
        private Image _ribbon, _reactorFill;
        private TextMeshProUGUI _title, _reason, _wave, _kills, _scrap, _reactor;
        private bool _victory, _stickHeld;
        private string _reasonKey;
        private int _waveReached, _totalWaves, _totalKills, _earned, _percent, _retriesRemaining;
        private int _first, _selected, _shownFrame;

        public bool IsOpen { get; private set; }

        public static ScrapResultUI Create(Action onRetryWave, Action onPlayAgain, Action onBackToLobby)
        {
            Canvas canvas = ScrapUi.Overlay("Scrap Results", 72);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var ui = canvas.gameObject.AddComponent<ScrapResultUI>();
            ui._actions = new[] { onRetryWave, onPlayAgain, onBackToLobby };
            ui.Build();
            LocalizationManager.OnLanguageChanged += ui.OnLanguageChanged;
            ui.Hide();
            return ui;
        }

        private void Build()
        {
            Image shade = ScrapUi.Graphic("Dimmer", transform, 0, 0, 0, 0);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.color = new Color(.025f, .005f, .07f, .8f);
            shade.raycastTarget = true;

            Transform panel = ScrapUi.Panel("Run Report", transform, 0, -15, 920, 514, Theme.NavyPanel).transform;
            _ribbon = ScrapUi.Panel("Ribbon", panel, 0, 212, 700, 110, Theme.RoyalPurpleDark, true);
            _title = ScrapUi.Text("Outcome", _ribbon.transform, 0, 0, 620, 100, 82, Color.white);
            _reason = ScrapUi.Text("Reason", panel, 0, 119, 840, 53, 38, Theme.CreamCard);

            _wave = Stat(panel, "Wave", -278, Theme.ArcadeBlue);
            _kills = Stat(panel, "Kills", 0, Theme.HotCrimson);
            _scrap = Stat(panel, "Scrap", 278, Theme.SunGold);
            _reactorFill = ScrapUi.Bar(panel, -74, 805, 48);
            _reactor = ScrapUi.Text("Reactor", panel, 0, -74, 748, 42, 33, Color.white);

            Vector2 center = Vector2.one * .5f;
            for (int i = 0; i < _buttons.Length; i++)
            {
                int choice = i;
                _buttons[i] = Theme.CreateComicButton("Choice " + i, panel, center, center, center,
                    Vector2.zero, new Vector2(260, 74), Theme.CreamCard, "", 31, Theme.InkNavy,
                    () => Choose(choice), out _buttonFaces[i], out _labels[i]);
                // Navigation is polled here so the EventSystem cannot advance the selection twice.
                _buttons[i].navigation = new Navigation { mode = Navigation.Mode.None };
            }
        }

        private static TextMeshProUGUI Stat(Transform parent, string name, float x, Color color)
        {
            Image box = ScrapUi.Panel(name, parent, x, 29, 262, 95, Theme.NavyDeep);
            return ScrapUi.Text("Value", box.transform, 0, 0, 240, 76, 35, color);
        }

        public void Show(bool victory, string reasonKey, int waveReached, int totalWaves, int totalKills,
            int totalScrapEarned, float reactorHpRatio, bool canRetryWave, int retriesRemaining = 0)
        {
            _victory = victory;
            _reasonKey = reasonKey;
            _waveReached = waveReached;
            _totalWaves = totalWaves;
            _totalKills = totalKills;
            _earned = totalScrapEarned;
            _retriesRemaining = retriesRemaining;
            float ratio = Mathf.Clamp01(reactorHpRatio);
            _percent = Mathf.CeilToInt(ratio * 100);
            _ribbon.color = victory ? Theme.EmeraldDark : Theme.HotCrimson;
            ScrapUi.Fill(_reactorFill, ratio, ratio < .25f ? Theme.HotCrimson : ratio < .55f ? Theme.SunGoldDark : Theme.Emerald);
            RefreshLabels();

            _first = canRetryWave ? 0 : 1;
            _buttons[0].gameObject.SetActive(canRetryWave);
            for (int i = _first; i < _buttons.Length; i++)
            {
                float x = (i - (_first + 2) * .5f) * 286;
                ((RectTransform)_buttons[i].transform).anchoredPosition = new Vector2(x, -174);
            }

            IsOpen = true;
            _shownFrame = Time.frameCount;
            _stickHeld = false;
            gameObject.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Select(_first);
        }

        private void RefreshLabels()
        {
            _title.text = _victory ? LocalizationManager.Get("scrap.result.victory", "VICTORY!")
                : LocalizationManager.Get("scrap.result.defeat", "DEFEAT");
            string fallback = _victory ? LocalizationManager.Get("scrap.result.complete", "ALL WAVES CLEARED!")
                : _percent == 0 ? LocalizationManager.Get("scrap.result.reactor_lost", "REACTOR DESTROYED")
                : LocalizationManager.Get("scrap.result.team_down", "TEAM DOWN");
            _reason.text = LocalizationManager.Get(_reasonKey, fallback);
            _wave.text = ScrapCatalog.FormatWaveLabel(LocalizationManager.Get("scrap.hud.wave", "WAVE {0} / {1}"), _waveReached, _totalWaves);
            _kills.SetText(LocalizationManager.Get("scrap.result.kills", "KILLS {0}"), _totalKills);
            _scrap.SetText(LocalizationManager.Get("scrap.result.earned", "SCRAP +{0}"), _earned);
            _reactor.SetText(LocalizationManager.Get("scrap.reactor", "REACTOR") + "   {0}%", _percent);
            string retryBase = LocalizationManager.Get("scrap.result.retry", "RETRY WAVE");
            _labels[0].text = _retriesRemaining > 0 ? $"{retryBase} ({_retriesRemaining})" : retryBase;
            _labels[1].text = LocalizationManager.Get("scrap.result.again", LocalizationManager.Get("PLAY AGAIN", "PLAY AGAIN"));
            _labels[2].text = LocalizationManager.Get("scrap.result.lobby", LocalizationManager.Get("BACK TO LOBBY", "BACK TO LOBBY"));
        }

        private void Select(int index)
        {
            _selected = index;
            for (int i = _first; i < _buttons.Length; i++)
                _buttonFaces[i].color = i == index ? Theme.SunGold : Theme.CreamCard;
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _shownFrame) return;

            Keyboard kb = Keyboard.current;
            bool left = kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame);
            bool right = kb != null && (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame);
            bool accept = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
            bool held = false;
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                Gamepad pad = pads[i];
                float x = pad.leftStick.x.ReadValue();
                held |= Mathf.Abs(x) > .55f;
                left |= pad.dpad.left.wasPressedThisFrame || (!_stickHeld && x < -.55f);
                right |= pad.dpad.right.wasPressedThisFrame || (!_stickHeld && x > .55f);
                accept |= pad.buttonSouth.wasPressedThisFrame;
            }
            _stickHeld = held;
            if (left != right)
            {
                int next = _selected + (left ? -1 : 1);
                Select(next < _first ? 2 : next > 2 ? _first : next);
            }
            if (accept) Choose(_selected);
        }

        private void Choose(int index)
        {
            if (!IsOpen || index < _first) return;
            Hide();
            _actions[index]?.Invoke();
        }

        public void Hide()
        {
            IsOpen = false;
            gameObject.SetActive(false);
        }

        private void OnLanguageChanged(GameLanguage language)
        {
            if (IsOpen) RefreshLabels();
        }

        private void OnDestroy() => LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
    }
}
