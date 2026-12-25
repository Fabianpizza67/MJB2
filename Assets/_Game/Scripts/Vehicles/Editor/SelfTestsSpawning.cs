using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>What the server says about a car before it is spawned gives no warnings (it gave seven for every car).</summary>
    public static class SelfTestsSpawning
    {
        public static void Run()
        {
            GameObject prefab = Resources.Load<GameObject>(VehicleService.PrefabResource);
            GameObject car = Object.Instantiate(prefab);
            int warnings = 0;
            Application.LogCallback count = (text, trace, type) => warnings += text.Contains("NetworkVariable") ? 1 : 0;
            Application.logMessageReceived += count;
            try
            {
                car.GetComponent<VehicleNet>().ServerSetup(2, 3, "AB-12-CD", true, new VehicleStatus { power = 7 }, 1, default);
            }
            finally
            {
                Application.logMessageReceived -= count;
                Object.DestroyImmediate(car);
            }
            SelfTests.Check(warnings == 0, "spawning: no warnings about network variables before a car is there (" + warnings + ")");
        }
    }
}
