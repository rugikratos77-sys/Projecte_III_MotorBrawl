using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Theme = MotorBrawl.Visuals.CartoonUITheme;

namespace MotorBrawl.Scrap
{
    public sealed class ScrapHud : MonoBehaviour
    {
        public struct PlayerHudSnapshot
        {
            public bool Active;
            public bool IsCpu;
            public string Label;
            public Color AccentColor;
            public float Hp;
            public float MaxHp;
            public int Scrap;
            public bool IsDowned;
            public float ReviveProgress01;
            public float AutoRespawnRemaining;
            public float TurboCooldown01;
            public Vector3 WorldPos;
        }

        private readonly Card[] _cards = new Card[4];
        private RectTransform _screen, _team;
        private Canvas _canvas;
        private Camera _camera;
        private Image _reactorFill, _banner;
        private TextMeshProUGUI _waveText, _objectiveText, _counter, _reactorText, _bannerText;
        private float _bannerTime;
        private bool _timed, _started;
        private ScrapPhase _phase;
        private ScrapObjective _objective;
        private int _wave, _total, _retries, _count, _hp, _maxHp, _activeMask = -1;
        private string _waveFormat, _reactorFormat, _enemyFormat, _walletFormat, _downFormat, _turbo, _cpu, _revivePrompt, _reviveProgressFmt;
        private readonly string[] _objectives = new string[8];
        private readonly string[] _introFormats = new string[8];
        private enum Toast { External, Intro, Cleared, Retry }
        private Toast _toast;

        public static ScrapHud Create()
        {
            Canvas canvas = ScrapUi.Overlay("Scrap HUD", 58);
            var hud = canvas.gameObject.AddComponent<ScrapHud>();
            hud._canvas = canvas;
            hud._screen = (RectTransform)canvas.transform;
            hud.Build();
            hud.LoadLanguage();
            LocalizationManager.OnLanguageChanged += hud.OnLanguageChanged;
            return hud;
        }

        private void Build()
        {
            // Existing player medallions start around +510 from screen centre.
            var top = new Vector2(.5f, 1);
            Image dash = ScrapUi.Panel("Dashboard", transform, 0, -67, 656, 106, Theme.NavyPanel, false, top);
            Image header = ScrapUi.Panel("Wave", dash.transform, 0, 23, 632, 42, Theme.NavyDeep, true);
            _waveText = ScrapUi.Text("Wave Number", header.transform, -215, 0, 178, 36, 28, Theme.SunGold);
            ScrapUi.Text("Divider", header.transform, -119, 0, 16, 36, 27, Theme.SoftSlate).text = "|";
            _objectiveText = ScrapUi.Text("Objective", header.transform, 6, 0, 222, 36, 28, Color.white);
            Image counter = ScrapUi.Panel("Remaining", header.transform, 219, 0, 181, 35, Theme.ArcadeBlue, true);
            _counter = ScrapUi.Text("Count", counter.transform, 0, 0, 163, 32, 25, Theme.InkNavy, false);
            _reactorFill = ScrapUi.Bar(dash.transform, -22, 622, 40);
            _reactorText = ScrapUi.Text("Reactor HP", dash.transform, 0, -22, 586, 38, 29, Color.white);

            _banner = ScrapUi.Panel("Alert", transform, 0, -165, 568, 62, Theme.HotCrimson, true, top);
            _bannerText = ScrapUi.Text("Message", _banner.transform, 0, 0, 526, 53, 38, Color.white);
            _banner.gameObject.SetActive(false);

            _team = new GameObject("Team", typeof(RectTransform)).GetComponent<RectTransform>();
            _team.SetParent(transform, false);
            _team.anchorMin = _team.anchorMax = new Vector2(.5f, 0);
            _team.pivot = new Vector2(.5f, 0);
            _team.sizeDelta = Vector2.zero;
            for (int i = 0; i < _cards.Length; i++) _cards[i] = new Card(this, i);
        }

        private void LoadLanguage()
        {
            _waveFormat = LocalizationManager.Get("scrap.hud.wave", "WAVE {0} / {1}");
            _reactorFormat = LocalizationManager.Get("scrap.reactor", "REACTOR") + "   {0} / {1}";
            _enemyFormat = LocalizationManager.Get("scrap.hud.enemies", "ENEMIES {0}");
            _walletFormat = LocalizationManager.Get("scrap.hud.wallet", "SCRAP: {0}");
            _downFormat = LocalizationManager.Get("scrap.downed", "DOWN! HELP!") + "  {0}%";
            _revivePrompt = LocalizationManager.Get("scrap.revive.prompt", "DRIVE NEAR TO REVIVE!");
            _reviveProgressFmt = LocalizationManager.Get("scrap.revive.progress", "REVIVING... {0}%");
            _turbo = LocalizationManager.Get("scrap.hud.turbo", "TURBO");
            _cpu = LocalizationManager.Get("scrap.hud.cpu", "CPU");
            _objectives[(int)ScrapObjective.Elimination] = LocalizationManager.Get("scrap.objective.elimination", "ELIMINATION");
            _objectives[(int)ScrapObjective.Defense] = LocalizationManager.Get("scrap.objective.defense", "DEFENSE");
            _objectives[(int)ScrapObjective.Survival] = LocalizationManager.Get("scrap.objective.survival", "SURVIVAL");
            _objectives[(int)ScrapObjective.Interception] = LocalizationManager.Get("scrap.objective.interception", "INTERCEPTION");
            _objectives[(int)ScrapObjective.Escort] = LocalizationManager.Get("scrap.objective.escort", "ESCORT");
            _objectives[(int)ScrapObjective.Territory] = LocalizationManager.Get("scrap.objective.territory", "TERRITORY");
            _objectives[(int)ScrapObjective.Hunt] = LocalizationManager.Get("scrap.objective.hunt", "HUNT");
            _objectives[(int)ScrapObjective.Boss] = LocalizationManager.Get("scrap.objective.boss", "FINAL BOSS");
            string intro = LocalizationManager.Get("scrap.hud.intro", "WAVE {0} — {1}!");
            for (int i = 0; i < _objectives.Length; i++) _introFormats[i] = intro.Replace("{1}", _objectives[i]);
        }

        public void Refresh(ScrapPhase phase, int wave, int totalWaves, ScrapObjective objective,
            float reactorHp, float reactorMaxHp, int enemiesRemaining, float phaseTimerSec,
            int retriesRemaining, PlayerHudSnapshot[] players)
        {
            bool stageChanged = !_started || _phase != phase || _wave != wave;
            bool retry = _started && (retriesRemaining < _retries || _phase == ScrapPhase.WaveLost && wave == _wave);
            bool details = stageChanged || objective != _objective;
            if (details || totalWaves != _total) _waveText.SetText(_waveFormat, wave, totalWaves);
            if (details) _objectiveText.text = _objectives[(int)objective];

            _timed = phase != ScrapPhase.Combat || objective == ScrapObjective.Survival
                || objective == ScrapObjective.Territory || objective == ScrapObjective.Hunt;
            int count = Mathf.Max(0, _timed ? Mathf.CeilToInt(phaseTimerSec) : enemiesRemaining);
            if (details || count != _count) SetCounter(_timed, count);

            int hp = Mathf.Max(0, Mathf.CeilToInt(reactorHp));
            int maxHp = Mathf.Max(0, Mathf.CeilToInt(reactorMaxHp));
            if (!_started || hp != _hp || maxHp != _maxHp)
            {
                _reactorText.SetText(_reactorFormat, hp, maxHp);
                float ratio = maxHp > 0 ? Mathf.Clamp01(reactorHp / reactorMaxHp) : 0;
                ScrapUi.Fill(_reactorFill, ratio, HealthColor(ratio));
            }

            _wave = wave;
            _total = totalWaves;
            _phase = phase;
            _objective = objective;
            _retries = retriesRemaining;
            _hp = hp;
            _maxHp = maxHp;
            _count = count;
            _started = true;
            if (stageChanged)
            {
                if (retry && (phase == ScrapPhase.Intro || phase == ScrapPhase.Combat))
                    PhaseBanner(Toast.Retry, Theme.HotOrange);
                else if (phase == ScrapPhase.Intro) PhaseBanner(Toast.Intro, Theme.RoyalPurpleDark);
                else if (phase == ScrapPhase.WaveCleared) PhaseBanner(Toast.Cleared, Theme.EmeraldDark);
            }

            int mask = 0, active = 0;
            int slots = Mathf.Min(players?.Length ?? 0, _cards.Length);
            for (int i = 0; i < slots; i++)
            {
                if (!players[i].Active) continue;
                mask |= 1 << i;
                active++;
            }
            int column = 0;
            for (int i = 0; i < _cards.Length; i++)
            {
                bool show = (mask & (1 << i)) != 0;
                if (mask != _activeMask)
                {
                    _cards[i].Place(show, (column - (active - 1) * .5f) * 332f);
                }
                if (!show) continue;
                _cards[i].Draw(this, players[i]);
                column++;
            }
            _activeMask = mask;
        }

        private void SetCounter(bool timed, int count)
        {
            if (!timed) _counter.SetText(_enemyFormat, count);
            else _counter.SetText(count % 60 < 10 ? "{0}:0{1}" : "{0}:{1}", count / 60, count % 60);
        }

        private static Color HealthColor(float ratio) => ratio < .25f ? Theme.HotCrimson
            : ratio < .55f ? Theme.SunGoldDark : Theme.Emerald;

        public void ShowBanner(string localizedMessage, Color bgColor, float durationSec = 2.6f)
        {
            _toast = Toast.External;
            _bannerText.text = localizedMessage;
            _banner.color = bgColor;
            _bannerTime = durationSec;
            _banner.gameObject.SetActive(durationSec > 0 && !string.IsNullOrEmpty(localizedMessage));
        }

        private void PhaseBanner(Toast toast, Color color)
        {
            _toast = toast;
            _banner.color = color;
            _bannerTime = 2.6f;
            _banner.gameObject.SetActive(true);
            SetPhaseText();
        }

        private void SetPhaseText()
        {
            switch (_toast)
            {
                case Toast.Intro: _bannerText.SetText(_introFormats[(int)_objective], _wave); break;
                case Toast.Cleared: _bannerText.text = LocalizationManager.Get("scrap.hud.cleared", "WAVE CLEARED!"); break;
                case Toast.Retry: _bannerText.text = LocalizationManager.Get("scrap.hud.retry", "RETRYING WAVE..."); break;
            }
        }

        public void SetVisible(bool visible) => _canvas.enabled = visible;

        private void LateUpdate()
        {
            if (_bannerTime > 0)
            {
                _bannerTime -= Time.deltaTime;
                if (_bannerTime <= 0) _banner.gameObject.SetActive(false);
            }
            if (!_canvas.enabled) return;
            Vector2 size = _screen.rect.size;
            float scale = Mathf.Min(1f, size.x / 1350f);
            if (_team.localScale.x != scale) _team.localScale = Vector3.one * scale;
            for (int i = 0; i < _cards.Length; i++)
            {
                Card card = _cards[i];
                if (!card.NeedsHelp) continue;
                if (_camera == null || !_camera.isActiveAndEnabled) _camera = Camera.main;
                card.Project(_camera, size);
            }
        }

        private void OnLanguageChanged(GameLanguage language)
        {
            LoadLanguage();
            if (_bannerTime > 0) SetPhaseText();
            if (!_started) return;

            // Language can change from the pause menu while the manager isn't ticking.
            _waveText.SetText(_waveFormat, _wave, _total);
            _objectiveText.text = _objectives[(int)_objective];
            SetCounter(_timed, _count);
            _reactorText.SetText(_reactorFormat, _hp, _maxHp);
            foreach (Card card in _cards) card.Relabel(this);
        }

        private void OnDestroy() => LocalizationManager.OnLanguageChanged -= OnLanguageChanged;

        private sealed class Card
        {
            private readonly RectTransform _root, _marker;
            private readonly Image _badge, _pip, _bar, _ring, _markerPromptBg;
            private readonly TextMeshProUGUI _name, _wallet, _turbo, _health, _markerPromptText;
            private readonly string _defaultName;
            private PlayerHudSnapshot _last;
            private int _hp, _maxHp, _progress, _seconds;
            private float _fill;
            internal bool NeedsHelp => _last.Active && _last.IsDowned;

            internal Card(ScrapHud hud, int index)
            {
                _defaultName = "P" + (index + 1);
                _root = ScrapUi.Panel(_defaultName, hud._team, 0, 58, 320, 86, Theme.NavyPanel).rectTransform;
                _badge = ScrapUi.Panel("Badge", _root, -117, 18, 68, 34, Theme.ArcadeBlue, true);
                _name = ScrapUi.Text("Driver", _badge.transform, 0, 0, 59, 29, 23, Color.white);
                _wallet = ScrapUi.Text("Scrap", _root, -12, 18, 138, 32, 24, Theme.SunGold);
                _pip = ScrapUi.Panel("Ready", _root, 106, 18, 88, 32, Theme.ArcadeBlue, true);
                _turbo = ScrapUi.Text("Turbo", _pip.transform, 0, 0, 77, 29, 21, Theme.InkNavy, false);
                _bar = ScrapUi.Bar(_root, -18, 298, 31);
                _health = ScrapUi.Text("HP or Revive", _root, 0, -18, 281, 31, 24, Color.white);

                var icon = ScrapUi.Graphic("Rescue " + _defaultName, hud.transform, 0, 0, 68, 68);
                Theme.StyleComicCircle(icon, Theme.HotCrimson);
                _marker = icon.rectTransform;
                _ring = ScrapUi.Graphic("Revive", _marker, 0, 0, 76, 76);
                _ring.sprite = Theme.CircleBorderSprite;
                _ring.type = Image.Type.Filled;
                _ring.fillMethod = Image.FillMethod.Radial360;
                _ring.fillOrigin = (int)Image.Origin360.Top;
                _ring.color = Theme.Emerald;
                ScrapUi.Text("Help", _marker, 0, 0, 58, 43, 26, Color.white).text = _defaultName + "!";
                // F-197: Unmistakable comic rescue prompt pill right below the overhead badge!
                _markerPromptBg = ScrapUi.Panel("RevivePrompt", _marker, 0, -56, 240, 34, Theme.HotCrimson, true);
                _markerPromptText = ScrapUi.Text("PromptTxt", _markerPromptBg.transform, 0, 0, 224, 28, 19, Theme.SunGold);
                Place(false, 0);
            }

            internal void Place(bool active, float x)
            {
                _root.gameObject.SetActive(active);
                if (active) _root.anchoredPosition = new Vector2(x, 58);
                else
                {
                    _last.Active = false;
                    _marker.gameObject.SetActive(false);
                }
            }

            internal void Relabel(ScrapHud hud)
            {
                if (_last.Active) Draw(hud, _last, true);
            }

            internal void Draw(ScrapHud hud, PlayerHudSnapshot p, bool dirty = false)
            {
                bool reset = !_last.Active || _last.IsDowned != p.IsDowned;
                dirty |= reset;
                if (dirty || p.Label != _last.Label || p.IsCpu != _last.IsCpu)
                {
                    _name.text = p.IsCpu ? hud._cpu : string.IsNullOrEmpty(p.Label) ? _defaultName : p.Label;
                }
                if (dirty || p.AccentColor != _last.AccentColor) _badge.color = p.AccentColor.a > 0 ? p.AccentColor : Theme.ArcadeBlue;
                if (dirty || p.Scrap != _last.Scrap) _wallet.SetText(hud._walletFormat, p.Scrap);

                int seconds = Mathf.Max(0, Mathf.CeilToInt(p.AutoRespawnRemaining));
                bool ready = p.TurboCooldown01 <= 0;
                if (dirty || ready != (_last.TurboCooldown01 <= 0) || p.IsDowned && seconds != _seconds)
                {
                    _pip.color = p.IsDowned ? Theme.SunGold : ready ? Theme.ArcadeBlue : Theme.SoftSlate;
                    if (p.IsDowned) _turbo.SetText("{0}s", seconds);
                    else _turbo.text = hud._turbo;
                    _turbo.color = !p.IsDowned && !ready ? Theme.NavyPanelMid : Theme.InkNavy;
                }
                int hp = Mathf.Max(0, Mathf.CeilToInt(p.Hp));
                int max = Mathf.Max(0, Mathf.CeilToInt(p.MaxHp));
                float progress = Mathf.Clamp01(p.ReviveProgress01);
                int percent = Mathf.RoundToInt(progress * 100);
                if (p.IsDowned)
                {
                    if (dirty || percent != _progress)
                    {
                        _health.SetText(hud._downFormat, percent);
                        bool rescuing = progress > 0.01f;
                        if (_markerPromptBg != null) _markerPromptBg.color = rescuing ? Theme.EmeraldDark : Theme.HotCrimson;
                        if (_markerPromptText != null)
                        {
                            _markerPromptText.color = rescuing ? Color.white : Theme.SunGold;
                            if (rescuing) _markerPromptText.SetText(hud._reviveProgressFmt, percent);
                            else _markerPromptText.text = hud._revivePrompt;
                        }
                    }
                    if (dirty || progress != _last.ReviveProgress01) _ring.fillAmount = progress;
                }
                else if (dirty || hp != _hp || max != _maxHp) _health.SetText("{0}/{1}", hp, max);
                if (reset) _marker.gameObject.SetActive(p.IsDowned);
                float ratio = p.MaxHp > 0 ? Mathf.Clamp01(p.Hp / p.MaxHp) : 0;
                float fill = p.IsDowned ? progress : reset ? ratio : Mathf.MoveTowards(_fill, ratio, Time.deltaTime * 2.8f);
                if (dirty || fill != _fill) ScrapUi.Fill(_bar, fill, p.IsDowned ? Theme.ArcadeBlue : HealthColor(fill));
                _fill = fill;
                _hp = hp;
                _maxHp = max;
                _progress = percent;
                _seconds = seconds;
                _last = p;
            }

            internal void Project(Camera camera, Vector2 size)
            {
                bool visible = camera != null;
                if (_marker.gameObject.activeSelf != visible) _marker.gameObject.SetActive(visible);
                if (!visible) return;
                Vector3 v = camera.WorldToViewportPoint(_last.WorldPos + Vector3.up * 1.5f);
                float x = (v.x - .5f) * size.x;
                float y = (v.y - .5f) * size.y;
                if (v.z < 0) { x = -x; y = -y; }
                y = Mathf.Clamp(y + 42, 156 - size.y * .5f, size.y * .5f - 54);
                float right = size.x * .5f - 54;
                if (y > -60) right = Mathf.Min(right, 448);
                x = Mathf.Clamp(x, 54 - size.x * .5f, right);
                if (Mathf.Abs(x) < 389) y = Mathf.Min(y, size.y * .5f - 248);
                _marker.anchoredPosition = new Vector2(x, y);
                _marker.localScale = Vector3.one * (1f + .11f * Mathf.Sin(Time.time * 7f));
            }
        }
    }

    internal static class ScrapUi
    {
        internal static Canvas Overlay(string name, int order)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            Theme.NormalizeCanvasScaler(canvas);
            return canvas;
        }

        internal static Image Graphic(string name, Transform parent, float x, float y, float w, float h, Vector2? anchor = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var image = go.GetComponent<Image>();
            RectTransform rt = image.rectTransform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor ?? Vector2.one * .5f;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            image.raycastTarget = false;
            return image;
        }

        internal static Image Panel(string name, Transform parent, float x, float y, float w, float h, Color color,
            bool pill = false, Vector2? anchor = null)
        {
            Image panel = Graphic(name, parent, x, y, w, h, anchor);
            Theme.StyleComicBox(panel, color, pill, h > 50 ? -5 : 0);
            return panel;
        }

        internal static TextMeshProUGUI Text(string name, Transform parent, float x, float y, float w, float h,
            float size, Color color, bool outline = true)
        {
            var pos = new Vector2(x, y);
            var half = new Vector2(w, h) * .5f;
            var center = Vector2.one * .5f;
            var text = Theme.CreateComicText(name, parent, center, center, pos - half, pos + half,
                "", size, color, addShadow: false);
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = size * .63f;
            text.overflowMode = TextOverflowModes.Ellipsis;
            if (outline) Theme.ApplyCrispTextOutline(text, .23f);
            return text;
        }

        internal static Image Bar(Transform parent, float y, float w, float h)
        {
            Image track = Graphic("Track", parent, 0, y, w, h);
            Image fill = Graphic("Fill", track.transform, 0, 0, w - 6, h - 6, new Vector2(0, .5f));
            fill.rectTransform.pivot = new Vector2(0, .5f);
            fill.rectTransform.anchoredPosition = new Vector2(3, 0);
            Theme.StyleProgressBar(track, fill, Theme.InkNavy, Theme.Emerald, h);
            return fill;
        }

        internal static void Fill(Image fill, float ratio, Color color)
        {
            RectTransform rt = fill.rectTransform;
            float width = ((RectTransform)rt.parent).sizeDelta.x - 6;
            rt.sizeDelta = new Vector2(width * ratio, rt.sizeDelta.y);
            fill.color = color;
        }
    }
}
