using MotorBrawl.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MainMenuManageInputs : MonoBehaviour
{
    public enum MenuState { MAIN, SETTINGS, CREDITS, GAMEMODE, COUNT };

    [SerializeField] Transform mainFather;
    [SerializeField] Transform creditsFather;
    [SerializeField] SettingsMenuScript settingsScript;

    internal Button[] mainButtons;
    Transform[] settingOptions;
    internal int mainIdx = 0;

    internal MenuState menuState = MenuState.MAIN;
    GlobalMenuInputs inputs;
    MenuFunctions menuFunctions;
    int _lastHighlightedIdx = -1;
    bool _prevGamepadOnlineHeld;

    void Start()
    {
        inputs = GetComponent<GlobalMenuInputs>();
        menuFunctions = GetComponent<MenuFunctions>();

        RefreshMainButtons();

        if (settingsScript != null)
        {
            settingOptions = new Transform[settingsScript.transform.childCount];
            for (int i = 0; i < settingOptions.Length; i++)
                settingOptions[i] = settingsScript.transform.GetChild(i);
        }

        SelectCurrentMainButton();
    }

    public void RefreshMainButtons()
    {
        if (mainFather == null) return;
        mainButtons = new Button[mainFather.childCount];
        for (int i = 0; i < mainButtons.Length; i++)
            mainButtons[i] = mainFather.GetChild(i).GetComponent<Button>();
        mainIdx = Mathf.Clamp(mainIdx, 0, Mathf.Max(0, mainButtons.Length - 1));
        _lastHighlightedIdx = -1;
        ApplyFocusBorderVisuals();
    }

    public void SelectCurrentMainButton()
    {
        if (mainButtons == null || mainButtons.Length == 0) RefreshMainButtons();
        if (mainButtons == null || mainButtons.Length == 0) return;
        mainIdx = Mathf.Clamp(mainIdx, 0, mainButtons.Length - 1);
        if (mainButtons[mainIdx] != null)
            mainButtons[mainIdx].Select();
        ApplyFocusBorderVisuals();
    }

    public void SelectMainButtonByNameContains(string needle)
    {
        if (mainButtons == null || mainButtons.Length == 0) RefreshMainButtons();
        if (mainButtons == null || mainButtons.Length == 0) return;
        for (int i = 0; i < mainButtons.Length; i++)
        {
            if (mainButtons[i] != null && mainButtons[i].gameObject.name.IndexOf(needle, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                mainIdx = i;
                mainButtons[i].Select();
                ApplyFocusBorderVisuals();
                return;
            }
        }
        if (mainButtons[0] != null)
        {
            mainIdx = 0;
            mainButtons[0].Select();
            ApplyFocusBorderVisuals();
        }
    }

    private void ApplyFocusBorderVisuals()
    {
        if (mainButtons == null || mainButtons.Length == 0) return;
        bool showFocus = menuState == MenuState.MAIN
            && !MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            && !MotorBrawl.Campaign.CampaignMenuUI.IsAnyModalOpen
            && !MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            && (MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance == null
                || !MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance.IsModeMenuOpen);
        int activeFocus = showFocus ? mainIdx : -1;
        if (_lastHighlightedIdx == activeFocus) return;
        _lastHighlightedIdx = activeFocus;

        for (int i = 0; i < mainButtons.Length; i++)
        {
            if (mainButtons[i] == null) continue;
            Transform borderT = mainButtons[i].transform.Find("MB_ComicBorder");
            Image bImg = borderT != null ? borderT.GetComponent<Image>() : null;
            if (bImg != null)
                bImg.color = (i == activeFocus) ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
        }
    }

    void Update()
    {
        if (inputs == null) return;

        // Yield navigation cleanly while Online Multiplayer, Campaign, or Career Hub modal is open
        // — or on the exact frame one of them just closed, preventing same-frame B/A bleed!
        if (MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Campaign.CampaignMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            || MotorBrawl.Online.OnlineMenuUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Campaign.CampaignMenuUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Engagement.ProgressionHubUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastModeMenuClosedFrame >= Time.frameCount - 1)
        {
            _prevGamepadOnlineHeld = IsAnyGamepadWestPressed();
            ApplyFocusBorderVisuals();
            return;
        }

        switch (menuState)
        {
            case MenuState.MAIN:
                UpdateMainMenu();
                break;

            case MenuState.SETTINGS:
                UpdateSettingsMenu();
                break;

            case MenuState.CREDITS:
                UpdateCreditsMenu();
                break;

            case MenuState.GAMEMODE:
                // Handled exclusively by MainMenuModeSelectorUI
                break;

            default:
                break;
        }

        ApplyFocusBorderVisuals();
    }

    private static bool IsAnyGamepadWestPressed()
    {
        var pads = Gamepad.all;
        for (int i = 0; i < pads.Count; i++)
        {
            if (pads[i] != null && pads[i].buttonWest.isPressed)
                return true;
        }
        return false;
    }

    void UpdateMainMenu()
    {
        if (mainFather != null && (mainButtons == null || mainButtons.Length != mainFather.childCount))
            RefreshMainButtons();
        if (mainButtons == null || mainButtons.Length == 0) return;
        if (menuFunctions != null && !menuFunctions.IsReadyForInput)
        {
            _prevGamepadOnlineHeld = IsAnyGamepadWestPressed();
            return;
        }
        if (MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance != null
            && MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance.IsModeMenuOpen)
        {
            _prevGamepadOnlineHeld = IsAnyGamepadWestPressed();
            return;
        }

        // Sync mainIdx if mouse/EventSystem selected a different button inside MainMenuButtons
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            GameObject curSel = EventSystem.current.currentSelectedGameObject;
            for (int i = 0; i < mainButtons.Length; i++)
            {
                if (mainButtons[i] != null && mainButtons[i].gameObject == curSel)
                {
                    mainIdx = i;
                    break;
                }
            }
        }

        // F-236: Gamepad X / Square opens Online Multiplayer modal directly from Main Menu!
        bool onlineWestHeld = IsAnyGamepadWestPressed();
        bool onlineWestPressed = onlineWestHeld && !_prevGamepadOnlineHeld;
        _prevGamepadOnlineHeld = onlineWestHeld;
        if (onlineWestPressed && MotorBrawl.Online.OnlineMenuUI.Instance != null)
        {
            inputs.ConsumePressedEdges(1);
            MotorBrawl.Online.OnlineMenuUI.Instance.OpenModal();
            return;
        }

        if (inputs.UpPressed)
        {
            mainIdx--;
            if (mainIdx < 0) mainIdx = mainButtons.Length - 1;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            SelectCurrentMainButton();
        }
        else if (inputs.DownPressed)
        {
            mainIdx++;
            if (mainIdx >= mainButtons.Length) mainIdx = 0;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            SelectCurrentMainButton();
        }
        else if (inputs.AcceptPressed)
        {
            if (mainButtons[mainIdx] != null)
            {
                inputs.ConsumePressedEdges(1);
                mainButtons[mainIdx].onClick.Invoke();
            }
        }
    }

    void UpdateSettingsMenu()
    {
        if (inputs.DeclinePressed || inputs.EscapeBttnPressed)
        {
            inputs.ConsumePressedEdges(1);
            if (menuFunctions != null)
            {
                menuFunctions.CloseSettings();
            }
            else
            {
                if (settingsScript != null) settingsScript.gameObject.SetActive(false);
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Click_SFX", 0.6f);
                menuState = MenuState.MAIN;
                SelectCurrentMainButton();
            }
        }
    }

    void UpdateCreditsMenu()
    {
        if (inputs.DeclinePressed || inputs.EscapeBttnPressed)
        {
            inputs.ConsumePressedEdges(1);
            if (menuFunctions != null)
            {
                menuFunctions.ActiveCredits(false);
            }
            else
            {
                if (creditsFather != null) creditsFather.gameObject.SetActive(false);
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Click_SFX", 0.6f);
                menuState = MenuState.MAIN;
                SelectCurrentMainButton();
            }
        }
    }
}
