using CityGame.Network;
using CityGame.Radio;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The centre screen of a car is one thing for everybody inside: the server keeps its state and everybody sees the same.</summary>
    public sealed partial class VehicleNet
    {
        private readonly NetworkVariable<CarScreenShare> screenShare = new NetworkVariable<CarScreenShare>();

        /// <summary>What the centre screen shows now, for everybody in this car.</summary>
        public CarScreenShare ScreenShare => screenShare.Value;

        /// <summary>The state changed (on every computer, also the one that asked).</summary>
        public event System.Action<CarScreenShare> ScreenChanged;

        private void OnScreenChanged(CarScreenShare before, CarScreenShare after)
        {
            ScreenChanged?.Invoke(after);
        }

        /// <summary>Somebody in front changed the screen. Station -2: something personal plays, keep the station as it is.</summary>
        public void RequestScreen(int page, int station, int volume, bool hasGoal, Vector2 goal, string goalName)
        {
            if (IsSpawned && HasLocalPlayer)
            {
                ScreenRpc((sbyte)Mathf.Clamp(page, -1, 100), (short)Mathf.Clamp(station, -2, 10000), (byte)Mathf.Clamp(volume, 0, 100), hasGoal, goal.x, goal.y,
                    new FixedString64Bytes(goalName ?? string.Empty));
            }
        }

        [Rpc(SendTo.Server)]
        private void ScreenRpc(sbyte page, short station, byte volume, bool hasGoal, float goalX, float goalZ, FixedString64Bytes goalName, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return;
            }
            int seat = seats.Value.SeatOf(sender);
            if (seat != 0 && seat != 1)
            {
                return;
            }
            CarScreenShare now = CarScreenShare.From(screenShare.Value, page, station, volume, hasGoal, goalX, goalZ, goalName.ToString(), RadioStations.All.Count);
            if (!now.Equals(screenShare.Value))
            {
                screenShare.Value = now;
            }
        }

        /// <summary>Server: the screen back to the start (the last person got out).</summary>
        public void ServerResetScreen()
        {
            if (IsServer && !screenShare.Value.Equals(default(CarScreenShare)))
            {
                screenShare.Value = default;
            }
        }
    }
}
