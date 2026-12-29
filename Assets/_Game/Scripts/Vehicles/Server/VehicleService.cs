using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Health;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>One car on the server: what is stored and the spawned object.</summary>
    public sealed class VehicleEntry
    {
        public SavedVehicle saved;
        public VehicleNet net;
        public int modelIndex;
        public bool dirty;
        public float lastBigHit;
        public readonly VehicleService.RollNotes roll = new VehicleService.RollNotes();
        public float idleSeconds;
        public float beltSeconds;

        /// <summary>For people in the back: the speed a moment ago, and the time until the next jolt.</summary>
        public float cargoSpeed = float.NaN;
        public float cargoWait;
        /// <summary>Power of the screens and the radio.</summary>
        public CarPower power;

        /// <summary>The brand app: until when the car pre-heats, when it may honk again, and whether the owner was close (auto-unlock).</summary>
        public float heatUntil;
        public float nextFind;
        public bool ownerNear;

        /// <summary>Where the car was when the traffic was last looked at.</summary>
        public Vector2 watchedAt;
        public bool watched;

        /// <summary>In water that is too deep for the engine.</summary>
        public bool drowned;
    }

    /// <summary>
    /// Server only: every rule about cars. Who may get in (lock, keys, free seats, distance), who drives at which handling level, fuel,
    /// damage, pedestrians, the stations and the garage, the test lot and the admin tools. Cars never despawn: every car is kept and saved
    /// (when it is parked, when its last rider leaves, every minute and at shutdown) and all of them are spawned again after a restart.
    /// Works the same in host mode (nothing saved), with -nodb and with the database.
    /// Economy and items are in VehicleService.Economy.cs, damage and fuel in VehicleService.Wear.cs, admin tools in VehicleService.Admin.cs,
    /// cars that rolled over in VehicleService.Rollover.cs.
    /// </summary>
    public sealed partial class VehicleService
    {
        public const string PrefabResource = "Vehicles/Vehicle";
        public const float EnterReach = 4.5f;
        public const float LockReach = 25f;

        private static VehicleService current;

        private readonly IVehiclePersistence persistence;
        private readonly Dictionary<long, VehicleEntry> byId = new Dictionary<long, VehicleEntry>();
        private readonly Dictionary<ulong, VehicleEntry> byNetwork = new Dictionary<ulong, VehicleEntry>();
        private readonly HashSet<string> plates = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<SavedVehicleKey> keys = new List<SavedVehicleKey>();
        private readonly System.Random random = new System.Random();
        private long nextVehicleId = 1;
        private long nextKeyId = 1;
        private bool spawned;

        /// <summary>Lines for the server log (admin actions, money, hits).</summary>
        public static event Action<string> Logged;

        /// <summary>
        /// A walking player was hit (victim connection, speed in km/h, hard enough for hospital). The game has no health system yet: this
        /// is the hook for it. The service already pushes the person out of the car's way and tells them.
        /// </summary>
        public static event Action<ulong, float, bool> PedestrianHit;

        public VehicleService(IVehiclePersistence persistence, SavedVehicles loaded)
        {
            this.persistence = persistence;
            if (loaded != null)
            {
                for (int i = 0; i < loaded.vehicles.Count; i++)
                {
                    SavedVehicle v = loaded.vehicles[i];
                    byId[v.id] = new VehicleEntry { saved = v, modelIndex = ModelIndexOf(v.model) };
                    plates.Add(v.plate);
                    nextVehicleId = Math.Max(nextVehicleId, v.id + 1);
                }
                for (int i = 0; i < loaded.keys.Count; i++)
                {
                    keys.Add(loaded.keys[i]);
                    nextKeyId = Math.Max(nextKeyId, loaded.keys[i].id + 1);
                }
                LoadItems(loaded.items);
            }
        }

        public static bool Exists => current != null;

        /// <summary>The running service (the online server starts it with its store; host mode makes one without saving).</summary>
        public static VehicleService Current => current;

        public bool Saves => persistence != null;

        /// <summary>Server setting min_handling_level: nobody drives below it.</summary>
        public int MinHandlingLevel { get; set; } = 1;

        /// <summary>Server setting: above this many cars the log warns once (there is no hard limit).</summary>
        public int WarningCount { get; set; } = 150;

        public int Count => byId.Count;

        public IEnumerable<VehicleEntry> Entries => byId.Values;

        public static VehicleService Begin(IVehiclePersistence persistence, SavedVehicles loaded)
        {
            current = new VehicleService(persistence, loaded);
            return current;
        }

        public static void End()
        {
            current = null;
        }

        // ---------------------------------------------------------------- spawning

        /// <summary>Once the network runs: every stored car appears where it was parked.</summary>
        public void SpawnAll()
        {
            if (spawned)
            {
                return;
            }
            spawned = true;
            List<VehicleEntry> all = new List<VehicleEntry>(byId.Values);
            for (int i = 0; i < all.Count; i++)
            {
                if (AwayRule != null && AwayRule(all[i]))
                {
                    continue;
                }
                MoveToSafety(all[i]);
                Spawn(all[i]);
            }
            CoupleAgain();
            if (byId.Count > WarningCount)
            {
                Log("There are " + byId.Count + " cars, more than vehicle_warning_count (" + WarningCount + "). Parked cars are cheap, but check the frame time.");
            }
            if (all.Count > 0)
            {
                Log("Restored " + all.Count + " car(s) from the database.");
            }
        }

        /// <summary>A car that was stored in the water or inside something gets the nearest free parking place. True when it moved.</summary>
        public bool MoveToSafety(VehicleEntry entry, bool always = false)
        {
            SavedVehicle v = entry.saved;
            Vector3 at = new Vector3(v.x, v.y, v.z);
            if (!always && !World.Coast.SafeSpots.InWater(at) && !World.Coast.SafeSpots.Buried(at, v.yaw)
                || !PlaceFor(entry, at, out Vector3 spot, out float yaw))
            {
                return false;
            }
            v.x = spot.x;
            v.y = spot.y + 0.05f;
            v.z = spot.z;
            v.yaw = yaw;
            entry.dirty = true;
            Log("Car " + v.plate + " was moved to a parking place near where it was.");
            return true;
        }

        private bool PlaceTaken(Vector3 at, VehicleEntry except)
        {
            foreach (VehicleEntry e in byId.Values)
            {
                Vector3 p = e.net != null && e.net.IsSpawned ? e.net.transform.position : new Vector3(e.saved.x, e.saved.y, e.saved.z);
                if (e != except && (p.x - at.x) * (p.x - at.x) + (p.z - at.z) * (p.z - at.z) < 9f)
                {
                    return true;
                }
            }
            return false;
        }

        private void Spawn(VehicleEntry entry)
        {
            GameObject prefab = Resources.Load<GameObject>(PrefabResource);
            if (prefab == null)
            {
                throw new InvalidOperationException("Resources/" + PrefabResource + ".prefab is missing (run City/Vehicles/Build Vehicle Assets).");
            }
            SavedVehicle v = entry.saved;
            Vector3 position = new Vector3(v.x, v.y, v.z);
            GameObject car = UnityEngine.Object.Instantiate(prefab, position, Quaternion.Euler(0f, v.yaw, 0f));
            car.name = "Car " + v.plate;
            VehicleNet net = car.GetComponent<VehicleNet>();
            net.ServerId = v.id;
            net.ServerSetup(entry.modelIndex, v.paint, v.plate, v.locked, StatusOf(entry, VehicleConfig.MinLevel), v.missingParts, InteriorOf(entry), TuningOf(entry));
            car.GetComponent<NetworkObject>().Spawn(true);
            entry.net = net;
            byNetwork[net.NetworkObjectId] = entry;
        }

        /// <summary>Makes, stores and spawns a new car with a fresh plate, full energy and one key for the owner.</summary>
        public VehicleEntry Create(long ownerId, string citizen, int modelIndex, int paint, Vector3 position, float yaw, bool locked)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            modelIndex = Mathf.Clamp(modelIndex, 0, config.models.Length - 1);
            VehicleModelConfig model = config.models[modelIndex];
            SavedVehicle v = new SavedVehicle
            {
                id = nextVehicleId++, ownerAccountId = ownerId, ownerCitizen = citizen ?? string.Empty, model = model.id,
                plate = VehiclePlates.Next(random, plates), paint = Mathf.Clamp(paint, 0, VehiclePaints.Count - 1),
                x = position.x, y = position.y, z = position.z, yaw = yaw, fuel = model.UsesFuel ? model.fuel_litres : 0f,
                charge = model.UsesBattery ? model.battery_kwh : 0f, locked = locked, damage = VehicleParts.Full(), createdAt = DateTime.UtcNow
            };
            VehicleEntry entry = new VehicleEntry { saved = v, modelIndex = modelIndex };
            byId[v.id] = entry;
            persistence?.SaveVehicle(v.Copy(), null);
            if (ownerId != 0)
            {
                GiveKey(v.id, ownerId);
            }
            if (spawned || IsServerRunning())
            {
                spawned = true;
                Spawn(entry);
            }
            if (byId.Count == WarningCount + 1)
            {
                Log("There are now more than " + WarningCount + " cars (vehicle_warning_count).");
            }
            RaiseOwnedChanged(ownerId);
            return entry;
        }

        /// <summary>Takes a car out of the world for good (admin removecar). Riders are put beside it first.</summary>
        public void Remove(VehicleEntry entry)
        {
            if (entry.net != null && entry.net.IsSpawned)
            {
                Uncouple(entry);
                EjectAll(entry.net);
                byNetwork.Remove(entry.net.NetworkObjectId);
                entry.net.NetworkObject.Despawn(true);
            }
            byId.Remove(entry.saved.id);
            plates.Remove(entry.saved.plate);
            for (int i = keys.Count - 1; i >= 0; i--)
            {
                if (keys[i].vehicleId == entry.saved.id)
                {
                    persistence?.SaveKey(keys[i], true);
                    keys.RemoveAt(i);
                }
            }
            persistence?.DeleteVehicle(entry.saved.id);
            Removed?.Invoke(entry);
            RaiseOwnedChanged(entry.saved.ownerAccountId);
        }

        /// <summary>A car is gone for good: reports and adverts about it end.</summary>
        public static event System.Action<VehicleEntry> Removed;

        private static bool IsServerRunning()
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.IsServer && manager.IsListening;
        }

        // ---------------------------------------------------------------- lookups

        public VehicleEntry Find(VehicleNet net)
        {
            return net != null && byNetwork.TryGetValue(net.NetworkObjectId, out VehicleEntry entry) ? entry : null;
        }

        public VehicleEntry FindNetwork(ulong networkId)
        {
            return byNetwork.TryGetValue(networkId, out VehicleEntry entry) ? entry : null;
        }

        public VehicleEntry FindPlate(string plate)
        {
            string normal = VehiclePlates.Normalize(plate);
            foreach (VehicleEntry entry in byId.Values)
            {
                if (entry.saved.plate == normal)
                {
                    return entry;
                }
            }
            return null;
        }

        /// <summary>How many cars an owner has.</summary>
        public int CountOwned(long ownerId)
        {
            int n = 0;
            foreach (VehicleEntry entry in byId.Values)
            {
                if (entry.saved.ownerAccountId == ownerId)
                {
                    n++;
                }
            }
            return n;
        }

        /// <summary>The owner id of a connected player: the account id online, a negative session id in host mode (nothing saved).</summary>
        public static long OwnerIdOf(ulong clientId)
        {
            CharacterEntry entry = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            if (entry != null && entry.accountId > 0)
            {
                return entry.accountId;
            }
            return -(long)(clientId + 1);
        }

        private static string CitizenOf(ulong clientId)
        {
            CharacterEntry entry = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            return entry != null ? entry.record.citizenNumber ?? string.Empty : string.Empty;
        }

        private static string NameOf(ulong clientId)
        {
            CharacterEntry entry = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            return entry != null && !string.IsNullOrEmpty(entry.username) ? entry.username : "player " + clientId;
        }

        // ---------------------------------------------------------------- keys

        /// <summary>Rules of others about who has the key of a car or may start it (person, car). Null = the normal rule. Set by the daily life service.</summary>
        public static Func<long, VehicleEntry, bool?> KeyRule { get; set; }
        public static Func<long, VehicleEntry, bool?> StartRule { get; set; }

        /// <summary>Why somebody cannot get in or out by themselves (handcuffs), or null.</summary>
        public static Func<ulong, string> HandsRule { get; set; }

        public bool HasKey(long holderId, long vehicleId)
        {
            if (KeyRule != null && byId.TryGetValue(vehicleId, out VehicleEntry car) && KeyRule(holderId, car) is bool has)
            {
                return has;
            }
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].vehicleId == vehicleId && keys[i].holderAccountId == holderId)
                {
                    return true;
                }
            }
            return false;
        }

        public int KeyCount(long vehicleId)
        {
            int n = 0;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].vehicleId == vehicleId)
                {
                    n++;
                }
            }
            return n;
        }

        /// <summary>One key per car: giving a key to a new holder takes it from the old one.</summary>
        public void GiveKey(long vehicleId, long holderId)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].vehicleId == vehicleId)
                {
                    keys[i].holderAccountId = holderId;
                    persistence?.SaveKey(keys[i], false);
                    return;
                }
            }
            SavedVehicleKey key = new SavedVehicleKey { id = nextKeyId++, vehicleId = vehicleId, holderAccountId = holderId };
            keys.Add(key);
            persistence?.SaveKey(key, false);
        }

        // ---------------------------------------------------------------- getting in and out

        /// <summary>The enter key on a car. Returns null when the player sits down, otherwise why not.</summary>
        public string TryEnter(VehicleNet net, ulong clientId, int requestedLevel)
        {
            return TryEnter(net, clientId, requestedLevel, false);
        }

        /// <summary>
        /// Somebody at a car who does not want a seat now: a mechanic at work, or a customer beside a car that is for sale. An answer (also an empty one)
        /// means that something else happened; null lets them get in.
        /// </summary>
        public static System.Func<ulong, VehicleEntry, string> EnterInstead;

        private readonly Dictionary<ulong, int> askedLevels = new Dictionary<ulong, int>();

        /// <param name="anyway">They chose to get in: nothing else happens, and the level they drive at is the one they asked for last.</param>
        public string TryEnter(VehicleNet net, ulong clientId, int requestedLevel, bool anyway)
        {
            if (anyway)
            {
                requestedLevel = askedLevels.TryGetValue(clientId, out int asked) ? asked : requestedLevel;
            }
            askedLevels[clientId] = requestedLevel;
            VehicleEntry entry = Find(net);
            if (entry == null || !ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                return "Not now.";
            }
            CharacterEntry character = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            if (character != null && character.Mode != CharacterMode.Playing)
            {
                return "Make your character first.";
            }
            if (PlayerHealth.IsCollapsed(clientId))
            {
                return "Not now.";
            }
            string hands = HandsRule?.Invoke(clientId);
            if (hands != null)
            {
                return hands;
            }
            if (SeatOf(clientId, out _) >= 0)
            {
                return "You are already in a car.";
            }
            if (player.GetComponent<PlayerController>().Mount != null)
            {
                return "Not now.";
            }
            if (!ServerChecks.CanReach(clientId, net.Box, EnterReach))
            {
                return "That car is too far away.";
            }
            if (net.Authority.State.tumbling)
            {
                return "Push the car back onto its wheels first.";
            }
            if (net.IsTowed)
            {
                return "It hangs on a tow truck.";
            }
            if (net.Model.IsTrailer)
            {
                return "Nobody can sit in a trailer. Its doors are at the back.";
            }
            string instead = anyway ? null : EnterInstead?.Invoke(clientId, entry);
            if (instead != null)
            {
                return instead;
            }
            long ownerId = OwnerIdOf(clientId);
            if (TestCar != null && TestCar(entry) && !HasKey(ownerId, entry.saved.id))
            {
                return "This car is used for a driving test.";
            }
            if (net.Locked)
            {
                if (!HasKey(ownerId, entry.saved.id))
                {
                    return "The car is locked.";
                }
                // The key opens it.
                SetLocked(entry, false);
            }
            Vector3 local = net.transform.InverseTransformPoint(player.transform.position);
            bool test = TestCar != null && TestCar(entry);
            int seat = test ? (net.Seats[0] == VehicleSeats.Empty ? 0 : -1) : net.Layout.NearestFreeSeat(local, net.Seats);
            if (seat < 0)
            {
                return "There is no free seat.";
            }
            string unfit = seat == 0 ? DriverRule?.Invoke(clientId) : null;
            if (unfit != null)
            {
                return unfit;
            }
            PlayerPose pose = player.GetComponent<PlayerPose>();
            if (pose != null)
            {
                pose.ServerStand();
            }
            VehicleSeats seats = net.Seats;
            seats[seat] = clientId;
            if (seat <= 1)
            {
                // Like opening the door: the screens come on for a moment.
                entry.power.Wake(VehicleConfigStore.Current.cabin.screens_stay_on_seconds);
            }
            if (seat == 0)
            {
                SetDriverLevel(net, requestedLevel, false);
            }
            net.ServerSetSeats(seats);
            return null;
        }

        /// <summary>Gets a player out. <paramref name="force"/>: logging out or an admin, which never fails.</summary>
        public string TryExit(VehicleNet net, ulong clientId, bool force)
        {
            VehicleEntry entry = Find(net);
            if (entry == null)
            {
                return null;
            }
            int seat = net.Seats.SeatOf(clientId);
            if (seat < 0)
            {
                return force ? null : "You are not in this car.";
            }
            string hands = force ? null : HandsRule?.Invoke(clientId);
            if (hands != null)
            {
                return hands;
            }
            if (!force && net.Cabin.Resting(seat))
            {
                // Out of bed first: back on the seat.
                return TryCabin(net, clientId, CabinAction.Bunk, 0);
            }
            float kmh = net.Authority.State.SpeedKmh;
            ExitKind kind = force ? ExitKind.Normal : CabinRules.Exit(kmh, net.Cabin.Belted(seat));
            bool jumping = kind == ExitKind.Jump;
            if (kind == ExitKind.Unbuckle)
            {
                return "Unbuckle first (B).";
            }
            Vector2 carVelocity = net.Authority.State.velocity;
            bool found = FindExitSpot(net, seat, out Vector3 spot);
            if (!found && !force)
            {
                return "There is no room to get out here.";
            }
            if (ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                PlayerController controller = player.GetComponent<PlayerController>();
                // Moved out first (a placement), then unmounted: nobody ever stands inside the car.
                controller.ServerTeleport(spot, net.transform.eulerAngles.y);
            }
            VehicleSeats seats = net.Seats;
            seats[seat] = VehicleSeats.Empty;
            net.ServerSetSeats(seats);
            if (seat == 0)
            {
                net.ServerSetLamps((ushort)(net.Lamps & ~(VehicleLamps.Horn | VehicleLamps.AnySiren)));
            }
            LeftSeat(net, seat);
            if (seats.Count == 0)
            {
                // Left as it is (engine, handbrake and all): save now.
                Save(entry);
            }
            return jumping ? JumpOut(clientId, kmh, carVelocity) : null;
        }

        /// <summary>A free spot beside the seat's door, else the other side, behind, in front; above the car as the last resort.</summary>
        private static bool FindExitSpot(VehicleNet net, int seat, out Vector3 spot)
        {
            Vector3 origin = Footprint(net, out Quaternion heading);
            VehicleModelConfig model = net.Model;
            Vector3 door = net.Layout.exit[seat];
            Vector3[] tries =
            {
                door, new Vector3(-door.x, 0f, door.z), new Vector3(0f, 0f, -model.length * 0.5f - 0.8f), new Vector3(0f, 0f, model.length * 0.5f + 0.8f)
            };
            for (int i = 0; i < tries.Length; i++)
            {
                Vector3 p = origin + heading * tries[i];
                if (SwimSpot(p, out spot))
                {
                    return true;
                }
                if (Free(p, out Vector3 ground))
                {
                    spot = ground;
                    return true;
                }
            }
            spot = origin + Vector3.up * (Mathf.Max(model.height, model.width) + 0.2f);
            return false;
        }

        private static bool Free(Vector3 point, out Vector3 ground)
        {
            ground = point;
            if (!Physics.Raycast(point + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 2.6f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }
            ground = hit.point + Vector3.up * 0.05f;
            return !Physics.CheckCapsule(ground + Vector3.up * 0.45f, ground + Vector3.up * 1.45f, 0.33f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
        }

        private void EjectAll(VehicleNet net)
        {
            EjectCargo(net);
            VehicleSeats seats = net.Seats;
            for (int i = 0; i < VehicleSeats.Max; i++)
            {
                if (seats[i] != VehicleSeats.Empty)
                {
                    TryExit(net, seats[i], true);
                }
            }
        }

        /// <summary>The seat a player sits in (and the car), or -1.</summary>
        public int SeatOf(ulong clientId, out VehicleEntry entry)
        {
            foreach (VehicleEntry e in byNetwork.Values)
            {
                if (e.net != null && e.net.IsSpawned)
                {
                    int seat = e.net.Seats.SeatOf(clientId);
                    if (seat >= 0)
                    {
                        entry = e;
                        return seat;
                    }
                }
            }
            entry = null;
            return -1;
        }

        /// <summary>A player logs out or loses the connection while in a car: out of the seat at once, and the car is saved.</summary>
        public void PlayerLeft(ulong clientId)
        {
            LeaveCargo(clientId);
            int seat = SeatOf(clientId, out VehicleEntry entry);
            if (seat < 0)
            {
                return;
            }
            VehicleSeats seats = entry.net.Seats;
            seats[seat] = VehicleSeats.Empty;
            entry.net.ServerSetSeats(seats);
            LeftSeat(entry.net, seat);
            Save(entry);
        }

        // ---------------------------------------------------------------- lock and handling level

        public string TryToggleLock(VehicleNet net, ulong clientId)
        {
            VehicleEntry entry = Find(net);
            if (entry == null)
            {
                return null;
            }
            if (!HasKey(OwnerIdOf(clientId), entry.saved.id))
            {
                return "You do not have the key of this car.";
            }
            bool inside = net.Seats.SeatOf(clientId) >= 0;
            if (!inside && !ServerChecks.IsNearFlat(clientId, net.transform.position, LockReach))
            {
                return "Too far away for the key.";
            }
            SetLocked(entry, !net.Locked);
            return net.Locked ? "Locked " + entry.saved.plate + "." : "Unlocked " + entry.saved.plate + ".";
        }

        public void SetLocked(VehicleEntry entry, bool value)
        {
            entry.saved.locked = value;
            entry.net?.ServerSetLocked(value);
            Save(entry);
        }

        public void SetDriverLevel(VehicleNet net, int requested)
        {
            SetDriverLevel(net, requested, true);
        }

        private void SetDriverLevel(VehicleNet net, int requested, bool apply)
        {
            VehicleEntry entry = Find(net);
            if (entry == null)
            {
                return;
            }
            int level = Mathf.Clamp(Mathf.Max(requested, MinHandlingLevel), VehicleConfig.MinLevel, VehicleConfig.MaxLevel);
            entry.net.ServerSetStatus(StatusOf(entry, level));
        }

        public void OnDriverChanged(VehicleNet net)
        {
            VehicleEntry entry = Find(net);
            if (entry != null)
            {
                entry.dirty = true;
            }
        }

        /// <summary>The lowest level everybody must drive at changed (server setting): drivers move up at once.</summary>
        public void ApplyMinimumLevel(int level)
        {
            MinHandlingLevel = Mathf.Clamp(level, VehicleConfig.MinLevel, VehicleConfig.MaxLevel);
            foreach (VehicleEntry entry in byNetwork.Values)
            {
                if (entry.net != null && entry.net.Status.level < MinHandlingLevel)
                {
                    entry.net.ServerSetStatus(StatusOf(entry, MinHandlingLevel));
                }
            }
        }

        // ---------------------------------------------------------------- saving

        /// <summary>Stores a car as it is now (position from the server's own simulation).</summary>
        public void Save(VehicleEntry entry, Economy.MoneyMove money = null)
        {
            CaptureState(entry);
            entry.dirty = false;
            persistence?.SaveVehicle(entry.saved.Copy(), money);
            // A truck and its trailer are always stored together, whichever of the two asked for it, so they are found together.
            VehicleEntry other = entry.net != null && entry.net.IsSpawned && entry.net.Haul.partner != 0 ? Find(entry.net.Partner) : null;
            if (other != null)
            {
                CaptureState(other);
                other.dirty = false;
                persistence?.SaveVehicle(other.saved.Copy(), null);
            }
        }

        private static void CaptureState(VehicleEntry entry)
        {
            if (entry.net == null || !entry.net.IsSpawned || entry.net.Authority == null)
            {
                return;
            }
            VehicleState s = entry.net.Authority.State;
            // A car on its roof is stored where it stands on its wheels again after a restart.
            Vector3 place = s.tumbling ? Footprint(entry.net, out _) : s.position;
            entry.saved.x = place.x;
            entry.saved.y = place.y;
            entry.saved.z = place.z;
            entry.saved.yaw = s.yaw;
        }

        /// <summary>Every minute and at shutdown: every car that moved or changed. Returns how many were saved.</summary>
        public int SaveAll(bool everything)
        {
            int saved = 0;
            foreach (VehicleEntry entry in byId.Values)
            {
                bool moving = entry.net != null && entry.net.IsSpawned && (entry.net.Seats.Count > 0 || entry.net.Authority.State.velocity.sqrMagnitude > 0.0001f);
                if (everything || entry.dirty || moving)
                {
                    Save(entry);
                    saved++;
                }
            }
            return saved;
        }

        private static void Log(string line)
        {
            if (Logged != null)
            {
                Logged("[Vehicles] " + line);
            }
            else
            {
                Debug.Log("[Vehicles] " + line);
            }
        }

        private static int ModelIndexOf(string id)
        {
            int index = VehicleConfigStore.Current.ModelIndex(id);
            return index >= 0 ? index : 0;
        }
    }
}
