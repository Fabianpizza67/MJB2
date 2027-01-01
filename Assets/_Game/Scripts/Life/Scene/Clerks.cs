using System.Collections.Generic;
using CityGame.Characters.Body;
using CityGame.Core;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Life.Scene
{
    /// <summary>
    /// The people behind the counters, and the customers that somebody at work has to help. They come and go with the room they are in. Where a player
    /// is at work the one behind the counter takes a break.
    /// </summary>
    public static class Clerks
    {
        private struct Place
        {
            public string building;
            public string job;
            public Vector3 at;
            public float yaw;
            public byte uniform;

            /// <summary>Only the hospital has people on more than one floor.</summary>
            public int storey;
        }

        // In the space of the building: x along the front, z negative to the inside; yaw 0 looks at the door.
        private static readonly Place[] Places =
        {
            At("cafe", Jobs.Cafe, 2.6f, -6.2f, 0f, CharacterMeshBuilder.Cafe), At("cafe", string.Empty, 5.2f, -8.6f, 200f, CharacterMeshBuilder.Cafe),
            At("market", Jobs.Market, WorkRooms.Tills[0].x - 0.85f, WorkRooms.Tills[0].z, 90f, CharacterMeshBuilder.Market),
            At("market", string.Empty, WorkRooms.Tills[1].x - 0.85f, WorkRooms.Tills[1].z, 90f, CharacterMeshBuilder.Market),
            At("market", string.Empty, 7.6f, -6.2f, 90f, CharacterMeshBuilder.Market), At("foodbank", string.Empty, -2.2f, -7.5f, 0f, 0), At("foodbank", string.Empty, 1.2f, -7.5f, 0f, 0),
            At("post", Jobs.Courier, -3.6f, -6.7f, 0f, CharacterMeshBuilder.Post), At("post", string.Empty, 3.6f, -6.7f, 0f, CharacterMeshBuilder.Post),
            At("harbour", string.Empty, 0f, -5.9f, 0f, CharacterMeshBuilder.Port), At("harbour", string.Empty, 6.6f, -10.9f, 0f, CharacterMeshBuilder.Port), At("hall", string.Empty, -9.9f, -6.9f, 0f, 0), At("hall", string.Empty, -8.1f, -6.9f, 0f, 0),
            At("hall", string.Empty, -0.5f, -7.1f, 0f, 0), At("bank", string.Empty, -1.6f, -7.1f, 0f, 0), At("bank", string.Empty, 1.8f, -7.1f, 0f, 0),
            At("keys", string.Empty, 0.6f, -6.1f, 0f, 0), At("police", string.Empty, 0.2f, LawRooms.DeskZ - 0.9f, 0f, CharacterMeshBuilder.Police),
            At("prison", string.Empty, 0.4f, -6.6f, 0f, CharacterMeshBuilder.Police),
            At(HospitalPlaces.Kind, string.Empty, -0.7f, -7.0f, 0f, CharacterMeshBuilder.Doctor), At(HospitalPlaces.Kind, string.Empty, -12.6f, -4.9f, 90f, CharacterMeshBuilder.Doctor),
            At(HospitalPlaces.Kind, string.Empty, 14.9f, -7.0f, 0f, CharacterMeshBuilder.Doctor), At(HospitalPlaces.Kind, Jobs.Doctor, 11.3f, -3.6f, 330f, CharacterMeshBuilder.Doctor),
            At(HospitalPlaces.Kind, string.Empty, -14.7f, -7.2f, 0f, CharacterMeshBuilder.Doctor, 1), At(HospitalPlaces.Kind, string.Empty, -19.6f, -18.3f, 270f, CharacterMeshBuilder.Doctor, 1),
            At(HospitalPlaces.Kind, string.Empty, -4.4f, -4.9f, 300f, 0, 1), At(HospitalPlaces.Kind, string.Empty, 3.8f, -6.9f, 180f, CharacterMeshBuilder.Doctor, 2),
            At(HospitalPlaces.Kind, string.Empty, 9.2f, -4.6f, 250f, CharacterMeshBuilder.Doctor, 2), At(HospitalPlaces.Kind, string.Empty, -9.0f, -16.2f, 20f, 0, 2),
            At(CityPlaces.Dealer, string.Empty, -0.6f, -18.4f, 0f, 0), At(CityPlaces.Garage, string.Empty, -0.4f, -18.7f, 0f, CharacterMeshBuilder.Port),
            At(CityPlaces.Garage, string.Empty, -3.9f, -7.4f, 250f, CharacterMeshBuilder.Port), At(CityPlaces.DrivingSchool, string.Empty, -5.4f, -7.0f, 0f, 0),
            At(CityPlaces.FurnitureStore, string.Empty, 0.5f, -12.7f, 0f, 0)
        };

        private sealed class Crew
        {
            public IslandBuilding building;
            public Transform root;
            public readonly List<TownPerson> people = new List<TownPerson>();
            public readonly List<Place> places = new List<Place>();
        }

        private static readonly Dictionary<IslandBuilding, Crew> Crews = new Dictionary<IslandBuilding, Crew>();
        private static readonly Dictionary<int, TownPerson> Queue = new Dictionary<int, TownPerson>();
        private static readonly Dictionary<int, CustomerNote> Notes = new Dictionary<int, CustomerNote>();
        private static readonly List<CustomerNote> Line = new List<CustomerNote>();

        private sealed class CustomerNote
        {
            public int id;
            public string shop;
            public int seed;
        }

        private static Place At(string building, string job, float x, float z, float yaw, byte uniform, int storey = 0)
        {
            return new Place { building = building, job = job, at = new Vector3(x, storey * HospitalPlaces.FloorHigh, z), yaw = yaw, uniform = uniform, storey = storey };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            Crews.Clear();
            Queue.Clear();
            Notes.Clear();
            Line.Clear();
            if (!HeadlessMode.Active)
            {
                InteriorStreamer.Changed += OnRoom;
            }
        }

        private static void OnRoom(InteriorPart part, GameObject room, bool there)
        {
            if (part.building.IsHome || part.number != 0 && part.building.kind != HospitalPlaces.Kind)
            {
                return;
            }
            if (part.number != 0)
            {
                // They go with the room they stand in.
                for (int i = 0; there && i < Places.Length; i++)
                {
                    if (Places[i].building == part.building.kind && Places[i].storey == part.number)
                    {
                        TownPerson.Create(room.transform, part.building.World(Places[i].at), part.building.yaw + Places[i].yaw, 4000 + i * 7, Places[i].uniform);
                    }
                }
                return;
            }
            if (!there)
            {
                Crews.Remove(part.building);
                return;
            }
            Crew crew = null;
            for (int i = 0; i < Places.Length; i++)
            {
                if (Places[i].building != part.building.kind && Places[i].building != part.building.name || Places[i].storey != 0)
                {
                    continue;
                }
                crew = crew ?? new Crew { building = part.building, root = room.transform };
                crew.places.Add(Places[i]);
                crew.people.Add(TownPerson.Create(crew.root, part.building.World(Places[i].at), part.building.yaw + Places[i].yaw, 4000 + i * 7, Places[i].uniform));
            }
            if (crew != null)
            {
                Crews[part.building] = crew;
                // Customers that were already waiting before this player came near.
                for (int i = 0; i < Line.Count; i++)
                {
                    if (KindOf(Line[i].shop) == part.building.kind)
                    {
                        Put(crew, Line[i], i, false);
                    }
                }
            }
        }

        private static string KindOf(string shop)
        {
            return shop == Jobs.Cafe ? "cafe" : "market";
        }

        /// <summary>The one at the counter nods when somebody was helped.</summary>
        public static void Nod(string shop)
        {
            foreach (Crew crew in Crews.Values)
            {
                if (crew.building.kind == (shop == "foodbank" ? shop : KindOf(shop)) && crew.people.Count > 0 && crew.people[0] != null)
                {
                    crew.people[0].Nod();
                }
            }
        }

        /// <summary>Somebody works here now (or not): then the clerk at that place is away.</summary>
        public static void Staffed(string job, bool byPlayer)
        {
            foreach (Crew crew in Crews.Values)
            {
                for (int i = 0; i < crew.places.Count; i++)
                {
                    if (crew.places[i].job == job && job.Length > 0 && crew.people[i] != null && crew.people[i].gameObject.activeSelf == byPlayer)
                    {
                        crew.people[i].Model.SetHidden(false);
                        crew.people[i].gameObject.SetActive(!byPlayer);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- customers

        public static void Customer(int id, string shop, int seed, bool comes)
        {
            Crew crew = null;
            foreach (Crew c in Crews.Values)
            {
                crew = c.building.kind == KindOf(shop) ? c : crew;
            }
            if (comes)
            {
                CustomerNote note = new CustomerNote { id = id, shop = shop, seed = seed };
                int place = 0;
                for (int i = 0; i < Line.Count; i++)
                {
                    place += Line[i].shop == shop ? 1 : 0;
                }
                Notes[id] = note;
                Line.Add(note);
                if (crew != null)
                {
                    Put(crew, note, place, true);
                }
                return;
            }
            Notes.TryGetValue(id, out CustomerNote gone);
            Notes.Remove(id);
            Line.Remove(gone);
            if (Queue.TryGetValue(id, out TownPerson person))
            {
                Queue.Remove(id);
                if (person != null && crew != null)
                {
                    person.Walk(new[] { Spot(crew, 1.2f, 3f), Door(crew, -0.6f), Door(crew, 1.5f) }, 0f, true);
                }
            }
            // The others move up.
            int next = 0;
            for (int i = 0; i < Line.Count && crew != null; i++)
            {
                if (Line[i].shop == shop)
                {
                    if (Queue.TryGetValue(Line[i].id, out TownPerson waiting) && waiting != null)
                    {
                        waiting.Walk(new[] { Spot(crew, 0f, next) }, crew.building.yaw + (shop == Jobs.Cafe ? 180f : 270f), false);
                    }
                    next++;
                }
            }
        }

        private static Vector3 Door(Crew crew, float z)
        {
            return crew.building.World(new Vector3(crew.building.door, 0f, z));
        }

        /// <summary>A place in the queue: 0 is at the counter.</summary>
        private static Vector3 Spot(Crew crew, float side, float place)
        {
            bool cafe = crew.building.kind == "cafe";
            Vector3 local = cafe ? new Vector3(2.15f + side, 0f, -4.3f + place * 0.9f) : new Vector3(WorkRooms.Tills[0].x + 0.75f + side * 0.3f, 0f, WorkRooms.Tills[0].z + place * 0.95f);
            return crew.building.World(local);
        }

        private static void Put(Crew crew, CustomerNote note, int place, bool walks)
        {
            float yaw = crew.building.yaw + (note.shop == Jobs.Cafe ? 180f : 270f);
            TownPerson person = TownPerson.Create(crew.root, walks ? Door(crew, 0.6f) : Spot(crew, 0f, place), yaw, note.seed, 0);
            if (walks)
            {
                person.Walk(new[] { Door(crew, -1.4f), Spot(crew, 0f, place) }, yaw, false);
            }
            Queue[note.id] = person;
        }
    }
}
