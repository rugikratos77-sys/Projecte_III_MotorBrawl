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

    [SerializeField] VehicleTriggerAndCollisionEvents player;
    public Button buttonRight, buttonLeft;

    [SerializeField] SpriteRenderer backgroundColor;
    Image textBackgroundColor;

    UseGradientMaterials parent;

    PlayerMenuInputsPressed playerInputs;
    Button lastButton = null;
    bool gradient = false;
    int randomSFX;

    // Start is called before the first frame update
    void Start()
    {
        parent = transform.parent.GetComponent<UseGradientMaterials>();
        gradient = parent.gradient;
        playerInputs = GetComponent<PlayerMenuInputsPressed>();

        textBackgroundColor = transform.GetChild(0).GetComponent<Image>();

        buttonRight.GetComponent<Image>().color = MotorBrawl.Visuals.CartoonUITheme.SunGold;
        buttonLeft.GetComponent<Image>().color = MotorBrawl.Visuals.CartoonUITheme.SunGold;

        int _rand = Random.Range(0, colorList.Count);

        while(colorList[_rand].Value == null)
        {
            _rand = Random.Range(0, colorList.Count);
        }
        currentValue = _rand;
        currentColor = colorList[_rand].Value;

        colorList[_rand] = new KeyValuePair<int, Material>(_rand, null);

        player.DefaultMaterial = currentColor;
        Color _curr = UseGradientMaterials.GetColor(currentColor.name);

        backgroundColor.color = new Color(_curr.r, _curr.g, _curr.b, 0.45f);
        textBackgroundColor.color = _curr;
    }

    private void OnEnable()
    {
        if (player.GetComponentInParent<PlayerData>().id == 0)
        {
            colorList.Clear();
            defaultColorList.Clear();

            Material[] mats;
            if (!gradient)
                mats = Resources.LoadAll<Material>("Materials/CarMaterials/Flat");
            else
                mats = Resources.LoadAll<Material>("Materials/CarMaterials/Gradient");

            for (int i = 0; i < mats.Length; i++)
            {
                colorList.Add(new KeyValuePair<int, Material>( i, mats[i]));
                defaultColorList.Add(new KeyValuePair<int, Material>(i, mats[i]));
            }
        }
    }

    private void Update()
    {
        if (playerInputs == null) return;
        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen || MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen)
            return;
        // When this player moved controller focus to the Hat row (via Up/Down), Left/Right switches hats instead of car color
        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsHatRowFocused(playerInputs.playerId))
            return;

        if (playerInputs.MenuRightPressed)
        {
            PressButton(buttonRight);
            SetNewColor(1);
            randomSFX = Random.Range(1, 5);
            AudioManager.Instance.Play_SFX("ChangeCarColor" + randomSFX + "_SFX");
        }
        else if (playerInputs.MenuLeftPressed)
        {
            PressButton(buttonLeft);
            SetNewColor(-1);
            randomSFX = Random.Range(1, 5);
            AudioManager.Instance.Play_SFX("ChangeCarColor" + randomSFX + "_SFX");
        }
    }

    public void SetNewColor(int _direction)
    {
        colorList[currentValue] = defaultColorList[currentValue];
        randomSFX = Random.Range(1, 5);

        do
        {
            currentValue += _direction;
            if (currentValue >= colorList.Count) currentValue = 0;
            else if (currentValue < 0) currentValue = colorList.Count - 1;

        } while (colorList[currentValue].Value == null);

        currentColor = colorList[currentValue].Value;
        colorList[currentValue] = new KeyValuePair<int, Material>(currentValue, null);

        player.DefaultMaterial = currentColor;

        Color _curr = UseGradientMaterials.GetColor(currentColor.name);

        backgroundColor.color = new Color(_curr.r, _curr.g, _curr.b, 0.45f);
        textBackgroundColor.color = _curr;

        NotifyOnlineColorChanged();
    }

    public void IncreaseColorId()
    {
        if (playerInputs != null)
            MotorBrawl.Cosmetics.HatPickerLobbyUI.SetFocusedRow(playerInputs.playerId, MotorBrawl.Cosmetics.HatPickerLobbyUI.LobbyFocusRow.Color);

        randomSFX = Random.Range(1, 5);
        AudioManager.Instance.Play_SFX("ChangeCarColor" + randomSFX +"_SFX");

        PressButton(buttonRight);

        if (!playerInputs.UsesKeyboard())
            return;
        colorList[currentValue] = defaultColorList[currentValue];

        do
        {
            currentValue += 1;
            if (currentValue >= colorList.Count) currentValue = 0;

        } while (colorList[currentValue].Value == null);

        currentColor = colorList[currentValue].Value;
        colorList[currentValue] = new KeyValuePair<int, Material>(currentValue, null);

        player.DefaultMaterial = currentColor;

        Color _curr = UseGradientMaterials.GetColor(currentColor.name);

        backgroundColor.color = new Color(_curr.r, _curr.g, _curr.b, 0.45f);
        textBackgroundColor.color = _curr;

        NotifyOnlineColorChanged();
    }

    public void DecreaseColorId()
    {
        if (playerInputs != null)
            MotorBrawl.Cosmetics.HatPickerLobbyUI.SetFocusedRow(playerInputs.playerId, MotorBrawl.Cosmetics.HatPickerLobbyUI.LobbyFocusRow.Color);

        randomSFX = Random.Range(1, 5);
        AudioManager.Instance.Play_SFX("ChangeCarColor" + randomSFX +"_SFX");

        PressButton(buttonLeft);

        if (!playerInputs.UsesKeyboard()) 
            return;

        colorList[currentValue]= defaultColorList[currentValue];
        
        do
        {
            currentValue += -1;
            if (currentValue < 0) currentValue = colorList.Count - 1;

        } while (colorList[currentValue].Value == null);

        currentColor = colorList[currentValue].Value;
        colorList[currentValue] = new KeyValuePair<int, Material>(currentValue, null);

        player.DefaultMaterial = currentColor;

        Color _curr = UseGradientMaterials.GetColor(currentColor.name);

        backgroundColor.color = new Color(_curr.r, _curr.g, _curr.b, 0.45f);
        textBackgroundColor.color = _curr;

        NotifyOnlineColorChanged();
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
        if (lastButton != null)
            lastButton.GetComponent<Image>().color = MotorBrawl.Visuals.CartoonUITheme.SunGold;

        _button.GetComponent<Image>().color = Color.white;
        StartCoroutine(LerpColor(_button.GetComponent<Image>(), MotorBrawl.Visuals.CartoonUITheme.SunGold));
        lastButton = _button;
    }

    IEnumerator LerpColor(Image _image, Color _color)
    {
        Color initColor = _image.color;
        yield return new WaitForSecondsRealtime(0.2f);

        float timer = 0.0f, maxTime = 0.2f;
        while(timer < maxTime)
        {
            yield return new WaitForEndOfFrame();
            timer += Time.deltaTime;
            _image.color = Color.Lerp(initColor, _color, timer / maxTime);
        }
        _image.color = _color;
    }
}
