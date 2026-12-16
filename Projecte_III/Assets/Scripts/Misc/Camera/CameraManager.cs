using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CameraManager : MonoBehaviour
{
    [SerializeField] Camera mainCamera;
    [SerializeField] Camera[] renderCameras;

    internal PlayersManager playersManager;
    ParsecStreamFull parsecStream;
    bool inGameScene;

    // Start is called before the first frame update
    void Awake()
    {
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
    }

    private void Start()
    {
        if (transform.childCount > 0)
            parsecStream = transform.GetChild(0).GetComponent<ParsecStreamFull>();

        if (parsecStream != null && SceneManager.GetActiveScene().name.Contains("Procedural") && GameObject.Find("PLAYER") == null)
            Destroy(parsecStream);
    }

    public int GetNumOfCameras()
    {
        return renderCameras != null ? renderCameras.Length : 0;
    }
    public Camera GetCamera()
    {
        return mainCamera;
    }
    public Camera GetCamera(int _idx = 0)
    {
        return mainCamera;
        //if (inGameScene) return mainCamera;


        //if (playersManager.gameMode == PlayersManager.GameModes.MONO) return renderCameras[0];

        //return renderCameras[_idx];
    }
    public Transform GetRendererCamera(int _idx = 0)
    {
        if (inGameScene)
        {
            Debug.LogError("Renderercamera was asked for in a game Scene");
        }
        return null;


        //if (playersManager.gameMode == PlayersManager.GameModes.MONO) return rendTexManager.transform.GetChild(0);

        //return rendTexManager.transform.GetChild(_idx);
    }
}
