using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Core;
using CityGame.Economy;
using CityGame.Network;
using CityGame.Phones;
using CityGame.Player;
using CityGame.Player.Movement;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Health
{
    /// <summary>
    /// On the player prefab. The server keeps the health, hurts, heals and lets a player collapse: out of the car, all cash on the ground.
    /// What a hit leaves behind and who helps somebody on the ground is decided by the medical part of the game; without it a player is up again after a
    /// few seconds at the arrival area. The owner only gets the number to show.
    /// </summary>
    public sealed class PlayerHealth : NetworkBehaviour
    {
        private const float TickSeconds = 0.25f;

        private static readonly Dictionary<ulong, PlayerHealth> Server = new Dictionary<ulong, PlayerHealth>();
        private static PlayerHealth local;

        /// <summary>Health rounded up in the low byte (0 = collapsed), the maximum in the high byte.</summary>
        private readonly NetworkVariable<ushort> shown = new NetworkVariable<ushort>(0, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

        /// <summary>Strength left for swimming in percent, 255 when it does not matter now.</summary>
        private readonly NetworkVariable<byte> breathShown = new NetworkVariable<byte>(NoBreath, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private const byte NoBreath = 255;

        private readonly Breath breath = new Breath();
        private bool warned;
        private HealthState state;
        private PlayerController controller;
        private float nextTick;

        /// <summary>Online server: the stored health of a returning player. Null in host mode (everybody starts healthy).</summary>
        public static Func<ulong, float> SavedHealth { get; set; }

        /// <summary>Server: something worth a line in the log.</summary>
        public static event Action<string> Logged;

        public static PlayerHealth Local => local;

        /// <summary>The own player lies on the ground: no walking, no interacting, no phone.</summary>
        public static bool LocalCollapsed => local != null && local.Max > 0 && local.Current == 0;

        public int Current => shown.Value & 0xFF;

        public int Max => shown.Value >> 8;

        /// <summary>0..1, or -1 when somebody is rested and dry.</summary>
        public float ShownBreath => breathShown.Value == NoBreath ? -1f : breathShown.Value / 100f;

        /// <summary>Server only.</summary>
        public Breath Breath => breath;

        /// <summary>Server only (null elsewhere).</summary>
        public HealthState State => state;

        private static HealthConfig Config => PlayerConfigStore.Current.health;

        public override void OnNetworkSpawn()
        {
            controller = GetComponent<PlayerController>();
            if (IsServer)
            {
                state = new HealthState(Config, SavedHealth != null ? SavedHealth(OwnerClientId) : Config.max_health);
                Server[OwnerClientId] = this;
                controller.Authority.Landed += OnLanded;
                Show();
            }
            if (IsOwner)
            {
                local = this;
                if (!HeadlessMode.Active)
                {
                    gameObject.AddComponent<HealthHud>();
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && Server.TryGetValue(OwnerClientId, out PlayerHealth registered) && registered == this)
            {
                Server.Remove(OwnerClientId);
                controller.Authority.Landed -= OnLanded;
            }
            if (local == this)
            {
                local = null;
            }
        }

        // ---------------------------------------------------------------- server

        public static bool TryGet(ulong clientId, out PlayerHealth health)
        {
            return Server.TryGetValue(clientId, out health) && health != null;
        }

        public static bool IsCollapsed(ulong clientId)
        {
            return TryGet(clientId, out PlayerHealth health) && health.state.Collapsed;
        }

        /// <summary>Server: hurts a player. Nothing happens to somebody who is still making a character.</summary>
        public static void Hurt(ulong clientId, float amount, string cause)
        {
            if (!(amount > 0f) || !TryGet(clientId, out PlayerHealth health) || !health.InWorld || health.state.Collapsed)
            {
                return;
            }
            Medical.MedicalWorld medical = Life.LifeWorld.Exists ? Life.LifeWorld.Current.Medical : null;
            amount = medical != null ? medical.Soften(clientId, amount, cause, health.state.Value) : amount;
            if (amount > 0f)
            {
                medical?.Hurt(clientId, amount, cause);
                health.After(health.state.Damage(amount), cause);
            }
        }

        /// <summary>Server: the health of a player, 0 for somebody on the ground or not here.</summary>
        public static float ValueOf(ulong clientId)
        {
            return TryGet(clientId, out PlayerHealth health) ? health.state.Value : 0f;
        }

        /// <summary>Server: somebody on the ground is helped up, or somebody gets at least this much health.</summary>
        public static void Raise(ulong clientId, float value)
        {
            if (!TryGet(clientId, out PlayerHealth health))
            {
                return;
            }
            if (health.state.Collapsed)
            {
                health.state.GetUp(Config, value);
                health.breath.Catch(1f);
                health.controller.Authority.Frozen = false;
            }
            else if (value > health.state.Value)
            {
                health.state.Set(Config, value);
            }
            health.Show();
        }

        /// <summary>Server, for admins: sets the health; 0 or less lets the player collapse. False when that is not possible now.</summary>
        public bool ServerSet(float value, string cause)
        {
            if (!InWorld || state.Collapsed)
            {
                return false;
            }
            After(state.Set(Config, value), cause);
            return true;
        }

        /// <summary>
        /// What to save for a player. Leaving while on the ground is no way out: that player is saved as already up again, at the arrival
        /// area. Returns -1 (leave the stored health alone) for somebody without health here.
        /// </summary>
        public static float ForSaving(ulong clientId, ref Vector3 position, ref float yaw)
        {
            if (!TryGet(clientId, out PlayerHealth health))
            {
                return -1f;
            }
            if (!health.state.Collapsed)
            {
                return health.state.Value;
            }
            if (health.state.Waits && Life.LifeWorld.Exists && Life.LifeWorld.Current.Medical.SavedPlace(out position, out yaw))
            {
                return Life.LifeWorld.Current.config.medical.hospital_health;
            }
            CharacterService.Current.ArrivalSpot(clientId, out position, out yaw);
            return Config.respawn_health;
        }

        private bool InWorld
        {
            get
            {
                CharacterEntry character = CharacterService.Exists ? CharacterService.Current.Find(OwnerClientId) : null;
                return character == null || character.inWorld;
            }
        }

        private void Update()
        {
            if (state == null || !IsSpawned || !IsServer || Time.unscaledTime < nextTick)
            {
                return;
            }
            float seconds = Mathf.Min(1f, Time.unscaledTime - nextTick + TickSeconds);
            nextTick = Time.unscaledTime + TickSeconds;
            float cap = Life.LifeWorld.Exists ? Life.LifeWorld.Current.Medical.HealthCap(OwnerClientId) : float.MaxValue;
            if (state.Tick(Config, seconds, Nutrition.IsFed(OwnerClientId), cap))
            {
                CharacterService.Current.ArrivalSpot(OwnerClientId, out Vector3 spot, out float yaw);
                state.GetUp(Config);
                breath.Catch(1f);
                controller.Authority.Frozen = false;
                controller.ServerTeleport(spot, yaw);
            }
            Swim(seconds);
            Show();
        }

        /// <summary>In deep water, or in a car that went under.</summary>
        private void Swim(float seconds)
        {
            float water = World.MapLayout.WaterLevel;
            bool rides = controller.Mount != null;
            float feet = rides ? controller.Mount.SeatPosition.y - 0.4f : controller.Authority.State.position.y;
            bool under = SwimRules.HeadUnder(feet, water);
            float hurt = state.Collapsed ? 0f : breath.Tick(Config, seconds, !rides && SwimRules.Swimming(feet, water), under);
            if (breath.Left <= 0.25f && !warned)
            {
                warned = true;
                PlayerMessages.Send(OwnerClientId, "You are getting tired. Get out of the water!");
            }
            warned &= breath.Left < 0.6f;
            byte wanted = breath.InWater || breath.Left < 1f ? (byte)Mathf.CeilToInt(breath.Left * 100f) : NoBreath;
            if (breathShown.Value != wanted)
            {
                breathShown.Value = wanted;
            }
            if (hurt > 0f)
            {
                Hurt(OwnerClientId, hurt, "drowning");
            }
        }

        private void OnLanded(float metres)
        {
            Hurt(OwnerClientId, HealthRules.Fall(Config, metres), "a fall");
        }

        private void After(bool collapsed, string cause)
        {
            if (collapsed)
            {
                Collapse(cause);
            }
            Show();
        }

        private void Collapse(string cause)
        {
            if (VehicleService.Exists)
            {
                VehicleService.Current.LeaveCargo(OwnerClientId);
            }
            if (VehicleService.Exists && VehicleService.Current.SeatOf(OwnerClientId, out VehicleEntry car) >= 0)
            {
                VehicleService.Current.TryExit(car.net, OwnerClientId, true);
            }
            if (Life.LifeWorld.Exists)
            {
                Life.LifeWorld.Current.GetOff(OwnerClientId);
            }
            controller.Authority.Frozen = true;
            bool safe = false;
            state.Waits = Life.LifeWorld.Exists && Life.LifeWorld.Current.Medical.Falls(OwnerClientId, cause, out safe);
            if (safe)
            {
                // Somebody who is new only gets wet: no money is lost.
                Logged?.Invoke(PlayerAccounts.DisplayName(OwnerClientId) + " collapsed (" + cause + "), new here.");
                return;
            }
            string account = Wallets.PlayerAccount(OwnerClientId);
            long cash = Wallets.Service.GetCash(account);
            bool dropped = cash > 0 && CashPickup.Drop(account, cash, DryPlace(controller.Authority.State.position));
            Logged?.Invoke(PlayerAccounts.DisplayName(OwnerClientId) + " collapsed (" + cause + ")" + (dropped ? " and dropped " + Money.Format(cash) + "." : "."));
        }

        /// <summary>Money that somebody lost in the water washes ashore.</summary>
        private static Vector3 DryPlace(Vector3 place)
        {
            return World.Coast.SafeSpots.InWater(place) && World.Coast.SafeSpots.ForThing(place, out Vector3 shore) ? shore : place;
        }

        private void Show()
        {
            int max = Mathf.CeilToInt(Config.max_health);
            int value = state.Collapsed ? 0 : Mathf.Clamp(Mathf.CeilToInt(state.Value), 1, max);
            ushort packed = (ushort)(max << 8 | value);
            if (shown.Value != packed)
            {
                shown.Value = packed;
            }
        }
    }
}
