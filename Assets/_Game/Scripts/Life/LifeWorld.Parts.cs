using System.Collections.Generic;
using CityGame.Bikes;
using CityGame.Boats;
using CityGame.CarTrade;
using CityGame.Races;
using CityGame.Companies;

namespace CityGame.Life
{
    /// <summary>Puts the parts together: which of them hear that somebody comes, leaves, waits a second or uses something.</summary>
    public sealed partial class LifeWorld
    {
        /// <summary>Somebody reported a picture: an admin has to look.</summary>
        internal static event System.Action PictureReported;

        /// <summary>Somebody reported something on television, or sent a web video in: an admin has to look. With what it is.</summary>
        internal static event System.Action<string> TvNeedsAdmin;

        /// <summary>The numbers that the town can change, like the sales tax.</summary>
        public TownRuleBook TownRules { get; private set; }

        /// <summary>The companies of players and their shops.</summary>
        public CompanyWorld Companies { get; private set; }

        /// <summary>Contracts and signatures.</summary>
        public CityGame.Papers.PaperWorld Papers { get; private set; }

        /// <summary>Homes that players rent and buy, their loans and furniture.</summary>
        public CityGame.Housing.HousingWorld Housing { get; private set; }

        /// <summary>The fields in the polder.</summary>
        public CityGame.Farms.FarmWorld Farms { get; private set; }

        /// <summary>The car dealer, used cars, pumps, the garage and the driving school.</summary>
        public CarWorld Cars { get; private set; }

        /// <summary>Things in the boot of a car.</summary>
        public BootWorld Boot { get; private set; }

        /// <summary>Freight jobs of the harbour, hired trucks and the truck licence.</summary>
        public CityGame.Haulage.HaulWorld Haul { get; private set; }

        /// <summary>People who drive others in their own car.</summary>
        public CityGame.Hailing.HailWorld Hailing { get; private set; }

        /// <summary>112 and 911.</summary>
        public CityGame.Emergency.EmergencyWorld Emergency { get; private set; }

        /// <summary>Boats of players and rented ones.</summary>
        public BoatWorld Boats { get; private set; }

        /// <summary>Bikes of players and rental bikes.</summary>
        public BikeWorld Bikes { get; private set; }

        /// <summary>The bus line.</summary>
        public CityGame.Transit.TransitWorld Transit { get; private set; }

        /// <summary>The racetrack: times, races and bets.</summary>
        public RaceWorld Races { get; private set; }

        /// <summary>Injuries, the ambulance and the hospital.</summary>
        public CityGame.Medical.MedicalWorld Medical { get; private set; }

        /// <summary>The invented drugs: labs, selling, addiction and what the police does about it.</summary>
        public CityGame.Drugs.DrugWorld Drugs { get; private set; }

        /// <summary>Fighting, guns, robberies, evidence and dirty money.</summary>
        public CityGame.Crime.CrimeWorld Crime { get; private set; }

        /// <summary>The tax on what somebody earns on a day.</summary>
        public IncomeTax Tax { get; private set; }

        /// <summary>Who is the chief of police.</summary>
        public PoliceChief Police { get; private set; }

        /// <summary>What players wear and have in their wardrobe.</summary>
        public CityGame.Clothing.ClothingWorld Clothing { get; private set; }

        /// <summary>Pictures of players: who has which, and reports.</summary>
        public CityGame.Pictures.PictureWorld Pictures { get; private set; }

        /// <summary>Clothes that players drew, and who may use them.</summary>
        public CityGame.Clothing.DesignWorld Designs { get; private set; }

        /// <summary>Television channels of players, their shows, recordings and videos.</summary>
        public CityGame.Tv.TvWorld Tv { get; private set; }

        private ServicePrices services;

        partial void LoadParts(LifeData data)
        {
            LoadJobs(data);
            LoadLaw(data);
            LoadGear(data);
            AddShops();
            AddJobMenus();
            AddLocker();
            AddFineMenus();
            AddBooking();
            AddPoliceMenus();
            AddWaterMenus();
            AddLifts();
            LoadWelcome(data);
            TownRules = new TownRuleBook(this, data);
            AddTuningRules();
            services = new ServicePrices(config);
            TownRules.AddMoney(config, services);
            Tax = new IncomeTax(this, data);
            Police = new PoliceChief(this, data);
            Pictures = new CityGame.Pictures.PictureWorld(this, data);
            Pictures.Reported += () => PictureReported?.Invoke();
            Designs = new CityGame.Clothing.DesignWorld(this, data);
            Clothing = new CityGame.Clothing.ClothingWorld(this, data);
            Medical = new CityGame.Medical.MedicalWorld(this, data);
            Drugs = new CityGame.Drugs.DrugWorld(this, data);
            Companies = new CompanyWorld(this, data);
            Papers = new CityGame.Papers.PaperWorld(this, data);
            Farms = new CityGame.Farms.FarmWorld(this, data);
            Housing = new CityGame.Housing.HousingWorld(this, data);
            Tv = new CityGame.Tv.TvWorld(this, data);
            Tv.AdminNeeded += what => TvNeedsAdmin?.Invoke(what);
            Cars = new CarWorld(this, data);
            LoadFreight(data);
            Boot = new BootWorld(this, data);
            Haul = new CityGame.Haulage.HaulWorld(this, data);
            Hailing = new CityGame.Hailing.HailWorld(this, data);
            Emergency = new CityGame.Emergency.EmergencyWorld(this);
            Boats = new BoatWorld(this, data);
            Bikes = new BikeWorld(this, data);
            Transit = new CityGame.Transit.TransitWorld(this);
            Races = new RaceWorld(this, data);
            Town = new CityGame.Town.TownWorld(this);
            Crime = new CityGame.Crime.CrimeWorld(this, data);
            Pack.More = Crime.CarryRoom;
            Economy.DirtyCash.Holds = Crime.Marked;
            Economy.DirtyCash.Cashier = Crime.PayCashier;
            Economy.DirtyCash.Dropped = Crime.TakeDropped;
            Economy.DirtyCash.Found = Crime.FoundStolen;
            Economy.CashMachines.Refuse = Crime.WhyNoDeposit;
        }

        partial void OnJoin(LifePlayer player)
        {
            Clothing.Join(player);
            Drugs.Join(player);
            Medical.Join(player);
            JobsJoin(player);
            LawJoin(player);
            WelcomeJoin(player);
            Papers.Join(player);
            Boats.Join(player);
            Haul.Join(player);
            Crime.Join(player);
        }

        partial void OnLeave(LifePlayer player)
        {
            Tv.Leave(player);
            Clothing.Leave(player);
            Crime.Leave(player);
            Medical.Leave(player);
            Drugs.Leave(player);
            Hailing.Leave(player);
            Emergency.Leave(player);
            Freight.Leave(player);
            Haul.Leave(player);
            Companies.Leave(player);
            Papers.Leave(player);
            Housing.Leave(player);
            Cars.Leave(player);
            Boats.Leave(player);
            Bikes.Leave(player);
            Transit.Leave(player);
            Races.Leave(player);
            LawLeave(player);
            JobsLeave(player);
        }

        partial void OnSecond()
        {
            services.Second();
            JobsSecond();
            Police.Second();
            WorkSecond();
            FinesSecond();
            ArrestSecond();
            CrimeSecond();
            CheckPoliceCars();
            WelcomeSecond();
            Companies.Second();
            Hailing.Second();
            Emergency.Second();
            Papers.Second();
            Farms.Second();
            Housing.Second();
            Cars.Second();
            Freight.Second();
            Haul.Second();
            Boats.Second();
            Bikes.Second();
            Transit.Second();
            Races.Second();
            Drugs.Second();
            Medical.Second();
            Crime.Second();
            Clothing.Second();
            Tv.Second();
            Town.RidesSecond();
        }

        partial void AtSpot(LifePlayer player, int spot, ref string answer)
        {
            answer = spot == CityGame.Freight.FreightWorld.StepSpot ? Freight.UseStep(player) : spot == CityGame.Haulage.HaulWorld.Spot ? Haul.UseSpot(player) : spot == CompanyWorld.TowSpot ? Companies.UseTow(player) : WorkSpot(player, spot);
        }

        partial void FillTask(LifePlayer player, TaskView view)
        {
            WorkTask(player, view);
            LawTask(player, view);
            Medical.FillTask(player, view);
            Companies.FillTask(player, view);
            Companies.TowTask(player, view);
            Companies.TestDriveTask(player, view);
            Hailing.FillTask(player, view);
            Emergency.FillTask(player, view);
            Haul.FillTask(player, view);
            Freight.FillTask(player, view);
            Farms.FillTask(player, view);
            WelcomeTask(player, view);
            Cars.FillTask(player, view);
            Freight.FillNews(player, view);
            Boats.FillTask(player, view);
            Bikes.FillTask(player, view);
            Transit.FillTask(player, view);
            Races.FillTask(player, view);
            Housing.FillTask(player, view);
            Crime.FillTask(player, view);
        }

        partial void MoreAdmin(string by, string name, List<string> args, ref string answer)
        {
            answer = JobAdmin(by, name, args) ?? Police.Admin(by, name, args) ?? LawAdmin(by, name, args) ?? Companies.Admin(by, name, args) ?? Papers.Admin(by, name, args) ?? Housing.Admin(by, name, args) ?? Farms.Admin(by, name, args) ?? Freight.Admin(by, name, args) ?? Haul.Admin(by, name, args) ?? Cars.Admin(by, name, args) ?? Boats.Admin(by, name, args) ?? Bikes.Admin(by, name, args) ?? Transit.Admin(by, name, args) ?? Races.Admin(by, name, args) ?? Town.Admin(by, name, args) ?? Medical.Admin(by, name, args) ?? Drugs.Admin(by, name, args) ?? Crime.Admin(by, name, args) ?? Pictures.Admin(by, name, args) ?? Tv.Admin(by, name, args);
        }

        /// <summary>Off a boat, a bike or a bus, whatever it does now: before somebody is put elsewhere.</summary>
        public void GetOff(ulong client)
        {
            Boats.Exit(client, true);
            Bikes.Exit(client, true);
            Transit.Exit(client, true);
        }

        partial void MoreSummary(ref string text)
        {
            text += ", " + members.Count + " with a job, " + Companies.Count + " companies";
        }

        /// <summary>Lines in the corner: a cell, handcuffs, something that takes a while, and fines.</summary>
        private void LawTask(LifePlayer player, TaskView view)
        {
            view.radio = player.duty == Jobs.Police && !player.cuffed;
            view.fines = OpenFines(player.owner).Count;
            Detention d = DetentionOf(player.owner);
            string more = d != null ? "Detained: " + UnityEngine.Mathf.CeilToInt((float)(d.until - Now()).TotalMinutes) + " minutes left"
                : player.doing == null ? string.Empty : player.doing.kind == "steal" ? "Picking a pocket. Stay behind them." : "Robbery: stay at the counter with the gun in your hand.";
            string ride = d != null ? Town.RideText(player.client) : string.Empty;
            more = ride.Length > 0 ? ride + ".\n" + more : more;
            more = more.Length > 0 ? more : Town.CaseText(player.client);
            view.text += (view.text.Length > 0 && more.Length > 0 ? "\n" : string.Empty) + more;
        }
    }
}
