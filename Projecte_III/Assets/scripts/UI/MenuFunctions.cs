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
        settingsMenu.gameObject.SetActive(true);
        MainMenuManageInputs mainMenuInputs = GetComponent<MainMenuManageInputs>();
        if (mainMenuInputs != null)
        {
            mainMenuInputs.menuState = MainMenuManageInputs.MenuState.SETTINGS;
            mainMenuInputs.SelectMainButtonByNameContains("Settings");
        }
        settingsMenu.Init(GetComponent<GlobalMenuInputs>(), null);
    }

    public void CloseSettings()
    {
        if (!ConsumeSingleFrameAction()) return;
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX", 0.6f);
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
            yield return new WaitForEndOfFrame();
            timer += Time.deltaTime;
            if (timer > moveCarsTime)
            {
                for (int i = 0; i < vehicles.Length; i++)
                {
                    AudioSource audio = vehicles[i].GetChild(0).GetComponent<AudioSource>();
                    if (audio != null && !audio.enabled)
                        audio.enabled = true;
                    vehicles[i].position += vehicles[i].TransformDirection(0, 0, Time.deltaTime * 50);
                }
            }
            else
            {
                float alpha = Mathf.Clamp01(1f - (timer / fadeDuration));
                if (btnsCg != null) btnsCg.alpha = alpha;
                if (titleCg != null) titleCg.alpha = alpha;
            }
        }

        Destroy(menuCutScene);
        GameObject.FindGameObjectWithTag("SceneManager").GetComponent<LoadSceneManager>().ChangeScene("Current Building Scene");
    }

}
