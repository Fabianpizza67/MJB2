using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Core;
using CityGame.Furniture;
using CityGame.Pictures.Scene;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Housing.Scene
{
    /// <summary>
    /// The furniture in homes and in the rooms of companies: boxes to bump into and to aim at (server and clients), and one mesh for a whole home, made beside the game. It comes and
    /// goes with the room, so a home far away costs nothing.
    /// </summary>
    public static class HomeScene
    {
        private sealed class Floor
        {
            public HomeSpot spot;
            public List<HomePiece> pieces = new List<HomePiece>();
            public Transform room;
            public GameObject solid;
            public GameObject seen;
            public PictureHangers pictures;
            public Task<CityMesh> work;
            public bool moved;
            public bool mine;
            public bool changed;
            public int triangles;

            /// <summary>The piece that the own player is moving, and what stands on it: not drawn at the old place.</summary>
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
            if (part.number != 0)
            {
                return;
            }
            bool home = part.building.kind == "units" || part.building.IsHome;
            int first = home ? HomeBook.NumberOf(part.building, 0) : HomeBook.Work + CityPlaces.NumberOf(part.building);
            for (int number = first; number < first + (home ? 2 : 1); number++)
            {
                if (HomeBook.Of(number) == null)
                {
                    continue;
                }
                Floors.TryGetValue(number, out Floor f);
                if (!there)
                {
                    Rooms.Remove(number);
                    if (f != null)
                    {
                        Drop(f);
                    }
                    continue;
                }
                Rooms[number] = room.transform;
                if (f != null)
                {
                    f.room = room.transform;
                    f.moved = f.changed = true;
                    Build(f);
                }
            }
        }

        /// <summary>The furniture of a home as it is now.</summary>
        public static void Set(int number, List<HomePiece> pieces, bool mine)
        {
            if (!Floors.TryGetValue(number, out Floor f))
            {
                HomeSpot spot = HomeBook.Of(number);
                if (pieces.Count == 0 || spot == null)
                {
                    return;
                }
                Floors.Add(number, f = new Floor { spot = spot });
            }
            HousingWorld.MarkLive(pieces);
            bool moved = !SamePlaces(f.pieces, pieces);
            f.moved |= moved;
            f.changed = true;
            f.pieces = pieces;
            f.mine = mine;
            f.room = Rooms.TryGetValue(number, out Transform room) ? room : null;
            if (moved)
            {
                HomeSeats.Set(number, pieces);
            }
        }

        /// <summary>A piece is moved by the own player now (0: none). It is drawn by build mode until it stands again.</summary>
        public static void Lift(int number, long id)
        {
            if (Floors.TryGetValue(number, out Floor f) && f.lifted != id)
            {
                f.lifted = id;
                f.changed = true;
            }
        }

        /// <summary>The picture of the room is up to date.</summary>
        public static bool Drawn(int number)
        {
            return !Floors.TryGetValue(number, out Floor f) || !f.changed && !f.moved && f.work == null;
        }

        private static bool SamePlaces(List<HomePiece> a, List<HomePiece> b)
        {
            bool same = a.Count == b.Count;
            for (int i = 0; same && i < a.Count; i++)
            {
                same = a[i].id == b[i].id && a[i].x == b[i].x && a[i].y == b[i].y && a[i].z == b[i].z && a[i].turn == b[i].turn;
            }
            return same;
        }

        /// <summary>Null when nothing is known of that home.</summary>
        public static IReadOnlyList<HomePiece> PiecesOf(int number)
        {
            return Floors.TryGetValue(number, out Floor f) ? f.pieces : null;
        }

        /// <summary>This player can move the furniture there.</summary>
        public static bool IsMine(int number)
        {
            return Floors.TryGetValue(number, out Floor f) && f.mine;
        }

        /// <summary>A piece as it is now, or null.</summary>
        public static HomePiece Find(int number, long id)
        {
            if (Floors.TryGetValue(number, out Floor f))
            {
                for (int i = 0; i < f.pieces.Count; i++)
                {
                    if (f.pieces[i].id == id)
                    {
                        return f.pieces[i];
                    }
                }
            }
            return null;
        }

        /// <summary>A camera that hangs in a room that is there now, or null.</summary>
        public static HomePiece CameraOf(long id, out HomeSpot spot)
        {
            foreach (Floor f in Floors.Values)
            {
                for (int i = 0; f.room != null && i < f.pieces.Count; i++)
                {
                    if (f.pieces[i].id == id)
                    {
                        spot = f.spot;
                        return f.pieces[i];
                    }
                }
            }
            spot = null;
            return null;
        }

        private static int lights = -1;

        /// <summary>A show began or stopped somewhere: rooms where a red light goes on or off are drawn again.</summary>
        private static void CheckLights()
        {
            if (lights == Tv.TvLights.Version)
            {
                return;
            }
            lights = Tv.TvLights.Version;
            foreach (Floor f in Floors.Values)
            {
                int before = Lit(f.pieces);
                HousingWorld.MarkLive(f.pieces);
                f.changed |= Lit(f.pieces) != before;
            }
        }

        private static int Lit(List<HomePiece> pieces)
        {
            int sum = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                sum = sum * 3 + (pieces[i].live ? 1 : 0);
            }
            return sum;
        }

        /// <summary>The televisions near a place that are on and show the channel of a player, the nearest first.</summary>
        public static void Screens(Vector3 near, float metres, int most, List<HomePiece> into)
        {
            into.Clear();
            foreach (Floor f in Floors.Values)
            {
                for (int i = 0; f.room != null && i < f.pieces.Count; i++)
                {
                    HomePiece p = f.pieces[i];
                    float away = p.channel != 0 && p.on ? (HousingWorld.PlaceOf(p) - near).sqrMagnitude : float.MaxValue;
                    if (away > metres * metres)
                    {
                        continue;
                    }
                    int at = into.Count;
                    while (at > 0 && (HousingWorld.PlaceOf(into[at - 1]) - near).sqrMagnitude > away)
                    {
                        at--;
                    }
                    into.Insert(at, p);
                    if (into.Count > most)
                    {
                        into.RemoveAt(most);
                    }
                }
            }
        }

        /// <summary>How many triangles the furniture that is shown now has, for measuring.</summary>
        public static int Triangles
        {
            get
            {
                int sum = 0;
                foreach (Floor f in Floors.Values)
                {
                    sum += f.seen != null ? f.triangles : 0;
                }
                return sum;
            }
        }

        public static void Clear()
        {
            foreach (Floor f in Floors.Values)
            {
                Drop(f);
            }
            Floors.Clear();
            HomeSeats.Clear();
        }

        /// <summary>Every frame: makes what changed, one home at a time.</summary>
        public static void Tick()
        {
            if (!HeadlessMode.Active)
            {
                HomePieceUse.Listen();
                CheckLights();
            }
            foreach (Floor f in Floors.Values)
            {
                if (f.room == null)
                {
                    continue;
                }
                if (f.work != null && f.work.IsCompleted)
                {
                    Show(f);
                    return;
                }
                if (f.moved || f.changed && f.work == null)
                {
                    Build(f);
                    return;
                }
            }
        }

        private static void Build(Floor f)
        {
            if (f.moved)
            {
                if (f.solid != null)
                {
                    Object.Destroy(f.solid);
                }
                f.solid = Solids(f);
            }
            f.moved = false;
            if (HeadlessMode.Active || f.work != null)
            {
                // What is being drawn now is old already: it is drawn again when it is ready.
                f.changed &= !HeadlessMode.Active;
                return;
            }
            f.changed = false;
            HomePiece own = f.lifted != 0 ? f.pieces.Find(p => p.id == f.lifted) : null;
            HomePiece[] pieces = own == null ? f.pieces.ToArray() : f.pieces.FindAll(p => p != own && !HomeFloor.StandsOn(p, own)).ToArray();
            IslandBuilding b = f.spot.building;
            Vector3[] lamps = new List<Vector3>(HomeFloor.LampsOf(f.spot)).ToArray();
            f.work = Task.Run(() =>
            {
                CityMesh mesh = new CityMesh();
                FurnitureLooks.Home(mesh, pieces, b, lamps);
                return mesh;
            });
        }

        private static void Show(Floor f)
        {
            Task<CityMesh> work = f.work;
            f.work = null;
            Hide(f);
            if (work.IsFaulted)
            {
                Debug.LogException(work.Exception);
                return;
            }
            CityMesh mesh = work.Result;
            if (!mesh.Empty)
            {
                f.triangles = mesh.triangles.Count / 3;
                f.seen = IslandWorld.MeshObject(f.room, "Furniture", mesh.ToMesh("Furniture"), IslandWorld.Material, false);
                f.pictures = PictureHangers.Show(f.room, mesh.pictures);
            }
        }

        private static void Hide(Floor f)
        {
            if (f.seen != null)
            {
                IslandWorld.Free(f.seen);
                f.seen = null;
            }
            if (f.pictures != null)
            {
                Object.Destroy(f.pictures.gameObject);
                f.pictures = null;
            }
        }

        private static void Drop(Floor f)
        {
            Hide(f);
            if (f.solid != null)
            {
                Object.Destroy(f.solid);
            }
            f.solid = null;
            f.room = null;
            f.work = null;
        }

        private static GameObject Solids(Floor f)
        {
            GameObject root = new GameObject("FurnitureBoxes");
            root.transform.SetParent(f.room, false);
            IslandBuilding b = f.spot.building;
            for (int i = 0; i < f.pieces.Count; i++)
            {
                HomePiece p = f.pieces[i];
                FurnitureDesign d = FurnitureBook.Of(p.item);
                GameObject go = new GameObject(d.id);
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(b.World(new Vector3(p.x, p.y + d.height * 0.5f, p.z)), Quaternion.Euler(0f, b.yaw + p.turn, 0f));
                if (d.levels.Length > 1)
                {
                    // Open shelves: a board for each, so that what stands between them can be used.
                    for (int l = 0; l < d.levels.Length; l++)
                    {
                        BoxCollider board = go.AddComponent<BoxCollider>();
                        board.size = new Vector3(d.width, 0.05f, d.depth);
                        board.center = new Vector3(0f, d.levels[l] - 0.03f - d.height * 0.5f, 0f);
                    }
                }
                else
                {
                    go.AddComponent<BoxCollider>().size = new Vector3(d.FootWide, d.height, d.FootDeep);
                }
                if (!HeadlessMode.Active)
                {
                    go.AddComponent<HomePieceUse>().Set(p, d);
                }
            }
            Physics.SyncTransforms();
            return root;
        }

        // ---------------------------------------------------------------- lamps and music

        /// <summary>The floor lamps in the home that somebody is in now.</summary>
        public static void LampsAt(Vector3 eye, List<Vector3> into)
        {
            into.Clear();
            foreach (Floor f in Floors.Values)
            {
                if (f.seen == null || !HomeBook.Inside(f.spot, eye + Vector3.down * 0.3f))
                {
                    continue;
                }
                for (int i = 0; i < f.pieces.Count; i++)
                {
                    HomePiece p = f.pieces[i];
                    FurnitureDesign d = FurnitureBook.Of(p.item);
                    if (d.light > 0f && p.on)
                    {
                        into.Add(f.spot.building.World(new Vector3(p.x, p.y + d.lightY, p.z)));
                    }
                }
                return;
            }
        }

        /// <summary>The nearest music player that is on, within some metres. <paramref name="same"/>: in the same home as the ear.</summary>
        public static bool NearestMusic(Vector3 ear, float metres, out Vector3 at, out int tune, out bool same)
        {
            float best = metres * metres;
            at = default;
            tune = 0;
            same = false;
            foreach (Floor f in Floors.Values)
            {
                for (int i = 0; f.room != null && i < f.pieces.Count; i++)
                {
                    if (f.pieces[i].tune == 0)
                    {
                        continue;
                    }
                    Vector3 place = HousingWorld.PlaceOf(f.pieces[i]) + Vector3.up * 0.7f;
                    float far = (place - ear).sqrMagnitude;
                    if (far < best)
                    {
                        best = far;
                        at = place;
                        tune = f.pieces[i].tune;
                        same = HomeBook.Inside(f.spot, ear + Vector3.down * 0.3f);
                    }
                }
            }
            return tune > 0;
        }
    }
}
