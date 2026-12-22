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
                }
            }
            Apply(default, status.Value);
        }

        public override void OnNetworkDespawn()
        {
            status.OnValueChanged -= OnStatus;
            EndEscort();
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
                if (after.action != before.action)
                {
                    held.Act();
                }
            }
        }

        private void Update()
        {
            ulong wanted = status.Value.escortPlusOne;
            NetworkObject officer = wanted != 0 ? PlayerRegistry.Get(wanted - 1) : null;
            if (officer != null && escort == null && controller.Mount == null)
            {
                escort = new EscortMount(officer.transform);
                controller.SetMount(escort);
            }
            else if (escort != null && (officer == null || escort.Gone || !ReferenceEquals(controller.Mount, escort)))
            {
                EndEscort();
            }
            held?.Tick();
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
        }
    }
}
