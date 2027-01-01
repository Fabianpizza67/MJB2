using System;
using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Companies;
using CityGame.Life;
using CityGame.Life.EditorTools;
using Unity.Collections;
using Unity.Netcode;

namespace CityGame.Kitchen.EditorTools
{
    /// <summary>What everybody sees of guests: who sits where, the plate in the hands of the waiter, and the one on the table until it is empty.</summary>
    public static partial class SelfTestsKitchen
    {
        /// <summary>Over the network and back, like a player gets it.</summary>
        internal static T Sent<T>(T value) where T : struct, INetworkSerializable
        {
            using (FastBufferWriter writer = new FastBufferWriter(1024, Allocator.Temp, 65536))
            {
                writer.WriteNetworkSerializable(value);
                using (FastBufferReader reader = new FastBufferReader(writer, Allocator.Temp))
                {
                    reader.ReadNetworkSerializable(out T back);
                    return back;
                }
            }
        }

        private static void SeenGuests()
        {
            LifeRig rig = Open(out _, out Company c, FittingKind.Table, FittingKind.Table);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            all.SetOpen(ann, c, true);
            Fitting shelf = Of(c, FittingKind.Shelf);
            List<Fitting> tables = c.fittings.FindAll(f => f.kind == FittingKind.Table && f.placed);
            Check(tables.Count == 2, "two tables: " + tables.Count);
            Fitting Seen(int table) => Sent(FloorView.Of(c, all.IsOpen(c))).Fittings().Find(f => f.id == tables[table].id);
            Stand(rig, c, shelf, Ann);
            rig.Give(Ann, "tomato_soup", 3);
            all.PutGoods(ann, c, shelf, 0, "tomato_soup", 3);
            StockPlace soup = shelf.places[0];
            int came = 0;
            int left = 0;
            all.GuestMoved += (company, table, comes) =>
            {
                came += comes ? 1 : 0;
                left += comes ? 0 : 1;
            };
            Check(Seen(0).guest == 0 && Seen(0).dish == null, "an empty table is empty for everybody");
            GuestOrder first = all.GuestComes(c, tables[0]);
            GuestOrder second = all.GuestComes(c, tables[1]);
            Check(came == 2 && Seen(0).guest > 0 && Seen(1).guest > 0 && Seen(1).guest != Seen(0).guest && Seen(0).dish == "tomato_soup" && !Seen(0).served, "players see who sits where and what they would like");

            ann.crate = true;
            Check(At(rig, c, FittingKind.Register, "guest " + first.id).Contains("hands are full") && first.carrier == ulong.MaxValue, "no plate with a crate in the arms");
            ann.crate = false;
            string take = At(rig, c, FittingKind.Register, "guest " + first.id);
            LifeStatus status = rig.life.StatusOf(ann);
            Check(status.Has(LifeStatus.PlateFlag) && status.item == Items.Find("tomato_soup").index + 1 && status.Stance == Stance.Carry, "everybody sees the waiter with the plate: " + take);
            Check(At(rig, c, FittingKind.Register, "guest " + second.id).Contains("already carry"), "one plate at a time");
            Check(rig.life.Freight.Pack(ann, new PremisesStore(all, c), "apple", 1).Contains("plate"), "and no crate with a plate in the hands");

            // The other guest wants the same soup.
            string key = "table:" + c.id + "." + tables[1].id;
            rig.places[Ann] = ShopFloor.World(ShopFloor.Of(c.premises.building), tables[1], 1f);
            MenuPage page = rig.life.Open(Ann, key, out _);
            rig.life.Choose(Ann, page.key, page.serial, "serve", string.Empty, out string answer);
            Check(all.Guests.Count == 1 && all.Guests[0] == first && first.carrier == ulong.MaxValue && first.basket == null && soup.amount == 2 && soup.reserved == 0, "a plate may go to whoever wants the same: " + answer);
            Check(Seen(1).served && Seen(1).dish == "tomato_soup" && Seen(1).guest > 0 && !rig.life.StatusOf(ann).Has(LifeStatus.PlateFlag), "it stands on the table, and the hands are empty");
            Check(rig.Read(Ann, key).Contains("eating here"), "that guest eats now");
            int look = tables[1].guest;
            all.SetWay(c, CompanyKitchen.Tables, true);
            rig.life.config.kitchen.guest_every_seconds = 5f;
            rig.Pass(rig.life.config.kitchen.guest_eats_seconds - 3f);
            Check(tables[1].guest == look && tables[1].served && left == 0, "nobody else sits down there meanwhile");
            all.SetWay(c, CompanyKitchen.Tables, false);
            Check(left == 1 && Seen(0).guest == 0 && all.Guests.Count == 0, "a guest who is sent away gets up");
            rig.Pass(5f);
            Check(left == 2 && Seen(1).guest == 0 && !Seen(1).served, "and who has eaten leaves");

            // The town freezes the company while the plate is on its way, and then the building is given up.
            GuestOrder third = all.GuestComes(c, tables[0]);
            At(rig, c, FittingKind.Register, "guest " + third.id);
            c.frozen = true;
            At(rig, c, FittingKind.Table, "serve");
            Check(tables[0].guest == 0 && !tables[0].served && soup.amount == 2 && soup.reserved == 0 && !rig.life.StatusOf(ann).Has(LifeStatus.PlateFlag), "a frozen company serves nobody, and the soup is still there");
            c.frozen = false;
            GuestOrder last = all.GuestComes(c, tables[1]);
            At(rig, c, FittingKind.Register, "guest " + last.id);
            all.GiveUp(c, "test");
            Check(all.Guests.Count == 0 && tables[1].guest == 0 && all.PlateOf(Ann) == null && CityGame.Freight.EditorTools.LooseCrates.Of(rig, c, "tomato_soup") == 2, "without a building nobody sits there any more, and the soup is kept");
        }

        private static void SeenWorkers()
        {
            LifeRig rig = Open(out _, out Company c);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            all.SetOpen(ann, c, true);
            int told = 0;
            all.FloorChanged += building => told++;
            Check(!Sent(FloorView.Of(c, all.IsOpen(c))).workers, "nobody of the town behind the register");
            string answer = all.HireWorkers(ann, c, true);
            Check(Sent(FloorView.Of(c, all.IsOpen(c))).workers && told > 0, "town workers are seen as soon as they are hired: " + answer);
            all.SetOpen(ann, c, false);
            Check(!Sent(FloorView.Of(c, all.IsOpen(c))).workers, "and go home when it closes");
            for (int i = 0; i < MarketPlan.Count; i++)
            {
                StallLook look = Sent(all.LookOf(i));
                Check(look.stall == i && !look.rented && look.items.Length == MarketPlan.Places, "a free stall can be sent too: " + (i + 1));
            }
        }
    }
}
