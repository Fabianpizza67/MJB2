using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Pushing a car that rolled over back onto its wheels: the client only says "I am pushing", the server counts and turns it.</summary>
    public sealed partial class VehicleNet
    {
        private const float PushSignEvery = 0.25f;
        private const int PushSteps = 50;

        /// <summary>Progress in fiftieths, and how many people push.</summary>
        private readonly NetworkVariable<ushort> push = new NetworkVariable<ushort>();

        private float nextPushSign;

        /// <summary>Not on its wheels: it can be pushed back and nobody can get in.</summary>
        public bool OffWheels => Shown.OffWheels;

        /// <summary>0..1, the same for everybody.</summary>
        public float PushProgress => (push.Value & 255) / (float)PushSteps;
        public int PushPeople => push.Value >> 8;

        /// <summary>The local player holds the interact key on this car.</summary>
        public void RequestPush()
        {
            if (IsSpawned && OffWheels && Time.unscaledTime >= nextPushSign)
            {
                nextPushSign = Time.unscaledTime + PushSignEvery;
                PushRpc();
            }
        }

        [Rpc(SendTo.Server)]
        private void PushRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (RpcGuard.Allow(sender, RpcGuard.Kind.Action) && VehicleService.Exists)
            {
                VehicleService.Current.TryPush(this, sender);
            }
        }

        public void ServerSetPush(float progress, int people)
        {
            ushort value = (ushort)(Mathf.FloorToInt(Mathf.Clamp01(progress) * PushSteps) | Mathf.Clamp(people, 0, 255) << 8);
            if (IsServer && push.Value != value)
            {
                push.Value = value;
            }
        }
    }
}
