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
            LeftBody left = new LeftBody { id = nextId++, body = looks.PackBody(), outfit = looks.PackOutfit(), width = looks.width, position = position, yaw = yaw };
            SavedApartment home = HomeService.Current.OfOwner(owner);
            if (home != null && FlatRooms.At(position) == home.number && FlatRooms.InBed(home.number, out Vector3 bed, out float bedYaw))
            {
                left.position = bed;
                left.yaw = bedYaw;
                left.lying = true;
            }
            notes.Add(new Note { id = left.id, owner = owner, until = Time.unscaledTime + seconds });
            bodies.Add(left);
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
            model.Show(CharacterLooks.Unpack(left.body, left.outfit, 0, left.width), true);
            return model;
        }
    }
}
