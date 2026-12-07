using System.Collections;
using System.Collections.Generic;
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

    void Awake()
    {
        EnsureModifierSpritesInitialized();
    }

    // Start is called before the first frame update
    void Start()
    {
        modifier = transform.GetChild(2).GetChild(0).GetComponent<Image>();
        if (modifier != null) modifier.preserveAspect = true;

        modifier.gameObject.SetActive(false);
        pManager = GameObject.Find("PlayersManager").GetComponent<PlayersManager>();

        player = pManager.GetPlayer(id).GetComponentInChildren<RandomModifierGet>();
        currentLifes = player.transform.GetComponent<PlayerVehicleScript>().lifes;

        if (!_hasExplicitColor)
        {
            MeshRenderer carMr = player.transform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
            if (carMr != null && carMr.sharedMaterial != null)
                mainColor = UseGradientMaterials.GetColor(carMr.sharedMaterial.name);
        }

        modifier.transform.parent.GetComponent<Image>().color = new Color(mainColor.r, mainColor.g, mainColor.b, 1.0f);
        //Destroy(GetComponent<UseGradientMaterials>());

        lifes = new Image[transform.GetChild(1).childCount];
        for (int i = 0; i < lifes.Length; i++)
        {
            lifes[i] = transform.GetChild(1).GetChild(i).GetComponent<Image>();
            lifes[i].color = new Color(mainColor.r, mainColor.g, mainColor.b, 1.0f);
            lifes[i].preserveAspect = true;
        }
        
        deadLine = transform.GetChild(3);
        deadLine.gameObject.SetActive(false);

        camLimit = transform.parent.GetComponent<PlayersHUDManager>().GetCamLimit();
        EnsureModifierSpritesInitialized();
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
            expanded[hpBombIdx] = GetOrCreateHotPotatoBombSprite();

        possibleModifiers = expanded;
    }

    private static Sprite _cachedHotPotatoBombSprite;

    private static Sprite GetOrCreateHotPotatoBombSprite()
    {
        if (_cachedHotPotatoBombSprite != null) return _cachedHotPotatoBombSprite;

        Sprite res = Resources.Load<Sprite>("Sprites/UIImages/HotPotatoBomb_Icon");
        if (res != null)
        {
            _cachedHotPotatoBombSprite = res;
            return _cachedHotPotatoBombSprite;
        }

        const int sz = 128;
        Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.name = "MB_HotPotatoBombIconTex";
        tex.hideFlags = HideFlags.HideAndDontSave;
        Color[] px = new Color[sz * sz];

        Color ink = new Color(0.08f, 0.08f, 0.14f, 1f);
        Color bombBody = new Color(0.18f, 0.19f, 0.26f, 1f);
        Color bombSpec = new Color(0.45f, 0.50f, 0.64f, 1f);
        Color capCol = new Color(0.62f, 0.66f, 0.74f, 1f);
        Color ropeCol = new Color(0.92f, 0.76f, 0.42f, 1f);
        Color sparkOuter = new Color(1.0f, 0.34f, 0.06f, 1f);
        Color sparkCore = new Color(1.0f, 0.94f, 0.35f, 1f);

        Vector2 bombCenter = new Vector2(56f, 48f);
        float bombR = 36f;
        Vector2 sparkCenter = new Vector2(96f, 98f);

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2(x, y);
                Color c = Color.clear;

                // Subtle fiery radial halo behind bomb
                float haloDist = Vector2.Distance(p, bombCenter) / 56f;
                if (haloDist < 1f)
                {
                    float a = Mathf.Clamp01((1f - haloDist) * 0.42f);
                    c = new Color(1f, 0.42f, 0.08f, a);
                }

                // Metallic fuse collar on top-right of bomb
                Vector2 collarP = p - new Vector2(68f, 82f);
                if (Mathf.Abs(collarP.x) <= 10f && Mathf.Abs(collarP.y) <= 7f)
                    c = (Mathf.Abs(collarP.x) >= 7.5f || Mathf.Abs(collarP.y) >= 4.5f) ? ink : capCol;

                // Curved rope fuse from collar to spark
                for (float t = 0f; t <= 1f; t += 0.05f)
                {
                    Vector2 fp = Vector2.Lerp(new Vector2(69f, 86f), sparkCenter, t) + new Vector2(0f, Mathf.Sin(t * Mathf.PI) * 10f);
                    float fd = Vector2.Distance(p, fp);
                    if (fd <= 5.5f) c = fd > 3.2f ? ink : ropeCol;
                }

                // Main cartoon round bomb body with bold ink border & crescent highlight
                float d = Vector2.Distance(p, bombCenter);
                if (d <= bombR + 4.5f)
                {
                    if (d >= bombR)
                    {
                        c = ink;
                    }
                    else
                    {
                        float specD = Vector2.Distance(p, bombCenter + new Vector2(-12f, 12f));
                        c = specD < 11f ? bombSpec : bombBody;
                        // Red hot warning stripe across bomb center
                        if (Mathf.Abs(p.y - (bombCenter.y - 4f)) < 5f && d < bombR - 4f)
                            c = new Color(0.95f, 0.22f, 0.14f, 1f);
                    }
                }

                // 8-point cartoon starburst fuse spark
                Vector2 sp = p - sparkCenter;
                float sd = sp.magnitude;
                float ang = Mathf.Atan2(sp.y, sp.x);
                float starR = 13f + 8f * Mathf.Cos(ang * 8f);
                if (sd <= starR + 2.5f)
                {
                    if (sd >= starR) c = ink;
                    else c = sd < 9f ? sparkCore : sparkOuter;
                }

                px[y * sz + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply(false, false);
        _cachedHotPotatoBombSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f);
        _cachedHotPotatoBombSprite.hideFlags = HideFlags.HideAndDontSave;
        return _cachedHotPotatoBombSprite;
    }

    private static Sprite LoadOrCreateModifierSprite(string resourcePath, Color fallbackColor)
    {
        Sprite loadedSprite = Resources.Load<Sprite>(resourcePath);
        if (loadedSprite != null) return loadedSprite;

        Texture2D tex = Resources.Load<Texture2D>(resourcePath);
        if (tex != null)
        {
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        Texture2D fallback = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[32 * 32];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = fallbackColor;
        fallback.SetPixels(pixels);
        fallback.Apply();
        return Sprite.Create(fallback, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));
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
        if (_currentLifes == currentLifes) return;

        int clampedLifes = Mathf.Clamp(_currentLifes, 0, lifes != null ? lifes.Length : 0);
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
            modifier.gameObject.SetActive(false);
            if (player != null) player.ResetModifiers();
        }

        currentLifes = clampedLifes;

        if (currentLifes <= 0)
        {
            if (modifier != null && modifier.transform.parent != null)
                modifier.transform.parent.GetComponent<Image>().color = new Color(0.2f, 0.2f, 0.2f, 0.7f);
            if (deadLine != null)
                deadLine.gameObject.SetActive(true);
        }
    }

    //Method that activates the roll couroutine
    public void RollModifiers()
    {
        if(!modifier.gameObject.activeSelf)
        {
            AudioManager.Instance.Play_SFX("ModifierBox_SFX");
            IEnumerator roll = RollModifier();
            StartCoroutine(roll);
        }
    }

    //Roll animation and set of the final modifier ingame
    IEnumerator RollModifier()
    {
        int _modifierIdx = GetModifierRolled();
        int timesShown = 0;
        int initial;
        do
        {
            initial = Random.Range(0, possibleModifiers.Length);

        } while (initial == _modifierIdx);

        if (initial >= possibleModifiers.Length) initial -= possibleModifiers.Length;
        int currentSprite = initial + 1;
        while(timesShown < 5)
        {
            if (currentSprite >= possibleModifiers.Length) currentSprite = 0;
            if (currentSprite == initial)
                timesShown++;

            modifier.sprite = possibleModifiers[currentSprite];

            if(!modifier.gameObject.activeSelf)
                modifier.gameObject.SetActive(true);

            currentSprite++;
            yield return new WaitForSeconds(0.05f);
        }

        modifier.sprite = possibleModifiers[_modifierIdx];
        RandomModifierGet.ModifierTypes _mod = (RandomModifierGet.ModifierTypes)_modifierIdx;
        player.SetModifier(_mod);

        yield return 0;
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
                pair.percentage = 100;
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
            
            percentages.Add(pair);
        }

        return CalculateModifier(ref percentages);
    }

    //Gets a modifier after calculating all percentages
    int CalculateModifier(ref List<Pair_Percentage_Modifier> percentages)
    {
        int _modifier = -1;

        int maxPercentage = 0;

        for (int i = 0; i < percentages.Count; i++)
        {
            maxPercentage += percentages[i].percentage;
        }

        //Sort percentages from lesser to greater and if percentages are equals, the first one that is in the Modifiers enum
        percentages.Sort(CompareModifierPercentages);

        int random = Random.Range(0, maxPercentage);
        int it = 0;

        while(random > percentages[it].percentage)
        {
            random -= percentages[it].percentage;
            it++;
        }

        _modifier = (int)percentages[it].modifier;

        //Debug method <<can be comented>>
        DebugPercentages(ref percentages, maxPercentage);

        return _modifier;
    }

    //Calculate percentage of modifier that depend on the number of lifes
    int CalculateNumberOfLifesPercentages(bool inversed)
    {
        int[] _lifes = transform.parent.GetComponent<PlayersHUDManager>().GetPlayerLifes();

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
        List<Transform> positions = new List<Transform>();

        for (int i = 0; i < pManager.numOfPlayers; i++)
        {
            positions.Add(pManager.GetPlayer(i));
        }

        //Sort positions from lesser to greater
        positions.Sort(ComparePlayerPositions);

        return PositionPercentageStateMachine(ref positions, inversed);
    }

    //State machine that sets the percentage depending on the player positions
    public int PositionPercentageStateMachine(ref List<Transform> positions, bool inversed)
    {
        int _position = 0;

        while(positions[_position].parent.GetComponent<PlayerData>().id != id)
        {
            _position++;
            if (_position >= positions.Count) return 0;
        }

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
    }

    /// <summary>
    /// Drops any currently held (or mid-roll) modifier item when the player dies/falls,
    /// across Deathmatch, Hot Potato, and Crown Rush alike.
    /// </summary>
    public void LoseHeldModifier()
    {
        StopAllCoroutines();
        ClearModifiers();
        if (player != null)
            player.ResetModifiers();
    }

    public void SetModifierImage(int _modIdx)
    {
        EnsureModifierSpritesInitialized();
        ClearModifiers();
        modifier.gameObject.SetActive(true);
        modifier.sprite = possibleModifiers[_modIdx];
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
