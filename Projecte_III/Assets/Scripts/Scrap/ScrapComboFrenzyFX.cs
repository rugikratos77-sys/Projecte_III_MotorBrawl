using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Theme = MotorBrawl.Visuals.CartoonUITheme;

namespace MotorBrawl.Scrap
{
    public sealed class ScrapComboFrenzyFX : MonoBehaviour
    {
        private const float ToastDuration = 1.8f;
        private readonly Toast[] _toasts = new Toast[3];
        private readonly string[] _names = new string[(int)ScrapCombo.Revenge + 1];
        private Canvas _canvas;
        private CanvasGroup _glow;
        private Image _fill;
        private TextMeshProUGUI _label;
        private string _rageFormat, _frenzyFormat;
        private bool _frenzy;
        private int _value;
        private float _target, _shown;

        public static ScrapComboFrenzyFX Create()
        {
            Canvas canvas = ScrapUi.Overlay("Scrap Combo & Frenzy", 59);
            var fx = canvas.gameObject.AddComponent<ScrapComboFrenzyFX>();
            fx._canvas = canvas;
            fx.Build();
            fx.LoadLanguage();
            LocalizationManager.OnLanguageChanged += fx.OnLanguageChanged;
            return fx;
        }

        private void Build()
        {
            _glow = new GameObject("Frenzy Glow", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            RectTransform frame = (RectTransform)_glow.transform;
            frame.SetParent(transform, false);
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.sizeDelta = Vector2.zero;
            _glow.blocksRaycasts = false;
            // Layer transparent strips so the light falls off toward the playfield.
            Edge("Top", new Vector2(.5f, 1), true);
            Edge("Bottom", new Vector2(.5f, 0), true);
            Edge("Left", new Vector2(0, .5f), false);
            Edge("Right", new Vector2(1, .5f), false);
            _glow.gameObject.SetActive(false);

            // F-209: Dock the Rage bar snugly underneath ScrapHud's top Reactor dashboard (bottom at -120)
            // so it stays cleanly in the sky margin above the arena rim and never blocks cars or P1..P4 tags!
            Image dock = ScrapUi.Panel("Rage", transform, 0, -139, 426, 28, Theme.NavyPanel,
                true, new Vector2(.5f, 1));
            _fill = ScrapUi.Bar(dock.transform, 0, 420, 22);
            ScrapUi.Fill(_fill, 0, Theme.SunGoldDark);
            _label = ScrapUi.Text("Rage or Frenzy", dock.transform, 0, 0, 392, 22, 21, Color.white);
            for (int i = 0; i < _toasts.Length; i++) _toasts[i] = new Toast(transform);
        }

        private void Edge(string name, Vector2 pivot, bool horizontal)
        {
            for (int i = 0; i < 3; i++)
            {
                float depth = 8 << i;
                Image edge = ScrapUi.Graphic(name, _glow.transform, 0, 0,
                    horizontal ? 0 : depth, horizontal ? depth : 0, pivot);
                RectTransform rt = edge.rectTransform;
                rt.pivot = pivot;
                rt.anchorMin = horizontal ? new Vector2(0, pivot.y) : new Vector2(pivot.x, 0);
                rt.anchorMax = horizontal ? new Vector2(1, pivot.y) : new Vector2(pivot.x, 1);
                rt.anchoredPosition = Vector2.zero;
                Color gold = Color.Lerp(Theme.SunGold, Theme.SunGoldDark, .55f);
                gold.a = i == 0 ? .55f : i == 1 ? .3f : .15f;
                edge.color = gold;
            }
        }

        public void RefreshRage(float rage0To100, bool frenzyActive, float frenzyRemainingSec)
        {
            _target = Mathf.Clamp01(rage0To100 / 100f);
            int value = frenzyActive ? Mathf.CeilToInt(Mathf.Max(0, frenzyRemainingSec) * 10)
                : Mathf.RoundToInt(_target * 100);
            if (_frenzy == frenzyActive && _value == value) return;
            if (_frenzy != frenzyActive)
            {
                _frenzy = frenzyActive;
                _glow.gameObject.SetActive(_frenzy);
                _shown = _frenzy ? 1f : _target;
                DrawBar();
            }
            _value = value;
            DrawLabel();
        }

        private void DrawLabel()
        {
            if (_frenzy) _label.SetText(_frenzyFormat, _value / 10, _value % 10);
            else _label.SetText(_rageFormat, _value);
        }

        private void DrawBar()
        {
            if (_frenzy)
            {
                float pulse = .5f + .5f * Mathf.Sin(Time.time * 7f);
                _glow.alpha = .17f + .1f * pulse;
                ScrapUi.Fill(_fill, 1, Color.Lerp(Theme.HotCrimson, Theme.HotOrange, pulse));
            }
            else
            {
                _shown = Mathf.MoveTowards(_shown, _target, Time.deltaTime * 2.8f);
                ScrapUi.Fill(_fill, _shown, Color.Lerp(Theme.SunGoldDark, Theme.HotOrange, _shown));
            }
        }

        public void ShowCombo(ScrapCombo combo, string detailSuffix = "")
        {
            if (combo == ScrapCombo.None || (int)combo >= _names.Length) return;

            // Recycle the oldest pill, keeping the newest at the top even on a burst of kills.
            Toast next = _toasts[_toasts.Length - 1];
            for (int i = _toasts.Length - 1; i > 0; i--)
            {
                _toasts[i] = _toasts[i - 1];
                _toasts[i].Place(i);
            }
            _toasts[0] = next;
            next.Show(combo, _names[(int)combo], detailSuffix);
        }

        public void SetVisible(bool visible) => _canvas.enabled = visible;

        private void LateUpdate()
        {
            if (_canvas.enabled && (_frenzy || _shown != _target)) DrawBar();
            foreach (Toast toast in _toasts) toast.Tick(Time.deltaTime);
        }

        private void LoadLanguage()
        {
            _rageFormat = LocalizationManager.Get("scrap.rage", "RAGE") + "  {0}%";
            _frenzyFormat = LocalizationManager.Get("scrap.frenzy", "FRENZY!").TrimEnd('!') + "!!  {0}.{1}s";
            _names[(int)ScrapCombo.Sandwich] = LocalizationManager.Get("scrap.combo.sandwich", "SANDWICH!");
            _names[(int)ScrapCombo.Pass] = LocalizationManager.Get("scrap.combo.pass", "ALLEY-OOP!");
            _names[(int)ScrapCombo.Pinball] = LocalizationManager.Get("scrap.combo.pinball", "PINBALL!");
            _names[(int)ScrapCombo.Save] = LocalizationManager.Get("scrap.combo.save", "SAVE!");
            _names[(int)ScrapCombo.Domino] = LocalizationManager.Get("scrap.combo.domino", "DOMINO!");
            _names[(int)ScrapCombo.Revenge] = LocalizationManager.Get("scrap.combo.revenge", "REVENGE!");
            DrawLabel();
            foreach (Toast toast in _toasts) toast.Relabel(_names[(int)toast.Combo]);
        }

        private void OnLanguageChanged(GameLanguage language) => LoadLanguage();
        private void OnDestroy() => LocalizationManager.OnLanguageChanged -= OnLanguageChanged;

        private sealed class Toast
        {
            private readonly Image _pill;
            private readonly CanvasGroup _group;
            private readonly TextMeshProUGUI _text;
            private string _suffix;
            private float _age;
            internal ScrapCombo Combo { get; private set; }

            internal Toast(Transform parent)
            {
                _pill = ScrapUi.Panel("Combo", parent, 220, 140, 354, 48, Theme.SunGold,
                    true, new Vector2(0, .5f));
                _group = _pill.gameObject.AddComponent<CanvasGroup>();
                _group.blocksRaycasts = false;
                _text = ScrapUi.Text("Callout", _pill.transform, 0, 0, 318, 44, 36, Color.white);
                _text.richText = false;
                _pill.gameObject.SetActive(false);
            }

            internal void Place(int index) => _pill.rectTransform.anchoredPosition = new Vector2(220, 140 - 60 * index);

            internal void Show(ScrapCombo combo, string name, string suffix)
            {
                Combo = combo;
                _suffix = suffix;
                _age = 0;
                Place(0);
                switch (combo)
                {
                    case ScrapCombo.Sandwich: _pill.color = Theme.SunGoldDark; break;
                    case ScrapCombo.Pass: _pill.color = Theme.ArcadeBlue; break;
                    case ScrapCombo.Pinball: _pill.color = Theme.CoralRed; break;
                    case ScrapCombo.Save: _pill.color = Theme.Emerald; break;
                    case ScrapCombo.Domino: _pill.color = Theme.HotOrange; break;
                    case ScrapCombo.Revenge: _pill.color = Theme.RoyalPurple; break;
                }
                Relabel(name);
                _pill.gameObject.SetActive(true);
                Tick(0);
            }

            internal void Relabel(string name)
            {
                if (Combo != ScrapCombo.None) _text.text = string.IsNullOrEmpty(_suffix) ? name : name + " " + _suffix;
            }

            internal void Tick(float dt)
            {
                if (Combo == ScrapCombo.None) return;
                _age += dt;
                if (_age >= ToastDuration)
                {
                    Combo = ScrapCombo.None;
                    _suffix = null;
                    _pill.gameObject.SetActive(false);
                    return;
                }
                float scale = _age < .45f ? 1f - .45f * Mathf.Exp(-14 * _age) * Mathf.Cos(21 * _age) : 1f;
                _pill.rectTransform.localScale = Vector3.one * scale;
                _group.alpha = Mathf.Clamp01((ToastDuration - _age) / .4f);
            }
        }
    }
}
