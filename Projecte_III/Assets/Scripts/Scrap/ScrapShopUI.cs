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
    public sealed class ScrapShopUI : MonoBehaviour
    {
        public struct UpgradeSlotView
        {
            public ScrapUpgrade Upgrade;
            public int Level;
            public int MaxLevel;
            public int NextCost;
            public bool CanRefund;
            public string EffectLabel;
        }

        public struct PlayerShopView
        {
            public bool Active;
            public bool IsCpu;
            public string Label;
            public Color AccentColor;
            public int Scrap;
            public float Hp;
            public float MaxHp;
            public bool Ready;
            public UpgradeSlotView[] Upgrades;
        }

        public struct WavePreviewEntry
        {
            public ScrapEnemyKind Kind;
            public int Count;
        }

        private const int UpgradeCount = ScrapUpgradeLedger.UpgradeCount;
        private const int LeftColumnRows = 6;
        private const int HealCar = UpgradeCount, Repair = HealCar + 1, RefundAll = Repair + 1, Ready = RefundAll + 1;
        private readonly Bay[] _bays = new Bay[ScrapMatchEngine.MaxPlayers];
        private readonly string[] _upgrades = new string[UpgradeCount];
        private readonly int[] _counts = new int[(int)ScrapEnemyKind.EscortTruck + 1];
        private readonly TextMeshProUGUI[] _preview = new TextMeshProUGUI[(int)ScrapEnemyKind.EscortTruck + 1];
        private Func<int, ScrapUpgrade, bool> _buy, _refund;
        private Func<int, bool> _refundAll, _repair, _healCar;
        private Action<int> _toggleReady;
        private PlayerInputs[] _inputs;
        private RectTransform _layout;
        private TextMeshProUGUI _title, _next, _reactor, _clock;
        private string _walletFormat, _reactorFormat, _hpFormat, _ready, _done, _notReady, _max, _auto, _healCarText, _repairText, _refundText;
        private int _nextWave, _totalWaves, _seconds, _hp, _maxHp;
        private int _reactorRepairHp = (int)ScrapUpgradeLedger.ReactorRepairHp;
        private ScrapObjective _objective;

        public bool IsOpen { get; private set; }

        private static bool IsOnlineClientSession =>
            OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.IsClientOnly;

        private static int LocalPointerSlot => IsOnlineClientSession
            ? Mathf.Clamp(OnlineMultiplayerManager.Instance.LocalSlotIndex, 0, ScrapMatchEngine.MaxPlayers - 1)
            : 0;

        public static ScrapShopUI Create(
            Func<int, ScrapUpgrade, bool> onBuyUpgrade,
            Func<int, ScrapUpgrade, bool> onRefundUpgrade,
            Func<int, bool> onRefundAll,
            Func<int, bool> onRepairReactor,
            Action<int> onToggleReady,
            Func<int, bool> onHealCar = null)
        {
            Canvas canvas = ScrapUi.Overlay("Scrap Shop", 66);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var ui = canvas.gameObject.AddComponent<ScrapShopUI>();
            ui._buy = onBuyUpgrade;
            ui._refund = onRefundUpgrade;
            ui._refundAll = onRefundAll;
            ui._repair = onRepairReactor;
            ui._healCar = onHealCar;
            ui._toggleReady = onToggleReady;
            ui.Build();
            LocalizationManager.OnLanguageChanged += ui.OnLanguageChanged;
            ui.Close();
            return ui;
        }

        private void Build()
        {
            Image shade = ScrapUi.Graphic("Dimmer", transform, 0, 0, 0, 0);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.color = new Color(.025f, .005f, .07f, .84f);
            shade.raycastTarget = true;

            _layout = new GameObject("Shop", typeof(RectTransform)).GetComponent<RectTransform>();
            _layout.SetParent(transform, false);
            _layout.sizeDelta = new Vector2(1920, 1080);
            Transform header = ScrapUi.Panel("Next Wave", _layout, 0, 448, 1860, 144, Theme.NavyPanel).transform;
            _title = ScrapUi.Text("Title", header, -698, 31, 414, 62, 52, Theme.SunGold);
            _next = ScrapUi.Text("Objective", header, -114, 31, 710, 56, 38, Color.white);
            Image timer = ScrapUi.Panel("Countdown", header, 349, 31, 156, 54, Theme.SunGold, true);
            _clock = ScrapUi.Text("Seconds", timer.transform, 0, 0, 124, 48, 40, Theme.InkNavy, false);
            Image reactor = ScrapUi.Panel("Reactor", header, 680, 31, 454, 54, Theme.NavyDeep, true);
            _reactor = ScrapUi.Text("HP", reactor.transform, 0, 0, 418, 48, 34, Theme.Emerald);
            for (int i = 0; i < _preview.Length; i++)
            {
                Image pill = ScrapUi.Panel("Enemy", header, 0, -31, 220, 36, Theme.ArcadeBlue, true);
                _preview[i] = ScrapUi.Text("Count", pill.transform, 0, 0, 200, 34, 26, Theme.InkNavy, false);
            }
            for (int i = 0; i < _bays.Length; i++) _bays[i] = new Bay(this, i);
        }

        public void Open(int nextWave, int totalWaves, ScrapObjective nextObjective, WavePreviewEntry[] previewEntries,
            float timeRemainingSec, float reactorHp, float reactorMaxHp, PlayerShopView[] players, PlayerInputs[] playerInputs,
            int reactorRepairHp = (int)ScrapUpgradeLedger.ReactorRepairHp)
        {
            _nextWave = nextWave;
            _totalWaves = totalWaves;
            _objective = nextObjective;
            _inputs = playerInputs;
            _reactorRepairHp = Mathf.Max(10, reactorRepairHp);
            _seconds = _hp = _maxHp = -1;
            Array.Clear(_counts, 0, _counts.Length);
            if (previewEntries != null)
            {
                foreach (WavePreviewEntry entry in previewEntries)
                    if ((int)entry.Kind < _counts.Length && entry.Count > 0) _counts[(int)entry.Kind] += entry.Count;
            }
            IsOpen = true;
            gameObject.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            FitScreen();
            LoadLanguage();
            foreach (Bay bay in _bays) bay.Hide();
            Refresh(timeRemainingSec, reactorHp, reactorMaxHp, players);
        }

        public void Refresh(float timeRemainingSec, float reactorHp, float reactorMaxHp, PlayerShopView[] players)
        {
            if (!IsOpen) return;
            int seconds = Mathf.Max(0, Mathf.CeilToInt(timeRemainingSec));
            if (seconds != _seconds)
            {
                _seconds = seconds;
                _clock.SetText("{0}s", seconds);
                _clock.color = seconds <= 5 ? Theme.HotCrimson : Theme.InkNavy;
            }
            int hp = Mathf.Max(0, Mathf.CeilToInt(reactorHp));
            int maxHp = Mathf.Max(0, Mathf.CeilToInt(reactorMaxHp));
            if (hp != _hp || maxHp != _maxHp)
            {
                _hp = hp;
                _maxHp = maxHp;
                _reactor.SetText(_reactorFormat, hp, maxHp);
                _reactor.color = hp < maxHp * .25f ? Theme.HotCrimson : hp < maxHp * .55f ? Theme.SunGold : Theme.Emerald;
            }

            // Compact the grid, but keep input devices and all transactions indexed by original slot.
            int slots = Mathf.Min(players?.Length ?? 0, _bays.Length);
            int active = 0;
            for (int i = 0; i < slots; i++) if (players[i].Active) active++;
            int position = 0;
            for (int i = 0; i < _bays.Length; i++)
            {
                if (i >= slots || !players[i].Active) _bays[i].Hide();
                else _bays[i].Draw(players[i], position++, active, reactorHp < reactorMaxHp);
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
            // PlayerInputs samples held controls in Update. A ready callback may close the shop.
            for (int i = 0; i < _bays.Length && IsOpen; i++) _bays[i].Poll();
        }

        private void LoadLanguage()
        {
            _title.text = LocalizationManager.Get("scrap.shop.title", "UPGRADE SHOP");
            string objective = LocalizationManager.Get(ScrapCatalog.GetObjectiveKey(_objective), _objective.ToString().ToUpperInvariant());
            string wavePair = _totalWaves <= 0 ? (_nextWave + " / \u221E") : (_nextWave + " / " + _totalWaves);
            _next.text = string.Format(LocalizationManager.Get("scrap.shop.next_wave", "NEXT: WAVE {0} - {1}"),
                wavePair, objective);
            _walletFormat = LocalizationManager.Get("scrap.hud.wallet", "SCRAP: {0}");
            _reactorFormat = LocalizationManager.Get("scrap.reactor", "REACTOR") + "  {0} / {1}";
            _hpFormat = LocalizationManager.Get("scrap.shop.hp_pill", "HP {0}/{1}");
            _healCarText = LocalizationManager.Get("scrap.shop.heal_car", "HEAL CAR (+50% / 15)");
            string repairRaw = LocalizationManager.Get("scrap.shop.repair", "FIX REACTOR (+40 / 10)");
            _repairText = _reactorRepairHp != (int)ScrapUpgradeLedger.ReactorRepairHp
                ? repairRaw.Replace("+40", "+" + _reactorRepairHp)
                : repairRaw;
            _refundText = LocalizationManager.Get("scrap.shop.refund_all", "REFUND ALL");
            _ready = LocalizationManager.Get("scrap.shop.ready", "READY");
            _done = LocalizationManager.Get("scrap.shop.ready_done", "READY!");
            _notReady = LocalizationManager.Get("scrap.shop.not_ready", "NOT READY");
            _max = LocalizationManager.Get("scrap.shop.max", "MAX");
            _auto = LocalizationManager.Get("scrap.shop.cpu_auto", "CPU AUTO-UPGRADE");
            _upgrades[(int)ScrapUpgrade.Engine] = LocalizationManager.Get("scrap.upgrade.engine", "ENGINE");
            _upgrades[(int)ScrapUpgrade.Acceleration] = LocalizationManager.Get("scrap.upgrade.acceleration", "ACCELERATION");
            _upgrades[(int)ScrapUpgrade.Armor] = LocalizationManager.Get("scrap.upgrade.armor", "ARMOR");
            _upgrades[(int)ScrapUpgrade.Mass] = LocalizationManager.Get("scrap.upgrade.mass", "MASS");
            _upgrades[(int)ScrapUpgrade.Resistance] = LocalizationManager.Get("scrap.upgrade.resistance", "RESISTANCE");
            _upgrades[(int)ScrapUpgrade.Stability] = LocalizationManager.Get("scrap.upgrade.stability", "STABILITY");
            _upgrades[(int)ScrapUpgrade.Turbo] = LocalizationManager.Get("scrap.upgrade.turbo", "TURBO");
            _upgrades[(int)ScrapUpgrade.Regeneration] = LocalizationManager.Get("scrap.upgrade.regeneration", "REGENERATION");
            _upgrades[(int)ScrapUpgrade.Repair] = LocalizationManager.Get("scrap.upgrade.repair", "REVIVE SPEED");
            _upgrades[(int)ScrapUpgrade.Destruction] = LocalizationManager.Get("scrap.upgrade.destruction", "DESTRUCTION");
            _upgrades[(int)ScrapUpgrade.Lifesteal] = LocalizationManager.Get("scrap.upgrade.lifesteal", "LIFESTEAL");
            DrawPreview();
        }

        private void DrawPreview()
        {
            int count = 0;
            foreach (int n in _counts) if (n > 0) count++;
            int columns = count > 8 ? (count + 1) / 2 : count;
            int index = 0;
            for (int i = 0; i < _counts.Length; i++)
            {
                if (_counts[i] == 0) continue;
                ScrapEnemyKind kind = (ScrapEnemyKind)i;
                string key = ScrapCatalog.GetEnemyNameKey(kind);
                string fallback = kind == ScrapEnemyKind.EscortTruck ? "ESCORT TRUCK" : kind.ToString().ToUpperInvariant();
                // The M1 catalog defaults unlisted future enemy kinds to Rookie.
                string name = kind != ScrapEnemyKind.Rookie && key == "scrap.enemy.rookie"
                    ? fallback : LocalizationManager.Get(key, fallback);
                int row = index / columns;
                int length = Mathf.Min(columns, count - row * columns);
                float pitch = Mathf.Min(300f, 1820f / columns);
                float height = count > 8 ? 29 : 40;
                TextMeshProUGUI label = _preview[index];
                RectTransform pill = (RectTransform)label.transform.parent;
                pill.gameObject.SetActive(true);
                pill.anchoredPosition = new Vector2((index % columns - (length - 1) * .5f) * pitch,
                    count > 8 ? -18 - row * 33 : -30);
                pill.sizeDelta = new Vector2(pitch - 8, height);
                label.rectTransform.sizeDelta = new Vector2(pitch - 30, height - 2);
                label.text = name + "  x" + _counts[i];
                index++;
            }
            for (; index < _preview.Length; index++) _preview[index].transform.parent.gameObject.SetActive(false);
        }

        private void OnLanguageChanged(GameLanguage language)
        {
            if (!IsOpen) return;
            LoadLanguage();
            _reactor.SetText(_reactorFormat, _hp, _maxHp);
            foreach (Bay bay in _bays) bay.Relabel();
        }

        private void OnDestroy() => LocalizationManager.OnLanguageChanged -= OnLanguageChanged;

        [Flags]
        private enum Keys { Up = 1, Down = 2, Left = 4, Right = 8, Accept = 16, Decline = 32 }

        private sealed class Bay
        {
            private readonly ScrapShopUI _shop;
            private readonly int _slot;
            private readonly string _defaultLabel;
            private readonly RectTransform _root, _body, _cursor;
            private readonly Image _badge, _hpPill, _status;
            private readonly TextMeshProUGUI _name, _hpText, _wallet, _state, _cpu;
            private readonly Row[] _rows = new Row[UpgradeCount];
            private readonly Control _healCarButton, _repairButton, _refundButton, _readyButton;
            private PlayerShopView _last;
            private int _position, _active, _selected, _actionFrame;
            private Keys _held;

            internal Bay(ScrapShopUI shop, int slot)
            {
                _shop = shop;
                _slot = slot;
                _defaultLabel = "P" + (slot + 1);
                _root = ScrapUi.Panel(_defaultLabel, shop._layout, 0, 0, 920, 420, Theme.NavyPanel).rectTransform;
                _badge = ScrapUi.Panel("Badge", _root, -362, 0, 156, 48, Theme.ArcadeBlue, true);
                _name = ScrapUi.Text("Driver", _badge.transform, 0, 0, 134, 43, 33, Color.white);
                _name.richText = false;
                _hpPill = ScrapUi.Panel("CarHP", _root, -196, 0, 160, 44, Theme.NavyDeep, true);
                _hpText = ScrapUi.Text("HP", _hpPill.transform, 0, 0, 144, 38, 26, Theme.Emerald);
                _wallet = ScrapUi.Text("Scrap", _root, 20, 0, 250, 48, 34, Theme.SunGold);
                _status = ScrapUi.Panel("Status", _root, 304, 0, 276, 44, Theme.NavyDeep, true);
                _state = ScrapUi.Text("Ready", _status.transform, 0, 0, 252, 40, 29, Color.white);
                _cpu = ScrapUi.Text("Auto Upgrade", _root, 0, -30, 844, 52, 40, Theme.ArcadeBlue);
                _body = new GameObject("Controls", typeof(RectTransform)).GetComponent<RectTransform>();
                _body.SetParent(_root, false);
                _body.sizeDelta = Vector2.zero;
                Image cursor = ScrapUi.Graphic("Selection", _body, 0, 0, 446, 54);
                Theme.StyleComicBox(cursor, Theme.SunGold, false, 0, false);
                _cursor = cursor.rectTransform;
                for (int i = 0; i < _rows.Length; i++) _rows[i] = new Row(this, i);
                _healCarButton = new Control(this, _body, HealCar, false, -336, 216, 54, 24);
                _repairButton = new Control(this, _body, Repair, false, -108, 220, 54, 24);
                _refundButton = new Control(this, _body, RefundAll, false, 104, 184, 54, 26);
                _readyButton = new Control(this, _body, Ready, false, 322, 232, 54, 34);
                Hide();
            }

            internal void Hide()
            {
                _last = default;
                if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false);
            }

            private void Place(int position, int active, bool cpu)
            {
                _position = position;
                _active = active;
                float x = active == 1 ? 0 : position % 2 == 0 ? -470 : 470;
                float y = active <= 2 ? -74 : position < 2 ? 146 : -296;
                float spacing = active <= 2 ? 1.3f : 1f;
                _root.anchoredPosition = new Vector2(x, y);
                _root.sizeDelta = new Vector2(920, cpu ? 140 : 420 * spacing);
                float header = cpu ? 29 : 169 * spacing;
                _badge.rectTransform.anchoredPosition = new Vector2(-362, header);
                _hpPill.rectTransform.anchoredPosition = new Vector2(-196, header);
                _wallet.rectTransform.anchoredPosition = new Vector2(20, header);
                _status.rectTransform.anchoredPosition = new Vector2(304, header);
                _body.gameObject.SetActive(!cpu);
                _cpu.gameObject.SetActive(cpu);
                if (cpu) return;
                for (int i = 0; i < _rows.Length; i++)
                {
                    bool rightCol = i >= LeftColumnRows;
                    int rowInCol = rightCol ? (i - LeftColumnRows) : i;
                    _rows[i].Root.anchoredPosition = new Vector2(rightCol ? 224 : -224, (116 - 44 * rowInCol) * spacing);
                }
                _healCarButton.Place(-168 * spacing);
                _repairButton.Place(-168 * spacing);
                _refundButton.Place(-168 * spacing);
                _readyButton.Place(-168 * spacing);
                Select(_selected);
            }

            internal void Draw(PlayerShopView player, int position, int active, bool damaged)
            {
                bool reset = !_last.Active || _last.IsCpu != player.IsCpu;
                if (reset)
                {
                    _selected = 0;
                    _held = player.IsCpu ? 0 : ReadKeys();
                    _actionFrame = Time.frameCount;
                    _root.gameObject.SetActive(true);
                }
                if (reset || position != _position || active != _active) Place(position, active, player.IsCpu);
                if (reset || player.Label != _last.Label)
                    _name.text = string.IsNullOrEmpty(player.Label) ? _defaultLabel : player.Label;
                if (reset || player.AccentColor != _last.AccentColor)
                    _badge.color = player.AccentColor.a > 0 ? player.AccentColor : Theme.GetPlayerAccentColor(_slot);
                bool walletChanged = reset || player.Scrap != _last.Scrap;
                bool hpChanged = reset || Mathf.CeilToInt(player.Hp) != Mathf.CeilToInt(_last.Hp) || Mathf.CeilToInt(player.MaxHp) != Mathf.CeilToInt(_last.MaxHp);
                bool readyChanged = reset || player.Ready != _last.Ready;
                _last = player;
                if (reset) Relabel();
                else
                {
                    if (walletChanged) _wallet.SetText(_shop._walletFormat, player.Scrap);
                    if (hpChanged) DrawCarHp();
                    if (readyChanged) DrawReady();
                }
                if (player.IsCpu) return;
                bool refundable = false;
                for (int i = 0; i < _rows.Length; i++)
                {
                    UpgradeSlotView data = i < (player.Upgrades?.Length ?? 0) ? player.Upgrades[i] : default;
                    _rows[i].Draw(data, player.Scrap, reset);
                    refundable |= data.CanRefund;
                }
                bool carDamaged = player.MaxHp > 0.5f && player.Hp < player.MaxHp - 0.01f;
                _healCarButton.Enable(carDamaged && player.Scrap >= ScrapUpgradeLedger.CarHealCost, Theme.Emerald);
                _repairButton.Enable(damaged && player.Scrap >= ScrapUpgradeLedger.ReactorRepairCost, Theme.ArcadeBlue);
                _refundButton.Enable(refundable, Theme.CreamCard);
            }

            private void DrawCarHp()
            {
                int hp = Mathf.Max(0, Mathf.CeilToInt(_last.Hp));
                int maxHp = Mathf.Max(1, Mathf.CeilToInt(_last.MaxHp > 0.5f ? _last.MaxHp : ScrapCatalog.BasePlayerMaxHp));
                _hpText.SetText(_shop._hpFormat, hp, maxHp);
                float ratio = hp / (float)maxHp;
                _hpText.color = ratio >= 0.75f ? Theme.Emerald : ratio >= 0.40f ? Theme.SunGold : Theme.HotCrimson;
            }

            private void DrawReady()
            {
                _status.color = _last.Ready ? Theme.EmeraldDark : Theme.NavyDeep;
                _state.text = _last.Ready ? _shop._done : _shop._notReady;
                if (_last.IsCpu) return;
                _readyButton.Label.text = _last.Ready ? _shop._done : _shop._ready;
                _readyButton.Enable(true, _last.Ready ? Theme.Emerald : Theme.ArcadeBlue);
            }

            internal void Relabel()
            {
                if (!_last.Active) return;
                _wallet.SetText(_shop._walletFormat, _last.Scrap);
                DrawCarHp();
                DrawReady();
                if (_last.IsCpu) _cpu.text = _shop._auto;
                else
                {
                    _healCarButton.Label.text = _shop._healCarText;
                    _repairButton.Label.text = _shop._repairText;
                    _refundButton.Label.text = _shop._refundText;
                    for (int i = 0; i < _rows.Length; i++) _rows[i].Relabel(_shop._upgrades[i], _shop._max);
                }
            }

            private void Select(int index)
            {
                _selected = index;
                RectTransform target = index < UpgradeCount ? _rows[index].Root
                    : index == HealCar ? _healCarButton.Root
                    : index == Repair ? _repairButton.Root
                    : index == RefundAll ? _refundButton.Root : _readyButton.Root;
                _cursor.anchoredPosition = target.anchoredPosition;
                _cursor.sizeDelta = target.sizeDelta + new Vector2(8, 8);
            }

            private Keys ReadKeys()
            {
                bool isOnlineClient = IsOnlineClientSession;
                if (isOnlineClient && _slot != LocalPointerSlot)
                    return 0;

                PlayerInputs input = _slot < (_shop._inputs?.Length ?? 0) ? _shop._inputs[_slot] : null;
                bool useDirectLocalDevice = isOnlineClient
                    || (OnlineMultiplayerManager.Instance != null
                        && OnlineMultiplayerManager.Instance.IsHost
                        && _slot == 0
                        && (input == null || !input.Inited()));

                if (useDirectLocalDevice)
                    return ReadDirectLocalKeys();

                if (input == null) return 0;
                Keys held = 0;
                if (input.MenuUp) held |= Keys.Up;
                if (input.MenuDown) held |= Keys.Down;
                if (input.MenuLeft) held |= Keys.Left;
                if (input.MenuRight) held |= Keys.Right;
                if (input.MenuAccept) held |= Keys.Accept;
                if (input.MenuDecline) held |= Keys.Decline;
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
                    if (kb.upArrowKey.isPressed || kb.wKey.isPressed) held |= Keys.Up;
                    if (kb.downArrowKey.isPressed || kb.sKey.isPressed) held |= Keys.Down;
                    if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) held |= Keys.Left;
                    if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) held |= Keys.Right;
                    if (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed) held |= Keys.Accept;
                    if (kb.backspaceKey.isPressed) held |= Keys.Decline;
                }
                var pads = Gamepad.all;
                for (int i = 0; i < pads.Count; i++)
                {
                    Gamepad pad = pads[i];
                    if (pad == null) continue;
                    Vector2 stick = pad.leftStick.ReadValue();
                    if (pad.dpad.up.isPressed || stick.y > 0.55f) held |= Keys.Up;
                    if (pad.dpad.down.isPressed || stick.y < -0.55f) held |= Keys.Down;
                    if (pad.dpad.left.isPressed || stick.x < -0.55f) held |= Keys.Left;
                    if (pad.dpad.right.isPressed || stick.x > 0.55f) held |= Keys.Right;
                    if (pad.buttonSouth.isPressed) held |= Keys.Accept;
                    if (pad.buttonEast.isPressed) held |= Keys.Decline;
                }
                return held;
            }

            internal bool AllowsPointer => _slot == LocalPointerSlot;

            internal void Poll()
            {
                if (!_last.Active || _last.IsCpu) return;
                Keys held = ReadKeys();
                Keys pressed = held & ~_held;
                _held = held;
                if (pressed == 0 || !CanAct) return;

                int dx = ((pressed & Keys.Right) != 0 ? 1 : 0) - ((pressed & Keys.Left) != 0 ? 1 : 0);
                int dy = ((pressed & Keys.Down) != 0 ? 1 : 0) - ((pressed & Keys.Up) != 0 ? 1 : 0);
                if (dy != 0) MoveVertical(dy);
                else if (dx != 0)
                {
                    if (_selected < UpgradeCount)
                    {
                        bool rightCol = _selected >= LeftColumnRows;
                        int rowInCol = rightCol ? (_selected - LeftColumnRows) : _selected;
                        int target = dx > 0
                            ? Mathf.Min(UpgradeCount - 1, LeftColumnRows + rowInCol)
                            : Mathf.Clamp(rowInCol, 0, LeftColumnRows - 1);
                        Select(target);
                    }
                    else Select(Mathf.Clamp(_selected + dx, HealCar, Ready));
                }
                if ((pressed & Keys.Decline) != 0) Act(_selected, true);
                else if ((pressed & Keys.Accept) != 0) Act(_selected, false);
            }

            private void MoveVertical(int direction)
            {
                // Left column (0..5) & right column (6..10) wrap cleanly through the 4-button action bar.
                if (_selected >= UpgradeCount)
                {
                    bool rightSide = _selected >= RefundAll;
                    int colStart = rightSide ? LeftColumnRows : 0;
                    int colEnd = rightSide ? (UpgradeCount - 1) : (LeftColumnRows - 1);
                    Select(direction > 0 ? colStart : colEnd);
                }
                else
                {
                    bool rightCol = _selected >= LeftColumnRows;
                    int colStart = rightCol ? LeftColumnRows : 0;
                    int colEnd = rightCol ? (UpgradeCount - 1) : (LeftColumnRows - 1);
                    int next = _selected + direction;
                    if (next < colStart || next > colEnd)
                        Select(rightCol ? Ready : HealCar);
                    else Select(next);
                }
            }

            private bool CanAct => _shop.IsOpen && _last.Active && !_last.IsCpu && Time.timeScale > 0
                && Time.frameCount != _actionFrame
                && (!IsOnlineClientSession || _slot == LocalPointerSlot);

            private void Act(int index, bool refund)
            {
                if (!CanAct || refund && index >= UpgradeCount) return;
                _actionFrame = Time.frameCount;
                Select(index);
                // Only the manager mutates the ledger. Refresh supplies the authoritative result.
                if (index < UpgradeCount)
                {
                    if (refund && _rows[index].Refund.Enabled) _shop._refund?.Invoke(_slot, (ScrapUpgrade)index);
                    else if (!refund && _rows[index].Buy.Enabled) _shop._buy?.Invoke(_slot, (ScrapUpgrade)index);
                }
                else if (index == Ready) _shop._toggleReady?.Invoke(_slot);
                else if (index == HealCar && _healCarButton.Enabled) _shop._healCar?.Invoke(_slot);
                else if (index == Repair && _repairButton.Enabled) _shop._repair?.Invoke(_slot);
                else if (index == RefundAll && _refundButton.Enabled) _shop._refundAll?.Invoke(_slot);
            }

            private sealed class Control
            {
                internal readonly TextMeshProUGUI Label;
                internal readonly RectTransform Root;
                internal bool Enabled { get; private set; }
                private readonly Bay _bay;
                private readonly Image _face;
                private readonly Button _button;

                internal Control(Bay bay, Transform parent, int index, bool refund, float x, float width, float height, float size)
                {
                    _bay = bay;
                    string name = index == HealCar ? "Heal Car"
                        : index == Repair ? "Repair Reactor"
                        : index == RefundAll ? "Refund All"
                        : index == Ready ? "Ready" : refund ? "Refund" : "Buy";
                    _face = ScrapUi.Panel(name, parent, x, 0, width, height, Theme.CreamCard, index < UpgradeCount);
                    Root = _face.rectTransform;
                    Label = ScrapUi.Text("Label", Root, 0, 0, width - 12, height - 4, size, Theme.InkNavy, false);
                    if (refund) Label.text = "-";
                    // F-269 (#2): Attach pointer buttons to all bays and gate interactability to LocalPointerSlot
                    // (Bay 0 locally / on Host; Bay LocalSlotIndex on Online Clients).
                    _face.raycastTarget = bay.AllowsPointer;
                    _button = _face.gameObject.AddComponent<Button>();
                    _button.targetGraphic = _face;
                    _button.navigation = new Navigation { mode = Navigation.Mode.None };
                    ColorBlock colors = _button.colors;
                    colors.disabledColor = Color.white;
                    colors.highlightedColor = new Color(.84f, .9f, 1f);
                    _button.colors = colors;
                    _button.interactable = bay.AllowsPointer;
                    _button.onClick.AddListener(() =>
                    {
                        if (bay.AllowsPointer) bay.Act(index, refund);
                    });
                }

                internal void Place(float y) => Root.anchoredPosition = new Vector2(Root.anchoredPosition.x, y);

                internal void Enable(bool enabled, Color color)
                {
                    Enabled = enabled;
                    _face.color = enabled ? color : Theme.NavyPanelMid;
                    Label.color = enabled ? Theme.InkNavy : Theme.SoftSlate;
                    bool pointerAllowed = _bay != null && _bay.AllowsPointer;
                    _face.raycastTarget = pointerAllowed;
                    if (_button != null) _button.interactable = enabled && pointerAllowed;
                }
            }

            private sealed class Row
            {
                internal readonly RectTransform Root;
                internal readonly Control Buy, Refund;
                private readonly TextMeshProUGUI _name, _level, _effect;
                private UpgradeSlotView _last;
                private string _max;

                internal Row(Bay bay, int index)
                {
                    Root = ScrapUi.Panel(((ScrapUpgrade)index).ToString(), bay._body, 0, 0, 438, 40, Theme.NavyDeep).rectTransform;
                    // F-214: Crisp framed custom upgrade icon on the left side of every Shop upgrade row!
                    Image iconFrame = ScrapUi.Panel("IconFrame", Root, -196, 0, 34, 34, Theme.CreamCard, true);
                    Image iconImg = ScrapUi.Graphic("Icon", iconFrame.transform, 0, 0, 28, 28);
                    iconImg.sprite = ScrapIconFactory.GetUpgradeIcon((ScrapUpgrade)index);
                    iconImg.preserveAspect = true;
                    iconImg.color = Color.white;

                    _name = ScrapUi.Text("Upgrade", Root, -110, 0, 132, 34, 21, Color.white, false);
                    _name.alignment = TextAlignmentOptions.Left;
                    _level = ScrapUi.Text("Level", Root, -18, 0, 44, 32, 21, Theme.SunGold, false);
                    _effect = ScrapUi.Text("Effect", Root, 40, 0, 68, 32, 20, Theme.Emerald, false);
                    _effect.richText = false;
                    Buy = new Control(bay, Root, index, false, 118, 74, 32, 23);
                    Refund = new Control(bay, Root, index, true, 185, 44, 32, 28);
                }

                internal void Relabel(string name, string max)
                {
                    _name.text = name;
                    _max = max;
                    if (_last.NextCost == 0) Buy.Label.text = max;
                }

                internal void Draw(UpgradeSlotView data, int scrap, bool reset)
                {
                    // The manager can reuse its arrays, so compare against a copy of each slot.
                    if (reset || data.Level != _last.Level || data.MaxLevel != _last.MaxLevel)
                        _level.SetText("{0}/{1}", data.Level, data.MaxLevel);
                    if (reset || data.EffectLabel != _last.EffectLabel) _effect.text = data.EffectLabel ?? "";
                    if (reset || data.NextCost != _last.NextCost)
                    {
                        if (data.NextCost == 0) Buy.Label.text = _max;
                        else Buy.Label.SetText("{0}", data.NextCost);
                    }
                    Buy.Enable(data.NextCost > 0 && data.NextCost <= scrap, Theme.SunGold);
                    Refund.Enable(data.CanRefund, Theme.CoralRed);
                    _last = data;
                }
            }
        }
    }
}
