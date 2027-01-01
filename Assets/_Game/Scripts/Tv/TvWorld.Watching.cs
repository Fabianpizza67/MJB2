using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.Housing;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>
    /// Who watches what. Every computer says which televisions it sees or hears now; the server checks that the player is really there, and that this television is on and
    /// shows that channel. Nothing is sent to anybody else.
    /// </summary>
    public sealed partial class TvWorld
    {
        public const int MostScreens = 12;
        private const float NearMetres = 32f;

        private sealed class Watching
        {
            public readonly List<long> pieces = new List<long>();
            public readonly List<bool> sees = new List<bool>();
        }

        private readonly Dictionary<ulong, Watching> watching = new Dictionary<ulong, Watching>();
        private readonly Dictionary<long, bool> wants = new Dictionary<long, bool>();

        /// <summary>What a computer said. Lists that are too long are cut off.</summary>
        public void Watch(ulong client, long[] pieces, bool[] sees)
        {
            if (!watching.TryGetValue(client, out Watching w))
            {
                watching.Add(client, w = new Watching());
            }
            w.pieces.Clear();
            w.sees.Clear();
            for (int i = 0; i < pieces.Length && i < sees.Length && i < MostScreens; i++)
            {
                w.pieces.Add(pieces[i]);
                w.sees.Add(sees[i]);
            }
            CheckWatching(client, w);
        }

        private bool IsThere(Vector3 me, long piece, out long channel)
        {
            HomePiece p = life.Housing.Piece(piece);
            channel = p != null && p.on && p.state == PieceState.Placed ? p.channel : 0;
            return channel != 0 && FurnitureBook.Of(p.item).kind == "screen" && (HousingWorld.PlaceOf(p) - me).sqrMagnitude < NearMetres * NearMetres;
        }

        private void CheckWatching(ulong client, Watching w)
        {
            wants.Clear();
            Vector3? me = life.Where(client);
            for (int i = 0; me.HasValue && i < w.pieces.Count; i++)
            {
                if (IsThere(me.Value, w.pieces[i], out long channel))
                {
                    wants[channel] = w.sees[i] || wants.TryGetValue(channel, out bool before) && before;
                }
            }
            for (int i = 0; i < order.Count; i++)
            {
                if (wants.TryGetValue(order[i].id, out bool sees))
                {
                    order[i].hub.Watch(client, sees);
                }
                else
                {
                    order[i].hub.Leave(client);
                }
            }
        }

        private void SecondWatching()
        {
            foreach (KeyValuePair<ulong, Watching> pair in watching)
            {
                if (pair.Value.pieces.Count > 0)
                {
                    CheckWatching(pair.Key, pair.Value);
                }
            }
        }
    }
}
