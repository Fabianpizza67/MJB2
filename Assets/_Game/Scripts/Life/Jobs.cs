using CityGame.Characters.Body;
using CityGame.World.Interiors;

namespace CityGame.Life
{
    public sealed class JobDef
    {
        public string id;
        public string name;
        public string boss;

        /// <summary>Of these somebody has at most one.</summary>
        public bool government;
        public byte uniform;
        public DeskKind desk;
        public string place;
        public string about;
    }

    /// <summary>The jobs. What somebody does in them is in LifeWorld.Work and LifeWorld.Police.</summary>
    public static class Jobs
    {
        public const string Police = "police";
        public const string Port = "port";
        public const string Cafe = "cafe";
        public const string Market = "market";
        public const string Courier = "courier";
        public const string Bus = "bus";

        public static readonly JobDef[] All =
        {
            new JobDef
            {
                id = Police, name = "Police officer", boss = "Police", government = true, uniform = CharacterMeshBuilder.Police, desk = DeskKind.PoliceLocker,
                place = "the lockers in the police station", about = "Help people, write fines and arrest criminals."
            },
            new JobDef
            {
                id = Port, name = "Harbour worker", boss = "Port authority", government = true, uniform = CharacterMeshBuilder.Port, desk = DeskKind.HarbourDesk,
                place = "the harbour office", about = "Carry crates from the cargo quay to the warehouse."
            },
            new JobDef
            {
                id = Cafe, name = "Cafe worker", boss = "Cafe De Linde", uniform = CharacterMeshBuilder.Cafe, desk = DeskKind.CafeCounter, place = "the counter of the cafe",
                about = "Give customers what they order."
            },
            new JobDef
            {
                id = Market, name = "Shop worker", boss = "the supermarket", uniform = CharacterMeshBuilder.Market, desk = DeskKind.MarketTill, place = "a till in the supermarket",
                about = "Help customers at the till."
            },
            new JobDef
            {
                id = Courier, name = "Parcel courier", boss = "the post office", uniform = CharacterMeshBuilder.Post, desk = DeskKind.PostDesk, place = "the counter of the post office",
                about = "Bring parcels to people's doors."
            },
            new JobDef
            {
                id = Bus, name = "Bus driver", boss = "City transport", government = true, uniform = CharacterMeshBuilder.Bus, desk = DeskKind.BusDepot, place = "the bus depot near the market square",
                about = "Drive line 1 by the timetable. You need a driving licence."
            }
        };

        public static JobDef Find(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].id == id)
                {
                    return All[i];
                }
            }
            return null;
        }
    }
}
