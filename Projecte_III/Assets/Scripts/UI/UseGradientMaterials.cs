using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UseGradientMaterials : MonoBehaviour
{
    [System.Serializable]
    public struct ColorData
    {
        public string colorName;
        public Color color;
    }

    public bool gradient = false;

    [SerializeField] ColorData[] UsedColors;

    static ColorData[] sharedUsedColors;

    private void Awake()
    {
        CacheSharedColors();
    }

    private void Start()
    {
        CacheSharedColors();
    }

    private void CacheSharedColors()
    {
        if (sharedUsedColors == null && UsedColors != null && UsedColors.Length > 0)
        {
            sharedUsedColors = new ColorData[UsedColors.Length];
            for (int i = 0; i < UsedColors.Length; i++)
                sharedUsedColors[i] = UsedColors[i];
        }
    }

    static public Color GetColor(string _colorName)
    {
        if (sharedUsedColors == null || string.IsNullOrEmpty(_colorName))
            return Color.black;

        for (int i = 0; i < sharedUsedColors.Length; i++)
        {
            if (!string.IsNullOrEmpty(sharedUsedColors[i].colorName) && _colorName.Contains(sharedUsedColors[i].colorName))
                return sharedUsedColors[i].color;
        }
        return Color.black;
    }

    static public Color GetColor(ref int _id)
    {
        if (sharedUsedColors == null || sharedUsedColors.Length == 0)
        {
            _id = 0;
            return Color.black;
        }
        if (_id < 0 || _id >= sharedUsedColors.Length) _id = 0;
        return sharedUsedColors[_id].color;
    }
}
