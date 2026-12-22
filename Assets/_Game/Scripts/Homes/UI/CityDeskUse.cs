using CityGame.Core;
using CityGame.World.Interiors;

namespace CityGame.Homes.UI
{
    /// <summary>A machine, counter or bed that opens a small window or says something.</summary>
    public sealed class CityDeskUse : Interactable
    {
        public DeskSpec Desk { get; set; }

        public override string Prompt
        {
            get
            {
                switch (Desk.kind)
                {
                    case DeskKind.Atm: return "E: Cash machine";
                    case DeskKind.BankCounter: return "E: Bank counter";
                    case DeskKind.KeyCounter: return "E: Locksmith (key copies)";
                    case DeskKind.CafeCounter: return "The kitchen is not open yet";
                    case DeskKind.FlatInside: return Desk.flat == HomeClient.OwnFlat ? "Your bed: you wake up here when you were away for a while" : null;
                    default: return null;
                }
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
            }
        }
    }
}
