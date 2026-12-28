using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Theme = MotorBrawl.Visuals.CartoonUITheme;

namespace MotorBrawl.Scrap
{
    public sealed class ScrapBossHud : MonoBehaviour
    {
        private const int MutatorCount = 11;
        private const float BarWidth = 732;
        private readonly Image[] _zones = new Image[3];
        private readonly Image[] _chips = new Image[MutatorCount];
        private readonly Label[] _mutators = new Label[MutatorCount];
        private Canvas _canvas;
        private RectTransform _corner;
        private Image _boss, _health, _phaseBadge, _firstTick, _secondTick;
        private Image _objective, _progress;
        private Label _name, _phaseName, _title;
        private TextMeshProUGUI _numbers, _detail;
        private string _lastDetail;
        private int _hp = -1, _maxHp = -1, _phase = -1, _zoneMask = -1, _chipCount;
        private float _healthRatio = -1, _progressRatio = -1;
        private bool _invulnerable;

        public static ScrapBossHud Create()
        {
            Canvas canvas = ScrapUi.Overlay("Scrap Boss & Objectives", 59);
            var hud = canvas.gameObject.AddComponent<ScrapBossHud>();
            hud._canvas = canvas;
            hud.BuildBoss();
            hud.BuildCorner();
            LocalizationManager.OnLanguageChanged += hud.OnLanguageChanged;
            return hud;
        }

        private void BuildBoss()
        {
            // The player cards end at y=101. Keep the lower edge at 102, without a drop shadow.
            _boss = ScrapUi.Graphic("Boss", transform, 0, 138, 760, 72, new Vector2(.5f, 0));
            Theme.StyleComicBox(_boss, Theme.NavyPanel, false, 0);
            Transform root = _boss.transform;
            _name = new Label(ScrapUi.Text("Name", root, -232, 13, 256, 36, 31, Theme.SunGold));
            _numbers = ScrapUi.Text("HP", root, 0, 13, 184, 34, 29, Color.white);
            _phaseBadge = ScrapUi.Panel("Phase", root, 232, 13, 264, 32, Theme.HotCrimson, true);
            _phaseName = new Label(ScrapUi.Text("Stage", _phaseBadge.transform, 0, 0, 244, 30, 25, Theme.InkNavy, false));
            _health = ScrapUi.Bar(root, -17, BarWidth, 22);
            float third = (BarWidth - 6) / 3;
            _firstTick = ScrapUi.Graphic("One Third", root, -third * .5f, -17, 5, 22);
            _secondTick = ScrapUi.Graphic("Two Thirds", root, third * .5f, -17, 5, 22);
            _firstTick.color = _secondTick.color = Theme.InkNavy;
            _boss.gameObject.SetActive(false);
        }

        private void BuildCorner()
        {
            _corner = new GameObject("Objectives & Mutators", typeof(RectTransform)).GetComponent<RectTransform>();
            _corner.SetParent(transform, false);
            _corner.anchorMin = _corner.anchorMax = _corner.pivot = new Vector2(0, 1);
            _corner.anchoredPosition = _corner.sizeDelta = Vector2.zero;
            _objective = ScrapUi.Panel("Objective", _corner, 210, -68, 360, 78, Theme.NavyPanel, true);
            Transform root = _objective.transform;
            _title = new Label(ScrapUi.Text("Title", root, 0, 20, 320, 29, 26, Theme.SunGold));
            _detail = ScrapUi.Text("Status", root, 0, -6, 324, 25, 23, Color.white);
            _detail.richText = false;
            _progress = ScrapUi.Bar(root, -24, 308, 14);
            for (int i = 0; i < _zones.Length; i++)
            {
                Image dot = ScrapUi.Graphic("Zone", root, 65 + i * 36, 20, 29, 29);
                Theme.StyleComicCircle(dot, Theme.SoftSlate, 0);
                ScrapUi.Text("Zone Number", dot.transform, 0, 0, 23, 23, 17, Theme.InkNavy, false).text = "Z" + (i + 1);
                dot.gameObject.SetActive(false);
                _zones[i] = dot;
            }
            _objective.gameObject.SetActive(false);

            for (int i = 0; i < _chips.Length; i++)
            {
                Image chip = ScrapUi.Panel("Mutator", _corner, 0, 0, 116, 30, Theme.Emerald, true);
                _chips[i] = chip;
                _mutators[i] = new Label(ScrapUi.Text("Name", chip.transform, 0, 0, 104, 26, 21, Theme.InkNavy, false));
                chip.gameObject.SetActive(false);
            }
        }

        public void SetBossState(bool visible, string nameKey, string nameFallback, float hp, float maxHp,
            int phase1To3, string phaseKey, string phaseFallback, bool invulnerable)
        {
            if (_boss.gameObject.activeSelf != visible) _boss.gameObject.SetActive(visible);
            if (!visible) return;

            _name.Set(nameKey, nameFallback);
            int phase = nameKey == ScrapCatalog.GetEnemyNameKey(ScrapEnemyKind.Titan) ? 0 : Mathf.Clamp(phase1To3, 0, 3);
            if (phase > 0) _phaseName.Set(phaseKey, phaseFallback);
            if (_phase != phase)
            {
                bool segmented = phase > 0;
                _phaseBadge.gameObject.SetActive(segmented);
                _firstTick.gameObject.SetActive(segmented);
                _secondTick.gameObject.SetActive(segmented);
                _numbers.rectTransform.anchoredPosition = new Vector2(segmented ? 0 : 232, 13);
            }

            int current = Mathf.Max(0, Mathf.CeilToInt(hp));
            int maximum = Mathf.Max(0, Mathf.CeilToInt(maxHp));
            if (current != _hp || maximum != _maxHp)
            {
                _hp = current;
                _maxHp = maximum;
                _numbers.SetText("{0} / {1}", current, maximum);
            }
            float ratio = maxHp > 0 ? Mathf.Clamp01(hp / maxHp) : 0;
            if (ratio != _healthRatio || phase != _phase || invulnerable != _invulnerable)
            {
                _healthRatio = ratio;
                _phase = phase;
                _invulnerable = invulnerable;
                Color color = phase == 1 ? Theme.ArcadeBlue : phase == 2 ? Theme.HotOrange : Theme.HotCrimson;
                _phaseBadge.color = invulnerable ? Theme.SunGold : color;
                ScrapUi.Fill(_health, ratio, invulnerable ? Color.white : color);
            }
        }

        public void SetObjectiveProgress(bool visible, string titleKey, string titleFallback, string detailText,
            float progress01, Color accentColor, int zoneHoldMask = -1)
        {
            visible &= titleKey != ScrapCatalog.GetObjectiveKey(ScrapObjective.Elimination)
                && titleKey != ScrapCatalog.GetObjectiveKey(ScrapObjective.Defense)
                && titleKey != ScrapCatalog.GetObjectiveKey(ScrapObjective.Survival)
                && titleKey != ScrapCatalog.GetObjectiveKey(ScrapObjective.Boss);
            if (_objective.gameObject.activeSelf != visible) _objective.gameObject.SetActive(visible);
            if (!visible) return;

            _title.Set(titleKey, titleFallback);
            // The caller supplies the localized numbers and units for the current objective.
            if (_lastDetail != detailText)
            {
                _lastDetail = detailText;
                _detail.text = detailText ?? "";
            }
            float ratio = Mathf.Clamp01(progress01);
            if (ratio != _progressRatio || _progress.color != accentColor)
            {
                _progressRatio = ratio;
                _title.Text.color = accentColor;
                ScrapUi.Fill(_progress, ratio, accentColor);
            }
            if (_zoneMask == zoneHoldMask) return;
            _zoneMask = zoneHoldMask;
            bool territory = zoneHoldMask >= 0;
            _title.Text.rectTransform.anchoredPosition = new Vector2(territory ? -55 : 0, 20);
            _title.Text.rectTransform.sizeDelta = new Vector2(territory ? 202 : 320, 29);
            for (int i = 0; i < _zones.Length; i++)
            {
                Image dot = _zones[i];
                if (dot.gameObject.activeSelf != territory) dot.gameObject.SetActive(territory);
                if (!territory) continue;
                switch ((zoneHoldMask >> (i * 2)) & 3)
                {
                    case 1: dot.color = Theme.Emerald; break;
                    case 2: dot.color = Theme.SunGold; break;
                    case 3: dot.color = Theme.HotCrimson; break;
                    default: dot.color = Theme.SoftSlate; break;
                }
            }
        }

        public void SetActiveMutators(string[] nameKeys, string[] fallbacks, bool[] isAdverse)
        {
            int length = Mathf.Max(nameKeys?.Length ?? 0, fallbacks?.Length ?? 0);
            int count = 0;
            for (int i = 0; i < length && count < _chips.Length; i++)
            {
                string key = i < (nameKeys?.Length ?? 0) ? nameKeys[i] : null;
                string fallback = i < (fallbacks?.Length ?? 0) ? fallbacks[i] : null;
                if (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(fallback)) continue;
                _mutators[count].Set(key, fallback);
                _chips[count].color = i < (isAdverse?.Length ?? 0) && isAdverse[i] ? Theme.HotCrimson : Theme.Emerald;
                count++;
            }
            if (_chipCount == count) return;
            for (int i = count; i < _chipCount; i++) _chips[i].gameObject.SetActive(false);
            _chipCount = count;
            int columns = count <= 4 ? 2 : 3;
            for (int i = 0; i < count; i++)
            {
                int row = i / columns;
                int rowSize = Mathf.Min(columns, count - row * columns);
                float pitch = 366f / rowSize;
                float x = 210 + (i % columns - (rowSize - 1) * .5f) * pitch;
                _chips[i].rectTransform.anchoredPosition = new Vector2(x, -132 - row * 34);
                _chips[i].rectTransform.sizeDelta = new Vector2(pitch - 6, 30);
                _mutators[i].Text.rectTransform.sizeDelta = new Vector2(pitch - 20, 26);
                _chips[i].gameObject.SetActive(true);
            }
        }

        public void SetVisible(bool visible) => _canvas.enabled = visible;

        private void LateUpdate()
        {
            if (!_canvas.enabled) return;
            // Keep the corner clear of the dashboard on narrow screens and combo toasts on ultrawide.
            Vector2 size = ((RectTransform)transform).rect.size;
            float scale = Mathf.Clamp01(Mathf.Min((size.x * .5f - 340) / 400, (size.y * .5f - 180) / 250));
            if (_corner.localScale.x != scale) _corner.localScale = Vector3.one * scale;
            if (_invulnerable && _boss.gameObject.activeSelf)
                _health.color = Color.Lerp(Color.white, Theme.SunGold, .5f + .5f * Mathf.Sin(Time.time * 14f));
        }

        private void OnLanguageChanged(GameLanguage language)
        {
            _name.Relabel();
            _phaseName.Relabel();
            _title.Relabel();
            foreach (Label mutator in _mutators) mutator.Relabel();
        }

        private void OnDestroy() => LocalizationManager.OnLanguageChanged -= OnLanguageChanged;

        // Snapshot each key, since the manager can reuse and overwrite its arrays between calls.
        private sealed class Label
        {
            internal readonly TextMeshProUGUI Text;
            private string _key, _fallback;

            internal Label(TextMeshProUGUI text) => Text = text;

            internal void Set(string key, string fallback)
            {
                if (_key == key && _fallback == fallback) return;
                _key = key;
                _fallback = fallback;
                Relabel();
            }

            internal void Relabel() => Text.text = LocalizationManager.Get(_key, _fallback);
        }
    }
}
