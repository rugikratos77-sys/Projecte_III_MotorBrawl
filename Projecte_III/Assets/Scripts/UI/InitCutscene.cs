using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class InitCutscene : MonoBehaviour
{
    private static bool _introAlreadyShown;

    [SerializeField] float disableTime = 9.0f;
    [SerializeField] Button defaultButton;

    GlobalMenuInputs inputSystem;

    void Start()
    {
        if (_introAlreadyShown)
        {
            if (defaultButton != null) defaultButton.Select();
            gameObject.SetActive(false);
            return;
        }

        GameObject menuCam = GameObject.Find("MenuCam");
        if (menuCam != null && menuCam.transform.childCount > 0)
            inputSystem = menuCam.transform.GetChild(0).GetComponent<GlobalMenuInputs>();
        StartCoroutine(WaitForDisable());
    }

    private void Update()
    {
        if (inputSystem == null) return;

        if (inputSystem.StartBttnReleased || inputSystem.EscapeBttnPressed
            || inputSystem.AcceptReleased || inputSystem.DeclineReleased
            || Input.GetKeyUp(KeyCode.Mouse0))
        {
            FinishCutscene();
        }
    }

    IEnumerator WaitForDisable()
    {
        yield return new WaitForSeconds(disableTime);
        FinishCutscene();
    }

    private void FinishCutscene()
    {
        _introAlreadyShown = true;
        StopAllCoroutines();
        if (inputSystem != null)
            inputSystem.ConsumePressedEdges(2);
        if (defaultButton != null) defaultButton.Select();
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        _introAlreadyShown = true;
    }
}
