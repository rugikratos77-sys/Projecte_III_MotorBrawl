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
    MaterialPropertyBlock _mpb;
    float lerpTime = 1, currentTime = 0.0f;
    private Light cubeLight;
    private bool alphaUpOrDown;

    private static Texture2D _sharedQuestionBoxTex;
    private static Material _sharedQuestionBoxMat;

    public static Texture2D GetSharedQuestionBoxTexture()
    {
        if (_sharedQuestionBoxTex != null) return _sharedQuestionBoxTex;
        // F-104: Crunchy 64x64 point-filtered ugly PSX wood/orange mystery crate with jagged pixel '?'!
        _sharedQuestionBoxTex = BuildOpaqueQuestionBoxTexture(64);
        return _sharedQuestionBoxTex;
    }

    public static Material GetSharedQuestionBoxMaterial()
    {
        if (_sharedQuestionBoxMat != null) return _sharedQuestionBoxMat;

        Shader toonShader = Shader.Find("MotorBrawl/URP/CarToonOutline")
            ?? Shader.Find("MotorBrawl/URP/WorldToonCel")
            ?? Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Standard");
        _sharedQuestionBoxMat = new Material(toonShader);
        _sharedQuestionBoxMat.name = "MB_OpaqueQuestionBoxMat";
        Texture2D qTex = GetSharedQuestionBoxTexture();
        if (_sharedQuestionBoxMat.HasProperty("_BaseMap")) _sharedQuestionBoxMat.SetTexture("_BaseMap", qTex);
        if (_sharedQuestionBoxMat.HasProperty("_MainTex")) _sharedQuestionBoxMat.SetTexture("_MainTex", qTex);
        if (_sharedQuestionBoxMat.HasProperty("_BaseColor")) _sharedQuestionBoxMat.SetColor("_BaseColor", Color.white);
        if (_sharedQuestionBoxMat.HasProperty("_Color")) _sharedQuestionBoxMat.SetColor("_Color", Color.white);
        if (_sharedQuestionBoxMat.HasProperty("_OutlineColor"))
            _sharedQuestionBoxMat.SetColor("_OutlineColor", new Color(0.08f, 0.11f, 0.21f, 1f));
        if (_sharedQuestionBoxMat.HasProperty("_OutlinePixels"))
            _sharedQuestionBoxMat.SetFloat("_OutlinePixels", 3.8f);
        if (_sharedQuestionBoxMat.HasProperty("_OutlineWidth"))
            _sharedQuestionBoxMat.SetFloat("_OutlineWidth", 0.034f);
        if (_sharedQuestionBoxMat.HasProperty("_SaturationBoost"))
            _sharedQuestionBoxMat.SetFloat("_SaturationBoost", 1.15f);
        return _sharedQuestionBoxMat;
    }

    private void Start()
    {
        mesh = GetComponent<MeshRenderer>();
        alphaUpOrDown = true;
        GameObject hudObj = GameObject.Find("HUD");
        if (hudObj != null)
            hudManager = hudObj.transform.GetComponentInChildren<PlayersHUDManager>();

        // F-089: Opaque cartoon-outlined mystery box with bold '?' on all 6 faces (shared zero-leak material!)
        currentColor = new Color(1.00f, 0.96f, 0.88f, 1.0f);
        nextColor = new Color(1.00f, 0.92f, 0.78f, 1.0f);
        boxMaterial = GetSharedQuestionBoxMaterial();
        _mpb = new MaterialPropertyBlock();
        if (mesh != null)
            mesh.sharedMaterial = boxMaterial;
        ApplyBoxColor(currentColor);
        cubeLight = GetComponent<Light>();

        _rotAddition.y = (transform.eulerAngles * rotSpeed).y;
    }

    private static Texture2D BuildOpaqueQuestionBoxTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "MB_OpaqueQuestionBoxTex";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Point;

        Color32[] pixels = new Color32[size * size];
        Color ink = new Color(0.06f, 0.05f, 0.09f, 1f);
        Color frameGold = new Color(0.76f, 0.42f, 0.10f, 1f);
        Color faceTop = new Color(0.92f, 0.68f, 0.16f, 1f);
        Color faceBot = new Color(0.74f, 0.44f, 0.10f, 1f);
        Color highlight = new Color(0.96f, 0.88f, 0.48f, 1f);
        Color qFill = new Color(0.96f, 0.94f, 0.80f, 1f);
        Color boltCol = new Color(0.22f, 0.20f, 0.24f, 1f);
        int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / (size - 1);

                // Crusty PSX crate plank grain + grime noise
                uint h = (uint)((x / 2) * 374761393 + (y / 2) * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                float grime = (((h ^ (h >> 16)) & 0x7FFFFFFFu) / (float)0x7FFFFFFF - 0.5f) * 0.22f;

                Color c = Color.Lerp(faceBot, faceTop, v);
                if ((y % 12) == 0) c *= 0.84f; // wood slat seams
                c = new Color(Mathf.Clamp01(c.r + grime), Mathf.Clamp01(c.g + grime), Mathf.Clamp01(c.b + grime), 1f);

                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                if (edge < 0.075f)
                    c = ink;
                else if (edge < 0.14f)
                    c = frameGold;
                else if (edge < 0.165f)
                    c = ink;
                else if (v > 0.78f && edge >= 0.165f)
                    c = Color.Lerp(c, highlight, 0.28f);

                float rx = Mathf.Min(Mathf.Abs(u - 0.105f), Mathf.Abs(u - 0.895f));
                float ry = Mathf.Min(Mathf.Abs(v - 0.105f), Mathf.Abs(v - 0.895f));
                float boltD = Mathf.Sqrt(rx * rx + ry * ry);
                if (boltD < 0.03f) c = boltCol;

                float qDist = EvalQuestionMarkSdf(u, v);
                float qShadow = EvalQuestionMarkSdf(u - 0.025f, v + 0.028f);

                if (qShadow < 0.088f)
                    c = Color.Lerp(c, ink, 0.62f);
                if (qDist < 0.092f)
                    c = ink;
                if (qDist < 0.056f)
                    c = qFill;

                // 15-bit PSX Bayer quantization baked right into the 64x64 crate texture!
                float bd = (bayer[(y & 3) * 4 + (x & 3)] / 16f - 0.5f) / 12f;
                c = new Color(
                    Mathf.Round(Mathf.Clamp01(c.r + bd) * 12f) / 12f,
                    Mathf.Round(Mathf.Clamp01(c.g + bd) * 12f) / 12f,
                    Mathf.Round(Mathf.Clamp01(c.b + bd) * 12f) / 12f, 1f);
                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static float EvalQuestionMarkSdf(float u, float v)
    {
        Vector2 p = new Vector2(u, v);

        // 1. Upper curved hook arc centered at (0.50, 0.65), radius 0.145, sweeping from 165 deg clockwise through top to -55 deg
        Vector2 arcC = new Vector2(0.50f, 0.64f);
        Vector2 rel = p - arcC;
        float ang = Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg; // -180..180
        // Clamp angle onto the valid hook arc [-55..175]
        float clampedAng;
        if (ang < -55f)
            clampedAng = (ang < -118f) ? 175f : -55f;
        else if (ang > 175f)
            clampedAng = 175f;
        else
            clampedAng = ang;
        float rad = clampedAng * Mathf.Deg2Rad;
        Vector2 closestOnArc = arcC + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * 0.145f;
        float dArc = Vector2.Distance(p, closestOnArc);

        // 2. Curved neck segment from hook lower-right (0.583, 0.521) down to vertical stem (0.50, 0.455)
        float dNeck = DistToSegment(p, new Vector2(0.583f, 0.521f), new Vector2(0.50f, 0.455f));

        // 3. Vertical stem down to (0.50, 0.375)
        float dStem = DistToSegment(p, new Vector2(0.50f, 0.455f), new Vector2(0.50f, 0.382f));

        // 4. Rounded dot at bottom (0.50, 0.245)
        float dDot = Vector2.Distance(p, new Vector2(0.50f, 0.245f)) - 0.008f;

        return Mathf.Min(Mathf.Min(dArc, dNeck), Mathf.Min(dStem, dDot));
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.00001f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t);
    }

    private void ApplyBoxColor(Color color)
    {
        color.a = 1.0f;
        if (mesh == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        mesh.GetPropertyBlock(_mpb);
        _mpb.SetColor("_BaseColor", color);
        _mpb.SetColor("_Color", color);
        mesh.SetPropertyBlock(_mpb);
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
        // F-089: Keep mystery boxes 100% opaque (alpha = 1.0) with a gentle lively sunny shimmer!
        currentTime += Time.deltaTime;
        float pulse = 0.5f + 0.5f * Mathf.Sin(currentTime * 3.4f);
        currentColor = Color.Lerp(new Color(0.95f, 0.92f, 0.85f, 1.0f), Color.white, pulse);
        currentColor.a = 1.0f;
        ApplyBoxColor(currentColor);
    }

    void SetNextColor()
    {
        currentColor = Color.white;
        nextColor = Color.white;
    }

    bool CompareColors(Color _a, Color _b)
    {
        return (_a.r - _b.r < 0.01f && _a.g - _b.g < 0.01f && _a.b - _b.b < 0.01f);
    }

}