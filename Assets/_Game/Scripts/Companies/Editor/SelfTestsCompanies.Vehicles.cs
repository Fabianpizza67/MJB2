using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Vans, trucks and tractors of companies: paying, keys by role, rent at midnight, giving back, and closing.</summary>
    public static partial class SelfTestsCompanies
    {
        private static void WorkVehicles()
        {
            LifeRig rig = Open(out TestWalletService wallet, out Company c, 2000000);
            CompanyWorld all = rig.life.Companies;
            VehicleService cars = new VehicleService(null, new SavedVehicles());
            rig.life.Cars.Cars = () => cars;
            rig.life.Cars.InUse = car => false;
            LifePlayer ann = rig.life.Player(Ann);
            rig.life.Admin("Tester", "givecompany", new System.Collections.Generic.List<string> { c.id.ToString(), "10000" });
            long start = wallet.GetBank(c.Account);
            WorkVehiclePrice van = rig.life.config.company.vehicles[1];
            Check(start >= 1000000 && van.model == "lindro_vrachter", "there is money in the account for the test");

            string no = all.TakeVehicle(rig.life.Player(Bob), c, van.model, false, van.buy_cents, out VehicleEntry none);
            Check(none == null && wallet.GetBank(c.Account) == start, "somebody from outside cannot buy one: " + no);
            no = all.TakeVehicle(ann, c, van.model, false, van.buy_cents - 1, out none);
            Check(none == null && wallet.GetBank(c.Account) == start, "nor for another price than the one of now: " + no);
            string yes = all.TakeVehicle(ann, c, van.model, false, van.buy_cents, out VehicleEntry bought);
            Check(bought != null && bought.saved.ownerAccountId == 0 && wallet.GetBank(c.Account) == start - van.buy_cents && all.CompanyOfVehicle(bought.saved.id) == c, "a van from the account of the company: " + yes);

            Check(all.VehicleKey(1, bought) == true && all.VehicleKey(2, bought) == false && all.VehicleKey(0, bought) == false, "the owner has the key, a stranger not");
            Hire(rig, c, Bob, "Bob");
            Staff bob = c.StaffOf(2);
            bob.rights = Rights.Restock;
            Check(rig.life.HasCarKey(2, bought) == false && rig.life.MayStart(2, bought) == false, "somebody at work without the box for driving has no key");
            bob.rights = Rights.Order | Rights.Hire | Rights.Prices;
            no = all.TakeVehicle(rig.life.Player(Bob), c, van.model, true, van.rent_cents, out none);
            Check(none == null && all.GiveBack(rig.life.Player(Bob), c, bought.saved.id, all.VehicleValue(all.VehiclesOf(c)[0])).Contains("not a vehicle") && all.VehiclesOf(c).Count == 1,
                "whoever orders goods does not buy or sell vans: " + no);
            bob.rights = Rights.Drive;
            Check(rig.life.HasCarKey(2, bought) == true && rig.life.MayStart(2, bought) == true, "with the box they have");
            VehicleEntry other = cars.Create(3, "x", 0, 0, new UnityEngine.Vector3(500f, 0f, 0f), 0f, true);
            Check(all.VehicleKey(1, other) == null, "a car of a person keeps the normal rule");

            WorkVehiclePrice truck = rig.life.config.company.vehicles[2];
            long before = wallet.GetBank(c.Account);
            all.TakeVehicle(ann, c, truck.model, true, truck.rent_cents, out VehicleEntry rented);
            Check(rented != null && wallet.GetBank(c.Account) == before - truck.rent_cents, "a truck for the day: the first day is paid at once");
            before = wallet.GetBank(c.Account);
            long rent = rig.life.config.company.rent_per_day_cents;
            Midnight(rig);
            long wages = before - wallet.GetBank(c.Account) - truck.rent_cents - rent;
            Check(wages >= 0 && wages <= 6000 && all.VehiclesOf(c).Count == 2, "at midnight the rent of the truck is taken once, not that of the bought van (" + (before - wallet.GetBank(c.Account)) + ")");

            CompanyVehicle row = all.VehiclesOf(c).Find(v => v.car == bought.saved.id);
            long worth = all.VehicleValue(row);
            Check(worth > 0 && worth < van.buy_cents, "a bought one is worth less than was paid: " + Money.Format(worth));
            before = wallet.GetBank(c.Account);
            no = all.GiveBack(ann, c, bought.saved.id, worth + 1);
            Check(all.VehiclesOf(c).Count == 2 && wallet.GetBank(c.Account) == before, "not for another amount than the one shown: " + no);
            all.VehicleBusy = id => "There are crates in it.";
            no = all.GiveBack(ann, c, bought.saved.id, worth);
            Check(all.VehiclesOf(c).Count == 2 && no.Contains("crates"), "not with goods in it: " + no);
            all.VehicleBusy = id => null;
            all.GiveBack(ann, c, bought.saved.id, worth);
            string twice = all.GiveBack(ann, c, bought.saved.id, worth);
            Check(all.VehiclesOf(c).Count == 1 && wallet.GetBank(c.Account) == before + worth && cars.FindId(bought.saved.id) == null, "sold back once, also when it is asked twice: " + twice);

            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Companies.CompanyOfVehicle(rented.saved.id) != null && next.life.Companies.CompanyOfVehicle(bought.saved.id) == null, "after a restart the company still has the truck, and not the van");
            LifeDatabase.Same("company vehicles", rig);

            // The end of a rent: what is broken, empty or not paid comes on the bill.
            CompanyVehicle lent = all.VehiclesOf(c).Find(v => v.car == rented.saved.id);
            Check(all.RentBill(lent) == 0, "a rented one that is as it was costs nothing at the end");
            rented.saved.fuel = 0f;
            rented.saved.engineBroken = true;
            lent.unpaid = 1;
            long bill = all.RentBill(lent);
            Check(bill > truck.rent_cents + cars.RepairCost(rented) && cars.RepairCost(rented) > 0, "an empty tank, a broken engine and an open day: " + Money.Format(bill));
            Check(all.TakeOut(ann, c, 100).Contains("rent"), "the owner takes no money out while rent is open");
            Check(rig.Read(Ann, "covehicles:" + c.id).Contains(Money.Format(bill) + " for damage"), "the page says what it costs");
            before = wallet.GetBank(c.Account);
            no = all.GiveBack(ann, c, rented.saved.id, 0);
            Check(all.VehiclesOf(c).Count == 1 && wallet.GetBank(c.Account) == before, "it cannot be given back as if nothing happened: " + no);
            Spend(wallet, c, before - 1);
            no = all.GiveBack(ann, c, rented.saved.id, bill);
            Check(all.VehiclesOf(c).Count == 1 && no.Contains("damage"), "nor without the money for it: " + no);
            wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, before - 1, "test");
            all.PutIn(ann, c, 1000);
            Check(lent.unpaid == 0 && wallet.GetBank(c.Account) == before + 1000 - truck.rent_cents, "money that is put in pays the open day first");
            bill = all.RentBill(lent);
            before = wallet.GetBank(c.Account);
            yes = all.GiveBack(ann, c, rented.saved.id, bill);
            Check(all.VehiclesOf(c).Count == 0 && before - wallet.GetBank(c.Account) == bill && cars.FindId(rented.saved.id) == null, "with the bill paid it is over: " + yes);
            LifeDatabase.Same("the end of a rent", rig);

            all.TakeVehicle(ann, c, truck.model, true, truck.rent_cents, out rented);
            wallet.TryTransfer(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, wallet.GetBank(c.Account), "test");
            all.Remove(c, "Tester");
            Check(all.CompanyOfVehicle(rented.saved.id) == null && cars.FindId(rented.saved.id) == null, "a company that stops has no vehicles any more");
        }
    }
}
