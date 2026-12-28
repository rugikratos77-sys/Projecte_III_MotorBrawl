using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-202: Serialized kit stored at Assets/Resources/Scrap/ScrapVehicleKit.asset referencing MotorBrawl's
    /// authentic Toon Vehicles Free prefabs (Sedan, Hatchback, Police, Ambulance) and Cars_Black material so
    /// every SCRAP enemy vehicle matches the exact player vehicle art style in both Editor and standalone builds.
    /// </summary>
    public sealed class ScrapVehicleKit : ScriptableObject
    {
        public GameObject SedanPrefab;
        public GameObject HatchbackPrefab;
        public GameObject PolicePrefab;
        public GameObject AmbulancePrefab;
        public Material CarsBlackMaterial;
    }
}
