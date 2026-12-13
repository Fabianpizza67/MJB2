namespace CityGame.World
{
    /// <summary>
    /// Layers used by the scenery. Props (trees, benches, lamps, small street objects) get a per-layer cull
    /// distance; Detail objects (gutters, shutters, cables ...) are also hidden or shown per quality level;
    /// Labels (price labels, small text) are culled at a short distance, where they could not be read anyway.
    /// City/Build Expansion writes the names into the project's TagManager.
    /// </summary>
    public static class CityLayers
    {
        public const int Props = 8;
        public const int Detail = 9;
        public const int Labels = 10;
        public const string PropsName = "Props";
        public const string DetailName = "Detail";
        public const string LabelsName = "Labels";
    }
}
