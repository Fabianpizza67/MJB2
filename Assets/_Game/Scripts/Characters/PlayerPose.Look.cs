using CityGame.Characters.Animation;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>
    /// Where a player in a vehicle looks. On foot the look comes with the movement, but nobody in a seat sends that. So the owner sends the two angles from
    /// the seat when they change, at most ten times a second, and the server passes them on to everybody. It only moves a head: nothing is decided with it.
    /// </summary>
    public sealed partial class PlayerPose
    {
        private const float LookSeconds = 0.1f;

        private readonly NetworkVariable<ushort> seatLook = new NetworkVariable<ushort>();
        private ushort sentLook;
        private float nextLook;

        /// <summary>The look in a seat as the server passes it on (tests).</summary>
        public ushort SeatLookNow => seatLook.Value;

        /// <summary>In a seat with a view of its own. Who walks around on board or lies down does not look with this.</summary>
        private bool LooksFromSeat => controller != null && controller.Mount != null && controller.OnDeck == null;

        private void OwnerLook()
        {
            if (!LooksFromSeat || view == null)
            {
                // The server starts at straight ahead again for the next seat.
                sentLook = 0;
                return;
            }
            ushort now = SeatLook.Pack(view.SeatYaw, view.Pitch);
            if (now == sentLook || Time.unscaledTime < nextLook)
            {
                return;
            }
            nextLook = Time.unscaledTime + LookSeconds;
            sentLook = now;
            LookRpc(now);
        }

        private void ServerLook()
        {
            if (seatLook.Value != 0 && !LooksFromSeat)
            {
                seatLook.Value = 0;
            }
        }

        [Rpc(SendTo.Server)]
        private void LookRpc(ushort packed, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId || !RpcGuard.Allow(sender, RpcGuard.Kind.Input) || !LooksFromSeat)
            {
                return;
            }
            seatLook.Value = SeatLook.Limit(packed);
        }

        /// <summary>Turns the head of somebody in a seat: the own one from the own view, the others from what the server says.</summary>
        private void LookFromSeat(IPlayerMount mount, ref AnimInputs inputs)
        {
            bool own = IsOwner && view != null;
            inputs.lookYaw = mount.SeatYaw + (own ? view.SeatYaw : SeatLook.Yaw(seatLook.Value));
            inputs.lookPitch = own ? view.Pitch : SeatLook.Pitch(seatLook.Value);
        }
    }
}
