using System;
using System.Collections.Generic;
using CityGame.Player;
using CityGame.Vehicles;
using CityGame.World.Island;
using CityGame.World.Roads;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>One player as the town sees them: where they are and how their screen looks into the world.</summary>
    public struct TownWatcher
    {
        public ulong client;
        public Vector3 at;
        public float yaw;
        public float pitch;
        public float fov;
        public float aspect;
        public float far;
        public float eye;

        /// <summary>In a car, a boat, on a bike or a bench: the head can look anywhere, so the whole circle counts as seen.</summary>
        public bool rides;

        /// <summary>In a building: glass is not a wall for the eyes, so walls hide nothing.</summary>
        public bool indoors;

        /// <summary>Came into the world or was put elsewhere this very moment: they have not seen this place yet, so it may fill up.</summary>
        public bool fresh;
    }

    /// <summary>What players can see. Nobody comes or goes where a player could notice it, however wide the screen is.</summary>
    public sealed partial class TownWorld
    {
        private const float TooNear = 16f;
        /// <summary>Somebody can turn a little in the moment before the message arrives.</summary>
        private const float Margin = 28f;

        private readonly List<TownWatcher> watchers = new List<TownWatcher>(64);
        private static readonly RaycastHit[] Rays = new RaycastHit[8];

        public IReadOnlyList<TownWatcher> Watchers => watchers;

        /// <summary>Fills in who is in the world. Replaceable for the self-tests.</summary>
        public Action<List<TownWatcher>> LookForPlayers;

        private void FindWatchers()
        {
            watchers.Clear();
            if (LookForPlayers != null)
            {
                LookForPlayers(watchers);
            }
            else
            {
                LookAtClients();
            }
            for (int i = 0; i < watchers.Count; i++)
            {
                TownWatcher w = watchers[i];
                bool known = arrivals.TryGetValue(w.client, out Arrival a);
                bool jumped = !known || Flat(a.at, w.at) > JumpMetres * JumpMetres;
                double now = Clock();
                a.until = jumped ? now + FreshSeconds : a.until;
                a.at = w.at;
                arrivals[w.client] = a;
                w.fresh = now < a.until;
                watchers[i] = w;
            }
        }

        private const float JumpMetres = 45f;
        private const double FreshSeconds = 0.35d;

        private struct Arrival
        {
            public Vector3 at;
            public double until;
        }

        /// <summary>Where everybody was the last time, to notice a teleport.</summary>
        private readonly Dictionary<ulong, Arrival> arrivals = new Dictionary<ulong, Arrival>();

        private void LookAtClients()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
            {
                return;
            }
            IReadOnlyList<NetworkClient> clients = manager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                NetworkObject body = clients[i].PlayerObject;
                if (body == null || life.Player(clients[i].ClientId) == null)
                {
                    continue;
                }
                body.TryGetComponent(out PlayerViewReport view);
                body.TryGetComponent(out PlayerController controller);
                Vector3 at = body.transform.position;
                watchers.Add(new TownWatcher
                {
                    client = clients[i].ClientId, at = at, yaw = body.transform.eulerAngles.y, pitch = view != null ? view.Pitch : 0f, fov = view != null ? view.VerticalFov : 70f,
                    aspect = view != null ? view.Aspect : 2.4f, far = view != null ? view.FarPlane : 600f, eye = view != null ? view.EyeHeight : 1.65f,
                    rides = controller != null && controller.Mount != null, indoors = Indoors(at)
                });
            }
        }

        private static bool Indoors(Vector3 at)
        {
            IslandBuilding[] buildings = IslandData.Current.buildings;
            for (int i = 0; i < buildings.Length; i++)
            {
                IslandBuilding b = buildings[i];
                if (Mathf.Abs(b.x - at.x) < 40f && Mathf.Abs(b.z - at.z) < 40f && WalkPaths.Inside(b, new Vector2(at.x, at.z), 0.3f))
                {
                    return true;
                }
            }
            return false;
        }

        private float NearestWatcher(Vector3 at)
        {
            float least = float.MaxValue;
            for (int i = 0; i < watchers.Count; i++)
            {
                least = Mathf.Min(least, Flat(watchers[i].at, at));
            }
            return least < float.MaxValue ? Mathf.Sqrt(least) : float.MaxValue;
        }

        /// <summary>From how far a person or a vehicle is drawn on the screen of this player: past it, it may appear.</summary>
        public static float ShownTo(bool person, float farPlane)
        {
            return person ? Mathf.Clamp(farPlane * 0.32f, 55f, 95f) : Mathf.Min(farPlane + 10f, 330f);
        }

        private bool Hidden(TownAgent a)
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                if (watchers[i].fresh)
                {
                    // Their street is filling up this moment; it must not empty again before their eyes.
                    return false;
                }
            }
            // Also just behind and in front of it: half of it may still stick out from behind a house.
            Vector3 half = a.Forward * (a.look.IsPerson ? 0.4f : a.drive != null ? a.drive.length * 0.5f : 1f);
            if (a.drive != null && a.drive.tow != null && !HiddenRig(a.drive.tow.at, a.drive.tow.Forward * a.drive.tow.HalfLength))
            {
                return false;
            }
            return Hidden(a.now.at, a.look.IsPerson) && Hidden(a.now.at - half, a.look.IsPerson) && Hidden(a.now.at + half, a.look.IsPerson);
        }

        /// <summary>No player can see this place now.</summary>
        public bool Hidden(Vector3 at, bool person)
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                if (Sees(watchers[i], at, person))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool Sees(in TownWatcher w, Vector3 at, bool person)
        {
            float metres = Mathf.Sqrt(Flat(w.at, at));
            if (metres > ShownTo(person, w.far))
            {
                return false;
            }
            if (metres < TooNear || w.fresh)
            {
                return metres < TooNear;
            }
            Vector3 eye = w.at + Vector3.up * w.eye;
            if (!w.rides)
            {
                Bounds box = new Bounds(at + Vector3.up, person ? new Vector3(1.2f, 2.2f, 1.2f) : new Vector3(5f, 2.4f, 5f));
                if (!PlayerSight.Sees(eye, Quaternion.Euler(w.pitch, w.yaw, 0f), w.fov, w.aspect, 2000f, Margin, box))
                {
                    return false;
                }
            }
            return w.indoors || !Walled(eye, at, person);
        }

        /// <summary>Buildings stand between an eye and every part of a figure.</summary>
        private static bool Walled(Vector3 eye, Vector3 at, bool person)
        {
            Vector3 way = at - eye;
            way.y = 0f;
            Vector3 side = new Vector3(way.z, 0f, -way.x).normalized * (person ? 0.6f : 2.7f);
            if (!person && !(Blocked(eye, at + side * 0.5f + Vector3.up * 1.2f) && Blocked(eye, at - side * 0.5f + Vector3.up * 1.2f) && Blocked(eye, at + side * 1.5f + Vector3.up * 1.2f) && Blocked(eye, at - side * 1.5f + Vector3.up * 1.2f)))
            {
                // A gap between two houses, or the corner it has only just passed.
                return false;
            }
            return Blocked(eye, at + Vector3.up * 1.7f) && Blocked(eye, at + side + Vector3.up) && Blocked(eye, at - side + Vector3.up) && Blocked(eye, at + Vector3.up * 0.4f) && Blocked(eye, at + Vector3.up * 1.2f);
        }

        /// <summary>A wall in between. Cars, buses and people are not walls: they drive or walk away.</summary>
        private static bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            int n = Physics.RaycastNonAlloc(from, way / Mathf.Max(0.01f, length), Rays, length, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Rays[i].collider;
                if (!(c is CharacterController) && !VehiclePhysicsWorld.IsVehicle(c) && c.attachedRigidbody == null && c.bounds.size.y > 2.4f)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Somebody of the town sees something: nothing solid in between.</summary>
        public static bool LineOfSight(Vector3 from, Vector3 to)
        {
            return !Blocked(from + Vector3.up * 1.6f, to + Vector3.up * 1.2f);
        }

        /// <summary>A place on the pavement around a player where somebody can appear, or -1.</summary>
        private int HiddenPlace(in TownWatcher w, float from, float to)
        {
            float angle = Rand(0f, Mathf.PI * 2f);
            // More of them close by: that is where a street has to look busy.
            float metres = Rand(from, to);
            long key = CellOf(w.at.x + Mathf.Cos(angle) * metres, w.at.z + Mathf.Sin(angle) * metres);
            if (!placeCells.TryGetValue(key, out List<int> list))
            {
                return -1;
            }
            int place = list[random.Next(list.Count)];
            Vector3 at = walks.places[place];
            for (int i = 0; i < agents.Count; i++)
            {
                if (agents[i].look.IsPerson && Flat(agents[i].now.at, at) < 9f)
                {
                    return -1;
                }
            }
            return Hidden(at, true) ? place : -1;
        }
    }
}
