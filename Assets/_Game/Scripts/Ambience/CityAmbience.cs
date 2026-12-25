using System.Collections.Generic;
using CityGame.Audio;
using CityGame.Core;
using CityGame.Homes;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Interiors;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Ambience
{
    /// <summary>
    /// The sound of the city on this computer: water and gulls at the canals, the church clock, far traffic from cars that really drive, music in
    /// the cafe and the shop, and in the apartments the bell, a knock and a loose window. It looks around five times a second and only plays what
    /// can be heard. Never made on a server without a screen.
    /// </summary>
    public sealed class CityAmbience : MonoBehaviour
    {
        private const float LookSeconds = 0.2f;
        private const float StrokeSeconds = 2.2f;
        private const float GullHeight = 14f;
        private const float ThroughWalls = 1100f;
        private const float Clear = 22000f;

        private sealed class Room
        {
            public IslandBuilding building;
            public Vector3 door;
            public Vector3 middle;
            public AmbientSource source;
            public MadeClip music;
        }

        private readonly List<Room> rooms = new List<Room>();
        private AmbientSource water;
        private AmbientSource gull;
        private AmbientSource church;
        private AmbientSource traffic;
        private AmbientSource rattle;
        private AmbientSource door;

        /// <summary>The nearest music player in a home of somebody.</summary>
        private const float HomeMusicMetres = 18f;
        private AmbientSource homeMusic;
        private int homeTune = 1;
        private float nextLook;
        private float nextGull;
        private float nextRattle;
        private float nextStroke;
        private int strokesLeft;
        private float clockBefore = -1f;
        private float walls = 1f;
        private bool inside;
        private int homeHere;
        private int flatHere;
        private DoorSpec rangAt;
        private bool rangKnock;
        private float rangUntil;

        public static CityAmbience Instance { get; private set; }

        public float TrafficVolume => traffic.Volume;
        public float WaterVolume => water.Volume;
        public int StrokesLeft => strokesLeft;

        /// <summary>How loud and how dull the music of a building is now (for the tests).</summary>
        public float MusicOf(string kind, out float cutoff)
        {
            Room room = rooms.Find(r => r.building.kind == kind);
            cutoff = room != null ? room.source.Cutoff : 0f;
            return room != null ? room.source.Volume : 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (HeadlessMode.Active || Instance != null)
            {
                return;
            }
            GameObject go = new GameObject("CityAmbience");
            DontDestroyOnLoad(go);
            go.AddComponent<CityAmbience>();
        }

        private void Awake()
        {
            Instance = this;
            water = new AmbientSource(transform, "Water", SoundGroup.Ambience, 200f, 400f);
            gull = new AmbientSource(transform, "Gull", SoundGroup.Ambience, 12f, 110f);
            church = new AmbientSource(transform, "Church", SoundGroup.Ambience, 25f, AmbienceRules.BellMetres);
            traffic = new AmbientSource(transform, "Traffic", SoundGroup.Ambience, 200f, 400f);
            traffic.Direction(0.7f);
            rattle = new AmbientSource(transform, "Window", SoundGroup.Ambience, 1.5f, 12f);
            door = new AmbientSource(transform, "Door", SoundGroup.Effects, 3f, 28f);
            IslandBuilding tower = IslandData.Current.Find("church");
            if (tower != null)
            {
                church.Place(tower.World(new Vector3(0f, 22f, -2f)));
            }
            AddRoom("cafe", AmbienceClips.CafeMusic);
            AddRoom("keys", AmbienceClips.ShopMusic);
            homeMusic = new AmbientSource(transform, "Music at home", SoundGroup.ShopMusic, 3f, HomeMusicMetres);
            CityServicesNet.Rang += OnRang;
        }

        private void OnDestroy()
        {
            CityServicesNet.Rang -= OnRang;
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void AddRoom(string kind, MadeClip music)
        {
            IslandBuilding b = IslandData.Current.Find(kind);
            if (b == null)
            {
                return;
            }
            AmbientSource source = new AmbientSource(transform, "Music " + kind, SoundGroup.ShopMusic, 200f, 400f);
            rooms.Add(new Room
            {
                building = b, music = music, source = source, door = b.World(new Vector3(b.door, 1.6f, 0f)), middle = b.World(new Vector3(0f, 2.4f, -b.depth * 0.5f))
            });
        }

        private void Update()
        {
            Camera eye = Camera.main;
            NetworkManager net = NetworkManager.Singleton;
            bool inWorld = eye != null && net != null && net.IsConnectedClient && InteriorStreamer.Instance != null;
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookSeconds;
                if (inWorld)
                {
                    Look(eye.transform.position);
                }
                else
                {
                    Quiet();
                }
            }
            float dt = Time.unscaledDeltaTime;
            water.Step(dt, AmbienceClips.Water);
            traffic.Step(dt, AmbienceClips.Traffic);
            double clock = inWorld ? net.ServerTime.Time : -1d;
            for (int i = 0; i < rooms.Count; i++)
            {
                rooms[i].source.Step(dt, rooms[i].music, clock);
            }
            homeMusic.Step(dt, homeTune == 2 ? AmbienceClips.ShopMusic : AmbienceClips.CafeMusic, clock);
            RingDoor(eye);
        }

        private void Quiet()
        {
            water.Want(0f, Clear);
            traffic.Want(0f, Clear);
            for (int i = 0; i < rooms.Count; i++)
            {
                rooms[i].source.Want(0f, Clear);
            }
            homeMusic.Want(0f, Clear);
            strokesLeft = 0;
            clockBefore = -1f;
            rangAt = null;
        }

        private void Look(Vector3 ear)
        {
            flatHere = FlatRooms.At(ear + Vector3.down);
            inside = false;
            bool open = false;
            IslandBuilding[] buildings = IslandData.Current.buildings;
            for (int i = 0; i < buildings.Length && !inside; i++)
            {
                if (buildings[i].CanEnter && AmbienceRules.Inside(buildings[i], ear))
                {
                    inside = true;
                    // A room upstairs with its own door hears nothing of an open front door.
                    open = flatHere == 0 && CityDoors.EntranceOpen(buildings[i]);
                }
            }
            walls = AmbienceRules.Walls(inside, open);
            Music(ear);
            Water(ear);
            Traffic(ear);
            Church();
            Window(ear);
        }

        private void Music(Vector3 ear)
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                Room room = rooms[i];
                bool here = AmbienceRules.Inside(room.building, ear);
                float metres = Vector3.Distance(room.door, ear);
                float volume = 0f;
                float cutoff = Clear;
                if (here || metres < AmbienceRules.MusicMetres)
                {
                    volume = AmbienceRules.Music(here, CityDoors.EntranceOpen(room.building), metres, out cutoff);
                    if (!here)
                    {
                        volume *= walls;
                    }
                }
                room.source.Place(here ? room.middle : room.door);
                room.source.Direction(here ? 0.3f : 1f);
                room.source.Want(volume, cutoff);
            }
            if (!CityGame.Housing.Scene.HomeScene.NearestMusic(ear, HomeMusicMetres, out Vector3 at, out int tune, out bool same))
            {
                homeMusic.Want(0f, Clear);
                return;
            }
            homeTune = tune;
            homeMusic.Place(at);
            homeMusic.Want(same ? 0.55f : 0.16f, same ? Clear : ThroughWalls);
        }

        private void Water(Vector3 ear)
        {
            float cutoff = inside ? ThroughWalls : Clear;
            bool near = AmbienceRules.NearestWater(ear, AmbienceRules.GullMetres, out Vector3 at);
            float metres = near ? Vector3.Distance(at, ear) : float.MaxValue;
            if (metres < AmbienceRules.WaterMetres)
            {
                water.Place(at);
                water.Want(AmbienceRules.Water(metres) * walls, cutoff);
            }
            else
            {
                water.Want(0f, cutoff);
            }
            if (Time.unscaledTime < nextGull)
            {
                return;
            }
            nextGull = Time.unscaledTime + Random.Range(7f, 26f);
            // Gulls sleep at night and sit still in the rain.
            float hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.ClockHours : 12f;
            if (near && hour > 5.5f && hour < 21.5f && !WeatherService.IsRaining)
            {
                Vector2 round = Random.insideUnitCircle * 25f;
                gull.Place(at + new Vector3(round.x, GullHeight, round.y));
                gull.Once(AmbienceClips.Gulls[Random.Range(0, AmbienceClips.Gulls.Length)], 0.55f * walls, cutoff, Random.Range(0.94f, 1.06f));
            }
        }

        private void Traffic(Vector3 ear)
        {
            float shares = 0f;
            Vector3 towards = Vector3.zero;
            List<VehicleNet> cars = VehicleNet.All;
            VehicleNet own = VehicleNet.LocalVehicle;
            for (int i = 0; i < cars.Count; i++)
            {
                if (cars[i] == own)
                {
                    continue;
                }
                Vector3 way = cars[i].transform.position - ear;
                float share = AmbienceRules.Traffic(way.magnitude, Mathf.Abs(cars[i].Shown.speed));
                if (share > 0f)
                {
                    shares += share;
                    towards += way.normalized * share;
                }
            }
            if (shares > 0f)
            {
                traffic.Place(ear + (towards.sqrMagnitude > 0.0001f ? towards.normalized : Vector3.forward) * 20f);
            }
            traffic.Want(AmbienceRules.TrafficVolume(shares) * walls, inside ? ThroughWalls : 2600f);
        }

        private void Church()
        {
            DayNightCycle day = DayNightCycle.Instance;
            if (day == null)
            {
                return;
            }
            float now = day.ClockHours;
            int hour = clockBefore >= 0f ? AmbienceRules.HourStarted(clockBefore, now) : -1;
            clockBefore = now;
            if (hour >= 0)
            {
                strokesLeft = AmbienceRules.Strokes(hour);
                nextStroke = 0f;
            }
            if (strokesLeft > 0 && Time.unscaledTime >= nextStroke && church.Once(AmbienceClips.Church, 0.9f * walls, inside ? ThroughWalls : Clear))
            {
                strokesLeft--;
                nextStroke = Time.unscaledTime + StrokeSeconds;
            }
        }

        /// <summary>The loose window of the apartment you are in.</summary>
        private void Window(Vector3 ear)
        {
            if (flatHere == 0 || Time.unscaledTime < nextRattle)
            {
                return;
            }
            bool first = nextRattle <= 0f;
            nextRattle = Time.unscaledTime + (WeatherService.IsRaining ? Random.Range(3f, 8f) : Random.Range(8f, 22f));
            if (!first && FlatRooms.WindowAt(flatHere, out Vector3 at))
            {
                rattle.Place(at);
                rattle.Once(AmbienceClips.Rattle, Random.Range(0.25f, 0.5f), Clear, Random.Range(0.9f, 1.1f));
            }
        }

        private void OnRang(DoorSpec at, bool knock)
        {
            rangAt = at;
            rangKnock = knock;
            rangUntil = Time.unscaledTime + 1.5f;
            Camera eye = Camera.main;
            homeHere = eye != null ? HomeBook.At(eye.transform.position + Vector3.down) : 0;
            if (homeHere != 0 && at.flat == homeHere)
            {
                GameMessages.Show(knock ? "Somebody knocks on the door." : "The door bell rings.");
            }
        }

        private void RingDoor(Camera eye)
        {
            if (rangAt == null)
            {
                return;
            }
            bool here = homeHere == rangAt.flat;
            door.Place(rangAt.Middle);
            bool wall = here ? false : flatHere != 0;
            if (eye == null || Time.unscaledTime > rangUntil
                || door.Once(rangKnock ? AmbienceClips.Knock : AmbienceClips.DoorBell, AmbienceRules.AtDoor(here, wall, rangKnock), here || rangKnock && !wall ? Clear : 1500f))
            {
                rangAt = null;
            }
        }
    }
}
