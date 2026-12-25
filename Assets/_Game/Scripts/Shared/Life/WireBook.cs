using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The cables under a steering wheel: a colour with a stripe of another one. They look alike on purpose; the letters are for who sees colours badly.</summary>
    public static class WireBook
    {
        private static readonly string[] Names = { "red", "blue", "yellow", "white", "black" };
        private static readonly string[] Letters = { "R", "B", "Y", "W", "K" };
        private static readonly Color[] Colours =
        {
            new Color(0.80f, 0.16f, 0.13f), new Color(0.16f, 0.36f, 0.78f), new Color(0.93f, 0.77f, 0.18f), new Color(0.93f, 0.93f, 0.90f), new Color(0.10f, 0.10f, 0.11f)
        };

        /// <summary>Every colour with every other colour as its stripe.</summary>
        public static int Count => Names.Length * (Names.Length - 1);

        private static int Base(int wire)
        {
            return Mathf.Clamp(wire, 0, Count - 1) / (Names.Length - 1);
        }

        private static int Stripe(int wire)
        {
            int other = Mathf.Clamp(wire, 0, Count - 1) % (Names.Length - 1);
            return other >= Base(wire) ? other + 1 : other;
        }

        public static Color Colour(int wire)
        {
            return Colours[Base(wire)];
        }

        public static Color StripeColour(int wire)
        {
            return Colours[Stripe(wire)];
        }

        public static string Name(int wire)
        {
            return Names[Base(wire)] + " with a " + Names[Stripe(wire)] + " stripe";
        }

        public static string Short(int wire)
        {
            return Letters[Base(wire)] + "/" + Letters[Stripe(wire)];
        }

        /// <summary>0 to count - 1 in any order.</summary>
        public static int[] Shuffled(int count, System.Random random)
        {
            int[] all = new int[count];
            for (int i = 0; i < count; i++)
            {
                int k = random.Next(i + 1);
                all[i] = all[k];
                all[k] = i;
            }
            return all;
        }
    }
}
