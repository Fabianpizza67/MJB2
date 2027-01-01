using CityGame.Core;
using CityGame.World.Interiors;

namespace CityGame.Homes.UI
{
    /// <summary>A machine, counter or bed that opens a small window or says something.</summary>
    public sealed class CityDeskUse : Interactable
    {
        public DeskSpec Desk { get; set; }

        public override bool Forgiving => true;

        public override string Prompt
        {
            get
            {
                switch (Desk.kind)
                {
                    case DeskKind.Atm: return "E: Cash machine";
                    case DeskKind.BankCounter: return "E: Bank counter";
                    case DeskKind.KeyCounter: return "E: Locksmith and hardware";
                    case DeskKind.CafeCounter: return "E: Order something";
                    case DeskKind.JobBoard: return "E: Job board";
                    case DeskKind.MarketTill: return "E: Till";
                    case DeskKind.MarketShelf: return "E: Buy groceries";
                    case DeskKind.FoodBank: return "E: Food bank";
                    case DeskKind.HarbourDesk: return "E: Harbour office";
                    case DeskKind.PostDesk: return "E: Post office";
                    case DeskKind.PoliceDesk: return "E: Front desk";
                    case DeskKind.PoliceLocker: return "E: Police lockers";
                    case DeskKind.PrisonDesk: return "E: Prison reception";
                    case DeskKind.CompanyDesk: return "E: Companies and buildings";
                    case DeskKind.Archive: return "E: Archive (contracts)";
                    case DeskKind.Wholesale: return "E: Wholesale desk";
                    case DeskKind.CarDealer: return "E: Car dealer";
                    case DeskKind.FurnitureStore: return "E: Furniture store";
                    case DeskKind.Garage: return "E: Garage";
                    case DeskKind.DrivingSchool: return "E: Driving school";
                    case DeskKind.FlatInside: return Desk.flat == HomeClient.OwnFlat ? "E: Your storage box. You wake up in this bed when you were away for a while" : null;
                    case DeskKind.HomeKitchen: return "E: Kitchen";
                    case DeskKind.HomeBath: return "E: Bathroom";
                    case DeskKind.HospitalDesk: return "E: Reception";
                    case DeskKind.Pharmacy: return "E: Pharmacy";
                    case DeskKind.HospitalLocker: return "E: Lockers of the doctors";
                    case DeskKind.HospitalChief: return "E: Desk of the chief";
                    case DeskKind.HospitalBed: return "E: Hospital bed";
                    case DeskKind.Lift: return "E: Choose a floor";
                    default: return null;
                }
            }
        }

        /// <summary>The page of the server that belongs to a desk, or null.</summary>
        public static string PageOf(DeskKind kind)
        {
            switch (kind)
            {
                case DeskKind.CafeCounter: return "cafe";
                case DeskKind.JobBoard: return "jobs";
                case DeskKind.MarketTill:
                case DeskKind.MarketShelf: return "market";
                case DeskKind.FoodBank: return "foodbank";
                case DeskKind.HarbourDesk: return "port";
                case DeskKind.PostDesk: return "post";
                case DeskKind.PoliceDesk: return "policedesk";
                case DeskKind.PoliceLocker: return "locker";
                case DeskKind.PrisonDesk: return "prison";
                case DeskKind.CompanyDesk: return "companydesk";
                case DeskKind.Archive: return "archive";
                case DeskKind.Wholesale: return "wholesale";
                case DeskKind.CarDealer: return "dealer";
                case DeskKind.FurnitureStore: return "furniturestore";
                case DeskKind.Garage: return "garage";
                case DeskKind.DrivingSchool: return "school";
                case DeskKind.HospitalDesk: return "hospital";
                case DeskKind.Pharmacy: return "pharmacy";
                case DeskKind.HospitalLocker: return "hospitallocker";
                case DeskKind.HospitalChief: return "hospitalchief";
                case DeskKind.HospitalBed: return "hospitalbed";
                case DeskKind.Lift: return "lift";
                default: return null;
            }
        }

        public override void Interact(bool repeat)
        {
            switch (Desk.kind)
            {
                case DeskKind.Atm:
                case DeskKind.BankCounter:
                    CityWindow.Open(Desk.kind == DeskKind.Atm ? CityPage.CashMachine : CityPage.BankCounter, 0);
                    break;
                case DeskKind.KeyCounter:
                    CityWindow.Open(CityPage.Locksmith, 0);
                    break;
                case DeskKind.FlatInside:
                    if (Desk.flat == HomeClient.OwnFlat)
                    {
                        CityGame.Life.LifeNet.Instance?.OpenPage("piece:box");
                    }
                    break;
                case DeskKind.HomeKitchen:
                case DeskKind.HomeBath:
                    CityGame.Life.LifeNet.Instance?.OpenPage((Desk.kind == DeskKind.HomeKitchen ? "homecook:" : "homebath:") + Desk.flat);
                    break;
                default:
                    string page = PageOf(Desk.kind);
                    if (page != null)
                    {
                        CityGame.Life.LifeNet.Instance?.OpenPage(page);
                    }
                    break;
            }
        }
    }
}
