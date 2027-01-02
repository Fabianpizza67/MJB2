using CityGame.Characters.Animation;
using CityGame.Characters.Seats;
using CityGame.Network;
using CityGame.Player;
using CityGame.Player.Movement;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>
    /// The server's side of sitting and emotes. Never trust the client: the server picks nothing from a request but the seat
    /// or emote id, checks distance, occupancy, the cooldown and the request rate, and ends seats and emotes by itself when
    /// the player walks, jumps, is moved, logs out or disconnects.
    /// </summary>
    public sealed partial class PlayerPose
    {
        /// <summary>A seated player moved further than this from the standing spot (moved by the server): the seat is freed.</summary>
        private const float LeaveSeatDistance = 1f;

        private int seenActive;
        private float emoteEndsAt;
        private float serverNextEmote;
        private byte emoteSerial;

        /// <summary>Server: emotes refused for coming too fast (tests).</summary>
        public int RefusedEmotes { get; private set; }

        private void OnServerSpawn()
        {
            if (controller != null && controller.Authority != null)
            {
                seenActive = controller.Authority.ActiveCommands;
            }
        }

        private void OnServerDespawn()
        {
            // Logging out or losing the connection frees the seat.
            SeatService.Free(OwnerClientId);
        }

        private void ServerUpdate()
        {
            MoveAuthority authority = controller != null ? controller.Authority : null;
            if (authority == null)
            {
                return;
            }
            bool moved = authority.ActiveCommands != seenActive;
            seenActive = authority.ActiveCommands;
            if (seat.Value >= 0)
            {
                bool away = !SeatRegistry.TryGet(seat.Value, out SeatInfo info)
                    || (authority.State.position - info.standSpot).sqrMagnitude > LeaveSeatDistance * LeaveSeatDistance;
                if (moved || away)
                {
                    ServerStand();
                }
            }
            if (emote.Value != 0 && (moved || Time.unscaledTime >= emoteEndsAt))
            {
                // Over, or cancelled by walking: late joiners must not see an old emote start again.
                emote.Value = (byte)(emoteSerial << 3);
            }
        }

        [Rpc(SendTo.Server)]
        private void SitRpc(short seatId, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId || !RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            string refusal = CityGame.Life.LifeWorld.Current.Player(sender)?.building > 0 ? CityGame.Life.LifeWorld.InBuildMode : ServerSit(seatId);
            if (refusal != null)
            {
                PlayerMessages.Send(OwnerClientId, refusal);
            }
        }

        [Rpc(SendTo.Server)]
        private void StandRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId || !RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            ServerStand();
        }

        [Rpc(SendTo.Server)]
        private void EmoteRpc(byte id, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId || !RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            if (!Emotes.IsValid(id))
            {
                RpcGuard.Invalid(sender, "emote");
                return;
            }
            ServerEmote(id);
        }

        /// <summary>Server: seats this player. Returns null or why not (also used by tests).</summary>
        public string ServerSit(int seatId)
        {
            if (!IsServer || controller == null || controller.Authority == null)
            {
                return "Not now.";
            }
            if (character != null && !character.IsMade)
            {
                return "Make your character first.";
            }
            FreeIfGone(seatId);
            string refusal = SeatService.TrySit(OwnerClientId, seatId, controller.Authority.State.position);
            if (refusal != null)
            {
                return refusal;
            }
            SeatRegistry.TryGet(seatId, out SeatInfo info);
            controller.ServerTeleport(info.standSpot, info.yaw);
            seenActive = controller.Authority.ActiveCommands;
            seat.Value = (short)seatId;
            return null;
        }

        /// <summary>Server: stands this player up and frees the seat.</summary>
        public void ServerStand()
        {
            if (!IsServer)
            {
                return;
            }
            SeatService.Free(OwnerClientId);
            if (seat.Value >= 0)
            {
                seat.Value = -1;
            }
        }

        /// <summary>Server: somebody started an emote (their client, which one).</summary>
        public static event System.Action<ulong, byte> Emoted;

        /// <summary>Server: starts an emote. False when it comes too soon after the last one.</summary>
        public bool ServerEmote(byte id)
        {
            if (!IsServer || !Emotes.IsValid(id))
            {
                return false;
            }
            float now = Time.unscaledTime;
            // A little slack for messages that arrive closer together than they were sent.
            if (now < serverNextEmote)
            {
                RefusedEmotes++;
                return false;
            }
            serverNextEmote = now + Emotes.Cooldown - 0.2f;
            emoteSerial = (byte)((emoteSerial + 1) & 31);
            emote.Value = (byte)(id | (emoteSerial << 3));
            emoteEndsAt = now + Emotes.Duration(id);
            Emoted?.Invoke(OwnerClientId, id);
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Tests play a spamming client: sends an emote request without the own cooldown.</summary>
        public void TestSendEmoteRaw(byte id)
        {
            if (IsOwner)
            {
                EmoteRpc(id);
            }
        }
#endif

        /// <summary>A seat still held by a player who is gone (should not happen, but never lock a seat for good).</summary>
        private static void FreeIfGone(int seatId)
        {
            ulong occupant = SeatService.OccupantOf(seatId);
            if (occupant != ulong.MaxValue && !ServerChecks.TryGetPlayer(occupant, out NetworkObject _))
            {
                SeatService.Free(occupant);
            }
        }
    }
}
