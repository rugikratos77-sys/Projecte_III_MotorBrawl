using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuFunctions : MonoBehaviour
{
    const float ANIMS_MARGIN = 0.8f;

    public GameObject creditsMenu;
    public SettingsMenuScript settingsMenu;
    public Slider localVoiceValue;
    private float changeSceneTime = 5;
    [SerializeField] Transform[] vehicles;
    [SerializeField] GameObject menuCutScene;
    [SerializeField] Transform menuTitle;
    [SerializeField] Transform mainMenuButtonsFather;
    //[SerializeField] Transform tunelTransform;

    bool enableButtons = false;
    bool _launchingLobby = false;
    int _lastActionFrame = -1;

    public bool IsReadyForInput => enableButtons && !_launchingLobby;

    private bool ConsumeSingleFrameAction()
    {
        if (_lastActionFrame == Time.frameCount) return false;
        _lastActionFrame = Time.frameCount;
        return true;
    }

    private void Update()
    {
        if (!enableButtons)
        {
            if (menuCutScene == null || !menuCutScene.activeSelf)
                enableButtons = true;
        }
    }

    public void HoverSound()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Hover_SFX");
    }

    public void OpenSettings()
    {
        if (!IsReadyForInput || !ConsumeSingleFrameAction()) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
        if (settingsMenu != null)
            settingsMenu.gameObject.SetActive(true);
        MainMenuManageInputs mainMenuInputs = GetComponent<MainMenuManageInputs>();
        if (mainMenuInputs != null)
        {
            mainMenuInputs.menuState = MainMenuManageInputs.MenuState.SETTINGS;
            mainMenuInputs.SelectMainButtonByNameContains("Settings");
        }
        if (settingsMenu != null)
            settingsMenu.Init(GetComponent<GlobalMenuInputs>(), null);
    }

    public void CloseSettings()
    {
        if (!ConsumeSingleFrameAction()) return;
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX", 0.6f);
        if (settingsMenu != null)
            settingsMenu.gameObject.SetActive(false);
        MainMenuManageInputs mainMenuInputs = GetComponent<MainMenuManageInputs>();
        if (mainMenuInputs != null)
        {
            mainMenuInputs.menuState = MainMenuManageInputs.MenuState.MAIN;
            mainMenuInputs.SelectMainButtonByNameContains("Settings");
        }
    }

    public void ActiveCredits(bool active)
    {
        if (active && !IsReadyForInput) return;
        if (!ConsumeSingleFrameAction()) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX", active ? -1f : 0.6f);
        if (creditsMenu != null)
            creditsMenu.SetActive(active);
        MainMenuManageInputs mainMenuInputs = GetComponent<MainMenuManageInputs>();
        if (mainMenuInputs != null)
        {
            if (active)
            {
                mainMenuInputs.menuState = MainMenuManageInputs.MenuState.CREDITS;
                mainMenuInputs.SelectMainButtonByNameContains("Credits");
            }
            else
            {
                mainMenuInputs.menuState = MainMenuManageInputs.MenuState.MAIN;
                mainMenuInputs.SelectMainButtonByNameContains("Credits");
            }
        }
    }

    public void Play()
    {
        if (!IsReadyForInput || !ConsumeSingleFrameAction()) return;

        MotorBrawl.Core.CampaignSession.ExitCampaign(openCampaignModalNext: false);
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");

        var modeUi = MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance;
        if (modeUi != null && modeUi.IsMainMenuModal)
        {
            MainMenuManageInputs mainMenuInputs = GetComponent<MainMenuManageInputs>();
            if (mainMenuInputs != null)
                mainMenuInputs.menuState = MainMenuManageInputs.MenuState.GAMEMODE;
            modeUi.OpenModeMenu(this, mainMenuInputs);
            return;
        }

        LaunchSelectedModeToLobby();
    }

    public void LaunchSelectedModeToLobby()
    {
        if (_launchingLobby) return;
        _launchingLobby = true;

        // F-270: Always clear any stale local PlayerPrefs device bindings before entering Lobby from Main Menu
        // so an old saved Keyboard/Gamepad deviceId from an aborted session can NEVER auto-join a phantom player!
        PlayerInputs.ClearSavedLocalBindings();

        if (transform.parent != null)
        {
            Animator anim = transform.parent.GetComponent<Animator>();
            if (anim != null) anim.enabled = true;
        }
        StartCoroutine(ExitMenuAnimationCoroutine());
    }
    //public void PlaySingle()
    //{
    //    transform.parent.GetComponent<Animator>().enabled = true;
    //    StartCoroutine(ExitMenuAnimationCoroutine());
    //    PlayerPrefs.SetString("GameMode", "Single");
    //}
    //public void PlayMultiLocal()
    //{
    //    transform.parent.GetComponent<Animator>().enabled = true;
    //    StartCoroutine(ExitMenuAnimationCoroutine());
    //    PlayerPrefs.SetString("GameMode", "MultiLocal");
    //}

    public void ExitGame()
    {
        if (!enableButtons) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
        Application.Quit();
    }


    IEnumerator ExitMenuAnimationCoroutine()
    {
        // F-092: Fade whole button group + title smoothly via CanvasGroup so comic borders, shadows & labels fade in unison
        CanvasGroup btnsCg = null;
        if (mainMenuButtonsFather != null)
        {
            btnsCg = mainMenuButtonsFather.GetComponent<CanvasGroup>();
            if (btnsCg == null) btnsCg = mainMenuButtonsFather.gameObject.AddComponent<CanvasGroup>();
            btnsCg.alpha = 1f;
            btnsCg.interactable = false;
            btnsCg.blocksRaycasts = false;
        }

        CanvasGroup titleCg = null;
        if (menuTitle != null)
        {
            titleCg = menuTitle.GetComponent<CanvasGroup>();
            if (titleCg == null) titleCg = menuTitle.gameObject.AddComponent<CanvasGroup>();
            titleCg.alpha = 1f;
        }

        // Run animations
        float timer = 0, moveCarsTime = 2.0f;
        float fadeDuration = Mathf.Max(0.1f, moveCarsTime - ANIMS_MARGIN);
        while (timer < changeSceneTime)
        {
            yield return null;
            timer += Time.deltaTime;
            if (timer > moveCarsTime)
            {
                if (vehicles != null)
                {
                    for (int i = 0; i < vehicles.Length; i++)
                    {
                        if (vehicles[i] == null) continue;
                        if (vehicles[i].childCount > 0)
                        {
                            AudioSource audio = vehicles[i].GetChild(0).GetComponent<AudioSource>();
                            if (audio != null && !audio.enabled)
                                audio.enabled = true;
                        }
                        vehicles[i].position += vehicles[i].TransformDirection(0, 0, Time.deltaTime * 50);
                    }
                }
            }
            else
            {
                float alpha = Mathf.Clamp01(1f - (timer / fadeDuration));
                if (btnsCg != null) btnsCg.alpha = alpha;
                if (titleCg != null) titleCg.alpha = alpha;
            }
        }

        if (menuCutScene != null) Destroy(menuCutScene);
        GameObject smObj = GameObject.FindGameObjectWithTag("SceneManager");
        LoadSceneManager lsm = smObj != null ? smObj.GetComponent<LoadSceneManager>() : null;
        if (lsm != null) lsm.ChangeScene("Current Building Scene");
        else SceneManager.LoadScene("Current Building Scene");
    }

}
