namespace CityGame.Vehicles
{
    /// <summary>
    /// The room in the boot. There is no storage yet: a later boot inventory asks here what fits, so the size of a boot has one home.
    /// </summary>
    public static class VehicleBoot
    {
        public static int Litres(VehicleModelConfig model)
        {
            return model.boot_litres;
        }

        /// <summary>Whether something of this size still goes in next to what is already there.</summary>
        public static bool Fits(VehicleModelConfig model, int usedLitres, int litres)
        {
            return litres >= 0 && usedLitres >= 0 && litres <= Litres(model) - usedLitres;
        }
    }
}
