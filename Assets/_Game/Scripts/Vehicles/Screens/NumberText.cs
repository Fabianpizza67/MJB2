using System.Globalization;

namespace CityGame.Vehicles.Screens
{
    /// <summary>A number as text that is only made again when the number changes, so drawing it makes no garbage.</summary>
    public sealed class NumberText
    {
        private readonly string before;
        private readonly string after;
        private int shown = int.MinValue;
        private string text = string.Empty;

        public NumberText(string before = "", string after = "")
        {
            this.before = before;
            this.after = after;
        }

        public string Of(int number)
        {
            if (number != shown)
            {
                shown = number;
                text = before + number.ToString(CultureInfo.InvariantCulture) + after;
            }
            return text;
        }
    }

    /// <summary>A distance for a driver: steps of 5 m close by, 10 m further away, and kilometres from 1000 m.</summary>
    public sealed class DistanceText
    {
        private int shown = int.MinValue;
        private string text = string.Empty;

        public string Of(float metres)
        {
            int step = Step(metres);
            if (step != shown)
            {
                shown = step;
                text = Write(step);
            }
            return text;
        }

        public static int Step(float metres)
        {
            float by = metres < 50f ? 5f : metres < 1000f ? 10f : 100f;
            return (int)(System.Math.Round(metres / by) * by);
        }

        public static string Write(int metres)
        {
            return metres < 1000 ? metres.ToString(CultureInfo.InvariantCulture) + " m" : (metres / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km";
        }
    }
}
