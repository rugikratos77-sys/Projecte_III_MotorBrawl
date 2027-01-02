using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ChangeColor : MonoBehaviour
{
    Material currentColor;

    public int currentValue;

    static List<KeyValuePair<int, Material>> colorList = new List<KeyValuePair<int, Material>>();
    static List<KeyValuePair<int, Material>> defaultColorList = new List<KeyValuePair<int, Material>>();
    static int s_lastSceneHandle = -1;

    [SerializeField] VehicleTriggerAndCollisionEvents player;
    public Button buttonRight, buttonLeft;

    [SerializeField] SpriteRenderer backgroundColor;
    Image textBackgroundColor;

    UseGradientMaterials parent;

    PlayerMenuInputsPressed playerInputs;
    Button lastButton = null;
    Coroutine _lerpCoroutine;
    bool _claimedSlot;
    bool _initialColorAssigned;
    bool gradient = false;
    int randomSFX;

    private void EnsureColorListLoaded(bool forceReset)
    {
        if (parent == null && transform.parent != null)
            parent = transform.parent.GetComponent<UseGradientMaterials>();
        gradient = parent != null && parent.gradient;

        if (!forceReset && colorList.Count > 0 && defaultColorList.Count == colorList.Count)
            return;

        colorList.Clear();
        defaultColorList.Clear();

        Material[] mats = !gradient
            ? Resources.LoadAll<Material>("Materials/CarMaterials/Flat")
            : Resources.LoadAll<Material>("Materials/CarMaterials/Gradient");

        if (mats != null)
        {
            System.Array.Sort(mats, (a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < mats.Length; i++)
            {
                colorList.Add(new KeyValuePair<int, Material>(i, mats[i]));
                defaultColorList.Add(new KeyValuePair<int, Material>(i, mats[i]));
            }
        }
    }

    private void ReleaseClaimedSlot()
    {
        if (!_claimedSlot) return;
        _claimedSlot = false;
        if (currentValue >= 0 && currentValue < colorList.Count && currentValue < defaultColorList.Count)
            colorList[currentValue] = defaultColorList[currentValue];
    }

    // Start is called before the first frame update
    void Start()
    {
        EnsureColorAssignedNow();
    }

    /// <summary>
    /// F-174: Synchronously assigns an unused distinct Lobby car color (safe to call immediately after
    /// enabling ChangeColor on an AI bot slot before Tournament or Arena scene transition captures roster colors).
    /// </summary>
    public void EnsureColorAssignedNow()
    {
        if (_initialColorAssigned && currentColor != null)
        {
            ApplySelectedMaterial();
            return;
        }
        _initialColorAssigned = true;

        EnsureColorListLoaded(false);
        playerInputs = GetComponent<PlayerMenuInputsPressed>();

        if (transform.childCount > 0)
            textBackgroundColor = transform.GetChild(0).GetComponent<Image>();

        if (buttonRight != null && buttonRight.GetComponent<Image>() != null)
            buttonRight.GetComponent<Image>().color = MotorBrawl.Visuals.CartoonUITheme.SunGold;
        if (buttonLeft != null && buttonLeft.GetComponent<Image>() != null)
            buttonLeft.GetComponent<Image>().color = MotorBrawl.Visuals.CartoonUITheme.SunGold;

        if (colorList.Count == 0) return;

        // F-238: Connect Lobby car colors to the Garage inventory!
        // Player 1 initializes on their chosen Garage color (if unclaimed), and local players cycle unlocked inventory colors.
        var progStore = MotorBrawl.Core.PlayerProgressionStore.Shared;
        PlayerData slotPd = player != null ? player.GetComponentInParent<PlayerData>() : null;
        bool isPlayer1 = (playerInputs != null && playerInputs.playerId == 0) || (slotPd != null && slotPd.id == 0);
        int preferredStart = isPlayer1
            ? Mathf.Clamp(progStore.EquippedCarColorIndex, 0, colorList.Count - 1)
            : Random.Range(0, colorList.Count);

        int foundIdx = -1;
        for (int step = 0; step < colorList.Count; step++)
        {
            int idx = (preferredStart + step) % colorList.Count;
            if (colorList[idx].Value != null && progStore.IsCarColorUnlocked(idx))
            {
                foundIdx = idx;
                break;
            }
        }
        if (foundIdx < 0)
        {
            for (int step = 0; step < colorList.Count; step++)
            {
                int idx = (preferredStart + step) % colorList.Count;
                if (colorList[idx].Value != null)
                {
                    foundIdx = idx;
                    break;
                }
            }
        }
        if (foundIdx < 0)
        {
            foundIdx = preferredStart;
            currentColor = defaultColorList[foundIdx].Value;
        }
        else
        {
            currentColor = colorList[foundIdx].Value;
            colorList[foundIdx] = new KeyValuePair<int, Material>(foundIdx, null);
            _claimedSlot = true;
        }
        currentValue = foundIdx;

        ApplySelectedMaterial();
    }

    private void OnEnable()
    {
        // F-266: Reset static color pool ONCE per Lobby scene load (never when slot 0 re-enables mid-Lobby,
        // which used to unclaim P2-P4's colors!). Also run EnsureColorAssignedNow() so dropping out and
        // re-joining a Lobby bay immediately restores controls and distinct car color!
        int sceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        bool newScene = sceneHandle != s_lastSceneHandle;
        if (newScene) s_lastSceneHandle = sceneHandle;
        EnsureColorListLoaded(newScene);
        EnsureColorAssignedNow();
    }

    private void OnDisable()
    {
        ReleaseClaimedSlot();
        _initialColorAssigned = false;
        if (_lerpCoroutine != null)
        {
            StopCoroutine(_lerpCoroutine);
            _lerpCoroutine = null;
        }
    }

    private void ApplySelectedMaterial()
    {
        if (currentColor == null) return;
        if (player != null)
        {
            player.DefaultMaterial = currentColor;
            Transform pt = player.transform;
            if (pt.childCount > 0 && pt.GetChild(0).childCount > 0)
            {
                MeshRenderer mr = pt.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = currentColor;
            }
        }
        Color _curr = UseGradientMaterials.GetColor(currentColor.name);
        if (backgroundColor != null)
            backgroundColor.color = new Color(_curr.r, _curr.g, _curr.b, 0.45f);
        if (textBackgroundColor != null)
            textBackgroundColor.color = _curr;

        // F-238: Keep equipped Rocket League Paint Finish / Texture layered crisply over the selected Lobby color!
        if (player != null)
        {
            var vis = player.GetComponent<MotorBrawl.Engagement.CarProgressionVisuals>();
            if (vis != null)
            {
                Color swatch = MotorBrawl.Core.PlayerProgressionStore.GetCarColorDef(currentValue).SwatchColor;
                vis.NotifyBaseColorMaterialChanged(currentColor, swatch, currentValue);
            }
        }
    }

    private void Update()
    {
        if (playerInputs == null) playerInputs = GetComponent<PlayerMenuInputsPressed>();
        if (playerInputs == null) return;
        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
            || MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused
            || DoneButtonManager.IsSlotReady(playerInputs.playerId))
            return;
        // When this player moved controller focus to the Hat row (via Up/Down), Left/Right switches hats instead of car color
        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsHatRowFocused(playerInputs.playerId))
            return;

        if (playerInputs.MenuRightPressed)
        {
            PressButton(buttonRight);
            SetNewColor(1);
            randomSFX = Random.Range(1, 5);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("ChangeCarColor" + randomSFX + "_SFX");
        }
        else if (playerInputs.MenuLeftPressed)
        {
            PressButton(buttonLeft);
            SetNewColor(-1);
            randomSFX = Random.Range(1, 5);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("ChangeCarColor" + randomSFX + "_SFX");
        }
    }

    public void SetNewColor(int _direction)
    {
        EnsureColorListLoaded(false);
        if (colorList.Count == 0) return;

        int stepDir = _direction >= 0 ? 1 : -1;
        ReleaseClaimedSlot();
        randomSFX = Random.Range(1, 5);

        var progStore = MotorBrawl.Core.PlayerProgressionStore.Shared;
        int candidate = Mathf.Clamp(currentValue, 0, colorList.Count - 1);
        bool found = false;
        for (int tries = 0; tries < colorList.Count; tries++)
        {
            candidate = (candidate + stepDir + colorList.Count) % colorList.Count;
            if (colorList[candidate].Value != null && progStore.IsCarColorUnlocked(candidate))
            {
                found = true;
                break;
            }
        }
        if (!found)
        {
            for (int tries = 0; tries < colorList.Count; tries++)
            {
                candidate = (candidate + stepDir + colorList.Count) % colorList.Count;
                if (colorList[candidate].Value != null)
                {
                    found = true;
                    break;
                }
            }
        }

        currentValue = candidate;
        if (found)
        {
            currentColor = colorList[currentValue].Value;
            colorList[currentValue] = new KeyValuePair<int, Material>(currentValue, null);
            _claimedSlot = true;
        }
        else
        {
            currentColor = defaultColorList[currentValue].Value;
        }

        ApplySelectedMaterial();
        NotifyOnlineColorChanged();
    }

    public void IncreaseColorId()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        if (playerInputs == null) playerInputs = GetComponent<PlayerMenuInputsPressed>();
        if (playerInputs == null || !playerInputs.Inited() || DoneButtonManager.IsSlotReady(playerInputs.playerId))
            return;

        MotorBrawl.Cosmetics.HatPickerLobbyUI.SetFocusedRow(playerInputs.playerId, MotorBrawl.Cosmetics.HatPickerLobbyUI.LobbyFocusRow.Color);

        randomSFX = Random.Range(1, 5);
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("ChangeCarColor" + randomSFX + "_SFX");

        PressButton(buttonRight);
        SetNewColor(1);
    }

    public void DecreaseColorId()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        if (playerInputs == null) playerInputs = GetComponent<PlayerMenuInputsPressed>();
        if (playerInputs == null || !playerInputs.Inited() || DoneButtonManager.IsSlotReady(playerInputs.playerId))
            return;

        MotorBrawl.Cosmetics.HatPickerLobbyUI.SetFocusedRow(playerInputs.playerId, MotorBrawl.Cosmetics.HatPickerLobbyUI.LobbyFocusRow.Color);

        randomSFX = Random.Range(1, 5);
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("ChangeCarColor" + randomSFX + "_SFX");

        PressButton(buttonLeft);
        SetNewColor(-1);
    }

    private void NotifyOnlineColorChanged()
    {
        if (player == null) return;
        var net = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (net == null) return;
        int bayId = playerInputs != null ? playerInputs.playerId : 0;
        net.NotifyLocalLobbyCarColorChanged(bayId, player.transform);
    }

    public void PressButton(Button _button)
    {
        if (_button == null) return;
        Image nextImg = _button.GetComponent<Image>();
        if (nextImg == null) return;

        if (_lerpCoroutine != null)
        {
            StopCoroutine(_lerpCoroutine);
            _lerpCoroutine = null;
        }
        if (lastButton != null)
        {
            Image lastImg = lastButton.GetComponent<Image>();
            if (lastImg != null) lastImg.color = MotorBrawl.Visuals.CartoonUITheme.SunGold;
        }

        nextImg.color = Color.white;
        if (isActiveAndEnabled)
            _lerpCoroutine = StartCoroutine(LerpColor(nextImg, MotorBrawl.Visuals.CartoonUITheme.SunGold));
        lastButton = _button;
    }

    IEnumerator LerpColor(Image _image, Color _color)
    {
        if (_image == null) yield break;
        Color initColor = _image.color;
        yield return new WaitForSecondsRealtime(0.2f);

        float timer = 0.0f, maxTime = 0.2f;
        while (timer < maxTime)
        {
            yield return null;
            if (_image == null) yield break;
            timer += Time.unscaledDeltaTime;
            _image.color = Color.Lerp(initColor, _color, Mathf.Clamp01(timer / maxTime));
        }
        if (_image != null)
            _image.color = _color;
        _lerpCoroutine = null;
    }
}
