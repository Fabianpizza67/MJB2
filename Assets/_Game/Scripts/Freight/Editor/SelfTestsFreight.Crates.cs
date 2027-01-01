using System.Collections.Generic;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Freight.EditorTools
{
    /// <summary>Crates on the street: piles, the clock that says who may take one, carts, and that there is no end to them.</summary>
    public static partial class SelfTestsFreight
    {
        /// <summary>Outside, far from every building.</summary>
        private static readonly Vector3 Street = new Vector3(2000f, 0f, 2000f);

        /// <summary>Somebody gets a crate with flour of the mill out of nothing and puts it down here.</summary>
        private static Crate Put(Town t, ulong who, Vector3 at, int number = 1)
        {
            LifeChange change = new LifeChange();
            Stock(t, t.mill, Flour, number);
            Stand(t, who, t.mill);
            t.Freight.Pack(t.P(who), Store(t, t.mill), Flour, number);
            Crate c = t.Freight.CarriedBy(t.P(who).owner);
            t.rig.places[who] = at;
            t.Freight.PutDown(t.P(who));
            return c;
        }

        private static void NoLimits()
        {
            Town t = Make();
            List<Crate> all = new List<Crate>();
            for (int i = 0; i < 260; i++)
            {
                all.Add(Put(t, Ann, Street + new Vector3(i % 20 * 3f, 0f, i / 20 * 3f)));
            }
            Check(all.TrueForAll(c => c != null && c.place == CratePlace.Ground) && t.Freight.Count == 260, "there is no end to the crates of one company: " + t.Freight.Count);

            List<Crate> pile = new List<Crate>();
            for (int i = 0; i < 9; i++)
            {
                pile.Add(Put(t, Ann, Street + Vector3.left * 40f));
            }
            bool apart = true;
            for (int i = 0; i < 9; i++)
            {
                for (int k = 0; k < i; k++)
                {
                    Vector3 d = pile[i].at - pile[k].at;
                    apart &= Mathf.Abs(d.x) > 0.6f || Mathf.Abs(d.z) > 0.45f || Mathf.Abs(d.y) > CrateSpots.Tall - 0.01f;
                }
                apart &= pile[i].at.y < CrateSpots.Highest;
            }
            Check(apart, "crates that are put down at one place stand on top of and beside each other, never in each other");
            Crate low = pile.Find(c => c.at.y < 0.01f && pile.Exists(o => o != c && o.at.y > 0.1f && Mathf.Abs(o.at.x - c.at.x) < 0.1f && Mathf.Abs(o.at.z - c.at.z) < 0.1f));
            Vector3 was = low.at;
            t.rig.places[Ann] = was;
            t.Freight.PickUp(t.P(Ann), low.id);
            Check(pile.Exists(c => c != low && (c.at - was).sqrMagnitude < 0.001f) && pile.TrueForAll(c => c == low || c.at.y > -0.01f), "what stood on it comes down");

            CrateDoor door = CrateSpots.Of(CityGame.World.Interiors.HomeBook.Work + t.bakery.premises.building);
            LifeChange change = new LifeChange();
            t.Freight.Deliver(change, door, t.bakery.id, 0, Flour, 40 * 30, 0);
            t.rig.life.Store(change);
            List<Crate> brought = t.Freight.AllOf(t.bakery.id);
            bool neat = brought.Count == 30;
            for (int i = 0; i < brought.Count; i++)
            {
                neat &= brought[i].Outside && brought[i].amount == 40 && CrateSpots.AtBuilding(door.building, brought[i].at);
                for (int k = 0; k < i; k++)
                {
                    neat &= (brought[i].at - brought[k].at).sqrMagnitude > 0.1f;
                }
            }
            Check(neat, "a delivery of thirty crates stands in piles outside the door");
            LifeDatabase.Same("freight, hundreds of crates", t.rig);
        }

        private static void Clock()
        {
            Town t = Make();
            Crate c = Put(t, Ann, Street);
            t.rig.places[Bob] = Street;
            Check(c.Outside && t.Freight.ClaimOf(t.P(Bob), c) == CrateClaim.Wait && t.Freight.PickUp(t.P(Bob), c.id).Contains("only Molen Noord"), "in the first hour only the owner takes it");
            t.rig.now = t.rig.now.AddMinutes(61);
            Check(t.Freight.ClaimOf(t.P(Ann), c) == CrateClaim.Own && t.Freight.ClaimOf(t.P(Bob), c) == CrateClaim.Theft, "after that it is theft");
            t.Freight.UseCrate(Bob, c.id, out string page);
            Check(page == "crate:" + c.id && t.rig.Read(Bob, page).Contains("theft"), "and the page says so first");
            t.rig.told.Clear();
            t.Freight.PickUp(t.P(Bob), c.id);
            t.rig.places[Bob] = Street + Vector3.right * 50f;
            t.Freight.PutDown(t.P(Bob));
            Check(c.company == t.mill.id && t.rig.told.Exists(s => s.Contains("carries off")), "a stolen crate stays of its owner");
            System.DateTime since = c.since.Value;
            t.rig.now = t.rig.now.AddHours(70.5);
            Check(!t.Freight.IsFree(c), "not free yet");
            t.rig.now = t.rig.now.AddHours(1);
            Check(t.Freight.IsFree(c) && c.since == since, "three days after it was put outside it is for everybody, also when a thief moved it");
            t.rig.told.Clear();
            t.rig.places[Cor] = c.at;
            t.Freight.PickUp(t.P(Cor), c.id);
            Check(t.Freight.CarriedBy(3) == c && FreightWorld.OwnerOf(c) == 3 && !t.rig.told.Exists(s => s.Contains("carries off")), "then whoever takes it has it");

            // Inside a shop nobody else takes anything, however long it stands there.
            Crate inside = Put(t, Ann, ShopSpot(t));
            t.rig.places[Bob] = inside.at;
            t.rig.now = t.rig.now.AddDays(10);
            Check(!inside.since.HasValue && inside.inside != 0 && t.Freight.PickUp(t.P(Bob), inside.id).Contains("keep an eye") && t.Freight.CarriedBy(2) == null, "inside a shop there is no clock");

            // A crate that waits for somebody who is not there.
            t.rig.life.Leave(Ann);
            LifeChange change = new LifeChange();
            t.Freight.Deliver(change, CrateSpots.OfKind("hall", "hall"), 0, 1, "apple", 5, 0, true);
            t.rig.life.Store(change);
            Crate waits = null;
            foreach (Crate one in t.Freight.Crates)
            {
                waits = one.item == "apple" ? one : waits;
            }
            t.rig.places[Bob] = waits.at;
            t.rig.now = t.rig.now.AddDays(30);
            t.rig.Pass(7f);
            Check(!waits.since.HasValue && t.Freight.PickUp(t.P(Bob), waits.id).Contains("waits for"), "a crate that waits for its owner is safe until they come");
            t.rig.Join(Ann);
            t.rig.Pass(7f);
            Check(waits.since.HasValue && t.Freight.ClaimOf(t.P(Bob), waits) == CrateClaim.Wait, "then its clock starts");
            LifeDatabase.Same("freight, the clock of crates", t.rig);
        }

        private static Vector3 ShopSpot(Town t)
        {
            return CityGame.Companies.ShopFloor.World(CityGame.Companies.ShopFloor.Of(t.mill.premises.building), t.mill.fittings[0], 1.2f);
        }

        private static void Carts()
        {
            Town t = Make();
            LifePlayer ann = t.P(Ann);
            for (int i = 0; i < 12; i++)
            {
                Put(t, Ann, Street);
            }
            t.rig.Give(Ann, Items.HandTruck, 1);
            t.rig.life.Hold(Ann, 0);
            int Lift(int want)
            {
                int n = 0;
                foreach (Crate c in new List<Crate>(t.Freight.Crates))
                {
                    if (c.place == CratePlace.Ground && n < want)
                    {
                        t.rig.places[Ann] = c.at;
                        n += t.Freight.PickUp(ann, c.id).Contains("full") ? 0 : 1;
                    }
                }
                return n;
            }
            Lift(6);
            Check(t.Freight.AllCarriedBy(1).Count == FreightRules.HandTruck && t.rig.life.StatusOf(ann).Pushes && t.rig.life.StatusOf(ann).load == 4, "a hand truck moves four at once");
            t.atVehicle = Ann;
            t.Freight.Load(ann);
            Check(t.Freight.InVehicle(t.vehicle) == 3 && t.Freight.AllCarriedBy(1).Count == 1, "loading takes all that fits");
            t.rig.life.Hold(Ann, 0);
            Check(t.Freight.AllCarriedBy(1).Count == 1, "one crate can stay in the arms without the cart");
            t.rig.places[Ann] = Street + Vector3.back * 30f;
            t.Freight.PutDown(ann);
            t.rig.life.Hold(Ann, 0);
            t.key = 1;
            string said = t.Freight.TakeOut(ann, t.Freight.SpaceNear(ann).Value, out _);
            Check(t.Freight.AllCarriedBy(1).Count == 3 && t.Freight.InVehicle(t.vehicle) == 0, "unloading fills the cart: " + said);
            t.rig.life.Hold(Ann, 0);
            t.rig.Pass(1f);
            Check(t.Freight.AllCarriedBy(1).Count == 1, "without the cart only one stays in the arms, the others stand on the ground");
            Check(Things(t, Flour) == 12, "and nothing is lost");
            LifeDatabase.Same("freight, carts", t.rig);
        }
    }
}
