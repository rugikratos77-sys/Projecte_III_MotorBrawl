using System.IO;
using MotorBrawl.Scrap;
using UnityEditor;
using UnityEngine;

namespace MotorBrawl.EditorTools
{
    /// <summary>
    /// F-202: Builds Assets/Resources/Scrap/ScrapVehicleKit.asset linking the official Toon Vehicles Free
    /// prefabs & Cars_Black gradient material so SCRAP enemies render with MotorBrawl's exact car meshes.
    /// </summary>
    public static class ScrapVehicleKitBuilder
    {
        private const string OutputDir = "Assets/Resources/Scrap";
        private const string AssetPath = OutputDir + "/ScrapVehicleKit.asset";

        [MenuItem("MotorBrawl/Rebuild SCRAP Vehicle Kit")]
        public static void BuildKitAsset()
        {
            if (!Directory.Exists(OutputDir))
                Directory.CreateDirectory(OutputDir);

            ScrapVehicleKit kit = AssetDatabase.LoadAssetAtPath<ScrapVehicleKit>(AssetPath);
            bool created = false;
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<ScrapVehicleKit>();
                created = true;
            }

            kit.SedanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External Assets/Toon Vehicles Free/Prefabs/Gradient/Sedan.prefab");
            kit.HatchbackPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External Assets/Toon Vehicles Free/Prefabs/Gradient/Hatchback.prefab");
            kit.PolicePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External Assets/Toon Vehicles Free/Prefabs/Gradient/Police.prefab");
            kit.AmbulancePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/External Assets/Toon Vehicles Free/Prefabs/Gradient/Ambulance.prefab");
            kit.CarsBlackMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/External Assets/Toon Vehicles Free/Materials/Gradient/Cars_Black.mat");

            if (kit.SedanPrefab == null || kit.HatchbackPrefab == null || kit.PolicePrefab == null || kit.AmbulancePrefab == null)
            {
                Debug.LogError("[ScrapVehicleKitBuilder] Failed to locate one or more Toon Vehicles Free prefabs!");
                return;
            }

            if (created)
                AssetDatabase.CreateAsset(kit, AssetPath);
            else
                EditorUtility.SetDirty(kit);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ScrapVehicleKitBuilder] Saved {AssetPath} cleanly (Sedan={kit.SedanPrefab.name}, Hatchback={kit.HatchbackPrefab.name}, Police={kit.PolicePrefab.name}, Ambulance={kit.AmbulancePrefab.name}, BlackMat={(kit.CarsBlackMaterial != null ? kit.CarsBlackMaterial.name : "null")}).");
        }
    }
}
