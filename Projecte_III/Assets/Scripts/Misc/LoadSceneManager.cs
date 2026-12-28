using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LoadSceneManager : MonoBehaviour
{
    Image blackImage;

    string currentSceneName;
    float fadeTime = 0.5f;
    //public string newScene;
    bool changeScene = false;

    private void Start()
    {
        currentSceneName = SceneManager.GetActiveScene().name;
        GameObject fadeObj = GameObject.FindGameObjectWithTag("TransitionFadeImage");
        blackImage = fadeObj != null ? fadeObj.GetComponent<Image>() : null;

        if (blackImage == null)
            return;

        if (currentSceneName == "Menu")
            blackImage.gameObject.SetActive(false);
        else
            StartCoroutine(StartSceneCoroutine());
    }

    //private void Update()
    //{
    //    if (changeScene && timer > 0)
    //    {
    //        timer -= Time.deltaTime;
    //        blackImage
    //    }

    //    if (/*newScene != currentSceneName*/ changeScene && timer <= 0)
    //    {
    //        //if (newScene == "Menu") PlayerPrefs.SetString("InitCutsceneEnabled", "false");
    //        if (newScene != "ProceduralMapSceneTest") 
    //            Destroy(GameObject.FindGameObjectWithTag("PlayersManager"));
    //        changeScene = false;
    //        SceneManager.LoadScene(newScene);
    //    }
    //}

    public void ChangeScene(string _newScene)
    {
        if (changeScene) return;
        changeScene = true;
        Time.timeScale = 1.0f;
        StopAllCoroutines();
        StartCoroutine(ChangeSceneCoroutine(_newScene));
    }

    IEnumerator ChangeSceneCoroutine(string _newScene)
    {
        if (blackImage != null)
        {
            blackImage.gameObject.SetActive(true);

            float timer = 0, maxTime = fadeTime;
            while (timer < maxTime)
            {
                yield return null;
                timer += Time.unscaledDeltaTime;
                blackImage.color = Color.Lerp(Color.clear, Color.black, timer / maxTime);
            }
            blackImage.color = Color.black;
        }

        if (_newScene != "ProceduralMapSceneTest")
        {
            GameObject[] oldManagers = GameObject.FindGameObjectsWithTag("PlayersManager");
            for (int m = 0; m < oldManagers.Length; m++)
            {
                GameObject pmObj = oldManagers[m];
                if (pmObj == null) continue;
                // Synchronously untag & deactivate before Destroy so the newly loaded Lobby scene
                // NEVER resolves a dying DontDestroyOnLoad PlayersManager via FindGameObjectWithTag!
                pmObj.tag = "Untagged";
                for (int i = 0; i < pmObj.transform.childCount; i++)
                {
                    PlayerData pd = pmObj.transform.GetChild(i).GetComponent<PlayerData>();
                    if (pd != null) SceneManager.sceneLoaded -= pd.OnSceneLoaded;
                }
                PlayersManager pmComp = pmObj.GetComponent<PlayersManager>();
                if (pmComp != null) SceneManager.sceneLoaded -= pmComp.OnSceneLoaded;
                pmObj.SetActive(false);
                Destroy(pmObj);
            }
        }
        Time.timeScale = 1.0f;
        SceneManager.LoadScene(_newScene);
    }
    IEnumerator StartSceneCoroutine()
    {
        if (blackImage == null) yield break;
        float timer = 0, maxTime = fadeTime;
        blackImage.color = Color.black;
        while (timer < maxTime)
        {
            yield return null;
            timer += Time.unscaledDeltaTime;
            blackImage.color = Color.Lerp(Color.black, Color.clear, timer / maxTime);
        }
        blackImage.color = Color.clear;

        blackImage.gameObject.SetActive(false);
    }
    IEnumerator ChangeFadeImageColor(Color _from, Color _to)
    {
        if (blackImage == null) yield break;
        float timer = 0, maxTime = fadeTime;
        blackImage.color = _from;
        while (timer < maxTime)
        {
            yield return null;
            timer += Time.unscaledDeltaTime;
            if (blackImage == null) yield break;
            blackImage.color = Color.Lerp(_from, _to, timer / maxTime);
        }
        if (blackImage != null)
            blackImage.color = _to;
    }


    public string GetSceneName() { return currentSceneName; }

    public void ReloadScene()
    {
        ChangeScene(GetSceneName());
    }
}
