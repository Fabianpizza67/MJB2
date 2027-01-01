using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Pictures.Scene;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>
    /// The rooms around a camera, built a second time for television and only on its own layer. So a room can be shown that is not there for the player, and a show of
    /// yesterday does not mix with the people who are in the real room now.
    /// </summary>
    internal sealed class TvRooms
    {
        private const float Near = 4f;
        private const float Away = 9f;
        private const int Most = 4;

        private sealed class Room
        {
            public InteriorPart part;
            public Task<CityMesh> work;
            public GameObject seen;
            public readonly List<Vector3> lamps = new List<Vector3>();
        }

        private readonly Transform root;
        private readonly List<Room> rooms = new List<Room>();
        private Task<CityMesh> furniture;
        private GameObject seenFurniture;
        private PictureHangers pictures;
        private TvScene scene;
        private float nextLook;

        public TvRooms(Transform parent)
        {
            root = new GameObject("Rooms").transform;
            root.SetParent(parent, false);
        }

        /// <summary>The camera is inside one of the rooms: nothing of the street is drawn.</summary>
        public bool Inside { get; private set; }

        /// <summary>The room that the camera is in is there.</summary>
        public bool Ready { get; private set; }

        /// <summary>Other furniture, and maybe another building.</summary>
        public void Begin(TvScene now)
        {
            scene = now;
            nextLook = 0f;
            furniture = null;
            HomeSpot spot = now.place != 0 ? HomeBook.Of(now.place) : null;
            if (spot == null || now.pieces.Count == 0)
            {
                ClearFurniture();
                return;
            }
            HomePiece[] pieces = now.pieces.ToArray();
            IslandBuilding b = spot.building;
            Vector3[] lamps = new List<Vector3>(HomeFloor.LampsOf(spot)).ToArray();
            furniture = Task.Run(() =>
            {
                CityMesh mesh = new CityMesh();
                FurnitureLooks.Home(mesh, pieces, b, lamps);
                return mesh;
            });
        }

        private static void OnLayer(GameObject go)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = TvStage.Layer;
            }
        }

        /// <summary>Before a picture: what has to be there, and at most one thing that is ready is put down.</summary>
        public void Step(Vector3 eye, float now)
        {
            if (now >= nextLook)
            {
                nextLook = now + 0.5f;
                Look(eye);
            }
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].work != null && rooms[i].work.IsCompleted)
                {
                    Show(rooms[i]);
                    return;
                }
            }
            if (furniture != null && furniture.IsCompleted)
            {
                Task<CityMesh> work = furniture;
                furniture = null;
                ClearFurniture();
                if (work.IsFaulted)
                {
                    Debug.LogException(work.Exception);
                    return;
                }
                if (!work.Result.Empty)
                {
                    seenFurniture = IslandWorld.MeshObject(root, "Furniture", work.Result.ToMesh("Furniture"), IslandWorld.Material, false);
                    pictures = PictureHangers.Show(root, work.Result.pictures);
                    OnLayer(seenFurniture);
                    if (pictures != null)
                    {
                        OnLayer(pictures.gameObject);
                    }
                }
            }
        }

        private void Look(Vector3 eye)
        {
            HomeSpot spot = scene != null && scene.place != 0 ? HomeBook.Of(scene.place) : null;
            IReadOnlyList<InteriorPart> parts = InteriorPlans.Parts;
            Inside = false;
            Ready = true;
            for (int i = rooms.Count - 1; i >= 0; i--)
            {
                if (rooms[i].part.Distance(eye) > Away || spot != null && rooms[i].part.building != spot.building)
                {
                    Free(rooms[i]);
                    rooms.RemoveAt(i);
                }
            }
            for (int i = 0; i < parts.Count; i++)
            {
                InteriorPart part = parts[i];
                if (spot != null && part.building != spot.building)
                {
                    continue;
                }
                float away = part.Distance(eye);
                if (away > Near)
                {
                    continue;
                }
                Room room = rooms.Find(r => r.part == part);
                if (room == null && rooms.Count < Most)
                {
                    rooms.Add(room = new Room { part = part, work = Task.Run(() => InteriorPlans.Build(part, new List<DeskSpec>(), false)) });
                }
                if (away <= 0.05f)
                {
                    Inside = true;
                    Ready &= room != null && room.seen != null;
                }
            }
        }

        private void Show(Room room)
        {
            Task<CityMesh> work = room.work;
            room.work = null;
            if (work.IsFaulted)
            {
                Debug.LogException(work.Exception);
                return;
            }
            CityMesh mesh = work.Result;
            room.seen = new GameObject("Room");
            room.seen.transform.SetParent(root, false);
            IslandWorld.MeshObject(room.seen.transform, "Seen", mesh.ToMesh("Room"), IslandWorld.Material, false);
            SignTexts texts = new SignTexts(mesh.texts);
            texts.Step(mesh.texts.Count);
            texts.ToObject(room.seen.transform);
            IReadOnlyList<DoorSpec> doors = DoorPlan.All;
            for (int i = 0; i < doors.Count; i++)
            {
                if (doors[i].building == room.part.building && (doors[i].part == room.part.number || doors[i].part < 0))
                {
                    DoorView.Copy(room.seen.transform, doors[i]);
                }
            }
            OnLayer(room.seen);
            room.lamps.AddRange(mesh.lamps);
            nextLook = 0f;
        }

        /// <summary>The lamps of these rooms closest to a place, nearest first. Returns how many.</summary>
        public int Lamps(Vector3 eye, Vector3[] into)
        {
            int count = 0;
            for (int r = 0; r < rooms.Count; r++)
            {
                for (int l = 0; l < rooms[r].lamps.Count; l++)
                {
                    Vector3 lamp = rooms[r].lamps[l];
                    float d = (lamp - eye).sqrMagnitude;
                    if (d > 100f)
                    {
                        continue;
                    }
                    int at = Mathf.Min(count, into.Length);
                    while (at > 0 && (into[at - 1] - eye).sqrMagnitude > d)
                    {
                        if (at < into.Length)
                        {
                            into[at] = into[at - 1];
                        }
                        at--;
                    }
                    if (at < into.Length)
                    {
                        into[at] = lamp;
                        count = Mathf.Min(count + 1, into.Length);
                    }
                }
            }
            return count;
        }

        private void ClearFurniture()
        {
            if (seenFurniture != null)
            {
                IslandWorld.Free(seenFurniture);
                seenFurniture = null;
            }
            if (pictures != null)
            {
                Object.Destroy(pictures.gameObject);
                pictures = null;
            }
        }

        private static void Free(Room room)
        {
            if (room.seen != null)
            {
                IslandWorld.Free(room.seen);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                Free(rooms[i]);
            }
            rooms.Clear();
            furniture = null;
            ClearFurniture();
            scene = null;
            Inside = false;
        }
    }
}
