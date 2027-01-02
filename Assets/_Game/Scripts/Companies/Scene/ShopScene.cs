using System.Collections.Generic;
using CityGame.Core;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.Scene
{
    /// <summary>
    /// The fittings in rented rooms: boxes to bump into and to aim at (server and clients), and one mesh per shop with everything that is seen. They
    /// come and go with the room.
    /// </summary>
    public static class ShopScene
    {
        /// <summary>A busy shop is drawn anew at most this often.</summary>
        private const float RedrawSeconds = 0.5f;

        private sealed class Floor
        {
            public long company;
            public List<Fitting> fittings;
            public bool workers;
            public Transform room;
            public GameObject solid;
            public GameObject seen;
            public ShopMannequins mannequins;
            public bool moved;
            public bool changed;
            public float drawnAt = -1f;

            /// <summary>The fitting that the own player is moving: not drawn at the old place.</summary>
            public long lifted;
        }

        private static readonly Dictionary<int, Floor> Floors = new Dictionary<int, Floor>();
        private static readonly Dictionary<int, Transform> Rooms = new Dictionary<int, Transform>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            Floors.Clear();
            Rooms.Clear();
            InteriorStreamer.Changed += OnRoom;
        }

        private static void OnRoom(InteriorPart part, GameObject room, bool there)
        {
            int building = part.number == 0 ? CityPlaces.NumberOf(part.building) : -1;
            if (building < 0 || !ShopFloor.CanRent(building))
            {
                return;
            }
            Floors.TryGetValue(building, out Floor f);
            if (!there)
            {
                Rooms.Remove(building);
                if (f != null)
                {
                    DropSeen(f);
                    f.mannequins?.Clear();
                    ShopPeople.Drop(building);
                    f.room = null;
                    f.solid = null;
                }
                return;
            }
            Rooms[building] = room.transform;
            if (f != null)
            {
                f.room = room.transform;
                f.moved = f.changed = true;
                Build(building, f);
                ShopPeople.Show(building, null, f.fittings, f.workers);
            }
        }

        /// <summary>The fittings of a shop as they are now, and whether town workers stand behind the register.</summary>
        public static void Set(int building, long company, List<Fitting> fittings, bool workers)
        {
            if (!Floors.TryGetValue(building, out Floor f))
            {
                Floors.Add(building, f = new Floor { moved = true });
            }
            f.moved |= f.company != company || !SamePlaces(f.fittings, fittings);
            f.changed = true;
            List<Fitting> before = f.company == company ? f.fittings : null;
            f.company = company;
            f.fittings = fittings;
            HomeSpot spot = HomeBook.Of(HomeBook.Work + building);
            if (spot != null)
            {
                spot.fittings = fittings;
            }
            f.workers = workers;
            f.room = Rooms.TryGetValue(building, out Transform room) ? room : null;
            if (f.room != null)
            {
                ShopPeople.Show(building, before, fittings, workers);
            }
        }

        /// <summary>A fitting is moved by the own player now (0: none).</summary>
        public static void Lift(int building, long id)
        {
            if (Floors.TryGetValue(building, out Floor f) && f.lifted != id)
            {
                f.lifted = id;
                f.changed = true;
                f.drawnAt = -1f;
            }
        }

        public static bool Drawn(int building)
        {
            return !Floors.TryGetValue(building, out Floor f) || !f.changed && !f.moved;
        }

        private static bool SamePlaces(List<Fitting> a, List<Fitting> b)
        {
            if (a == null || a.Count != b.Count)
            {
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].id != b[i].id || a[i].x != b[i].x || a[i].z != b[i].z || a[i].turn != b[i].turn)
                {
                    return false;
                }
            }
            return true;
        }

        public static IReadOnlyList<Fitting> FittingsOf(int building)
        {
            return Floors.TryGetValue(building, out Floor f) ? f.fittings : null;
        }

        public static bool HasRoom(int building)
        {
            return Rooms.ContainsKey(building);
        }

        public static void Forget(int building)
        {
            if (Floors.TryGetValue(building, out Floor f))
            {
                Floors.Remove(building);
                DropSeen(f);
                f.mannequins?.Clear();
                ShopPeople.Drop(building);
                if (f.solid != null)
                {
                    Object.Destroy(f.solid);
                }
            }
        }

        /// <summary>Every frame: makes what changed, one shop at a time.</summary>
        public static void Tick()
        {
            foreach (KeyValuePair<int, Floor> pair in Floors)
            {
                Floor f = pair.Value;
                if (f.room != null && (f.moved || f.changed && Time.unscaledTime - f.drawnAt >= RedrawSeconds))
                {
                    Build(pair.Key, f);
                    return;
                }
            }
        }

        private static void Build(int building, Floor f)
        {
            IslandBuilding b = ShopFloor.Of(building);
            if (f.moved)
            {
                if (f.solid != null)
                {
                    Object.Destroy(f.solid);
                }
                f.solid = Solids(b, f);
            }
            f.moved = f.changed = false;
            if (HeadlessMode.Active)
            {
                return;
            }
            f.drawnAt = Time.unscaledTime;
            DropSeen(f);
            List<Fitting> shown = f.lifted != 0 ? f.fittings.FindAll(t => t.id != f.lifted) : f.fittings;
            (f.mannequins = f.mannequins ?? new ShopMannequins()).Show(f.room, b, shown);
            CityMesh mesh = new CityMesh();
            WorkRooms.Fittings(mesh, b, shown);
            if (mesh.Empty)
            {
                return;
            }
            f.seen = IslandWorld.MeshObject(f.room, "Fittings", mesh.ToMesh("Fittings"), IslandWorld.Material, false);
            SignTexts texts = new SignTexts(mesh.texts);
            texts.Step(mesh.texts.Count);
            texts.ToObject(f.seen.transform);
        }

        private static void DropSeen(Floor f)
        {
            if (f.seen != null)
            {
                IslandWorld.Free(f.seen);
                f.seen = null;
            }
        }

        private static GameObject Solids(IslandBuilding b, Floor f)
        {
            GameObject root = new GameObject("FittingBoxes");
            root.transform.SetParent(f.room, false);
            for (int i = 0; i < f.fittings.Count; i++)
            {
                Fitting t = f.fittings[i];
                Vector2 size = ShopFloor.Size(t.kind);
                float height = WorkRooms.HeightOf(t.kind);
                GameObject go = new GameObject("Fitting_" + t.kind);
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(b.World(new Vector3(t.x, height * 0.5f, t.z)), Quaternion.Euler(0f, b.yaw + t.turn, 0f));
                go.AddComponent<BoxCollider>().size = new Vector3(size.x, height, size.y);
                if (!HeadlessMode.Active)
                {
                    go.AddComponent<ShopFittingUse>().Set(f.company, CityPlaces.NumberOf(b), t);
                }
            }
            Physics.SyncTransforms();
            return root;
        }
    }

    /// <summary>A shelf, a crate or a register to aim at.</summary>
    public sealed class ShopFittingUse : Interactable
    {
        private string key;
        private string prompt;
        private int building;

        /// <summary>The number of a table: what it says changes with who sits there. 0 for everything else.</summary>
        private long table;
        private IReadOnlyList<Fitting> read;

        public override string Prompt
        {
            get
            {
                IReadOnlyList<Fitting> now = table != 0 ? ShopScene.FittingsOf(building) : null;
                if (now != null && !ReferenceEquals(now, read))
                {
                    read = now;
                    ReadTable(now);
                }
                return Placing ? null : prompt;
            }
        }

        /// <summary>The same key puts something down now.</summary>
        private static bool Placing => CityGame.Housing.UI.BuildMode.Active;

        /// <summary>Its number, for build mode.</summary>
        public long Id { get; private set; }


        private void ReadTable(IReadOnlyList<Fitting> now)
        {
            for (int i = 0; i < now.Count; i++)
            {
                Fitting t = now[i];
                if (t.id == table)
                {
                    prompt = "E: " + (t.guest == 0 ? ShopFloor.NameOf(t.kind) : t.served ? "Table, somebody is eating" : "Guest, would like " + ItemService.Amount(t.dish, 1));
                }
            }
        }

        /// <summary>A register: shelves and tables stand side by side, so those have to be looked at.</summary>
        private bool register;

        public override bool Forgiving => register;

        public void Set(long company, int number, Fitting f)
        {
            building = number;
            Id = f.id;
            register = f.kind == FittingKind.Register || f.kind == FittingKind.SelfCheckout;
            table = f.kind == FittingKind.Table ? f.id : 0;
            string page = f.kind == FittingKind.Register ? "till:" : f.kind == FittingKind.Table ? "table:" : f.kind == FittingKind.SelfCheckout ? "scan:" : f.kind == FittingKind.FittingRoom ? "fitroom:" : f.places.Length > 0 ? "shelf:" : "station:";
            key = page + company + "." + f.id;
            prompt = "E: " + ShopFloor.NameOf(f.kind);
        }

        public override void Interact(bool repeat)
        {
            if (!Placing)
            {
                LifeNet.Instance?.OpenPage(key);
            }
        }
    }
}
