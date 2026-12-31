using UnityEngine;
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

        if (mainButtons != null && mainButtons.Length > 0 && mainButtons[mainIdx] != null)
            mainButtons[mainIdx].Select();
    }

    public void RefreshMainButtons()
    {
        if (mainFather == null) return;
        mainButtons = new Button[mainFather.childCount];
        for (int i = 0; i < mainButtons.Length; i++)
            mainButtons[i] = mainFather.GetChild(i).GetComponent<Button>();
        mainIdx = Mathf.Clamp(mainIdx, 0, Mathf.Max(0, mainButtons.Length - 1));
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
                return;
            }
        }
        if (mainButtons[0] != null)
        {
            mainIdx = 0;
            mainButtons[0].Select();
        }
    }

    void Update()
    {
        if (inputs == null) return;

        // Yield navigation cleanly while Online Multiplayer, Campaign, or Career Hub modal is open
        if (MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Campaign.CampaignMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen)
            return;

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
    }

    void UpdateMainMenu()
    {
        if (mainButtons == null || mainButtons.Length == 0) return;
        if (menuFunctions != null && !menuFunctions.IsReadyForInput) return;
        if (MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance != null
            && MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance.IsModeMenuOpen)
            return;

        if (inputs.UpPressed)
        {
            mainIdx--;
            if (mainIdx < 0) mainIdx = mainButtons.Length - 1;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            if (mainButtons[mainIdx] != null) mainButtons[mainIdx].Select();
        }
        else if (inputs.DownPressed)
        {
            mainIdx++;
            if (mainIdx >= mainButtons.Length) mainIdx = 0;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            if (mainButtons[mainIdx] != null) mainButtons[mainIdx].Select();
        }
        else if (inputs.AcceptPressed)
        {
            if (mainButtons[mainIdx] != null)
                mainButtons[mainIdx].onClick.Invoke();
        }
    }

    void UpdateSettingsMenu()
    {
        if (inputs.DeclinePressed || inputs.EscapeBttnPressed)
        {
            if (menuFunctions != null)
            {
                menuFunctions.CloseSettings();
            }
            else
            {
                if (settingsScript != null) settingsScript.gameObject.SetActive(false);
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Click_SFX", 0.6f);
                menuState = MenuState.MAIN;
                if (mainButtons != null && mainIdx < mainButtons.Length && mainButtons[mainIdx] != null)
                    mainButtons[mainIdx].Select();
            }
        }
    }

    void UpdateCreditsMenu()
    {
        if (inputs.DeclinePressed || inputs.EscapeBttnPressed)
        {
            if (menuFunctions != null)
            {
                menuFunctions.ActiveCredits(false);
            }
            else
            {
                if (creditsFather != null) creditsFather.gameObject.SetActive(false);
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Click_SFX", 0.6f);
                menuState = MenuState.MAIN;
                if (mainButtons != null && mainIdx < mainButtons.Length && mainButtons[mainIdx] != null)
                    mainButtons[mainIdx].Select();
            }
        }
    }
}
