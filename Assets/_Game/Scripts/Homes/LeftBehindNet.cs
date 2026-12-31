using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Core;
using CityGame.Health;
using CityGame.Player;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Homes
{
    /// <summary>The body of somebody who logged out. Nobody can hurt it or walk against it.</summary>
    public struct LeftBody : INetworkSerializable, IEquatable<LeftBody>
    {
        public uint id;
        public ulong body;
        public ulong outfit;
        public byte width;
        public WornClothes clothes;
        public Vector3 position;
        public float yaw;

        /// <summary>In the own bed, else standing where they were.</summary>
        public bool lying;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref id);
            serializer.SerializeValue(ref body);
            serializer.SerializeValue(ref outfit);
            serializer.SerializeValue(ref width);
            serializer.SerializeValue(ref clothes.first);
            serializer.SerializeValue(ref clothes.second);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref lying);
        }

        public bool Equals(LeftBody other)
        {
            return id == other.id;
        }
    }

    /// <summary>
    /// Who logs out stays visible for a while (15 minutes) and is then safe at home in bed. The body is only something to look at: the server keeps
    /// the list, every client draws the ones that are near. Coming back ends it at once. Where somebody comes back is decided at login (ServerHost.Homes).
    /// </summary>
    public sealed class LeftBehindNet : NetworkBehaviour
    {
        private const float CheckSeconds = 0.5f;
        private const float ShowMetres = 60f;
        private const float HideMetres = 70f;

        /// <summary>More than this many are not kept; the oldest goes home early.</summary>
        private const int Most = 64;

        private struct Note
        {
            public uint id;
            public long owner;
            public float until;

            /// <summary>Knocked out: until when, and how the body was before that.</summary>
            public float outUntil;
            public LeftBody stood;
        }

        private readonly NetworkList<LeftBody> bodies = new NetworkList<LeftBody>();
        private readonly List<Note> notes = new List<Note>();
        private readonly Dictionary<uint, CharacterModel> models = new Dictionary<uint, CharacterModel>();
        private readonly List<uint> gone = new List<uint>();
        private uint nextId = 1;
        private float nextCheck;

        public static LeftBehindNet Instance { get; private set; }

        public int Count => bodies.Count;

        /// <summary>How many are drawn now (for the tests).</summary>
        public int Drawn => models.Count;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                PlayerController.ServerLeaving += OnLeaving;
            }
        }

        public override void OnNetworkDespawn()
        {
            PlayerController.ServerLeaving -= OnLeaving;
            foreach (CharacterModel model in models.Values)
            {
                if (model != null)
                {
                    Destroy(model.gameObject);
                }
            }
            models.Clear();
            notes.Clear();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnLeaving(ulong clientId, Vector3 position, float yaw)
        {
            CharacterEntry character = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            if (character == null || !character.inWorld || PlayerHealth.IsCollapsed(clientId) || !IsSpawned || NetworkManager.ShutdownInProgress || clientId == NetworkManager.LocalClientId)
            {
                return;
            }
            Leave(HomeService.Current.OwnerOf(clientId), character.record.looks, position, yaw, CharacterSettings.Current.stay_after_logout_minutes * 60f);
        }

        /// <summary>Server: puts a body where somebody left. In the own apartment it lies in bed.</summary>
        public void Leave(long owner, CharacterLooks looks, Vector3 position, float yaw, float seconds)
        {
            Remove(owner);
            if (seconds <= 0f)
            {
                return;
            }
            if (bodies.Count >= Most)
            {
                RemoveAt(0);
            }
            LeftBody left = new LeftBody { id = nextId++, body = looks.PackBody(), outfit = looks.PackOutfit(), width = looks.width, clothes = looks.clothes, position = position, yaw = yaw };
            SavedApartment home = HomeService.Current.OfOwner(owner);
            if (home != null && FlatRooms.At(position) == home.number && FlatRooms.InBed(home.number, out Vector3 bed, out float bedYaw))
            {
                left.position = bed;
                left.yaw = bedYaw;
                left.lying = true;
            }
            if (!left.lying && Life.LifeWorld.Exists && World.Interiors.HospitalPlaces.Exists && Life.LifeWorld.Current.Medical.LeavesInBed(owner, out Vector3 sickbed, out float sickYaw))
            {
                // The feet are at the zero of the model, the middle of the body at the middle of the bed.
                left.position = sickbed + Quaternion.Euler(0f, sickYaw, 0f) * new Vector3(0f, LyingHeight, 0.85f);
                left.yaw = sickYaw;
                left.lying = true;
            }
            notes.Add(new Note { id = left.id, owner = owner, until = Time.unscaledTime + seconds });
            bodies.Add(left);
        }

        // ---------------------------------------------------------------- knocked out

        /// <summary>Half a body: this high the middle is while somebody lies on their back.</summary>
        private const float LyingHeight = 0.13f;
        private const float HitKmh = 15f;

        /// <summary>Server: a player strikes or shoots along their own view. A body can be knocked out, never more than that.</summary>
        public bool KnockOut(ulong clientId, float range, float seconds)
        {
            int best = -1;
            float nearest = range;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (!bodies[i].lying)
                {
                    float t = Life.LifeAim.BodyAlong(clientId, bodies[i].position, nearest);
                    if (t >= 0f)
                    {
                        nearest = t;
                        best = i;
                    }
                }
            }
            if (best < 0)
            {
                return false;
            }
            Fall(best, seconds, false);
            return true;
        }

        private void Fall(int index, float seconds, bool byCar)
        {
            Note note = notes[index];
            note.stood = bodies[index];
            note.outUntil = Time.unscaledTime + seconds;
            LeftBody down = bodies[index];
            down.id = nextId++;
            down.position += Vector3.up * LyingHeight;
            down.lying = true;
            note.id = down.id;
            notes[index] = note;
            bodies[index] = down;
            if (Life.LifeWorld.Exists)
            {
                Life.LifeWorld.Current.Medical.WasKnockedOut(note.owner, byCar);
            }
        }

        /// <summary>Back on their feet after a while, and struck by cars that pass through them.</summary>
        private void Knocks()
        {
            for (int i = 0; i < notes.Count; i++)
            {
                Note note = notes[i];
                if (note.outUntil > 0f && Time.unscaledTime >= note.outUntil)
                {
                    note.outUntil = 0f;
                    LeftBody up = note.stood;
                    up.id = nextId++;
                    note.id = up.id;
                    notes[i] = note;
                    bodies[i] = up;
                }
                else if (note.outUntil <= 0f && !bodies[i].lying && HitByCar(bodies[i].position))
                {
                    Fall(i, Life.LifeWorld.Exists ? Life.LifeWorld.Current.Medical.Rules.absent_knockout_seconds : 60f, true);
                }
            }
        }

        private static bool HitByCar(Vector3 at)
        {
            if (!Vehicles.VehicleService.Exists)
            {
                return false;
            }
            foreach (Vehicles.VehicleEntry car in Vehicles.VehicleService.Current.Entries)
            {
                if (car.net == null || !car.net.IsSpawned || car.net.Authority == null || car.net.Authority.State.SpeedKmh < HitKmh)
                {
                    continue;
                }
                // The way the car went since the last look.
                Vector3 now = car.net.transform.position;
                Vector3 way = car.net.transform.forward * (car.net.Authority.State.SpeedKmh / 3.6f * CheckSeconds);
                Vector3 to = at - (now - way);
                float along = Mathf.Clamp01(Vector3.Dot(to, way) / Mathf.Max(0.01f, way.sqrMagnitude));
                Vector3 off = to - way * along;
                if (Mathf.Abs(off.y) < 2f && off.x * off.x + off.z * off.z < 1.7f)
                {
                    return true;
                }
            }
            return false;
        }

        private void Remove(long owner)
        {
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                if (notes[i].owner == owner)
                {
                    RemoveAt(i);
                }
            }
        }

        private void RemoveAt(int index)
        {
            notes.RemoveAt(index);
            bodies.RemoveAt(index);
        }

        private void Update()
        {
            if (!IsSpawned || Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            if (IsServer && notes.Count > 0)
            {
                Sweep();
                Knocks();
            }
            if (IsClient && !HeadlessMode.Active)
            {
                Draw();
            }
        }

        /// <summary>Server: the time is over, or the player is back.</summary>
        private void Sweep()
        {
            var clients = NetworkManager.ConnectedClientsList;
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                bool over = Time.unscaledTime >= notes[i].until;
                for (int c = 0; c < clients.Count && !over; c++)
                {
                    over = clients[c].PlayerObject != null && HomeService.Current.OwnerOf(clients[c].ClientId) == notes[i].owner;
                }
                if (over)
                {
                    RemoveAt(i);
                }
            }
        }

        private void Draw()
        {
            Camera eye = Camera.main;
            if (eye == null)
            {
                return;
            }
            gone.Clear();
            foreach (uint id in models.Keys)
            {
                gone.Add(id);
            }
            for (int i = 0; i < bodies.Count; i++)
            {
                LeftBody left = bodies[i];
                bool drawn = models.ContainsKey(left.id);
                float metres = drawn ? HideMetres : ShowMetres;
                if ((left.position - eye.transform.position).sqrMagnitude > metres * metres)
                {
                    continue;
                }
                gone.Remove(left.id);
                if (!drawn)
                {
                    models.Add(left.id, Make(left));
                }
            }
            for (int i = 0; i < gone.Count; i++)
            {
                if (models[gone[i]] != null)
                {
                    Destroy(models[gone[i]].gameObject);
                }
                models.Remove(gone[i]);
            }
        }

        private CharacterModel Make(LeftBody left)
        {
            CharacterModel model = CharacterModel.Create(transform, gameObject.layer);
            model.transform.SetPositionAndRotation(left.position, left.lying ? Quaternion.Euler(0f, left.yaw, 0f) * Quaternion.Euler(-90f, 0f, 0f) : Quaternion.Euler(0f, left.yaw, 0f));
            CharacterLooks looks = CharacterLooks.Unpack(left.body, left.outfit, 0, left.width);
            looks.clothes = left.clothes;
            model.Show(looks, true);
            return model;
        }
    }
}
