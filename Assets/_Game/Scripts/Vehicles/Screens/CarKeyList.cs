using CityGame.Core;

namespace CityGame.Vehicles.Screens
{
    /// <summary>The car's keys in the order people look for them: for the panel while driving, the page on the car screen and the hint.</summary>
    public static class CarKeyList
    {
        public static readonly string[] Names =
        {
            "Get in or out", "Start or stop the engine", "Screens and radio without the engine", "Select D: drive", "Select R: reverse", "Select N: neutral", "Select P: park", "Shift up", "Shift down", "Clutch (full manual)",
            "Use what you look at", "Left indicator", "Right indicator", "Hazard lights", "Headlights", "Horn", "Siren (police car)", "Wailing siren (police car)", "Handbrake", "Wipers",
            "My window", "Seatbelt", "Lock or unlock", "Cruise control: set", "Cruise control: resume", "Cruise control: cancel", "Cruise control: faster", "Cruise control: slower",
            "Volume up", "Volume down", "Next station", "Previous station", "Answer a call", "Hang up", "Seat forward", "Seat back", "Seat up", "Seat down", "Use a repair kit", "Couple or uncouple a trailer", "ABS and traction control on or off", "Show or hide the keys"
        };

        public static readonly string[] Actions =
        {
            "Player/EnterExit", "Vehicle/EngineStart", "Vehicle/Accessory", "Vehicle/GearDrive", "Vehicle/GearReverse", "Vehicle/GearNeutral", "Vehicle/GearPark", "Vehicle/ShiftUp", "Vehicle/ShiftDown", "Vehicle/Clutch",
            "Vehicle/CabinClick", "Vehicle/IndicatorLeft", "Vehicle/IndicatorRight", "Vehicle/Hazards", "Vehicle/Lights", "Vehicle/Horn", "Vehicle/Siren", "Vehicle/SirenWail",
            "Vehicle/Handbrake", "Vehicle/Wipers", "Vehicle/Window", "Vehicle/Seatbelt", "Vehicle/Lock", "Vehicle/CruiseSet", "Vehicle/CruiseResume", "Vehicle/CruiseCancel",
            "Vehicle/CruiseUp", "Vehicle/CruiseDown", "Vehicle/VolumeUp", "Vehicle/VolumeDown", "Vehicle/NextTrack", "Vehicle/PreviousTrack", "Vehicle/Answer", "Vehicle/HangUp",
            "Vehicle/SeatForward", "Vehicle/SeatBack", "Vehicle/SeatUp", "Vehicle/SeatDown", "Vehicle/RepairKit", "Vehicle/Coupling", "Vehicle/Aids", "Vehicle/ControlsPanel"
        };

        public static int Count => Names.Length;

        public static string Key(int index)
        {
            return InputLabels.Key(Actions[index]);
        }
    }
}
