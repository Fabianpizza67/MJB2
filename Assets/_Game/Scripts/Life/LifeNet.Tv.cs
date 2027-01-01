using System.Collections.Generic;
using CityGame.Network;
using CityGame.Tv;
using CityGame.Tv.Scene;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// Television of players over the network: which televisions somebody sees, the parts of the channels on them, the sign ON AIR and the red lights. Movements and voices
    /// go without waiting for lost ones; what has to arrive goes reliably.
    /// </summary>
    public sealed partial class LifeNet
    {
        private readonly HashSet<ulong> toldLights = new HashSet<ulong>();

        /// <summary>Bytes of television that this server sent, for measuring.</summary>
        public static long TvBytes { get; private set; }

        /// <summary>The same for what this computer got.</summary>
        public static long TvCame { get; private set; }

        private void BeginTv()
        {
            life.Tv.Send = SendTv;
            life.Tv.SignChanged += OnTvSign;
            life.Tv.LightsChanged += OnTvLights;
            life.Housing.PiecesChanged += life.Tv.PiecesChanged;
            if (life.Tv.Media == null)
            {
                // A host plays alone or with friends for a quick test: nothing of its world is kept, so neither are its recordings.
                life.Tv.UseMedia(new TvMedia(System.IO.Path.Combine(Application.temporaryCachePath, "tv-host")), 0d);
            }
        }

        private void EndTv()
        {
            life.Tv.Close();
            life.Tv.Send = (client, channel, part, data) => { };
            life.Tv.SignChanged -= OnTvSign;
            life.Tv.LightsChanged -= OnTvLights;
            life.Housing.PiecesChanged -= life.Tv.PiecesChanged;
            toldLights.Clear();
        }

        /// <summary>Somebody who just came does not know which lights are on.</summary>
        private void TickTv()
        {
            foreach (ulong id in here)
            {
                if (toldLights.Add(id) && (life.Tv.Lights.Count > 0 || life.Tv.Lenses.Count > 0))
                {
                    TvLightsRpc(Copy(life.Tv.Lights), Copy(life.Tv.Lenses), RpcTarget.Single(id, RpcTargetUse.Temp));
                }
            }
            toldLights.IntersectWith(here);
        }

        private static T[] Copy<T>(IReadOnlyList<T> list)
        {
            T[] copy = new T[list.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = list[i];
            }
            return copy;
        }

        private void OnTvLights()
        {
            TvLightsRpc(Copy(life.Tv.Lights), Copy(life.Tv.Lenses), RpcTarget.ClientsAndHost);
        }

        private void OnTvSign(ulong client, TvSign sign, string channel)
        {
            if (here.Contains(client))
            {
                TvSignRpc((byte)sign, channel, RpcTarget.Single(client, RpcTargetUse.Temp));
            }
        }

        private void SendTv(ulong client, long channel, TvPart part, byte[] data)
        {
            if (!here.Contains(client))
            {
                return;
            }
            TvBytes += data.Length;
            RpcParams to = RpcTarget.Single(client, RpcTargetUse.Temp);
            if (part == TvPart.Step || part == TvPart.Voice)
            {
                TvFastRpc((uint)channel, (byte)part, data, to);
            }
            else
            {
                TvPartRpc((uint)channel, (byte)part, data, to);
            }
        }

        // ---------------------------------------------------------------- the televisions around a player

        /// <summary>Client: the televisions with a channel that are on and near, and which of them are in view.</summary>
        public void WatchTv(long[] pieces, bool[] sees)
        {
            TvWatchRpc(pieces, sees);
        }

        [Rpc(SendTo.Server)]
        private void TvWatchRpc(long[] pieces, bool[] sees, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || life == null || !here.Contains(sender))
            {
                return;
            }
            if (pieces == null || sees == null || pieces.Length != sees.Length || pieces.Length > TvWorld.MostScreens)
            {
                RpcGuard.Invalid(sender, "televisions");
                return;
            }
            life.Tv.Watch(sender, pieces, sees);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void TvPartRpc(uint channel, byte part, byte[] data, RpcParams rpcParams)
        {
            TvCame += data?.Length ?? 0;
            TvClient.OnPart(channel, (TvPart)part, data);
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        private void TvFastRpc(uint channel, byte part, byte[] data, RpcParams rpcParams)
        {
            TvCame += data?.Length ?? 0;
            TvClient.OnPart(channel, (TvPart)part, data);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void TvSignRpc(byte sign, string channel, RpcParams rpcParams)
        {
            TvClient.OnSign((TvSign)sign, channel);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void TvLightsRpc(long[] pieces, ulong[] hands, RpcParams rpcParams)
        {
            TvLights.Set(pieces, hands);
        }
    }
}
