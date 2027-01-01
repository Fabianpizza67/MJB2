using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.Homes;
using CityGame.Housing;
using CityGame.Housing.Scene;
using CityGame.Housing.UI;
using CityGame.Player;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Homes of players over the network: how they look and what is offered goes to everybody, the furniture only to who is near.</summary>
    public sealed partial class LifeNet
    {
        private readonly HashSet<ulong> toldHomes = new HashSet<ulong>();
        private readonly HashSet<int> changedHomes = new HashSet<int>();
        private readonly Dictionary<int, int> pieceVersions = new Dictionary<int, int>();
        private readonly HashSet<int> changedPieces = new HashSet<int>();
        private readonly Dictionary<(ulong, int), int> toldPieces = new Dictionary<(ulong, int), int>();
        private readonly List<(ulong, int)> gonePieces = new List<(ulong, int)>();
        private float nextHomes;
        private CityGame.Economy.IWalletService homeWallets;

        private void BeginHomes()
        {
            life.Housing.Connect(HomeService.Current);
            life.Housing.HomeChanged += OnHome;
            life.Housing.PiecesChanged += OnPieces;
            life.Housing.DoorOpened += OnDoor;
            life.Housing.PlacingWanted += OnPiecePlacing;
            foreach (Home h in life.Housing.All)
            {
                if (h.Spot != null && h.pieces.Count > 0)
                {
                    OnPieces(h.number);
                }
            }
            foreach (Home w in life.Housing.WorkPlaces)
            {
                if (w.Spot != null && w.pieces.Count > 0)
                {
                    OnPieces(w.number);
                }
            }
            homeWallets = CityGame.Economy.Wallets.Service;
            homeWallets.Moved += life.Housing.OnMoney;
        }

        private void EndHomes()
        {
            life.Housing.HomeChanged -= OnHome;
            life.Housing.PiecesChanged -= OnPieces;
            life.Housing.DoorOpened -= OnDoor;
            life.Housing.PlacingWanted -= OnPiecePlacing;
            pieceVersions.Clear();
            changedPieces.Clear();
            toldPieces.Clear();
            homeWallets.Moved -= life.Housing.OnMoney;
            toldHomes.Clear();
            changedHomes.Clear();
        }

        private void OnHome(int number)
        {
            changedHomes.Add(number);
            if (pieceVersions.ContainsKey(number))
            {
                // Who lives there may have changed, and with it who can move the furniture.
                OnPieces(number);
            }
        }

        private static void OnDoor(int number)
        {
            DoorSpec door = DoorPlan.Flat(number);
            if (door != null)
            {
                CityDoorsNet.Instance?.ServerOpen(door);
            }
        }

        private void OnPieces(int number)
        {
            pieceVersions[number] = (pieceVersions.TryGetValue(number, out int v) ? v : 0) + 1;
            changedPieces.Add(number);
        }

        private void OnPiecePlacing(ulong client, HomePiece p)
        {
            HomePlacingRpc(p.number, p.id, (ushort)(FurnitureBook.Of(p.item).index << 2 | FurnitureBook.StarOf(p.item)), (short)p.turn, HomePieces.LookOf(p), p.picture, RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        /// <summary>The boxes on the server itself, and one home for every player who is near and has not seen it as it is now.</summary>
        private void TickPieces()
        {
            foreach (int number in changedPieces)
            {
                HomeScene.Set(number, HomePieces.Of(life.Housing.HomeAt(number).pieces).Pieces(number), IsHost && life.Housing.MayDecorate(NetworkManager.LocalClientId, number));
            }
            changedPieces.Clear();
            foreach (ulong id in here)
            {
                NetworkObject body = id == NetworkManager.LocalClientId && IsHost ? null : PlayerRegistry.Get(id);
                if (body == null)
                {
                    continue;
                }
                Vector3 at = body.transform.position;
                foreach (KeyValuePair<int, int> home in pieceVersions)
                {
                    if (toldPieces.TryGetValue((id, home.Key), out int told) && told == home.Value || (HomeBook.Of(home.Key).building.Origin - at).sqrMagnitude > FloorFrom * FloorFrom)
                    {
                        continue;
                    }
                    toldPieces[(id, home.Key)] = home.Value;
                    HomePieces view = HomePieces.Of(life.Housing.HomeAt(home.Key).pieces);
                    view.mine = life.Housing.MayDecorate(id, home.Key);
                    HomePiecesRpc(home.Key, view, RpcTarget.Single(id, RpcTargetUse.Temp));
                    break;
                }
            }
            foreach ((ulong, int) key in toldPieces.Keys)
            {
                if (!here.Contains(key.Item1))
                {
                    gonePieces.Add(key);
                }
            }
            for (int i = 0; i < gonePieces.Count; i++)
            {
                toldPieces.Remove(gonePieces[i]);
            }
            gonePieces.Clear();
        }

        private void TickHomes()
        {
            if (Time.unscaledTime < nextHomes)
            {
                return;
            }
            nextHomes = Time.unscaledTime + 0.25f;
            TickPieces();
            if (changedHomes.Count > 0)
            {
                HomeStatesRpc(life.Housing.StatesOf(changedHomes, false), RpcTarget.ClientsAndHost);
                changedHomes.Clear();
            }
            foreach (ulong id in here)
            {
                if (toldHomes.Add(id))
                {
                    HousingRules r = life.config.housing;
                    HomePricesRpc(new[] { r.flat.rent_cents, r.row_house.rent_cents, r.detached.rent_cents, r.small_flat.rent_cents }, new[] { r.flat.price_cents, r.row_house.price_cents, r.detached.price_cents, r.small_flat.price_cents },
                        RpcTarget.Single(id, RpcTargetUse.Temp));
                    HomeStatesRpc(life.Housing.StatesOf(null, true), RpcTarget.Single(id, RpcTargetUse.Temp));
                }
            }
            toldHomes.IntersectWith(here);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void HomePricesRpc(int[] rents, int[] prices, RpcParams rpcParams)
        {
            HomeSigns.Clear();
            HomeSigns.SetTown(rents, prices);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void HomeStatesRpc(HomeStates states, RpcParams rpcParams)
        {
            if (states.first)
            {
                HomeLooks.SetAll(states.numbers, states.looks);
            }
            for (int i = 0; i < states.numbers.Length; i++)
            {
                HomeLooks.Set(states.numbers[i], HomeLook.Unpack(states.looks[i]));
                HomeSigns.Set(states.numbers[i], states.rents[i], states.prices[i]);
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void HomePiecesRpc(int number, HomePieces pieces, RpcParams rpcParams)
        {
            HomeScene.Set(number, pieces.Pieces(number), pieces.mine);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void HomePlacingRpc(int number, long piece, ushort kind, short turn, ushort look, long picture, RpcParams rpcParams)
        {
            HomePiece p = HomePieces.One(piece, number, kind, look);
            if (p != null)
            {
                p.turn = turn;
                p.picture = picture;
                HomePlacing.Begin(p);
            }
        }
    }
}
