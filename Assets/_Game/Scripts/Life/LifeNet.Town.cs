using CityGame.Characters.Seats;
using CityGame.Core;
using CityGame.Town;
using CityGame.Town.Scene;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Runs the town on the server and hands its messages to the scene on a client.</summary>
    public sealed partial class LifeNet
    {
        private TownSender townSender;
        private bool hearsTown;

        private void BeginTown()
        {
            if (IsServer)
            {
                townSender = new TownSender(life.Town);
                SeatService.Taken = life.Town.SeatTaken;
            }
            if (IsClient && !HeadlessMode.Active)
            {
                CustomMessagingManager messages = NetworkManager.CustomMessagingManager;
                messages.RegisterNamedMessageHandler(TownWire.CameMessage, TownCame);
                messages.RegisterNamedMessageHandler(TownWire.WentMessage, TownWent);
                messages.RegisterNamedMessageHandler(TownWire.MovesMessage, TownMoves);
                hearsTown = true;
            }
        }

        private void EndTown()
        {
            if (townSender != null)
            {
                life.Town.Clear();
                SeatService.Taken = null;
                townSender = null;
            }
            if (hearsTown)
            {
                hearsTown = false;
                CustomMessagingManager messages = NetworkManager != null ? NetworkManager.CustomMessagingManager : null;
                if (messages != null)
                {
                    messages.UnregisterNamedMessageHandler(TownWire.CameMessage);
                    messages.UnregisterNamedMessageHandler(TownWire.WentMessage);
                    messages.UnregisterNamedMessageHandler(TownWire.MovesMessage);
                }
                TownScene.Clear();
            }
        }

        private void TickTown()
        {
            if (townSender != null)
            {
                life.Town.Frame(Mathf.Min(Time.deltaTime, 0.1f));
                townSender.Frame();
            }
        }

        private static void TownCame(ulong sender, FastBufferReader reader)
        {
            if (sender != NetworkManager.ServerClientId)
            {
                return;
            }
            reader.ReadValueSafe(out ushort count);
            for (int i = 0; i < count; i++)
            {
                TownLook look = TownWire.ReadLook(ref reader);
                TownScene.Came(look, TownWire.ReadMove(ref reader));
            }
        }

        private static void TownWent(ulong sender, FastBufferReader reader)
        {
            if (sender != NetworkManager.ServerClientId)
            {
                return;
            }
            reader.ReadValueSafe(out ushort count);
            for (int i = 0; i < count; i++)
            {
                reader.ReadValueSafe(out ushort id);
                TownScene.Went(id);
            }
        }

        private static void TownMoves(ulong sender, FastBufferReader reader)
        {
            if (sender != NetworkManager.ServerClientId)
            {
                return;
            }
            reader.ReadValueSafe(out int beat);
            while (reader.Length - reader.Position >= 2 + TownWire.MoveBytes)
            {
                reader.ReadValueSafe(out ushort id);
                TownScene.Moved(id, TownWire.ReadMove(ref reader), beat);
            }
        }
    }
}
