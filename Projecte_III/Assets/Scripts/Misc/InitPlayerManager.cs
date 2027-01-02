using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class InitPlayerManager : MonoBehaviour
{
    [SerializeField] Transform[] initPoses;
    PlayersManager playersManager;

    private void Awake()
    {
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null)
            playersManager = pmObj.GetComponent<PlayersManager>();
    }
    private void Start()
    {
        if (playersManager == null)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
                playersManager = pmObj.GetComponent<PlayersManager>();
        }
        if (playersManager != null && SceneManager.GetActiveScene().name.Contains("ProceduralMap"))
        {
            SetInitPoses();
            playersManager.InitPlayers();
        }
    }


    public Transform GetInitPos(int _idx)
    {
        if (initPoses == null || initPoses.Length == 0) return null;
        if (playersManager != null && playersManager.gameMode == PlayersManager.GameModes.MONO) return initPoses[0];
        if (_idx < 0 || _idx >= initPoses.Length) return initPoses[0];

        return initPoses[_idx];
    }

    void SetInitPoses()
    {
        if (playersManager == null || playersManager.players == null || playersManager.players.Length == 0)
            return;

        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        bool isToilet = MotorBrawl.Core.GameModeConfig.IsToiletArena;
        bool isFallingPlatforms = MotorBrawl.Core.GameModeConfig.IsFallingPlatformsArena;
        bool isBuilder = MotorBrawl.Core.GameModeConfig.IsBuilderArena;
        bool isPoolTable = MotorBrawl.Core.GameModeConfig.IsPoolTableArena;
        bool isSoccer = MotorBrawl.Core.GameModeConfig.IsSoccerArena;
        bool isNukeDesk = MotorBrawl.Core.GameModeConfig.IsNukeDeskArena;
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        bool useExplicitSlots = (onlineNet != null && onlineNet.IsOnlineSessionActive) || playersManager.HasExplicitLocalSlotLayout;

        int activeCount = 0;
        if (useExplicitSlots)
        {
            for (int i = 0; i < playersManager.players.Length; i++)
            {
                if (playersManager.IsSlotActiveForCurrentSession(i))
                    activeCount++;
            }
        }
        else
        {
            activeCount = playersManager.numOfPlayers;
        }
        int playerCount = Mathf.Clamp(activeCount, 1, playersManager.players.Length);

        Vector3[] derbySpawns = isBuilder
            ? MotorBrawl.Core.CreativeArenaEngine.ComputeSpawnPositions(playerCount, Vector3.zero, 1.35f)
            : (isPoolTable
                ? MotorBrawl.Derby.PoolTableArenaBehaviour.ComputePoolSpawnPositions(playerCount, Vector3.zero, 1.35f)
                : (isSoccer
                    ? MotorBrawl.Derby.SoccerArenaBehaviour.ComputeSoccerSpawnPositions(playerCount, Vector3.zero, 1.35f)
                    : (isNukeDesk
                        ? MotorBrawl.Derby.NukeDeskArenaBehaviour.ComputeNukeDeskSpawnPositions(playerCount, Vector3.zero, 1.35f)
                        : (isFallingPlatforms
                            ? MotorBrawl.Core.FallingPlatformsEngine.ComputeSpawnPositions(playerCount, Vector3.zero, 1.35f)
                            : (isToilet
                                ? MotorBrawl.Core.ToiletArenaEngine.ComputeToiletCarSpawnPositions(playerCount, Vector3.zero, 1.35f)
                                : (isDerby
                                    ? MotorBrawl.Core.DerbyArenaEngine.ComputeCarSpawnPositions(
                                        playerCount,
                                        Vector3.zero,
                                        MotorBrawl.Core.DerbyArenaEngine.CarSpawnRingRadius,
                                        1.35f)
                                    : null))))));
        Vector3 derbyLookTarget = isToilet
            ? MotorBrawl.Core.ToiletArenaEngine.GetToiletArenaFocalPoint(Vector3.zero)
            : Vector3.zero;

        int spawnIdx = 0;
        int loopEnd = useExplicitSlots ? playersManager.players.Length : Mathf.Min(playersManager.numOfPlayers, playersManager.players.Length);
        for (int i = 0; i < loopEnd; i++)
        {
            if (useExplicitSlots && !playersManager.IsSlotActiveForCurrentSession(i))
                continue;

            Transform currPlayer = playersManager.GetPlayer(i);
            if (currPlayer == null) continue;
            if (!isDerby && (initPoses == null || spawnIdx >= initPoses.Length || initPoses[spawnIdx] == null))
            {
                spawnIdx++;
                continue;
            }
            if (isDerby && (derbySpawns == null || spawnIdx >= derbySpawns.Length))
                break;

            Vector3 spawnPos = isDerby ? derbySpawns[spawnIdx] : initPoses[spawnIdx].position;
            Quaternion spawnRot = isDerby
                ? MotorBrawl.Core.DerbyArenaEngine.ComputeInwardFacingRotation(spawnPos, derbyLookTarget)
                : transform.rotation;
            spawnIdx++;

            if (currPlayer.parent != null)
            {
                currPlayer.parent.localScale = Vector3.one;
                currPlayer.parent.position = spawnPos;
                currPlayer.parent.rotation = spawnRot;
            }

            currPlayer.localScale = Vector3.one;
            currPlayer.localPosition = Vector3.zero;
            currPlayer.localRotation = Quaternion.identity;
            currPlayer.position = spawnPos;
            currPlayer.rotation = spawnRot;

            Rigidbody rb = currPlayer.GetComponent<Rigidbody>();
            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.constraints = RigidbodyConstraints.None;
                    rb.useGravity = true;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.position = spawnPos;
                rb.rotation = spawnRot;
            }

            PlayerVehicleScript pv = currPlayer.GetComponent<PlayerVehicleScript>();
            if (pv != null)
                pv.SetCountdownGridAnchor(spawnPos, spawnRot);

            // Keep sibling wheels visual root aligned with the car at spawn
            if (currPlayer.parent != null && currPlayer.parent.childCount > 1)
            {
                Transform wheelsRoot = currPlayer.parent.GetChild(1);
                wheelsRoot.localPosition = Vector3.zero;
                wheelsRoot.localRotation = Quaternion.identity;
                wheelsRoot.localScale = Vector3.one;
            }
        }

        Physics.SyncTransforms();
    }

}
