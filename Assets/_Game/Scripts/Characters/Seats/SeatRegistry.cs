using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Characters.Seats
{
    /// <summary>One place to sit: on the floor under the seat, facing <see cref="yaw"/>; players stand up at <see cref="standSpot"/>.</summary>
    public struct SeatInfo
    {
        public Vector3 position;
        public float yaw;
        public Vector3 standSpot;

        /// <summary>A bed: somebody lies there with the feet to <see cref="yaw"/>.</summary>
        public bool lies;

        /// <summary>Furniture: the own eyes go to the seat too. On a bench outside they stay above the feet.</summary>
        public bool indoors;
    }

    /// <summary>
    /// Every seat in the city, numbered the same on the server and every client. Benches are found by their shape
    /// ("Bench" with a "Seat" collider; built by the scene and by CityExpansion on every peer, the headless server too)
    /// and sorted by position, so the numbers never depend on load order. A bench has two seats.
    /// </summary>
    public static class SeatRegistry
    {
        /// <summary>Seats on one bench, left and right of its middle.</summary>
        public const float SeatOffset = 0.4f;

        /// <summary>Where a seated player's walking body waits: in front of the bench, clear of it.</summary>
        public const float StandDistance = 0.65f;

        private static readonly List<SeatInfo> Seats = new List<SeatInfo>(256);
        private static int builtForScene = -1;

        /// <summary>Seats that come and go: furniture in homes. Their numbers are far above those of the benches.</summary>
        private static readonly Dictionary<int, SeatInfo> Made = new Dictionary<int, SeatInfo>();

        /// <summary>False when that number is in use already.</summary>
        public static bool AddMade(int id, SeatInfo seat)
        {
            if (Made.ContainsKey(id))
            {
                return false;
            }
            Made.Add(id, seat);
            return true;
        }

        public static void RemoveMade(int id)
        {
            Made.Remove(id);
        }

        public static int Count
        {
            get
            {
                Ensure();
                return Seats.Count;
            }
        }

        public static bool TryGet(int id, out SeatInfo seat)
        {
            Ensure();
            if (id >= 0 && id < Seats.Count)
            {
                seat = Seats[id];
                return true;
            }
            return Made.TryGetValue(id, out seat);
        }

        /// <summary>Finds the benches once per loaded scene (cheap after the first call).</summary>
        public static void Ensure()
        {
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (builtForScene == scene && Seats.Count > 0)
            {
                return;
            }
            builtForScene = scene;
            Seats.Clear();
            List<Transform> benches = new List<Transform>();
            BoxCollider[] colliders = Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < colliders.Length; i++)
            {
                Transform seat = colliders[i].transform;
                if (seat.name == "Seat" && seat.parent != null && seat.parent.name == "Bench")
                {
                    benches.Add(seat.parent);
                }
            }
            benches.Sort(Compare);
            for (int b = 0; b < benches.Count; b++)
            {
                Transform bench = benches[b];
                Vector3 forward = bench.forward;
                forward.y = 0f;
                forward.Normalize();
                Vector3 right = new Vector3(forward.z, 0f, -forward.x);
                float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                int first = Seats.Count;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 position = bench.position + right * (side * SeatOffset);
                    Seats.Add(new SeatInfo { position = position, yaw = yaw, standSpot = position + forward * StandDistance });
                }
                if (!Application.isPlaying)
                {
                    // Edit-mode tests only read the seats; the scene must not change.
                    continue;
                }
                GameObject seatObject = bench.Find("Seat").gameObject;
                BenchSeat interactable = seatObject.GetComponent<BenchSeat>();
                if (interactable == null)
                {
                    interactable = seatObject.AddComponent<BenchSeat>();
                }
                interactable.Init(first, first + 1);
            }
        }

        /// <summary>Order by position rounded to centimetres, x first.</summary>
        private static int Compare(Transform a, Transform b)
        {
            int ax = Mathf.RoundToInt(a.position.x * 100f), bx = Mathf.RoundToInt(b.position.x * 100f);
            if (ax != bx)
            {
                return ax.CompareTo(bx);
            }
            int az = Mathf.RoundToInt(a.position.z * 100f), bz = Mathf.RoundToInt(b.position.z * 100f);
            if (az != bz)
            {
                return az.CompareTo(bz);
            }
            return Mathf.RoundToInt(a.position.y * 100f).CompareTo(Mathf.RoundToInt(b.position.y * 100f));
        }
    }
}
