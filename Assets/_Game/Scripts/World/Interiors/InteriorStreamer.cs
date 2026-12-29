using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Core;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// Makes the rooms of a building when somebody comes near and throws them away when nobody is. Clients look from their own camera and get
    /// what is seen and what is solid; the server looks from every player and only needs what is solid. Rooms are in their real place, so
    /// walking in needs no loading screen and voices, phones and doors work as they do outside.
    /// </summary>
    public sealed class InteriorStreamer : MonoBehaviour
    {
        /// <summary>The server keeps rooms a little longer than any client, so its floor is always there first.</summary>
        public const float ServerExtra = 6f;

        /// <summary>Closer than this a room is made at once, in the same frame.</summary>
        private const float AtOnce = 3f;
        private const float CheckSeconds = 0.2f;

        private sealed class Slot
        {
            public InteriorPart part;
            /// <summary>The cell of the house, -1 without one, -2 not looked up yet.</summary>
            public int cell;
            public Task<CityMesh> work;
            public readonly List<DeskSpec> desks = new List<DeskSpec>();
            public GameObject solid;
            public GameObject seen;
            public readonly List<Vector3> lamps = new List<Vector3>();
            public float distance;
        }

        private readonly List<Slot> slots = new List<Slot>();
        private readonly List<Vector3> people = new List<Vector3>();
        private bool draws;
        private float nextCheck;

        public static InteriorStreamer Instance { get; private set; }

        /// <summary>How many parts are there now (what is solid, and what is seen).</summary>
        public int SolidParts { get; private set; }
        public int SeenParts { get; private set; }

        /// <summary>Raised after a part was made or before it goes: the doors, sounds and people inside follow it.</summary>
        public static event System.Action<InteriorPart, GameObject, bool> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Changed = null;
        }

        private void Awake()
        {
            Instance = this;
            draws = !HeadlessMode.Active;
            IReadOnlyList<InteriorPart> parts = InteriorPlans.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                slots.Add(new Slot { part = parts[i], cell = -2 });
            }
            IslandBuilding bank = IslandData.Current.Find("bank");
            if (bank != null)
            {
                RoomDesks.Create(transform, bank, PublicRooms.OutsideMachine);
            }
            IReadOnlyList<DoorSpec> doors = DoorPlan.All;
            for (int i = 0; i < doors.Count; i++)
            {
                if (doors[i].part < 0)
                {
                    DoorView.Create(transform, doors[i], draws);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckSeconds;
                Decide();
            }
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                if (s.work != null && s.work.IsCompleted)
                {
                    Show(s);
                    return;
                }
            }
        }

        private void Decide()
        {
            Camera eye = draws ? Camera.main : null;
            people.Clear();
            NetworkManager net = NetworkManager.Singleton;
            if (net != null && net.IsServer)
            {
                IReadOnlyList<NetworkClient> clients = net.ConnectedClientsList;
                for (int i = 0; i < clients.Count; i++)
                {
                    if (clients[i].PlayerObject != null)
                    {
                        people.Add(clients[i].PlayerObject.transform.position);
                    }
                }
            }
            if (eye != null)
            {
                DoorView.ShowNear(eye.transform.position);
            }
            // On Medium and up you look in through the windows, so the rooms are there from further away. The windows open as far as all rooms are made.
            float look = eye != null ? ClearGlass.RealRooms : 0f;
            float ready = look;
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                float seen = eye != null ? s.part.Distance(eye.transform.position) : float.MaxValue;
                float near = float.MaxValue;
                for (int p = 0; p < people.Count; p++)
                {
                    near = Mathf.Min(near, s.part.Distance(people[p]));
                }
                s.distance = seen;
                bool isSeen = s.seen != null || s.work != null;
                float range = Mathf.Max(s.part.range, look);
                bool wantSeen = seen < range + (isSeen ? InteriorPlans.Slack : 0f) || (s.part.range < InteriorPlans.OpenRange && seen < InteriorPlans.OpenRange && s.part.EntranceOpen);
                bool wantSolid = wantSeen || near < s.part.range + ServerExtra + (s.solid != null ? InteriorPlans.Slack : 0f);
                if (wantSolid && s.solid == null)
                {
                    MakeSolid(s);
                }
                if (wantSeen && s.seen == null)
                {
                    if (seen < AtOnce)
                    {
                        s.work = s.work ?? Start(s.part);
                        Show(s);
                    }
                    else if (s.work == null)
                    {
                        s.work = Start(s.part);
                    }
                }
                if (!wantSeen && s.seen != null)
                {
                    HideSeen(s);
                }
                if (s.seen != null)
                {
                    // Never a room in the open air: from outside it waits for the house around it.
                    IslandBuilding b = s.part.building;
                    bool shown = (seen <= 0.5f || HouseStands(s)) && (eye == null || b.kind != HospitalPlaces.Kind
                        || !HospitalPlaces.OutOfSight(s.part.number, b.Local(eye.transform.position), b.width, b.depth, b.Height));
                    if (s.seen.activeSelf != shown)
                    {
                        s.seen.SetActive(shown);
                    }
                }
                if (s.seen == null)
                {
                    ready = Mathf.Min(ready, seen - 1f);
                }
                if (!wantSolid && s.solid != null)
                {
                    Unload(s);
                }
            }
            if (draws)
            {
                ClearGlass.Set(ready);
            }
        }

        private static bool HouseStands(Slot s)
        {
            IslandWorld world = IslandWorld.Instance;
            if (world == null)
            {
                return true;
            }
            if (s.cell == -2)
            {
                s.cell = world.CellOf(s.part.building);
            }
            return world.Stands(s.cell);
        }

        private static Task<CityMesh> Start(InteriorPart part)
        {
            return Task.Run(() => InteriorPlans.Build(part, new List<DeskSpec>(), false));
        }

        /// <summary>Server, before somebody is put somewhere: the rooms around that place are solid from now on.</summary>
        public void EnsureSolid(Vector3 place)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].solid == null && slots[i].part.Distance(place) < slots[i].part.range)
                {
                    MakeSolid(slots[i]);
                }
            }
        }

        /// <summary>The rooms of a building are different from now on: made again at once where they are there, without a moment without a floor.</summary>
        public void Rebuild(IslandBuilding building)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                if (s.part.building == building)
                {
                    s.work = null;
                    if (s.solid != null)
                    {
                        Unload(s);
                        MakeSolid(s);
                        nextCheck = 0f;
                    }
                }
            }
        }

        private void MakeSolid(Slot s)
        {
            s.desks.Clear();
            CityMesh mesh = InteriorPlans.Build(s.part, s.desks, true);
            s.solid = SolidBoxes.Build(transform, "Room_" + s.part.building.kind + "_" + s.part.number, mesh.solids);
            for (int i = 0; i < s.desks.Count; i++)
            {
                RoomDesks.Create(s.solid.transform, s.part.building, s.desks[i]);
            }
            IReadOnlyList<DoorSpec> doors = DoorPlan.All;
            for (int i = 0; i < doors.Count; i++)
            {
                if (doors[i].building == s.part.building && doors[i].part == s.part.number)
                {
                    DoorView.Create(s.solid.transform, doors[i], draws);
                }
            }
            Physics.SyncTransforms();
            SolidParts++;
            Changed?.Invoke(s.part, s.solid, true);
        }

        private void Show(Slot s)
        {
            CityMesh mesh = s.work.Result;
            s.work = null;
            if (s.solid == null)
            {
                return;
            }
            s.seen = IslandWorld.MeshObject(s.solid.transform, "Seen", mesh.ToMesh("Room"), IslandWorld.Material, false);
            SignTexts texts = new SignTexts(mesh.texts);
            texts.Step(mesh.texts.Count);
            texts.ToObject(s.seen.transform);
            s.seen.SetActive(s.distance <= 0.5f || HouseStands(s));
            s.lamps.Clear();
            s.lamps.AddRange(mesh.lamps);
            SeenParts++;
        }

        private void HideSeen(Slot s)
        {
            IslandWorld.Free(s.seen);
            s.seen = null;
            s.lamps.Clear();
            SeenParts--;
        }

        private void Unload(Slot s)
        {
            Changed?.Invoke(s.part, s.solid, false);
            if (s.seen != null)
            {
                HideSeen(s);
            }
            s.work = null;
            Destroy(s.solid);
            s.solid = null;
            SolidParts--;
        }

        /// <summary>Puts the lights at the lamps nearest to somebody inside. Returns how many are used (0 outside).</summary>
        public int NearestLamps(Vector3 eye, Light[] lights)
        {
            int count = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].lamps.Count > 0 && slots[i].distance <= 0.5f)
                {
                    Near(slots[i].lamps, eye, lights, ref count);
                }
            }
            CityGame.Housing.Scene.HomeScene.LampsAt(eye, homeLamps);
            Near(homeLamps, eye, lights, ref count);
            return count;
        }

        private readonly List<Vector3> homeLamps = new List<Vector3>();

        private static void Near(List<Vector3> lamps, Vector3 eye, Light[] lights, ref int count)
        {
            for (int l = 0; l < lamps.Count; l++)
            {
                float d = (lamps[l] - eye).sqrMagnitude;
                if (d > 81f)
                {
                    continue;
                }
                int at = count < lights.Length ? count : lights.Length - 1;
                if (count == lights.Length && d >= (lights[at].transform.position - eye).sqrMagnitude)
                {
                    continue;
                }
                while (at > 0 && (lights[at - 1].transform.position - eye).sqrMagnitude > d)
                {
                    lights[at].transform.position = lights[at - 1].transform.position;
                    at--;
                }
                lights[at].transform.position = lamps[l];
                count = Mathf.Min(count + 1, lights.Length);
            }
        }
    }
}
