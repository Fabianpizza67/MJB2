using System;
using System.Collections.Generic;
using CityGame.CarTrade;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>
    /// Stealing a load: an unlocked trailer with something in it can be coupled to the truck of somebody else and sold behind the farm. The trailer itself
    /// always comes back, and the driver only loses the pay. The same people as with cars are left alone: who is new, who is away, and who just lost something.
    /// </summary>
    public sealed partial class HaulWorld
    {
        private sealed class HaulTheft
        {
            public DateTime at;
            public string kind;
            public long owner;
            public long thief;
        }

        private const string TakenKind = "stolen";
        private const string SoldKind = "sold";
        private const float SellReach = 30f;
        private readonly List<HaulTheft> thefts = new List<HaulTheft>();

        private void LoadThefts(LifeData data)
        {
            foreach (LifeRow r in data.Rows(HaulTables.Log))
            {
                nextLine = Math.Max(nextLine, r.Long(0) + 1);
                if (r.Text(2) == TakenKind || r.Text(2) == SoldKind)
                {
                    thefts.Add(new HaulTheft { at = r.Time(1) ?? DateTime.UtcNow, kind = r.Text(2), owner = r.Long(4), thief = r.Long(6) });
                }
            }
        }

        private bool Since(string kind, float hours, Predicate<HaulTheft> who)
        {
            DateTime from = life.Now().AddHours(-hours);
            return thefts.Exists(t => t.kind == kind && t.at > from && who(t));
        }

        /// <summary>For the coupling of a trailer: why this person cannot have it, or null.</summary>
        public string WhyNotCouple(ulong client, VehicleEntry trailer)
        {
            LifePlayer p = life.Player(client);
            if (p == null)
            {
                return "Not now.";
            }
            if (Cars.HasKey(p.owner, trailer.saved.id))
            {
                return null;
            }
            HaulJob j = JobWith(trailer.saved.id);
            if (j == null || j.InTrailer <= 0)
            {
                return "That is the trailer of somebody else, and there is nothing in it.";
            }
            if (j.Stolen && j.thief == p.owner)
            {
                return null;
            }
            if (p.duty == Life.Jobs.Police)
            {
                return "Call the driver, or have it brought back at the harbour office.";
            }
            if (trailer.saved.locked)
            {
                return "There is a lock on the pin of this trailer. You need its key.";
            }
            if (p.duty.Length > 0)
            {
                return "Not while you are at work.";
            }
            if (life.IsNewHere(p.owner) || life.IsNewHere(j.owner))
            {
                return life.IsNewHere(p.owner) ? "You are new here. Look around first." : "The driver is new here. Leave it alone.";
            }
            if (!life.Online(j.owner))
            {
                return "The driver is away. The harbour keeps an eye on it.";
            }
            if (Since(TakenKind, Rules.victim_wait_hours, t => t.owner == j.owner))
            {
                return "Somebody took a load of this driver not long ago. Everybody keeps an eye on it now.";
            }
            return Since(SoldKind, Rules.thief_wait_hours, t => t.thief == p.owner) ? "You did this not long ago. Everybody would know you." : null;
        }

        private void OnCoupling(VehicleEntry truck, VehicleEntry trailer, bool coupled, ulong client)
        {
            if (coupled)
            {
                Coupled(trailer, client);
            }
        }

        /// <summary>Somebody hung this trailer behind their truck: its driver, or a thief.</summary>
        public void Coupled(VehicleEntry trailer, ulong client)
        {
            HaulJob j = JobWith(trailer.saved.id);
            LifePlayer p = life.Player(client);
            if (j == null || p == null)
            {
                return;
            }
            if (Cars.HasKey(p.owner, trailer.saved.id))
            {
                if (j.Stolen)
                {
                    Recovered(j);
                    life.TellOwner(j.owner, "Your trailer " + trailer.saved.plate + " is back.");
                }
                return;
            }
            if (j.thief == p.owner)
            {
                return;
            }
            j.thief = p.owner;
            j.stolenAt = life.Now();
            j.hose = false;
            LifeChange change = new LifeChange();
            Write(change, j);
            Log(change, TakenKind, j, p.owner, 0, j.What + ", " + trailer.saved.plate);
            life.Store(change);
            thefts.Add(new HaulTheft { at = life.Now(), kind = TakenKind, owner = j.owner, thief = p.owner });
            life.SetStolen(trailer.saved.id, true, p.owner);
            life.TownCrime("cargo_theft", life.Cars.CarAt(trailer), p.owner, "trailer " + trailer.saved.plate + " with " + j.What);
            life.TellOwner(j.owner, "Somebody couples your trailer " + trailer.saved.plate + " to another truck! Call 112. In " + Mathf.CeilToInt(Rules.fetch_minutes) + " minutes the harbour can have it brought back.");
            life.Notify(j.owner, LifeView.Task);
        }

        /// <summary>Something that drives freight around, with or without a trailer.</summary>
        public bool IsTruck(VehicleEntry car)
        {
            return ModelOf(car).IsSemi || ModelOf(car).kind == "truck" || ModelOf(car).kind == "van";
        }

        /// <summary>A driver who lost a load not long ago is left alone. Null when there is nothing against it.</summary>
        public string WhyNotHijack(VehicleEntry truck)
        {
            VehicleEntry trailer = PartnerOf(truck);
            HaulJob j = trailer != null ? JobWith(trailer.saved.id) : null;
            return j != null && j.InTrailer > 0 && Since(TakenKind, Rules.victim_wait_hours, t => t.owner == j.owner) ? "Somebody took a load of this driver not long ago. Leave them alone." : null;
        }

        /// <summary>Somebody forced the driver out: the load behind the truck is theirs now, as if they had coupled it. What it is, or null.</summary>
        public string TakeOver(VehicleEntry truck, ulong client)
        {
            VehicleEntry trailer = PartnerOf(truck);
            HaulJob j = trailer != null ? JobWith(trailer.saved.id) : null;
            if (j == null || j.InTrailer <= 0)
            {
                return null;
            }
            Coupled(trailer, client);
            return j.What;
        }

        private void Recovered(HaulJob j)
        {
            j.thief = 0;
            j.stolenAt = null;
            Save(j);
            life.SetStolen(j.trailer, false, 0);
            life.Notify(j.owner, LifeView.Task);
        }

        /// <summary>The trailer with what is in it goes back to the yard, whoever has it.</summary>
        private void BringBack(HaulJob j, string text)
        {
            VehicleEntry trailer = Vehicle(j.trailer);
            if (trailer == null)
            {
                return;
            }
            Cars.Uncouple(trailer);
            if (Cars.FreeInYard(true, trailer, out Vector3 spot, out float yaw))
            {
                Cars.BringTo(trailer, spot + Vector3.up * 0.05f, yaw);
            }
            else
            {
                Cars.SetLocked(trailer, true);
            }
            Recovered(j);
            life.TellOwner(j.owner, text);
        }

        private string FetchBack(HaulJob j)
        {
            if (!j.Stolen || !j.stolenAt.HasValue || j.stolenAt.Value.AddMinutes(Rules.fetch_minutes) > life.Now())
            {
                return "Not yet.";
            }
            BringBack(j, "Your trailer is back on the truck yard, locked, with everything in it.");
            return null;
        }

        // ---------------------------------------------------------------- the buyer

        /// <summary>The stolen load that somebody brought to the buyer behind the farm, or null.</summary>
        public HaulJob Brought(LifePlayer player)
        {
            HaulJob j = jobs.Find(x => x.thief == player.owner && x.thief != 0);
            VehicleEntry trailer = j != null ? Vehicle(j.trailer) : null;
            return trailer != null && Flat(life.Cars.CarAt(trailer), ChopYard.Bell) < SellReach ? j : null;
        }

        public long StolenCents(HaulJob j)
        {
            return CompanyRules.Part(j.pay, Rules.stolen_percent * j.quality / 100f);
        }

        /// <summary>The load is sold: the thief gets cash, the driver the whole deposit, and the trailer goes back.</summary>
        public string SellStolen(LifePlayer player, long seen)
        {
            HaulJob j = Brought(player);
            if (j == null)
            {
                return "\"No load, no money.\"";
            }
            if (player.duty.Length > 0 || life.Town != null && life.Town.IsChased(player.client))
            {
                return "\"With the police this close? Get lost!\"";
            }
            long cents = StolenCents(j);
            if (cents != seen)
            {
                return "\"" + Money.Format(cents) + " now.\"";
            }
            VehicleEntry trailer = Vehicle(j.trailer);
            LifeChange change = new LifeChange();
            if (cents > 0 && !life.Crime.StolenCash(WalletAccounts.External, MoneyKind.Bank, player, cents, "Chop shop", change))
            {
                return "\"Not now.\"";
            }
            GiveBack(j, AccountOf(j), j.deposit, "Freight job: " + j.What, change);
            Companies.BookFreight(change, j.company, "freight", j.deposit, j.owner, "Freight job: deposit back, the load was stolen");
            Log(change, SoldKind, j, player.owner, cents, j.What + " sold to a buyer");
            thefts.Add(new HaulTheft { at = life.Now(), kind = SoldKind, owner = j.owner, thief = player.owner });
            End(j, change);
            Cars.Uncouple(trailer);
            if (Cars.FreeInYard(true, trailer, out Vector3 spot, out float yaw))
            {
                Cars.BringTo(trailer, spot + Vector3.up * 0.05f, yaw);
            }
            life.TownCrime("cargo_theft", ChopYard.Bell, player.owner, j.What + " sold");
            life.TellOwner(j.owner, "The load of your freight job was stolen and is gone. The trailer is back on the truck yard and you have your deposit back.");
            life.GoTo(string.Empty);
            return "They empty the trailer in no time, and you hold " + Money.Format(cents) + ". The trailer goes back to the harbour.";
        }
    }
}
