using CityGame.Furniture;

namespace CityGame.Housing
{
    /// <summary>What is written at furniture that can be on or off, or open or shut.</summary>
    public static class PieceTalk
    {
        /// <summary>What happens when somebody uses it now.</summary>
        public static string Verb(FurnitureDesign d, bool on)
        {
            switch (d.kind)
            {
                case "lamp": return on ? "Switch off" : "Switch on";
                case "fire": return on ? "Put the fire out" : "Light the fire";
                case "open": return on ? "Shut" : "Open";
                case "screen": return on ? "Television off" : "Television on";
                case "camera": return on ? "Camera off" : "Camera on";
                case "mic": return on ? "Microphone off" : "Microphone on";
                default: return d.id == "f_shower" ? on ? "Turn the water off" : "Turn the water on" : on ? "Switch off" : "Switch on";
            }
        }

        public static string State(FurnitureDesign d, bool on)
        {
            switch (d.kind)
            {
                case "lamp": return on ? "It gives light." : "It is off.";
                case "fire": return on ? "The fire burns." : "There is no fire in it.";
                case "open": return on ? "It is open." : "It is shut.";
                case "camera": return on ? "It is on. Its red light shines while a television or a channel shows it." : "It is off.";
                case "mic": return on ? "It is on. It only listens during a show that you make in this room; its red light shines then." : "It is off.";
                default: return on ? "It is on." : "It is off.";
            }
        }
    }
}
