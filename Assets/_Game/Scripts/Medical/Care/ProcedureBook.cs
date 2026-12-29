using System.Collections.Generic;
using CityGame.World.Interiors;

namespace CityGame.Medical
{
    /// <summary>Something a doctor does with their hands. How it goes is decided by a few timing bars.</summary>
    public sealed class Procedure
    {
        public string id;
        public string name;
        public string about;

        /// <summary>The words on the buttons: the next one, and the moment to press.</summary>
        public string next;
        public string press;

        /// <summary>0: no bars, it is simply done.</summary>
        public int rounds = 2;
        public float slow = 1f;
        public float best = 0.12f;
        public float good = 0.26f;

        /// <summary>What it uses up.</summary>
        public string[] uses = new string[0];

        /// <summary>Only in this room; null for every bed, and in the street when <see cref="street"/> is set.</summary>
        public BedKind? room;
        public bool street = true;

        /// <summary>What happens when nobody needed it. Null: nothing bad.</summary>
        public string harm;
        public string did;
    }

    public static class ProcedureBook
    {
        public const string Oxygen = "oxygen";
        public const string Drip = "drip";
        public const string Blood = "blood";
        public const string Shock = "shock";
        public const string Suction = "suction";

        public static readonly Procedure[] All =
        {
            new Procedure { id = Oxygen, name = "Oxygen mask", about = "More air for everybody with a low number for oxygen. It buys time.", rounds = 0, uses = new[] { "oxygen" }, did = "The mask is on. The number for oxygen climbs." },
            new Procedure { id = Drip, name = "Drip with salt water", about = "A needle in the arm and a bag of water. Fills up people who lost blood or water, and buys time.", next = "Find a vein", press = "Needle in!", rounds = 1, best = 0.13f, good = 0.28f, uses = new[] { "drip" }, did = "The drip runs." },
            new Procedure { id = Blood, name = "Bag of blood", about = "For people who lost a lot of blood. It has to be their own group, or O negative, which fits everybody. The blood test shows the group.", rounds = 0, street = false, did = "The blood runs in." },
            new Procedure { id = "clean", name = "Clean the wound", about = "Rinse until all dirt is out.", next = "Rinse", press = "Rinse now!", rounds = 2, best = 0.16f, good = 0.34f, uses = new[] { "gauze" }, did = "The wound is clean." },
            new Procedure { id = "stitch", name = "Stitches", about = "Close a clean wound with needle and thread. Never close a wound with dirt or metal in it.", next = "Make a stitch", press = "Needle through!", rounds = 5, slow = 0.85f, best = 0.11f, good = 0.24f, uses = new[] { "stitches" }, harm = "There was nothing to stitch. You locked dirt in.", did = "The wound is closed with a neat row." },
            new Procedure { id = "bandage", name = "Bandage or sling", about = "Holds and covers.", next = "Wrap it around", press = "Tighten!", rounds = 2, slow = 1.15f, best = 0.15f, good = 0.32f, uses = new[] { "gauze" }, did = "The bandage sits well." },
            new Procedure { id = "cool", name = "Cool with water", about = "For burns and for people who are far too hot.", next = "Pour water", press = "Now!", rounds = 2, best = 0.18f, good = 0.36f, did = "The heat goes out." },
            new Procedure { id = "setbone", name = "Pull the bone straight", about = "One calm pull until both halves line up. Give a strong painkiller first.", next = "Take hold", press = "Pull now!", rounds = 3, best = 0.08f, good = 0.19f, street = false, harm = "The bone was not out of its place. You hurt them.", did = "Both halves line up." },
            new Procedure { id = "setjoint", name = "Put the joint back", about = "One calm pull and the ball slips back. Give a strong painkiller first.", next = "Take the arm", press = "Pull now!", rounds = 2, best = 0.08f, good = 0.18f, street = false, harm = "The joint was fine. You hurt them.", did = "A dull plop: the ball is back in its joint." },
            new Procedure { id = "cast", name = "Plaster cast", about = "Wet plaster in layers, smooth and not too tight. Only in the plaster room.", next = "Next layer", press = "Smooth it!", rounds = 4, best = 0.13f, good = 0.28f, uses = new[] { "plaster" }, room = BedKind.Plaster, street = false, harm = "The plaster was for nothing. It itches.", did = "The plaster is hard and fits." },
            new Procedure { id = "calm", name = "Talk calmly and breathe together", about = "In for four, out for six. Works better than any pill for panic.", next = "Breathe in together", press = "And out!", rounds = 3, slow = 1.3f, best = 0.2f, good = 0.42f, did = "Their breath gets slower." },
            new Procedure { id = "rest", name = "Rest: dark, quiet, sleep", about = "Sometimes this is the medicine.", rounds = 0, did = "You close the curtains. They sleep." },
            new Procedure { id = Suction, name = "Clear the throat with suction", about = "For when something blocks the way of the air.", next = "Tube in", press = "Suck now!", rounds = 1, best = 0.12f, good = 0.26f, did = "The airway is free." },
            new Procedure { id = Shock, name = "Electric shock", about = "For a heart in chaos. Never for a flat line, and never for a heart that beats well.", next = "Charge", press = "Clear! Shock!", rounds = 1, best = 0.1f, good = 0.22f, uses = new[] { "pads" }, harm = "You gave a shock to a heart that did not need it.", did = "The body jumps. The line on the monitor stands still for a moment, and then..." }
        };

        private static readonly Dictionary<string, Procedure> ById = Make();

        private static Dictionary<string, Procedure> Make()
        {
            Dictionary<string, Procedure> all = new Dictionary<string, Procedure>();
            for (int i = 0; i < All.Length; i++)
            {
                all.Add(All[i].id, All[i]);
            }
            return all;
        }

        public static Procedure Find(string id)
        {
            return id != null && ById.TryGetValue(id, out Procedure p) ? p : null;
        }
    }
}
