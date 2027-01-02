using System;
using System.Collections.Generic;
using CityGame.Health;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Somebody who is in the world now: everything that is over when they leave.</summary>
    public sealed class LifePlayer
    {
        public ulong client;
        public long owner;

        /// <summary>Seconds since the last sign of life, for the pay.</summary>
        public float idle;
        public int heldSlot = -1;
        public bool toldCard;

        /// <summary>Asked for in the Help app: a column of light at the next thing of the first hour, of the farm, and none at places that only have to be reached.</summary>
        public bool wayFirst;
        public bool wayFarm;
        public bool noColumns;
        public bool handsUp;
        public bool cuffed;

        /// <summary>On the clock of <see cref="LifeWorld.Clock"/>.</summary>
        public double downUntil;
        public ulong escortedBy = ulong.MaxValue;
        public bool crate;

        /// <summary>How many crates somebody carries or pushes.</summary>
        public byte load;
        public bool parcel;

        /// <summary>Pushes a pallet truck with a pallet of a freight job.</summary>
        public bool pallet;
        public byte uniform;
        public byte action;

        /// <summary>Counts up with every punch, stroke, throw and reload, and which of them it was.</summary>
        public byte blow;
        public CityGame.Crime.BlowKind blowKind;
        public readonly CityGame.Crime.Fighter fighter = new CityGame.Crime.Fighter();

        /// <summary>Hands on the back with a rope.</summary>
        public bool tied;

        /// <summary>The page this player looks at, and its number: a click on an older one is not done.</summary>
        public string page = string.Empty;
        public int pageSerial;

        /// <summary>The job somebody is doing now, or empty.</summary>
        public string duty = string.Empty;
        public bool idleTold;
        public readonly List<World.Island.IslandBuilding> parcels = new List<World.Island.IslandBuilding>();
        public int bay;
        public int jobsDone;
        public double workReadyAt;
        public Doing doing;
        public RadarNote radar;
        public double gearReadyAt;
        public double shotNoteAt;
        public int strokes;
        public double strokesUntil;
        public float forgotten;
        public int buyCount = 1;
        public bool payCash;
        /// <summary>The kind of furniture chosen last at a desk, or -1.</summary>
        public int furnitureGroup = -1;

        /// <summary>The furniture store puts what this person buys straight into their vehicle outside.</summary>
        public bool loadBought;

        /// <summary>The home or the room of a company that they are changing in build mode, 0 when they are not.</summary>
        public int building;

        /// <summary>The hospital bed this player lies in, or -1.</summary>
        public int bed = -1;

        /// <summary>Whoever carries this player has a stretcher.</summary>
        public bool stretcher;

        /// <summary>With the police or the ambulance of the town: whom or what they go along with, and how.</summary>
        public ushort rideId;
        public Town.RideSeat rideSeat;

        public bool Riding { get; set; }
        public bool Led => escortedBy != ulong.MaxValue;
    }

    /// <summary>This file: who is here, what others see of them, hunger and thirst.</summary>
    public sealed partial class LifeWorld
    {
        /// <summary>How often hunger is felt: longer than this without damage and health would grow back.</summary>
        private const float HurtEvery = 10f;
        private const float SaveEvery = 120f;

        private readonly Dictionary<ulong, LifePlayer> players = new Dictionary<ulong, LifePlayer>();
        private readonly List<LifePlayer> list = new List<LifePlayer>();
        private float hurtIn = HurtEvery;
        private float tidyIn = 10f;

        /// <summary>Seconds that only go up. Replaceable for the self-tests.</summary>
        public Func<double> Clock = () => Time.unscaledTimeAsDouble;
        public Action<ulong, float, string> Hurt = PlayerHealth.Hurt;
        public Func<ulong, bool> Collapsed = PlayerHealth.IsCollapsed;

        /// <summary>What others see of somebody changed.</summary>
        public event Action<LifePlayer> StatusChanged;

        public IReadOnlyList<LifePlayer> Players => list;

        /// <summary>Null for somebody who is not in the world.</summary>
        public LifePlayer Player(ulong clientId)
        {
            return players.TryGetValue(clientId, out LifePlayer player) ? player : null;
        }

        /// <summary>A player walks into the world (after making a character).</summary>
        public LifePlayer Join(ulong clientId)
        {
            LifePlayer player = new LifePlayer { client = clientId, owner = OwnerOf(clientId) };
            Leave(clientId);
            players[clientId] = player;
            list.Add(player);
            Items.MoveOldKits(player.owner);
            OnJoin(player);
            for (LifeView view = LifeView.Items; view <= LifeView.Body; view++)
            {
                Notify(player.owner, view);
            }
            ShowStatus(player);
            return player;
        }

        public void Leave(ulong clientId)
        {
            if (!players.TryGetValue(clientId, out LifePlayer player))
            {
                return;
            }
            OnLeave(player);
            players.Remove(clientId);
            list.Remove(player);
            Items.Forget(clientId);
            LifeChange change = new LifeChange();
            WriteCitizen(player.owner, change);
            Store(change);
        }

        /// <summary>The server stops: everybody's hunger and gear is put away before the last save.</summary>
        public void LeaveAll()
        {
            Companies.Stop();
            Races.Stop();
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Leave(list[i].client);
            }
        }

        partial void MoreSummary(ref string text);

        public string Summary()
        {
            int lying = 0;
            foreach (DroppedItem drop in Items.Drops)
            {
                lying++;
            }
            string text = citizens.Count + " people known, " + lying + " thing(s) on the ground";
            MoreSummary(ref text);
            return text + ".";
        }

        partial void OnJoin(LifePlayer player);
        partial void OnLeave(LifePlayer player);
        partial void OnSecond();
        partial void WhyBlocked(LifePlayer player, ref string why);

        public void ShowStatus(LifePlayer player)
        {
            StatusChanged?.Invoke(player);
            CardInHand(player.client, Held(player)?.id == Life.Items.IdCard && StatusOf(player).item != 0);
        }

        public LifeStatus StatusOf(LifePlayer player)
        {
            string held = player.heldSlot >= 0 ? Items.PackOf(player.owner).ItemAt(player.heldSlot) : null;
            ItemDef def = Life.Items.Find(held);
            ItemDef plate = Life.Items.Find(Companies.PlateOf(player.client));
            byte flags = 0;
            flags |= player.handsUp ? LifeStatus.HandsUpFlag : (byte)0;
            flags |= player.cuffed ? LifeStatus.CuffedFlag : (byte)0;
            flags |= player.downUntil > Clock() ? LifeStatus.DownFlag : (byte)0;
            flags |= player.crate || player.pallet ? LifeStatus.CrateFlag : (byte)0;
            flags |= player.parcel ? LifeStatus.ParcelFlag : (byte)0;
            flags |= plate != null ? LifeStatus.PlateFlag : (byte)0;
            bool cart = Life.Items.IsCart(def) && (flags & ~LifeStatus.CrateFlag) == 0;
            LifeStatus status = new LifeStatus
            {
                load = player.load, item = plate != null ? (byte)(plate.index + 1) : def != null && (flags == 0 || cart) ? (byte)(def.index + 1) : (byte)0, flags = flags, uniform = player.uniform, action = player.action,
                escortPlusOne = player.Led ? player.escortedBy + 1 : 0, rideId = player.rideId, rideSeat = player.rideSeat
            };
            status.marks |= player.pallet ? LifeStatus.PalletMark : (byte)0;
            status.marks |= player.tied ? LifeStatus.TiedMark : (byte)0;
            status.flags |= player.fighter.blocks && flags == 0 ? LifeStatus.BlockFlag : (byte)0;
            status.blow = player.blow;
            status.blowKind = player.blowKind;
            Medical.Show(player, ref status);
            return status;
        }

        /// <summary>Why somebody cannot use their hands now, or null.</summary>
        public string Blocked(ulong clientId)
        {
            LifePlayer player = Player(clientId);
            if (player == null || Collapsed(clientId))
            {
                return "Not now.";
            }
            string why = player.cuffed ? "You are handcuffed." : player.tied ? "Your hands are tied." : player.bed >= 0 ? "You are lying in bed." : player.downUntil > Clock() ? "You are lying on the ground." : null;
            if (why == null)
            {
                WhyBlocked(player, ref why);
            }
            return why;
        }

        /// <summary>Takes what is in a pocket in the hand, or puts it away (-1, or the same place again).</summary>
        public string Hold(ulong clientId, int slot)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            LifePlayer player = Player(clientId);
            ItemDef def = Life.Items.Find(Items.PackOf(player.owner).ItemAt(slot));
            if (slot >= 0 && slot != player.heldSlot && (def == null || !def.Holdable || slot >= Items.PackOf(player.owner).Size))
            {
                return def == null ? "That pocket is empty." : def.name + " is not something to hold in your hand.";
            }
            player.heldSlot = slot == player.heldSlot || slot < 0 ? -1 : slot;
            player.handsUp = false;
            if (IsDrawn(Held(player)?.id))
            {
                EndProtection(player.owner);
            }
            ShowStatus(player);
            return null;
        }

        /// <summary>What somebody has in the hand, or null.</summary>
        public ItemDef Held(LifePlayer player)
        {
            return player.heldSlot < 0 ? null : Life.Items.Find(Items.PackOf(player.owner).ItemAt(player.heldSlot));
        }

        private void OnPackChanged(long owner)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].owner == owner)
                {
                    ItemDef held = Held(list[i]);
                    if (list[i].heldSlot >= 0 && (held == null || !held.Holdable))
                    {
                        list[i].heldSlot = -1;
                    }
                    ShowStatus(list[i]);
                }
            }
        }

        // ---------------------------------------------------------------- every second

        /// <summary>Everything that goes on by itself. Called about once a second.</summary>
        public void Tick(float seconds)
        {
            hurtIn -= seconds;
            bool hurt = hurtIn <= 0f;
            hurtIn = hurt ? HurtEvery : hurtIn;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                LifePlayer player = list[i];
                player.idle += seconds;
                TickNeeds(player, seconds, hurt);
                CheckCard(player);
            }
            OnSecond();
            tidyIn -= seconds;
            if (tidyIn <= 0f)
            {
                tidyIn = 10f;
                Items.Tidy();
            }
        }

        private void TickNeeds(LifePlayer player, float seconds, bool hurt)
        {
            Citizen c = Of(player.owner);
            int before = Mathf.CeilToInt(c.hunger) * 1000 + Mathf.CeilToInt(c.thirst);
            double saveBefore = Math.Floor(c.onlineSeconds / SaveEvery);
            c.onlineSeconds += seconds;
            if (Collapsed(player.client))
            {
                // Somebody comes round with something in the stomach, so nobody falls down again and again.
                c.hunger = Mathf.Max(c.hunger, 20f);
                c.thirst = Mathf.Max(c.thirst, 20f);
            }
            float speed = seconds * Housing.NeedsSpeed(player.owner);
            float warn = config.needs.warn_below;
            bool fine = c.hunger > warn && c.thirst > warn;
            c.hunger = Mathf.Max(0f, c.hunger - speed * 100f / (config.needs.hunger_minutes * 60f));
            c.thirst = Mathf.Max(0f, c.thirst - speed * 100f / (config.needs.thirst_minutes * 60f));
            if (fine && (c.hunger <= warn || c.thirst <= warn))
            {
                Tell(player.client, c.hunger <= warn ? "You are getting hungry. Eat something soon." : "You are getting thirsty. Drink something soon.");
            }
            int empty = (c.hunger <= 0f ? 1 : 0) + (c.thirst <= 0f ? 1 : 0);
            if (hurt && empty > 0)
            {
                Hurt(player.client, config.needs.hurt_per_minute * empty * HurtEvery / 60f, c.hunger <= 0f ? "hunger" : "thirst");
            }
            if (Mathf.CeilToInt(c.hunger) * 1000 + Mathf.CeilToInt(c.thirst) != before)
            {
                Notify(player.owner, LifeView.Needs);
            }
            if (Math.Floor(c.onlineSeconds / SaveEvery) != saveBefore)
            {
                LifeChange change = new LifeChange();
                WriteCitizen(player.owner, change);
                Store(change);
            }
        }

        public bool IsFed(ulong clientId)
        {
            LifePlayer player = Player(clientId);
            if (player == null)
            {
                return true;
            }
            Citizen c = Of(player.owner);
            return c.hunger > config.needs.warn_below && c.thirst > config.needs.warn_below;
        }
    }
}
