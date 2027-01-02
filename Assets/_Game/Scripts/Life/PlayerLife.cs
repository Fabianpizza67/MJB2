using CityGame.Characters;
using CityGame.Core;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>On the player prefab: what others see of somebody's daily life (what is in the hand, hands up, handcuffs, a crate, work clothes). The server writes it.</summary>
    public sealed class PlayerLife : NetworkBehaviour
    {
        private readonly NetworkVariable<LifeStatus> status = new NetworkVariable<LifeStatus>();

        private PlayerController controller;
        private PlayerCharacter character;
        private EscortMount escort;
        private HeldModel held;
        private Medical.BedMount bed;
        private RideMount ride;
        private Medical.Scene.WoundModel wounds;

        public static PlayerLife Local { get; private set; }

        public LifeStatus Status => status.Value;

        public override void OnNetworkSpawn()
        {
            controller = GetComponent<PlayerController>();
            character = GetComponent<PlayerCharacter>();
            status.OnValueChanged += OnStatus;
            if (IsOwner)
            {
                Local = this;
                if (!HeadlessMode.Active)
                {
                    gameObject.AddComponent<UI.LifeControls>();
                    gameObject.AddComponent<UI.LifeHud>();
                    gameObject.AddComponent<Tv.UI.TvSignHud>();
                    gameObject.AddComponent<Medical.UI.Senses>();
                    gameObject.AddComponent<Medical.UI.DownScreen>();
                }
            }
            Apply(default, status.Value);
        }

        public override void OnNetworkDespawn()
        {
            status.OnValueChanged -= OnStatus;
            EndEscort();
            EndBed();
            EndRide();
            if (Local == this)
            {
                Local = null;
            }
        }

        /// <summary>Server only.</summary>
        public void ServerShow(LifeStatus next)
        {
            if (!next.Equals(status.Value))
            {
                status.Value = next;
            }
        }

        private void OnStatus(LifeStatus before, LifeStatus after)
        {
            Apply(before, after);
        }

        private void Apply(LifeStatus before, LifeStatus after)
        {
            if (IsServer || IsOwner)
            {
                controller.Pace = after.Pace;
            }
            if (before.uniform != after.uniform)
            {
                character.ShowUniform(after.uniform);
            }
            if (!HeadlessMode.Active)
            {
                if (held == null)
                {
                    held = new HeldModel(this, character);
                }
                held.Show(after);
                if (wounds == null && after.wounds != 0)
                {
                    wounds = new Medical.Scene.WoundModel(character);
                }
                wounds?.Show(after.wounds);
                if (after.action != before.action)
                {
                    held.Act();
                }
                if (after.blow != before.blow)
                {
                    held.Blow(after.blowKind);
                }
            }
        }

        private void Update()
        {
            ulong wanted = status.Value.escortPlusOne;
            NetworkObject officer = wanted != 0 ? PlayerRegistry.Get(wanted - 1) : null;
            if (officer != null && escort == null && controller.Mount == null)
            {
                escort = new EscortMount(officer.transform, status.Value.Has(LifeStatus.DownFlag), status.Value.Marked(LifeStatus.StretcherMark));
                controller.SetMount(escort);
            }
            else if (escort != null && (officer == null || escort.Gone || !ReferenceEquals(controller.Mount, escort)))
            {
                EndEscort();
            }
            held?.Tick();
            wounds?.Tick();
            Bed();
            Ride();
        }

        /// <summary>The crate in the own arms out of sight: build mode shows what is in it.</summary>
        public void HideLoad(bool hide)
        {
            held?.HideLoad(hide);
        }

        /// <summary>Into a hospital bed and out of it, on every computer.</summary>
        private void Bed()
        {
            int wanted = status.Value.bed;
            if (bed != null && (bed.Number != wanted || !ReferenceEquals(controller.Mount, bed)))
            {
                EndBed();
            }
            if (wanted != 0 && bed == null && controller.Mount == null && World.Interiors.HospitalPlaces.Exists)
            {
                bed = new Medical.BedMount(wanted);
                controller.SetMount(bed);
            }
        }

        private void EndBed()
        {
            if (bed == null)
            {
                return;
            }
            if (controller != null && ReferenceEquals(controller.Mount, bed))
            {
                controller.SetMount(null);
            }
            bed.End();
            bed = null;
        }

        /// <summary>With an officer, in a police car or in an ambulance of the town. From one to the next without standing in the street in between.</summary>
        private void Ride()
        {
            LifeStatus now = status.Value;
            if (ride != null && !ReferenceEquals(controller.Mount, ride))
            {
                EndRide();
            }
            if (ride != null && (ride.Id != now.rideId || ride.Seat != now.rideSeat))
            {
                if (now.rideSeat == Town.RideSeat.None)
                {
                    EndRide();
                }
                else
                {
                    RideMount old = ride;
                    ride = new RideMount(now.rideId, now.rideSeat, transform, IsOwner);
                    controller.SetMount(ride);
                    old.End();
                }
            }
            if (ride == null && now.rideSeat != Town.RideSeat.None && controller.Mount == null)
            {
                ride = new RideMount(now.rideId, now.rideSeat, transform, IsOwner);
                controller.SetMount(ride);
            }
            ride?.Tick();
        }

        private void EndRide()
        {
            if (ride == null)
            {
                return;
            }
            if (controller != null && ReferenceEquals(controller.Mount, ride))
            {
                controller.SetMount(null);
            }
            ride.End();
            ride = null;
        }

        private void EndEscort()
        {
            if (escort == null)
            {
                return;
            }
            if (controller != null && ReferenceEquals(controller.Mount, escort))
            {
                controller.SetMount(null);
            }
            escort.End();
            escort = null;
        }

        /// <summary>Server: stops being led at once, so the player can be put somewhere in the same frame.</summary>
        public void ServerFree()
        {
            EndEscort();
            EndBed();
            EndRide();
        }
    }
}
