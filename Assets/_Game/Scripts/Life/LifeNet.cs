using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Core;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What a player can ask. The numbers that come with it are explained at <see cref="LifeNet.Do"/>.</summary>
    public enum LifeAsk : byte
    {
        Move = 0,
        Drop = 1,
        Take = 2,
        Give = 3,
        Destroy = 4,
        Use = 5,
        TakeOff = 6,
        Hold = 7,

        /// <summary>The left mouse button with something in the hand.</summary>
        UseHeld = 8,
        HandsUp = 9,

        /// <summary>A spot in the world: a crate, a door to deliver at (see LifeSpots).</summary>
        Spot = 10,

        /// <summary>The ferry ride of a new player is over.</summary>
        Arrived = 11,

        /// <summary>A shelf, rack or register on the floor of the own shop: a = its number (below zero: of the crate in the arms), and its place and turn as HomeFloor.Pack makes them.</summary>
        PlaceFitting = 12,

        /// <summary>A piece of furniture (below zero: the crate in the arms), and its place and turn as HomeFloor.Pack makes them.</summary>
        PlacePiece = 13,

        /// <summary>The back of a vehicle, a = its network number: loads the crate in the arms, or takes one out.</summary>
        Cargo = 14,

        /// <summary>A crate on the ground, a = its number: picks it up, or shows whose it is.</summary>
        Crate = 15,

        /// <summary>On the ground: straight to the hospital. In a hospital bed: get up.</summary>
        GiveUp = 16,

        /// <summary>A piece of furniture: on or off, open or shut.</summary>
        SwitchPiece = 17,

        /// <summary>Puts down the crate in the arms, or all crates of the cart.</summary>
        CratesDown = 18,

        /// <summary>Starts (a = 1) or stops (0) build mode in the home or shop where the player is.</summary>
        Build = 19,

        /// <summary>Build mode: a piece (a = its number) or a fitting (b = 1) back into a crate.</summary>
        PackPiece = 20,

        /// <summary>Build mode: takes the last step back.</summary>
        Undo = 21,

        /// <summary>Build mode: the piece a gets the colour and the material of the piece b.</summary>
        PaintLike = 22
    }

    /// <summary>
    /// Items, shops, jobs and the law over the network, on the same object as the other world services. Clients only ask; what they see comes from
    /// the server. On the server it also runs the clock of <see cref="LifeWorld"/>.
    /// </summary>
    public sealed partial class LifeNet : NetworkBehaviour
    {
        private const float CheckSeconds = 0.25f;
        private const int LongestText = 120;

        /// <summary>What somebody types can be the link of a video.</summary>
        private const int LongestTyped = 600;

        /// <summary>Characters of one page as it is sent, and the rows that always stay.</summary>
        private const int LongestPage = 28000;
        private const int ShortestList = 12;
        private const int MostSecondsAtOnce = 5;

        private readonly HashSet<ulong> here = new HashSet<ulong>();
        private readonly HashSet<ulong> toldDrops = new HashSet<ulong>();
        private readonly List<ulong> gone = new List<ulong>();
        private LifeWorld life;
        private float nextCheck;
        private float lastTick;

        public static LifeNet Instance { get; private set; }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                life = LifeWorld.Current;
                life.Changed += OnChanged;
                life.StatusChanged += OnStatus;
                life.Items.DropChanged += OnDrop;
                lastTick = Time.unscaledTime;
                BeginParts();
            }
            BeginTown();
        }

        public override void OnNetworkDespawn()
        {
            EndTown();
            if (life != null)
            {
                EndParts();
                life.Races.Stop();
                foreach (ulong clientId in here)
                {
                    life.Leave(clientId);
                }
                here.Clear();
                toldDrops.Clear();
                life.Changed -= OnChanged;
                life.StatusChanged -= OnStatus;
                life.Items.DropChanged -= OnDrop;
                life = null;
                if (IsHost)
                {
                    LifeWorld.End();
                }
            }
            if (Instance == this)
            {
                Instance = null;
                LifeClient.Clear();
                Scene.DroppedItems.Clear();
                CityGame.Crime.Scene.BrokenScene.Clear();
                CityGame.Pictures.PictureClient.Clear();
                CityGame.Tv.Scene.TvClient.Clear();
                ForgetShops();
            }
        }

#if UNITY_EDITOR
        /// <summary>Self-tests: requests go to this world, without a network.</summary>
        public void UseForTest(LifeWorld world)
        {
            life = world;
        }
#endif

        partial void BeginParts();
        partial void EndParts();
        partial void TickParts();

        /// <summary>Every frame of the server, for what cannot wait for the next check.</summary>
        partial void FrameParts();

        // ---------------------------------------------------------------- server: the clock and who is here

        private void Update()
        {
            TickTown();
            if (life == null)
            {
                return;
            }
            FrameParts();
            if (Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            WhoIsHere();
            TickParts();
            for (int due = SecondsDue(Time.unscaledTime, ref lastTick); due > 0; due--)
            {
                life.Tick(1f);
            }
        }

        /// <summary>
        /// How many whole seconds of <see cref="LifeWorld.Tick"/> are due. What is left of a second stays for the next time, so working time and fines
        /// run as fast as a real clock. After a long hiccup at most <see cref="MostSecondsAtOnce"/> are made up for.
        /// </summary>
        public static int SecondsDue(float now, ref float last)
        {
            int due = Mathf.FloorToInt(now - last);
            if (due > MostSecondsAtOnce)
            {
                last = now;
                return MostSecondsAtOnce;
            }
            last += Mathf.Max(0, due);
            return Mathf.Max(0, due);
        }

        private void WhoIsHere()
        {
            IReadOnlyList<NetworkClient> clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                ulong id = clients[i].ClientId;
                if (clients[i].PlayerObject == null || !CharacterService.Exists)
                {
                    continue;
                }
                if (toldDrops.Add(id))
                {
                    foreach (DroppedItem drop in life.Items.Drops)
                    {
                        DropRpc(drop.id, (short)Items.Find(drop.item).index, (short)drop.count, drop.position, RpcTarget.Single(id, RpcTargetUse.Temp));
                    }
                }
                CharacterEntry entry = CharacterService.Current.Find(id);
                bool inWorld = entry != null && entry.inWorld;
                if (inWorld)
                {
                    life.Know(life.OwnerOf(id), entry.username, entry.record.FullName, entry.record.citizenNumber);
                }
                if (inWorld && here.Add(id))
                {
                    life.Join(id);
                }
                else if (inWorld)
                {
                    LookAlive(id, clients[i].PlayerObject);
                }
            }
            gone.Clear();
            foreach (ulong id in toldDrops)
            {
                if (!NetworkManager.ConnectedClients.ContainsKey(id))
                {
                    gone.Add(id);
                }
            }
            for (int i = 0; i < gone.Count; i++)
            {
                Forget(gone[i]);
            }
        }

        /// <summary>Somebody leaves. Also called by the online server right at the log-out, so nothing is written after the last save.</summary>
        public void Forget(ulong clientId)
        {
            toldDrops.Remove(clientId);
            seen.Remove(clientId);
            if (here.Remove(clientId))
            {
                life.Leave(clientId);
            }
        }

        private readonly Dictionary<ulong, Vector3> seen = new Dictionary<ulong, Vector3>();

        /// <summary>Walking and driving count as doing something. Looking around or a stuck key against a wall do not.</summary>
        private void LookAlive(ulong id, NetworkObject player)
        {
            Vector3 now = player.transform.position;
            if (!seen.TryGetValue(id, out Vector3 before) || (now - before).sqrMagnitude > 4f)
            {
                seen[id] = now;
                LifePlayer person = life.Player(id);
                if (person != null)
                {
                    person.idle = 0f;
                }
            }
        }

        private void OnStatus(LifePlayer player)
        {
            NetworkObject body = PlayerRegistry.Get(player.client);
            PlayerLife shown = body != null ? body.GetComponent<PlayerLife>() : null;
            if (shown != null && shown.IsSpawned)
            {
                shown.ServerShow(life.StatusOf(player));
            }
        }

        private void OnChanged(long owner, LifeView view)
        {
            ulong client = life.ClientOf(owner);
            if (client == ulong.MaxValue || life.Player(client) == null)
            {
                return;
            }
            ViewRpc((byte)view, view == LifeView.Phone ? string.Empty : JsonUtility.ToJson(MakeView(owner, view)), RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        private object MakeView(long owner, LifeView view)
        {
            switch (view)
            {
                case LifeView.Items: return ViewOf(life.Items.PackOf(owner));
                case LifeView.Needs:
                    Citizen c = life.Of(owner);
                    return new NeedsView { hunger = Mathf.CeilToInt(c.hunger), thirst = Mathf.CeilToInt(c.thirst), warn = Mathf.RoundToInt(life.config.needs.warn_below) };
                case LifeView.Body: return life.Medical.ViewOf(owner);
                default: return life.TaskOf(owner);
            }
        }

        public static ItemsView ViewOf(Pack pack)
        {
            ItemsView view = new ItemsView { serial = pack.Serial, backpack = pack.Backpack, item = new int[Pack.Most], count = new int[Pack.Most], mark = new int[Pack.Most] };
            for (int i = 0; i < Pack.Most; i++)
            {
                ItemDef def = Items.Find(pack.ItemAt(i));
                view.item[i] = def != null ? def.index + 1 : 0;
                view.count[i] = pack.CountAt(i);
                view.mark[i] = pack.MarkAt(i);
            }
            return view;
        }

        private void OnDrop(long id, DroppedItem drop)
        {
            DropRpc(id, drop != null ? (short)Items.Find(drop.item).index : (short)-1, drop != null ? (short)drop.count : (short)0, drop != null ? drop.position : Vector3.zero,
                RpcTarget.ClientsAndHost);
        }

        // ---------------------------------------------------------------- requests

        /// <summary>Asks something. Nothing is sent while an earlier question has no answer yet.</summary>
        public void Ask(LifeAsk what, long a = 0, int b = 0, int c = 0)
        {
            if (!LifeClient.Waiting)
            {
                LifeClient.Wait();
                AskRpc((byte)what, LifeClient.Pack.serial, a, b, c);
            }
        }

        public void OpenPage(string key, bool phone = false)
        {
            if (!LifeClient.Waiting)
            {
                LifeClient.Wait();
                PageRpc(phone, 0, key, string.Empty, string.Empty);
            }
        }

        public void Choose(bool phone, MenuPage page, string act, string typed)
        {
            if (!LifeClient.Waiting)
            {
                LifeClient.Wait();
                PageRpc(phone, page.serial, page.key, act, typed ?? string.Empty);
            }
        }

        [Rpc(SendTo.Server)]
        private void AskRpc(byte what, int serial, long a, int b, int c, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || life == null || life.Player(sender) == null)
            {
                return;
            }
            life.Player(sender).idle = 0f;
            AnswerRpc(Do(sender, (LifeAsk)what, serial, a, b, c) ?? string.Empty, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        /// <summary>
        /// One request. For things in pockets: a = place, b = other place or number, c = number; the serial says which state of the pockets the player
        /// saw. Taking: a = the number of the thing on the ground.
        /// </summary>
        public string Do(ulong sender, LifeAsk what, int serial, long a, int b, int c)
        {
            long owner = life.OwnerOf(sender);
            int slot = a >= 0 && a < Pack.Most ? (int)a : -1;
            if (what <= LifeAsk.TakeOff && what != LifeAsk.Take && serial != life.Items.PackOf(owner).Serial)
            {
                life.Notify(owner, LifeView.Items);
                return null;
            }
            switch (what)
            {
                case LifeAsk.Move: return life.Items.Move(sender, slot, b, c);
                case LifeAsk.Drop: return life.Items.Drop(sender, slot, b);
                case LifeAsk.Take: return life.Items.Take(sender, a);
                case LifeAsk.Give: return life.Items.Give(sender, slot, b);
                case LifeAsk.Destroy: return life.Items.Destroy(sender, slot, b);
                case LifeAsk.Use: return life.Items.Use(sender, slot);
                case LifeAsk.TakeOff: return life.Items.TakeOff(sender);
                case LifeAsk.Hold: return life.Hold(sender, slot);
                case LifeAsk.UseHeld: return life.UseHeld(sender);
                case LifeAsk.HandsUp: return life.HandsUp(sender);
                case LifeAsk.Spot: return life.UseSpot(sender, (int)a);
                case LifeAsk.Cargo:
                    string said = life.Freight.UseCargo(sender, (ulong)a, out string page);
                    if (page != null)
                    {
                        ServerShow(sender, page);
                    }
                    return said;
                case LifeAsk.Crate:
                    string lifted = life.Freight.UseCrate(sender, a, out string whose);
                    if (whose != null)
                    {
                        ServerShow(sender, whose);
                    }
                    return lifted;
                case LifeAsk.CratesDown: return life.Freight.PutDown(life.Player(sender));
                case LifeAsk.Arrived: return life.Arrived(sender);
                case LifeAsk.GiveUp: return life.Medical.GiveUp(sender);
                case LifeAsk.PlaceFitting:
                    Housing.HomeFloor.Unpack(b, c, out float fx, out _, out float fz, out int faced);
                    return life.Companies.Place(sender, a, fx, fz, faced);
                case LifeAsk.Build:
                    string shut = life.Housing.Build(sender, a != 0);
                    // The same key throws what is in the hand: when there is nothing to build here it does that.
                    return shut != null && b != 0 && life.Held(life.Player(sender)) != null ? life.Crime.Throw(sender) : shut;
                case LifeAsk.PackPiece: return b != 0 ? life.Companies.PickUp(sender, a) : life.Housing.PackIn(sender, a);
                case LifeAsk.Undo: return life.Housing.Undo(sender);
                case LifeAsk.PaintLike: return life.Housing.PaintLike(sender, b, a);
                case LifeAsk.PlacePiece:
                    Housing.HomeFloor.Unpack(b, c, out float px, out float py, out float pz, out int turned);
                    return life.Housing.Place(sender, a, px, py, pz, turned);
                case LifeAsk.SwitchPiece: return life.Housing.Switch(sender, a);
                default:
                    RpcGuard.Invalid(sender, "daily life request");
                    return null;
            }
        }

        [Rpc(SendTo.Server)]
        private void PageRpc(bool phone, int serial, string key, string act, string typed, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || life == null || life.Player(sender) == null)
            {
                return;
            }
            if (key == null || act == null || typed == null || key.Length > LongestText || act.Length > LongestText || typed.Length > LongestTyped)
            {
                RpcGuard.Invalid(sender, "daily life page");
                return;
            }
            life.Player(sender).idle = 0f;
            string answer;
            MenuPage page = serial == 0 ? life.Open(sender, key, out answer) : life.Choose(sender, key, serial, act, typed, out answer);
            // Only now: a "Temp" target is one shared object, and the choice itself may have sent something to somebody else. Made before it, this page
            // would go to that other player.
            RpcParams back = RpcTarget.Single(sender, RpcTargetUse.Temp);
            if (page != null)
            {
                ShowRpc(phone, Json(page), back);
            }
            else
            {
                AnswerRpc(answer ?? string.Empty, back);
            }
        }

        /// <summary>Server: shows somebody a page without being asked.</summary>
        public void ServerShow(ulong clientId, string key)
        {
            MenuPage page = life.Open(clientId, key, out _);
            if (page != null)
            {
                ShowRpc(false, Json(page), RpcTarget.Single(clientId, RpcTargetUse.Temp));
            }
        }

        /// <summary>
        /// A message holds 64 KB and a character takes two bytes. A longer page would not arrive at all, so the end of a very long list is left out; the
        /// last row stays, because that is the way back.
        /// </summary>
        internal static string Json(MenuPage page)
        {
            string json = JsonUtility.ToJson(page);
            while (json.Length > LongestPage && page.rows.Count > ShortestList)
            {
                MenuRow last = page.rows[page.rows.Count - 1];
                int keep = page.rows.Count * 3 / 4;
                page.rows.RemoveRange(keep, page.rows.Count - keep);
                page.Line("There is more than fits on this page.").rows.Add(last);
                json = JsonUtility.ToJson(page);
            }
            return json;
        }

        // ---------------------------------------------------------------- client: hear

        [Rpc(SendTo.SpecifiedInParams)]
        private void ViewRpc(byte view, string json, RpcParams rpcParams)
        {
            LifeClient.Set((LifeView)view, json);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void AnswerRpc(string text, RpcParams rpcParams)
        {
            LifeClient.Answer(text);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void ShowRpc(bool phone, string json, RpcParams rpcParams)
        {
            LifeClient.ShowPage(phone, JsonUtility.FromJson<MenuPage>(json));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void DropRpc(long id, short item, short count, Vector3 position, RpcParams rpcParams)
        {
            if (HeadlessMode.Active)
            {
                return;
            }
            ItemDef def = Items.At(item);
            if (def != null)
            {
                Scene.DroppedItems.Show(id, def, count, position);
            }
            else
            {
                Scene.DroppedItems.Hide(id);
            }
        }
    }
}
