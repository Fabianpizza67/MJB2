using System;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>Draws the ferry and the cargo ship where the timetable has them. Nothing is done while the camera is far away.</summary>
    public sealed class HarbourShips : MonoBehaviour
    {
        private const float SeenFrom = 900f;

        private Transform ferry;
        private Transform cargo;
        private Transform cargoBig;

        /// <summary>The ride of a new player has the ferry for itself: metres from the quay, or a negative number for the timetable.</summary>
        public static float RideAway { get; set; } = -1f;

        /// <summary>For measuring and pictures: the ships as they are at this moment (UTC) instead of now.</summary>
        public static DateTime? TestTime { get; set; }

        /// <summary>The ferry as it is drawn now.</summary>
        public static Transform FerryNow { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            RideAway = -1f;
            TestTime = null;
            FerryNow = null;
        }

        public static void Create(Transform parent)
        {
            new GameObject("HarbourShips").AddComponent<HarbourShips>().transform.SetParent(parent, false);
        }

        private static Transform Make(Transform parent, string name, CityMesh mesh)
        {
            GameObject go = IslandWorld.MeshObject(parent, name, mesh.ToMesh(name), IslandWorld.Material, true);
            go.SetActive(false);
            return go.transform;
        }

        private void LateUpdate()
        {
            Camera eye = Camera.main;
            if (eye == null || RideAway < 0f && (eye.transform.position - Harbour.Landing).sqrMagnitude > SeenFrom * SeenFrom)
            {
                return;
            }
            Refresh(TestTime ?? DateTime.UtcNow);
        }

        /// <summary>Puts the ships in their places for a moment in time.</summary>
        public void Refresh(DateTime utc)
        {
            if (ferry == null)
            {
                ferry = Make(transform, "Ferry", HarbourKit.Ferry());
                cargo = Make(transform, "CargoShip", HarbourKit.Cargo(false));
                cargoBig = Make(transform, "CargoShipBig", HarbourKit.Cargo(true));
                FerryNow = ferry;
            }
            float away = RideAway >= 0f ? RideAway : Harbour.FerryAway(utc);
            float bob = Mathf.Sin(Time.time * 0.7f) * 0.05f;
            Show(ferry, away < Harbour.FerryFar, Harbour.Ferry(away) + Vector3.up * bob, Mathf.Sin(Time.time * 0.5f) * 0.5f);
            float ship = Harbour.CargoAway(DutchTime.FromUtc(utc), out bool big);
            float x = MapLayout.MainEastX + 1.4f + HarbourKit.CargoWidth(big) * 0.5f;
            Vector3 at = new Vector3(x, MapLayout.WaterLevel + bob * 0.5f, Harbour.CargoZ + ship);
            Show(cargo, !big && ship < Harbour.CargoFar, at, 0f);
            Show(cargoBig, big && ship < Harbour.CargoFar, at, 0f);
        }

        private static void Show(Transform ship, bool on, Vector3 at, float roll)
        {
            if (ship.gameObject.activeSelf != on)
            {
                ship.gameObject.SetActive(on);
            }
            if (on)
            {
                // The bow looks at the land.
                ship.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, roll));
            }
        }
    }
}
