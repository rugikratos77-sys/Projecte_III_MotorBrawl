using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BoxModifierScript : MonoBehaviour
{
    bool destroy;
    float timer = 2;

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
        if (other.gameObject.tag.Contains("Player") && !destroy)
        {
            //collision.transform.GetComponent<RandomModifierGet>().GetModifier();

            //Box Picked Particles
            other.transform.parent.GetChild(3).GetChild(6).GetComponent<ParticleSystem>().Play();

            //AudioManager.Instance.Play_SFX("ModifierBox_SFX");

            destroy = true;
            Physics.IgnoreCollision(other, GetComponent<Collider>());
            if(hudManager == null) hudManager = GameObject.Find("HUD").transform.GetComponentInChildren<PlayersHUDManager>();
            PlayersHUD currHud = hudManager.GetPlayerHUD(other.GetComponentInParent<PlayerData>().id);
            //if (currHud == null) Debug.LogError("currHud not found");
            currHud.RollModifiers();
        }
    }

    private void Update()
    {
        Vector3 currRot = transform.rotation.eulerAngles;
        currRot.y += rotSpeed * Time.deltaTime;

        transform.rotation = Quaternion.Euler(currRot);

        ChangeColor();
        if (cubeLight.range >= 1 || cubeLight.range <= 0.7)
            alphaUpOrDown = !alphaUpOrDown;

        if (cubeLight.range > 0.7 && !alphaUpOrDown)
            cubeLight.range -= Time.deltaTime * 0.2f;
        else if(cubeLight.range < 1 && alphaUpOrDown)
            cubeLight.range += Time.deltaTime * 0.2f;

        if (destroy)
        {
            timer -= Time.deltaTime;
            if (timer <= 0 || transform.localScale.x <= 0.0f)
                Destroy(gameObject);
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