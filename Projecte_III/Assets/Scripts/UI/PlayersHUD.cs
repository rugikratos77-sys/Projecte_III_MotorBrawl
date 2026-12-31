using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayersHUD : MonoBehaviour
{
    public struct Pair_Percentage_Modifier
    {
        public RandomModifierGet.ModifierTypes modifier;
        public int percentage;
    }

    [SerializeField] Sprite[] possibleModifiers;

    [SerializeField] RandomModifierGet player;
    public int id;

    public ModifiersRollData modifiersRollValues;

    private PlayersManager pManager;

    Image modifier;
    Image[] lifes;

    Transform deadLine;

    Color mainColor;
    bool _hasExplicitColor;

    int currentLifes;

    Transform camLimit;

    public bool IsRolling { get; private set; }
    private Coroutine _rollCoroutine;

    void Awake()
    {
        EnsureModifierSpritesInitialized();
    }

    // Start is called before the first frame update
    void Start()
    {
        if (transform.childCount > 2 && transform.GetChild(2).childCount > 0)
            modifier = transform.GetChild(2).GetChild(0).GetComponent<Image>();
        if (modifier != null)
        {
            modifier.preserveAspect = true;
            modifier.gameObject.SetActive(false);
        }

        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj == null) pmObj = GameObject.Find("PlayersManager");
        pManager = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;

        Transform playerT = pManager != null ? pManager.GetPlayer(id) : null;
        if (playerT != null)
        {
            player = playerT.GetComponentInChildren<RandomModifierGet>();
            PlayerVehicleScript pv = player != null ? player.GetComponent<PlayerVehicleScript>() : playerT.GetComponent<PlayerVehicleScript>();
            if (pv != null) currentLifes = pv.lifes;

            if (!_hasExplicitColor && player != null && player.transform.childCount > 0 && player.transform.GetChild(0).childCount > 0)
            {
                MeshRenderer carMr = player.transform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                if (carMr != null && carMr.sharedMaterial != null)
                    mainColor = UseGradientMaterials.GetColor(carMr.sharedMaterial.name);
            }
        }

        if (modifier != null && modifier.transform.parent != null)
        {
            Image modBg = modifier.transform.parent.GetComponent<Image>();
            if (modBg != null) modBg.color = new Color(mainColor.r, mainColor.g, mainColor.b, 1.0f);
        }

        bool hideLives = MotorBrawl.Core.GameModeConfig.ShouldHidePlayerLivesHud;

        if (transform.childCount > 1)
        {
            Transform lifeContainer = transform.GetChild(1);
            lifeContainer.gameObject.SetActive(!hideLives);
            lifes = new Image[lifeContainer.childCount];
            for (int i = 0; i < lifes.Length; i++)
            {
                lifes[i] = lifeContainer.GetChild(i).GetComponent<Image>();
                if (lifes[i] == null) continue;
                lifes[i].color = i < currentLifes
                    ? new Color(mainColor.r, mainColor.g, mainColor.b, 1.0f)
                    : new Color(0.2f, 0.2f, 0.2f, 0.7f);
                lifes[i].preserveAspect = true;
            }
        }

        if (transform.childCount > 3)
        {
            deadLine = transform.GetChild(3);
            deadLine.gameObject.SetActive(!hideLives && currentLifes <= 0);
        }

        PlayersHUDManager mgr = transform.parent != null ? transform.parent.GetComponent<PlayersHUDManager>() : null;
        if (mgr != null) camLimit = mgr.GetCamLimit();
        EnsureModifierSpritesInitialized();
        RefreshDriverLevelBadge();
    }

    private Image _levelBadgeBg;
    private TextMeshProUGUI _levelBadgeText;
    public bool IsDriverLevelBadgeVisible => _levelBadgeBg != null && _levelBadgeBg.gameObject.activeSelf;

    /// <summary>
    /// F-233: Displays a crisp corner career level badge (LV X / P1 LV X) on active human player HUD cards
    /// (showing each player's synced progression in Online Multiplayer or local P1 career rank offline).
    /// </summary>
    public void RefreshDriverLevelBadge()
    {
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.LobbyState != null
            && id >= 0 && id < onlineNet.LobbyState.Slots.Length)
        {
            var slot = onlineNet.LobbyState.Slots[id];
            if (slot.Occupied)
            {
                SetDriverLevelBadge(slot.PlayerLevel, slot.Prestige);
                return;
            }
            SetDriverLevelBadge(0, 0);
            return;
        }

        // Offline/local: show Player 1's persistent Career Level badge when P1 is a human driver
        bool isHumanP1 = id == 0;
        if (isHumanP1 && pManager != null)
        {
            Transform p0 = pManager.GetPlayer(0);
            PlayerVehicleScript pv = p0 != null ? p0.GetComponent<PlayerVehicleScript>() : null;
            if (pv != null && pv.iaEnabled) isHumanP1 = false;
        }
        if (isHumanP1)
        {
            var prog = MotorBrawl.Core.PlayerProgressionStore.Shared;
            SetDriverLevelBadge(prog.Level, prog.Prestige);
        }
        else
        {
            SetDriverLevelBadge(0, 0);
        }
    }

    public void SetDriverLevelBadge(int level, int prestige)
    {
        if (level <= 0)
        {
            if (_levelBadgeBg != null) _levelBadgeBg.gameObject.SetActive(false);
            return;
        }

        if (_levelBadgeBg == null)
        {
            GameObject badgeObj = new GameObject("MB_DriverLevelBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(transform, false);
            RectTransform rt = badgeObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-10f, 12f);
            rt.sizeDelta = new Vector2(78f, 26f);

            _levelBadgeBg = badgeObj.GetComponent<Image>();
            _levelBadgeBg.raycastTarget = false;
            MotorBrawl.Visuals.CartoonUITheme.StyleComicBox(
                _levelBadgeBg,
                MotorBrawl.Visuals.CartoonUITheme.SunGold,
                pill: true,
                shadowOffsetY: -2f,
                addInkBorder: true,
                borderColor: MotorBrawl.Visuals.CartoonUITheme.InkNavy);

            _levelBadgeText = MotorBrawl.Visuals.CartoonUITheme.CreateComicText(
                "LevelValue",
                badgeObj.transform,
                Vector2.zero,
                Vector2.one,
                new Vector2(4f, 0f),
                new Vector2(-4f, 0f),
                "LV 1",
                14f,
                MotorBrawl.Visuals.CartoonUITheme.InkNavy,
                TextAlignmentOptions.Center,
                bold: true,
                addShadow: false);
            _levelBadgeText.raycastTarget = false;
            _levelBadgeText.enableWordWrapping = false;
            _levelBadgeText.enableAutoSizing = true;
            _levelBadgeText.fontSizeMin = 10f;
            _levelBadgeText.fontSizeMax = 14f;
        }

        Color rankCol = MotorBrawl.Core.PlayerProgressionStore.GetCareerRankColor(level, prestige);
        bool bright = (rankCol.r * 0.299f + rankCol.g * 0.587f + rankCol.b * 0.114f) > 0.62f;
        _levelBadgeBg.color = rankCol;
        _levelBadgeBg.gameObject.SetActive(true);
        _levelBadgeBg.transform.SetAsLastSibling();
        if (_levelBadgeText != null)
        {
            _levelBadgeText.color = bright ? MotorBrawl.Visuals.CartoonUITheme.InkNavy : Color.white;
            _levelBadgeText.text = MotorBrawl.Core.PlayerProgressionStore.FormatLevelBadge(level, prestige);
        }
    }

    private void EnsureModifierSpritesInitialized()
    {
        int expectedCount = (int)RandomModifierGet.ModifierTypes.COUNT;
        if (possibleModifiers != null && possibleModifiers.Length >= expectedCount)
        {
            // Ensure no trailing null slots
            bool anyNull = false;
            for (int i = 0; i < expectedCount; i++)
                if (possibleModifiers[i] == null) { anyNull = true; break; }
            if (!anyNull) return;
        }

        Sprite[] expanded = new Sprite[expectedCount];
        if (possibleModifiers != null)
        {
            for (int i = 0; i < Mathf.Min(possibleModifiers.Length, expectedCount); i++)
                expanded[i] = possibleModifiers[i];
        }

        int shockIdx = (int)RandomModifierGet.ModifierTypes.SHOCKWAVE;
        int gravIdx = (int)RandomModifierGet.ModifierTypes.GRAVITY_CHAOS;
        int hpBombIdx = (int)RandomModifierGet.ModifierTypes.HOT_POTATO_BOMB;
        if (shockIdx < expectedCount && expanded[shockIdx] == null)
            expanded[shockIdx] = LoadOrCreateModifierSprite("Sprites/UIImages/Shockwave_Icon", new Color(0.2f, 0.9f, 1f, 1f));
        if (gravIdx < expectedCount && expanded[gravIdx] == null)
            expanded[gravIdx] = LoadOrCreateModifierSprite("Sprites/UIImages/GravityChaos_Icon", new Color(0.75f, 0.25f, 1f, 1f));
        if (hpBombIdx < expectedCount && expanded[hpBombIdx] == null)
            expanded[hpBombIdx] = LoadOrCreateModifierSprite("Sprites/UIImages/HotPotatoBomb_Icon", Color.white);

        possibleModifiers = expanded;
    }

    private static readonly Dictionary<string, Sprite> _cachedModifierSprites = new Dictionary<string, Sprite>();

    private static Sprite LoadOrCreateModifierSprite(string resourcePath, Color fallbackColor)
    {
        if (_cachedModifierSprites.TryGetValue(resourcePath, out Sprite cached) && cached != null)
            return cached;

        Sprite loadedSprite = Resources.Load<Sprite>(resourcePath);
        if (loadedSprite != null)
        {
            _cachedModifierSprites[resourcePath] = loadedSprite;
            return loadedSprite;
        }

        Texture2D tex = Resources.Load<Texture2D>(resourcePath);
        if (tex != null)
        {
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            s.hideFlags = HideFlags.HideAndDontSave;
            _cachedModifierSprites[resourcePath] = s;
            return s;
        }

        Texture2D fallback = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        fallback.hideFlags = HideFlags.HideAndDontSave;
        Color[] pixels = new Color[32 * 32];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = fallbackColor;
        fallback.SetPixels(pixels);
        fallback.Apply(false, true);
        Sprite fallbackSprite = Sprite.Create(fallback, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));
        fallbackSprite.hideFlags = HideFlags.HideAndDontSave;
        _cachedModifierSprites[resourcePath] = fallbackSprite;
        return fallbackSprite;
    }

    public int GetLifes()
    {
        return currentLifes;
    }

    public void ApplyPlayerColor(Color newColor)
    {
        _hasExplicitColor = true;
        mainColor = new Color(newColor.r, newColor.g, newColor.b, 1.0f);

        if (modifier != null && modifier.transform.parent != null && currentLifes > 0)
        {
            Image modBg = modifier.transform.parent.GetComponent<Image>();
            if (modBg != null) modBg.color = mainColor;
        }

        if (lifes != null)
        {
            for (int i = 0; i < lifes.Length; i++)
            {
                if (lifes[i] == null) continue;
                lifes[i].color = i < currentLifes
                    ? mainColor
                    : new Color(0.2f, 0.2f, 0.2f, 0.7f);
            }
        }
    }

    public void UpdateLifes(int _currentLifes)
    {
        if (MotorBrawl.Core.GameModeConfig.ShouldHidePlayerLivesHud)
        {
            if (transform.childCount > 1 && transform.GetChild(1).gameObject.activeSelf)
                transform.GetChild(1).gameObject.SetActive(false);
            if (deadLine != null && deadLine.gameObject.activeSelf)
                deadLine.gameObject.SetActive(false);
            return;
        }

        int maxLifes = lifes != null && lifes.Length > 0 ? lifes.Length : 3;
        int clampedLifes = Mathf.Clamp(_currentLifes, 0, maxLifes);
        if (clampedLifes == currentLifes && lifes != null) return;

        bool lostLife = clampedLifes < currentLifes;

        if (lifes != null)
        {
            for (int i = 0; i < lifes.Length; i++)
            {
                if (lifes[i] == null) continue;
                lifes[i].color = i < clampedLifes
                    ? new Color(mainColor.r, mainColor.g, mainColor.b, 1.0f)
                    : new Color(0.2f, 0.2f, 0.2f, 0.7f);
            }
        }

        if (lostLife && modifier != null)
        {
            StopActiveRoll();
            modifier.gameObject.SetActive(false);
            if (player != null) player.ResetModifiers();
        }

        currentLifes = clampedLifes;

        if (currentLifes <= 0)
        {
            if (modifier != null && modifier.transform.parent != null)
            {
                Image modBg = modifier.transform.parent.GetComponent<Image>();
                if (modBg != null) modBg.color = new Color(0.2f, 0.2f, 0.2f, 0.7f);
            }
            if (deadLine != null)
                deadLine.gameObject.SetActive(true);
        }
    }

    //Method that activates the roll couroutine
    public void RollModifiers()
    {
        if (modifier != null && !modifier.gameObject.activeSelf && !IsRolling)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("ModifierBox_SFX");
            _rollCoroutine = StartCoroutine(RollModifier());
        }
    }

    private void StopActiveRoll()
    {
        if (_rollCoroutine != null)
        {
            StopCoroutine(_rollCoroutine);
            _rollCoroutine = null;
        }
        IsRolling = false;
    }

    //Roll animation and set of the final modifier ingame
    IEnumerator RollModifier()
    {
        EnsureModifierSpritesInitialized();
        IsRolling = true;
        int _modifierIdx = GetModifierRolled();
        int timesShown = 0;
        int initial;
        do
        {
            initial = Random.Range(0, possibleModifiers.Length);

        } while (initial == _modifierIdx);

        // F-066: Broadcast roulette spin start (exact target & start index) so all online Clients spin in sync!
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsHost)
        {
            int packedSeed = (_modifierIdx & 0xFF) | ((initial & 0xFF) << 8);
            onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
            {
                EventType = MotorBrawl.Core.OnlineItemEventType.ItemRouletteStart,
                CasterSlot = (byte)Mathf.Clamp(id, 0, 3),
                Origin = Vector3.zero,
                Seed = packedSeed
            });
        }

        if (initial >= possibleModifiers.Length) initial -= possibleModifiers.Length;
        // F-226 / F-231: Lightning-fast item roulette in SCRAP co-op (~0.27s instead of 2.25s) so players can fire immediately!
        int targetSpins = MotorBrawl.Core.GameModeConfig.IsScrapMode ? 1 : 5;
        float tickWait = MotorBrawl.Core.GameModeConfig.IsScrapMode ? 0.030f : 0.05f;
        int currentSprite = initial + 1;
        while (timesShown < targetSpins)
        {
            if (currentSprite >= possibleModifiers.Length) currentSprite = 0;
            if (currentSprite == initial)
                timesShown++;

            modifier.sprite = possibleModifiers[currentSprite];

            if(!modifier.gameObject.activeSelf)
                modifier.gameObject.SetActive(true);

            currentSprite++;
            yield return new WaitForSeconds(tickWait);
        }

        modifier.sprite = possibleModifiers[_modifierIdx];
        RandomModifierGet.ModifierTypes _mod = (RandomModifierGet.ModifierTypes)_modifierIdx;
        if (player != null)
            player.SetModifier(_mod);

        IsRolling = false;
        _rollCoroutine = null;
        yield return 0;
    }

    /// <summary>
    /// F-066: Mirrors the Host's exact item roulette spin animation & SFX on Online Clients
    /// without mutating local gameplay state (Host stays authoritative for item activation).
    /// </summary>
    public void PlayNetworkRollAnimation(int finalModifierIdx, int initialSpriteIdx)
    {
        EnsureModifierSpritesInitialized();
        if (modifier == null || possibleModifiers == null || possibleModifiers.Length == 0)
            return;

        StopActiveRoll();
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("ModifierBox_SFX");
        _rollCoroutine = StartCoroutine(NetworkRollCoroutine(finalModifierIdx, initialSpriteIdx));
    }

    private IEnumerator NetworkRollCoroutine(int finalModifierIdx, int initialSpriteIdx)
    {
        IsRolling = true;
        int len = possibleModifiers.Length;
        int targetIdx = Mathf.Clamp(finalModifierIdx, 0, len - 1);
        int initial = ((initialSpriteIdx % len) + len) % len;
        if (initial == targetIdx)
            initial = (targetIdx + 1) % len;

        int timesShown = 0;
        int targetSpins = MotorBrawl.Core.GameModeConfig.IsScrapMode ? 1 : 5;
        float tickWait = MotorBrawl.Core.GameModeConfig.IsScrapMode ? 0.030f : 0.05f;
        int currentSprite = initial + 1;
        while (timesShown < targetSpins)
        {
            if (currentSprite >= len) currentSprite = 0;
            if (currentSprite == initial)
                timesShown++;

            if (modifier != null)
            {
                modifier.sprite = possibleModifiers[currentSprite];
                if (!modifier.gameObject.activeSelf)
                    modifier.gameObject.SetActive(true);
            }

            currentSprite++;
            yield return new WaitForSeconds(tickWait);
        }

        if (modifier != null)
        {
            modifier.sprite = possibleModifiers[targetIdx];
            if (!modifier.gameObject.activeSelf)
                modifier.gameObject.SetActive(true);
            SetModifierCharges(MotorBrawl.Scrap.ScrapGameManager.IsDuplicationActiveStatic ? 2 : 1);
        }

        IsRolling = false;
        _rollCoroutine = null;
    }

    //Calculate all percentages and returns the resulting modifier
    int GetModifierRolled()
    {
        List<Pair_Percentage_Modifier> percentages = new List<Pair_Percentage_Modifier>();
        for (int i = 0; i < (int)RandomModifierGet.ModifierTypes.COUNT; i++)
        {
            Pair_Percentage_Modifier pair = new Pair_Percentage_Modifier();
            pair.modifier = (RandomModifierGet.ModifierTypes)i;
            pair.percentage = 0;

            if (modifiersRollValues == null || modifiersRollValues.Modifiers == null || i >= modifiersRollValues.Modifiers.Length)
            {
                pair.percentage = pair.modifier == RandomModifierGet.ModifierTypes.HOT_POTATO_BOMB
                    ? MotorBrawl.Core.GameModeConfig.GetHotPotatoBombRollWeight(MotorBrawl.Core.GameModeConfig.IsScrapMode)
                    : 100;
                percentages.Add(pair);
                continue;
            }

            ModifiersRollData.ModifierData modifierType = modifiersRollValues.Modifiers[(int)pair.modifier];

            ModifiersRollData.PercentageModificators[] modifierPercentages = modifierType.modificator;

            for (int j = 0; j < modifierPercentages.Length; j++)
            {
                switch (modifierPercentages[j])
                {
                    case ModifiersRollData.PercentageModificators.LESS_LIFES:
                        pair.percentage += CalculateNumberOfLifesPercentages(modifierType.invertModificator);
                        break;
                    case ModifiersRollData.PercentageModificators.MORE_POSITION:
                        pair.percentage += CalculatePositionPercentage(modifierType.invertModificator);
                        break;
                    case ModifiersRollData.PercentageModificators.NONE:
                        pair.percentage += 100;
                        break;
                }
            }
            if (pair.modifier == RandomModifierGet.ModifierTypes.HOT_POTATO_BOMB && !MotorBrawl.Core.GameModeConfig.IsScrapMode)
            {
                pair.percentage = Mathf.Min(pair.percentage, MotorBrawl.Core.GameModeConfig.HotPotatoBombPvpRollWeight);
            }
            
            percentages.Add(pair);
        }

        return CalculateModifier(ref percentages);
    }

    //Gets a modifier after calculating all percentages
    int CalculateModifier(ref List<Pair_Percentage_Modifier> percentages)
    {
        if (percentages == null || percentages.Count == 0)
            return 0;

        int maxPercentage = 0;

        for (int i = 0; i < percentages.Count; i++)
        {
            if (percentages[i].percentage > 0)
                maxPercentage += percentages[i].percentage;
        }

        if (maxPercentage <= 0)
            return (int)percentages[Random.Range(0, percentages.Count)].modifier;

        //Sort percentages from lesser to greater and if percentages are equals, the first one that is in the Modifiers enum
        percentages.Sort(CompareModifierPercentages);

        int random = Random.Range(0, maxPercentage);
        int it = 0;

        while (it < percentages.Count - 1 && random >= percentages[it].percentage)
        {
            random -= percentages[it].percentage;
            it++;
        }

        return (int)percentages[it].modifier;
    }

    //Calculate percentage of modifier that depend on the number of lifes
    int CalculateNumberOfLifesPercentages(bool inversed)
    {
        PlayersHUDManager hudMgr = transform.parent != null ? transform.parent.GetComponent<PlayersHUDManager>() : null;
        if (hudMgr == null) return 100;
        int[] _lifes = hudMgr.GetPlayerLifes();

        int maxLifes = -1, minLifes = 100, playersCount = 0;

        int mulTotalLifes = 1;

        for (int i = 0; i < _lifes.Length; i++)
        {
            mulTotalLifes *= _lifes[i];
            if (i == id) continue;
            if (_lifes[i] == 0) continue;

            if (_lifes[i] > maxLifes) maxLifes = _lifes[i];
            if (_lifes[i] < minLifes) minLifes = _lifes[i];

            if (_lifes[i] == currentLifes) playersCount++;
        }

        return LifesPercentageStateMachine(maxLifes, minLifes, playersCount, mulTotalLifes, inversed);
    }

    //State machine that sets the percentage depending on the lifes of all players
    int LifesPercentageStateMachine(int _max, int _min, int _playersWithSameLifes, int _totalMultiplication, bool inversed)
    {
        if (currentLifes == _max && _max == _min) return 100;                 // 100% percentage

        if (currentLifes < _min)
        {
            if (inversed) return 0;
            return 175;                                         // 175% percentage
        }
        else if (currentLifes == _min)
        {
            if (_playersWithSameLifes == 1)
            {
                if (inversed) return 75;
                return 150;                                           // 150% percentage
            }
            else if (_playersWithSameLifes == 2)
            {
                if (inversed) return 50;
                return 125;                                      // 125% percentage
            }
        }
        else if (currentLifes > _min)
        {
            if (currentLifes > _max)
            {
                if (inversed) return 175;
                return 0;                                         // 0% percentage
            }
            else if (currentLifes == _max)
            {
                if (_totalMultiplication == 18)
                {
                    if (inversed) return 150;
                    return 0;                                      //Case 2 players with 3 lifes, 1 with 2 lifes and 1 with 1 life
                }
                if (_playersWithSameLifes == 1)
                {
                    if (inversed) return 150;
                    return 75;                                       // 75% percentage
                }
                else if (_playersWithSameLifes == 2)
                {
                    if (inversed) return 125;
                    return 50;                                  // 50% percentage
                }
            }
        }
        else
        {
            if (_playersWithSameLifes == 0)
            {
                if (inversed) return 75;
                return 125;                                  // 50% percentage
            }
            if (_playersWithSameLifes == 1) return 100;
        }

        return 0;
    }

    //Calculate percentage of modifier that depends on the position
    int CalculatePositionPercentage(bool inversed)
    {
        if (pManager == null || pManager.players == null) return 100;
        List<Transform> positions = new List<Transform>();

        for (int i = 0; i < pManager.players.Length; i++)
        {
            Transform p = pManager.GetPlayer(i);
            if (p != null && p.gameObject.activeInHierarchy)
                positions.Add(p);
        }

        if (positions.Count == 0) return 100;

        //Sort positions from lesser to greater
        positions.Sort(ComparePlayerPositions);

        return PositionPercentageStateMachine(ref positions, inversed);
    }

    //State machine that sets the percentage depending on the player positions
    public int PositionPercentageStateMachine(ref List<Transform> positions, bool inversed)
    {
        if (positions == null || positions.Count == 0) return 0;

        int _position = 0;
        while (_position < positions.Count)
        {
            Transform t = positions[_position];
            PlayerData pd = (t != null && t.parent != null) ? t.parent.GetComponent<PlayerData>() : null;
            if (pd != null && pd.id == id)
                break;
            _position++;
        }
        if (_position >= positions.Count) return 0;

        if (inversed) _position = positions.Count - _position - 1;

        if(_position == 0)
            return 175;
        else if (_position == 1)
            return 125;
        else if (_position == 2)
            return 75;
        else if (_position == 3)
            return 0;

        return 0;
    }

    //Comparison of players distance to the front camera limit plane 
    public int ComparePlayerPositions(Transform player1, Transform player2)
    {
        if (camLimit == null || player1 == null || player2 == null) return 0;
        Plane _camLimitPlane = new Plane(-camLimit.forward, camLimit.position);

        float distanceP1 = _camLimitPlane.GetDistanceToPoint(player1.position);
        float distanceP2 = _camLimitPlane.GetDistanceToPoint(player2.position);

        return distanceP1.CompareTo(distanceP2);
    }

    //Comparison of Modifier Percentages to Sort the percentage list
    public int CompareModifierPercentages(Pair_Percentage_Modifier first, Pair_Percentage_Modifier second)
    {
        int comparison = first.percentage.CompareTo(second.percentage);

        if (comparison == 0)
            return first.modifier.CompareTo(second.modifier);
        return comparison;
    }

    public void ClearModifiers()
    {
        if (modifier != null && modifier.gameObject.activeSelf)
            modifier.gameObject.SetActive(false);
        SetModifierCharges(0);
    }

    private Image _chargesBadgeBg;
    private TextMeshProUGUI _chargesBadgeText;
    private int _displayedCharges;
    public int DisplayedModifierCharges => _displayedCharges;
    public bool IsModifierChargesBadgeVisible => _chargesBadgeBg != null && _chargesBadgeBg.gameObject.activeSelf;

    /// <summary>
    /// F-225: Shows a crisp golden "x2" corner badge on the item slot whenever SCRAP Duplication
    /// grants 2 uses per item box, and hides cleanly after Use #1 while keeping the item icon visible!
    /// </summary>
    public void SetModifierCharges(int totalUses)
    {
        _displayedCharges = Mathf.Max(0, totalUses);
        bool show = _displayedCharges >= 2 && modifier != null && modifier.gameObject.activeSelf;
        if (!show)
        {
            if (_chargesBadgeBg != null && _chargesBadgeBg.gameObject.activeSelf)
                _chargesBadgeBg.gameObject.SetActive(false);
            return;
        }

        if (_chargesBadgeBg == null && modifier != null)
        {
            Transform host = modifier.transform.parent != null ? modifier.transform.parent : modifier.transform;
            GameObject badgeObj = new GameObject("MB_ItemChargesBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(host, false);
            RectTransform rt = badgeObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(8f, -8f);
            rt.sizeDelta = new Vector2(56f, 34f);

            _chargesBadgeBg = badgeObj.GetComponent<Image>();
            _chargesBadgeBg.raycastTarget = false;
            MotorBrawl.Visuals.CartoonUITheme.StyleComicBox(
                _chargesBadgeBg,
                MotorBrawl.Visuals.CartoonUITheme.SunGold,
                pill: true,
                shadowOffsetY: -2f,
                addInkBorder: true,
                borderColor: MotorBrawl.Visuals.CartoonUITheme.InkNavy);

            _chargesBadgeText = MotorBrawl.Visuals.CartoonUITheme.CreateComicText(
                "ChargesValue",
                badgeObj.transform,
                Vector2.zero,
                Vector2.one,
                new Vector2(2f, 1f),
                new Vector2(-2f, -1f),
                "x2",
                26f,
                MotorBrawl.Visuals.CartoonUITheme.InkNavy,
                TextAlignmentOptions.Center,
                bold: true,
                addShadow: false);
            _chargesBadgeText.raycastTarget = false;
            _chargesBadgeText.enableWordWrapping = false;
        }

        if (_chargesBadgeBg != null)
        {
            _chargesBadgeBg.gameObject.SetActive(true);
            _chargesBadgeBg.transform.SetAsLastSibling();
            _chargesBadgeBg.rectTransform.localScale = Vector3.one * 1.12f;
            if (_chargesBadgeText != null)
                _chargesBadgeText.SetText("x{0}", _displayedCharges);
        }
    }

    public void PulseModifierIcon()
    {
        if (modifier != null && modifier.gameObject.activeSelf)
            modifier.rectTransform.localScale = Vector3.one * 1.18f;
    }

    void Update()
    {
        float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
        if (_chargesBadgeBg != null && _chargesBadgeBg.gameObject.activeSelf)
        {
            Vector3 s = _chargesBadgeBg.rectTransform.localScale;
            if ((s - Vector3.one).sqrMagnitude > 0.0001f)
                _chargesBadgeBg.rectTransform.localScale = Vector3.Lerp(s, Vector3.one, k);
        }
        if (modifier != null && modifier.gameObject.activeSelf)
        {
            Vector3 ms = modifier.rectTransform.localScale;
            if ((ms - Vector3.one).sqrMagnitude > 0.0001f)
                modifier.rectTransform.localScale = Vector3.Lerp(ms, Vector3.one, k);
        }
    }

    /// <summary>
    /// Drops any currently held (or mid-roll) modifier item when the player dies/falls,
    /// across Deathmatch, Hot Potato, and Crown Rush alike.
    /// </summary>
    public void LoseHeldModifier()
    {
        StopActiveRoll();
        StopAllCoroutines();
        ClearModifiers();
        if (player != null)
            player.ResetModifiers();
    }

    public void SetModifierImage(int _modIdx)
    {
        EnsureModifierSpritesInitialized();
        StopActiveRoll();
        ClearModifiers();
        if (modifier == null || possibleModifiers == null || _modIdx < 0 || _modIdx >= possibleModifiers.Length)
            return;
        modifier.gameObject.SetActive(true);
        modifier.rectTransform.localScale = Vector3.one;
        modifier.sprite = possibleModifiers[_modIdx];
        if (player != null && player.RemainingDuplicateCharges > 0 && MotorBrawl.Core.GameModeConfig.IsScrapMode)
            SetModifierCharges(1 + player.RemainingDuplicateCharges);
    }

    public void DebugPercentages(ref List<Pair_Percentage_Modifier> percentages, int maxPercentage)
    {
        Debug.Log("Max percentage value: " + maxPercentage + "%");
        for (int i = 0; i < percentages.Count; i++)
        {
            Debug.Log("Player " + id.ToString() + ": " + percentages[i].modifier.ToString() + " modifier has a " + percentages[i].percentage + "%");
        }
    }
}
