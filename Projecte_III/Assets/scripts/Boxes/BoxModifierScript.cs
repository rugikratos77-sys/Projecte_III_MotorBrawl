using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BoxModifierScript : MonoBehaviour
{
    bool destroy;
    float timer = 2;
    public bool IsConsumed => destroy;
    [HideInInspector] public int NetworkBoxId = -1;

    [SerializeField] int currentColorID = 0;
    [SerializeField] Color currentColor, nextColor;
    [SerializeField] float colorSpeed = 1.0f;

    public PlayersHUDManager hudManager;

    Vector3 _rotAddition = Vector3.zero;
    [SerializeField] float rotSpeed = 20.0f;

    MeshRenderer mesh;
    Material boxMaterial;
    float lerpTime = 1, currentTime = 0.0f;
    private Light cubeLight;
    private bool alphaUpOrDown;


    private void Start()
    {
        mesh = GetComponent<MeshRenderer>();
        alphaUpOrDown = true;
        GameObject hudObj = GameObject.Find("HUD");
        if (hudObj != null)
            hudManager = hudObj.transform.GetComponentInChildren<PlayersHUDManager>();

        currentColor = UseGradientMaterials.GetColor(ref currentColorID);
        currentColorID++;
        nextColor = UseGradientMaterials.GetColor(ref currentColorID);

        currentColor.a = 0.45f;
        nextColor.a = 0.45f;

        Shader glowShader = Shader.Find("MotorBrawl/URP/ItemBoxGlow");
        boxMaterial = glowShader != null ? new Material(glowShader) : new Material(mesh.material);
        ApplyBoxColor(currentColor);
        mesh.material = boxMaterial;
        cubeLight = GetComponent<Light>();

        _rotAddition.y = (transform.eulerAngles * rotSpeed).y;
    }

    private void OnDestroy()
    {
        if (boxMaterial != null)
            Destroy(boxMaterial);
    }

    private void ApplyBoxColor(Color color)
    {
        if (boxMaterial == null) return;
        if (boxMaterial.HasProperty("_BaseColor"))
            boxMaterial.SetColor("_BaseColor", color);
        else
            boxMaterial.color = color;
    }

    private void OnTriggerEnter(Collider other)
    {
        // F-042: Online clients NEVER consume boxes locally — Host authorizes pickups and broadcasts removal!
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsClientOnly)
            return;

        if (other != null && other.gameObject.tag.Contains("Player") && !destroy)
        {
            // Box Picked Particles (null-safe across all car setups)
            if (other.transform.parent != null && other.transform.parent.childCount > 3)
            {
                Transform fxGroup = other.transform.parent.GetChild(3);
                if (fxGroup != null && fxGroup.childCount > 6)
                {
                    ParticleSystem ps = fxGroup.GetChild(6).GetComponent<ParticleSystem>();
                    if (ps != null) ps.Play();
                }
            }

            destroy = true;
            Collider myCol = GetComponent<Collider>();
            if (myCol != null) Physics.IgnoreCollision(other, myCol);

            if (onlineNet != null && onlineNet.IsHost)
            {
                if (NetworkBoxId > 0)
                {
                    onlineNet.RecordAndBroadcastWorldObject(new MotorBrawl.Core.OnlineWorldObjectPacket
                    {
                        Action = MotorBrawl.Core.OnlineWorldObjectAction.RemoveDerbyBox,
                        NetId = NetworkBoxId,
                        Position = transform.position,
                        Rotation = Quaternion.identity
                    });
                }
                else
                {
                    onlineNet.RecordAndBroadcastWorldObject(new MotorBrawl.Core.OnlineWorldObjectPacket
                    {
                        Action = MotorBrawl.Core.OnlineWorldObjectAction.RemoveRoadBoxAtPos,
                        Position = transform.position,
                        Rotation = Quaternion.identity
                    });
                }
            }

            if (hudManager == null)
            {
                GameObject hudObj = GameObject.Find("HUD");
                if (hudObj != null)
                    hudManager = hudObj.transform.GetComponentInChildren<PlayersHUDManager>();
            }
            PlayerData pd = other.GetComponentInParent<PlayerData>();
            if (hudManager != null && pd != null)
            {
                PlayersHUD currHud = hudManager.GetPlayerHUD(pd.id);
                if (currHud != null)
                    currHud.RollModifiers();
            }
        }
    }

    /// <summary>
    /// F-042: Triggered on Online Clients when Host broadcasts that this box was picked up.
    /// </summary>
    public void TriggerNetworkPickup()
    {
        if (destroy) return;
        destroy = true;
        Collider myCol = GetComponent<Collider>();
        if (myCol != null) myCol.enabled = false;
    }

    private void DestroyBoxCleanly()
    {
        // ObjectRoll.prefab wraps this child inside an empty "ObjectRoll" parent; destroy the wrapper too
        // so empty parent shells never accumulate and never clog DerbyArenaManager's active box cap (F-018)!
        Transform parent = transform.parent;
        if (parent != null && parent.name.StartsWith("ObjectRoll") && parent.childCount <= 1)
        {
            Destroy(parent.gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        Vector3 currRot = transform.rotation.eulerAngles;
        currRot.y += rotSpeed * Time.deltaTime;

        transform.rotation = Quaternion.Euler(currRot);

        ChangeColor();
        if (cubeLight != null)
        {
            if (cubeLight.range >= 1 || cubeLight.range <= 0.7)
                alphaUpOrDown = !alphaUpOrDown;

            if (cubeLight.range > 0.7 && !alphaUpOrDown)
                cubeLight.range -= Time.deltaTime * 0.2f;
            else if(cubeLight.range < 1 && alphaUpOrDown)
                cubeLight.range += Time.deltaTime * 0.2f;
        }

        if (destroy)
        {
            timer -= Time.deltaTime;
            if (timer <= 0 || transform.localScale.x <= 0.0f)
                DestroyBoxCleanly();
            else
                transform.localScale -= new Vector3(5.0f, 5.0f, 5.0f) * Time.deltaTime;
        }
    }

    void ChangeColor()
    {
        currentColor = Color.Lerp(currentColor, nextColor, colorSpeed * Time.deltaTime);
        currentTime += Time.deltaTime;
        currentColor.a = 0.45f;

        ApplyBoxColor(currentColor);

        if (CompareColors(currentColor, nextColor)) SetNextColor();
    }

    void SetNextColor()
    {
        currentColor = nextColor;

        currentColorID++;
        nextColor = UseGradientMaterials.GetColor(ref currentColorID);
        nextColor.a = 0.45f;
    }

    bool CompareColors(Color _a, Color _b)
    {
        return (_a.r - _b.r < 0.01f && _a.g - _b.g < 0.01f && _a.b - _b.b < 0.01f);
    }

}