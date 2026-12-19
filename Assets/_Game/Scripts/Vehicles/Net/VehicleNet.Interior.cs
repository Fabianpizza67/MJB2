using CityGame.Network;
using Unity.Netcode;

namespace CityGame.Vehicles
{
    /// <summary>Changing what the inside is made of.</summary>
    public sealed partial class VehicleNet
    {
        /// <summary>The owner picked something on the car's screen.</summary>
        public void RequestInterior(InteriorPart part, int value)
        {
            if (IsSpawned && value >= 0 && value <= byte.MaxValue)
            {
                InteriorRpc((byte)part, (byte)value);
            }
        }

        [Rpc(SendTo.Server)]
        private void InteriorRpc(byte part, byte value, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !VehicleService.Exists)
            {
                return;
            }
            if (part >= CarInteriorRules.Parts)
            {
                RpcGuard.Invalid(sender, "interior");
                return;
            }
            Tell(sender, VehicleService.Current.TrySetInterior(this, sender, (InteriorPart)part, value));
        }

        public void ServerSetInterior(CarInterior value)
        {
            if (IsServer)
            {
                interior.Value = value.Pack();
            }
        }
    }
}
