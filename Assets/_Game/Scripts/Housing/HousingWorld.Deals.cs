using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Papers;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>
    /// Renting and buying. Both go with a contract: the town writes it, everybody signs, and at the last signature the money, the home and the signed
    /// paper are stored as one change. So a home cannot be sold twice and money cannot go without the home, also when the server stops in between.
    /// </summary>
    public sealed partial class HousingWorld : IPaperDeals
    {
        private const int MostAsked = 3;
        private readonly Dictionary<long, HomeDeal> deals = new Dictionary<long, HomeDeal>();

        private void LoadDeals(LifeData data)
        {
            life.Papers.Deals = this;
            foreach (LifeRow r in data.Rows(HousingTables.Deals))
            {
                HomeDeal d = new HomeDeal
                {
                    contract = r.Long(0), kind = (DealKind)r.Int(1), number = r.Int(2), asker = r.Long(3), owner = r.Long(4), price = r.Long(5), loan = r.Long(6), paintOk = r.Bool(7),
                    access = (LandlordAccess)r.Int(8)
                };
                deals[d.contract] = d;
            }
        }

        public HomeDeal DealOf(long contract)
        {
            return deals.TryGetValue(contract, out HomeDeal d) ? d : null;
        }

        private HomeDeal AskedBy(long account, int number)
        {
            foreach (HomeDeal d in deals.Values)
            {
                if (d.asker == account && d.number == number)
                {
                    return d;
                }
            }
            return null;
        }

        private int CountAsked(long account)
        {
            int n = 0;
            foreach (HomeDeal d in deals.Values)
            {
                n += d.asker == account ? 1 : 0;
            }
            return n;
        }

        /// <summary>How much of its deposit a home asks.</summary>
        public long DepositFor(long rent)
        {
            return rent * Rules.deposit_days;
        }

        // ---------------------------------------------------------------- writing the paper

        /// <summary>Why this person cannot rent or buy this home now, or null. The same check when the paper is made and at every signature.</summary>
        private string Problem(HomeDeal d)
        {
            Home h = Look(d.number);
            if (h == null || h.Spot == null)
            {
                return "That home is not there any more.";
            }
            if (h.owner != d.owner)
            {
                return h.Address + " has another owner now. Ask again.";
            }
            if (d.asker == h.owner)
            {
                return "This home is yours already.";
            }
            if (d.kind == DealKind.Rent)
            {
                Home now = RentedBy(d.asker);
                return h.let != null ? "Somebody else rents " + h.Address + " already."
                    : h.owner == 0 && d.price != TypeOf(h).rent_cents ? "The rent changed. Ask again."
                    : now != null ? "You rent " + now.Address + " already. Stop that first."
                    : h.owner != 0 && RentedOut(h.owner) >= Rules.most_rented_out ? "The owner rents out too many homes already."
                    : null;
            }
            if (h.owner == 0 && (h.let != null || d.price != TypeOf(h).price_cents))
            {
                return h.let != null ? "Somebody rents " + h.Address + " from the town now." : "The price changed. Ask again.";
            }
            if (OwnedBy(d.asker).Count >= Rules.most_owned)
            {
                return "You own " + Rules.most_owned + " homes already. More is not allowed.";
            }
            if (h.let != null && h.let.tenant != d.asker && RentedOut(d.asker) >= Rules.most_rented_out)
            {
                return "Somebody rents this home, and you rent out " + Rules.most_rented_out + " homes already.";
            }
            return d.loan > 0 ? LoanProblem(d) : null;
        }

        public int RentedOut(long account)
        {
            int n = 0;
            foreach (Home h in homes.Values)
            {
                n += account != 0 && h.owner == account && h.let != null ? 1 : 0;
            }
            return n;
        }

        /// <summary>What the asker has to have in the bank at the last signature.</summary>
        private long NeededFor(HomeDeal d)
        {
            return d.kind == DealKind.Rent ? DepositFor(d.price) + d.price : d.price - d.loan;
        }

        private string MoneyProblem(HomeDeal d, long reader)
        {
            long need = NeededFor(d);
            return BankOf(d.asker) >= need ? null : reader == d.asker ? "You need " + Money.Format(need) + " in your bank account for this." : life.NameOf(d.asker) + " does not have the money in the bank now.";
        }

        /// <summary>Makes the contract for renting or buying and puts it on the screen. Null when that went well.</summary>
        public string Ask(LifePlayer player, Home h, DealKind kind, long loan)
        {
            HomeDeal old = AskedBy(player.owner, h.number);
            if (old != null)
            {
                life.Papers.Cancel(life.Papers.Find(old.contract));
            }
            long price = kind == DealKind.Rent ? RentOf(h) : PriceOf(h);
            if (price <= 0)
            {
                return kind == DealKind.Rent ? "This home is not for rent now." : "This home is not for sale now.";
            }
            if (CountAsked(player.owner) >= MostAsked)
            {
                return MostAsked + " papers about homes wait already. Take one back first, in the Contracts app.";
            }
            HomeDeal d = new HomeDeal
            {
                kind = kind, number = h.number, asker = player.owner, owner = h.owner, price = price, loan = kind == DealKind.Sale ? Math.Max(0, loan) : 0, paintOk = h.owner == 0 || h.paintOk,
                access = h.owner == 0 ? LandlordAccess.Never : h.access
            };
            string no = Problem(d) ?? MoneyProblem(d, player.owner);
            if (no != null)
            {
                return no;
            }
            List<long> signers = new List<long> { player.owner };
            if (h.owner != 0)
            {
                signers.Add(h.owner);
            }
            LifeChange change = new LifeChange();
            Contract c = life.Papers.Fixed((kind == DealKind.Rent ? "Rent agreement " : "Sale of ") + h.Address, TextOf(d, h), player.owner, signers, change);
            d.contract = c.id;
            deals.Add(d.contract, d);
            change.Write(HousingTables.Deals, d.contract, (int)d.kind, d.number, d.asker, d.owner, d.price, d.loan, d.paintOk, (int)d.access);
            life.Store(change);
            life.Papers.ShowTo(player.client, c);
            life.TellOwner(h.owner, life.NameOf(player.owner) + (kind == DealKind.Rent ? " wants to rent " : " wants to buy ") + h.Address + ". The paper is in the Contracts app on your phone.");
            life.Notify(h.owner, LifeView.Phone);
            return null;
        }

        private string TextOf(HomeDeal d, Home h)
        {
            string owner = d.owner == 0 ? "the town" : life.NameOf(d.owner);
            string asker = life.NameOf(d.asker);
            string date = DutchTime.FromUtc(life.Now()).ToString("d-M-yyyy");
            if (d.kind == DealKind.Rent)
            {
                return "Home: " + h.Address + ", a " + TypeName(h.Spot.type) + ".\nLandlord: " + owner + "\nTenant: " + asker + "\nDate: " + date
                    + "\n\n1. The rent is " + Money.Format(d.price) + " a day. It goes from the bank account of the tenant every night, also while the tenant is away. The first day is paid now."
                    + "\n2. The deposit is " + Money.Format(DepositFor(d.price)) + ". The town keeps it, and pays it back at the end when the home is clean and nothing is owed."
                    + "\n3. " + (d.paintOk ? "The tenant may paint, put up wallpaper and change the floors." : "The tenant may not paint, put up wallpaper or change the floors without asking the landlord.")
                    + "\n4. " + (d.access == LandlordAccess.Never ? "The landlord has no key and does not come in." : d.access == LandlordAccess.Always ? "The landlord has no key, but may come in at any time."
                        : "The landlord has no key. The landlord may come in for a visit that is announced " + Minutes(Rules.visit_after_minutes) + " before.")
                    + "\n5. After " + Rules.unpaid_days + " days without paying, the tenant loses the home. What stands in it goes outside the front door, in crates."
                    + "\n6. The tenant can leave on any day. " + (d.owner == 0 ? "The town does not end this agreement." : "The landlord can end this agreement with " + Rules.notice_days + " days of notice.")
                    + "\n\nThe town does what is written here as soon as everybody signed.";
            }
            long fee = d.owner != 0 ? FeeOf(d.price) : 0;
            return "Home: " + h.Address + ", a " + TypeName(h.Spot.type) + ".\nSeller: " + owner + "\nBuyer: " + asker + "\nDate: " + date
                + "\n\n1. The price is " + Money.Format(d.price) + ", from the bank account of the buyer."
                + (d.loan > 0 ? "\n2. The bank of the town lends " + Money.Format(d.loan) + " of it. The buyer pays back " + Money.Format(WithInterest(d.loan)) + ": " + Money.Format(DayOf(d.loan)) + " every night for "
                    + Rules.loan_days + " days. After " + Rules.unpaid_days + " days without paying, the town can take the home." : "\n2. The buyer borrows nothing for it.")
                + (fee > 0 ? "\n3. The seller pays " + Money.Format(fee) + " of the price to the town." : "\n3. There are no other costs.")
                + (h.let != null ? "\n4. " + life.NameOf(h.let.tenant) + " rents this home and stays. The buyer becomes the landlord, on the same terms." : "\n4. The home is empty. The buyer gets a new lock and key.")
                + "\n\nThe town does what is written here as soon as everybody signed.";
        }

        private static string Minutes(float minutes)
        {
            return minutes >= 90f ? Math.Round(minutes / 60f) + " hours" : Math.Round(minutes) + " minutes";
        }

        private long FeeOf(long price)
        {
            return (long)Math.Round(price * (double)Rules.sale_fee_percent / 100.0);
        }

        // ---------------------------------------------------------------- for the contracts (IPaperDeals)

        public string WhyNot(Contract c, LifePlayer signer)
        {
            HomeDeal d = DealOf(c.id);
            return d == null ? "This paper is not worth anything any more." : Problem(d) ?? MoneyProblem(d, signer.owner);
        }

        public string Execute(Contract c, LifeChange change)
        {
            HomeDeal d = DealOf(c.id);
            string no = d == null ? "This paper is not worth anything any more." : Problem(d) ?? MoneyProblem(d, 0);
            if (no != null)
            {
                return no;
            }
            no = d.kind == DealKind.Rent ? Rent(d, HomeAt(d.number), change) : Sell(d, HomeAt(d.number), change);
            if (no == null)
            {
                done = d;
                deals.Remove(d.contract);
                change.Delete(HousingTables.Deals, d.contract);
            }
            return no;
        }

        private string Rent(HomeDeal d, Home h, LifeChange change)
        {
            long deposit = DepositFor(d.price);
            string from = AccountOf(d.asker);
            if (!Move(from, CompanyWorld.Escrow, deposit, "Deposit " + h.Address, change))
            {
                return "The money is not there.";
            }
            if (!Move(from, AccountOf(h.owner), d.price, "Rent " + h.Address, change))
            {
                Move(CompanyWorld.Escrow, from, deposit, "Deposit " + h.Address, change);
                return "The money is not there.";
            }
            if (h.owner == 0)
            {
                life.Companies.BookTown(change, "home rent", d.price, 0, h.Address);
            }
            else
            {
                life.Tax.Earned(h.owner, d.price, change);
            }
            h.let = new Let { tenant = d.asker, rent = d.price, deposit = deposit, paintOk = d.paintOk, access = d.access, contract = d.contract, since = life.Now(), paidDay = Today };
            h.since = life.Now();
            h.rentCents = 0;
            h.dirt = 0;
            Clear(h, change);
            Write(change, h);
            WriteLet(change, h);
            CheckStarter(d.asker, change);
            Say(change, d.asker, h.number, "rent", d.price, "You rent " + h.Address + " now, for " + Money.Format(d.price) + " a day. Your key is in your pocket.");
            Say(change, h.owner, h.number, "rent", d.price, life.NameOf(d.asker) + " rents " + h.Address + " from you now.");
            return null;
        }

        private string Sell(HomeDeal d, Home h, LifeChange change)
        {
            long before = h.owner;
            string buyer = AccountOf(d.asker);
            string seller = AccountOf(before);
            HomeLoan old = LoanOn(h.number);
            long fee = before != 0 ? FeeOf(d.price) : 0;
            // The loan of the seller is paid from the price, and the rest of it from their account. That has to be there before anything moves.
            if (old != null && BankOf(before) + d.price - fee < old.left)
            {
                return life.NameOf(before) + " cannot pay back the loan on this home with this price.";
            }
            if (!Move(buyer, seller, d.price - d.loan, "Home " + h.Address, change))
            {
                return "The money is not there.";
            }
            Move(WalletAccounts.External, seller, d.loan, "Home loan " + h.Address, change);
            Move(seller, WalletAccounts.Government, fee, "Fee for selling " + h.Address, change);
            life.Companies.BookTown(change, before == 0 ? "home sale" : "home fee", before == 0 ? d.price : fee, 0, h.Address);
            if (old != null)
            {
                Move(seller, WalletAccounts.External, old.left, "Home loan paid back", change);
                EndLoan(old, change);
            }
            if (before != 0 && h.let == null)
            {
                Clear(h, change);
            }
            // A tenant who buys the home does not rent it any more.
            if (h.let != null && h.let.tenant == d.asker)
            {
                PayDeposit(h, h.let.deposit, change);
                change.Delete(HousingTables.Lets, h.number);
                h.let = null;
            }
            h.owner = d.asker;
            h.saleCents = 0;
            h.rentCents = 0;
            h.agent = 0;
            h.since = life.Now();
            Write(change, h);
            if (d.loan > 0)
            {
                StartLoan(d, change);
            }
            CheckStarter(d.asker, change);
            Say(change, d.asker, h.number, "bought", d.price, "You own " + h.Address + " now." + (h.let == null ? " Your key is in your pocket." : " " + life.NameOf(h.let.tenant) + " rents it from you."));
            Say(change, before, h.number, "sold", d.price - fee, "You sold " + h.Address + " to " + life.NameOf(d.asker) + " for " + Money.Format(d.price) + (fee > 0 ? ", " + Money.Format(fee) + " of it for the town." : "."));
            return null;
        }

        /// <summary>Everything that stands in a home goes in crates to the front door of its owners, and the roommates go. For a home that gets other people.</summary>
        private void Clear(Home h, LifeChange change)
        {
            for (int i = h.pieces.Count - 1; i >= 0; i--)
            {
                Out(h.pieces[i], change, h.number);
            }
            life.Freight.HomeLeft(change, h.number);
            for (int i = 0; i < h.mates.Count; i++)
            {
                change.Delete(HousingTables.Mates, h.number, h.mates[i]);
                left.Add(h.mates[i]);
            }
            h.mates.Clear();
            pendingPieces.Add(h.number);
        }

        /// <summary>The deal of the last signature, until it is stored.</summary>
        private HomeDeal done;
        private readonly List<long> left = new List<long>();
        private readonly List<int> pendingPieces = new List<int>();

        public void Executed(Contract c)
        {
            HomeDeal d = done;
            done = null;
            if (d == null || d.contract != c.id)
            {
                return;
            }
            Home h = HomeAt(d.number);
            // A home that is sold with its tenant keeps its lock.
            if (h.let == null || h.let.contract == c.id)
            {
                PutStrangersOut(h);
                NewLock(h);
            }
            Changed(h);
            CancelOthers(h.number);
            for (int i = 0; i < c.signers.Count; i++)
            {
                BackToStarter(c.signers[i].account);
            }
        }

        private void TellRooms()
        {
            for (int i = 0; i < pendingPieces.Count; i++)
            {
                PiecesChanged?.Invoke(pendingPieces[i]);
            }
            pendingPieces.Clear();
        }

        /// <summary>After a change of owner, tenant or roommates is stored: the street, the phones and those who left.</summary>
        private void Changed(Home h)
        {
            Refresh(h);
            TellRooms();
            List<long> gone = new List<long>(left);
            left.Clear();
            for (int i = 0; i < gone.Count; i++)
            {
                life.TellOwner(gone[i], "You do not live at " + h.Address + " any more. What was yours stands " + Outside(gone[i], h.number) + ".");
                BackToStarter(gone[i]);
            }
        }

        private void CancelOthers(int number)
        {
            List<HomeDeal> others = new List<HomeDeal>();
            foreach (HomeDeal d in deals.Values)
            {
                if (d.number == number)
                {
                    others.Add(d);
                }
            }
            for (int i = 0; i < others.Count; i++)
            {
                if (Problem(others[i]) != null)
                {
                    life.TellOwner(others[i].asker, HomeBook.Address(number) + " went to somebody else. Your paper is thrown away.");
                    life.Papers.Cancel(life.Papers.Find(others[i].contract));
                }
            }
        }

        public void Gone(Contract c, LifeChange change)
        {
            if (deals.Remove(c.id))
            {
                change.Delete(HousingTables.Deals, c.id);
            }
        }
    }
}
