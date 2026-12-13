using System.Collections.Generic;

namespace CityGame.Core
{
    /// <summary>A block of text for the HUD's top-left panel. Return a cached string (or null to hide it).</summary>
    public interface IHudSource
    {
        string HudText { get; }
    }

    /// <summary>Registry of HUD text blocks, drawn in registration order by the local player's HUD.</summary>
    public static class HudSources
    {
        public static readonly List<IHudSource> All = new List<IHudSource>();

        public static void Register(IHudSource source)
        {
            if (!All.Contains(source))
            {
                All.Add(source);
            }
        }

        public static void Unregister(IHudSource source)
        {
            All.Remove(source);
        }
    }
}
