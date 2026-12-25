using System;
using System.Collections.Generic;

namespace CityGame.Life
{
    /// <summary>One line of a page: only text, or something to choose.</summary>
    [Serializable]
    public sealed class MenuRow
    {
        public string text;

        /// <summary>Sent back when it is chosen. Empty for a line of text. The server decides again whether it is allowed.</summary>
        public string act = string.Empty;

        /// <summary>Asks "are you sure" first.</summary>
        public bool sure;
        public string icon = string.Empty;
        public string colour = string.Empty;
    }

    /// <summary>A small page the server makes for one player: a shop, the job board, a fine. The client only shows it and says what was chosen.</summary>
    [Serializable]
    public sealed class MenuPage
    {
        public string key = string.Empty;
        public int serial;
        public string title = string.Empty;
        public string text = string.Empty;

        /// <summary>What the last choice led to.</summary>
        public string answer = string.Empty;
        public List<MenuRow> rows = new List<MenuRow>();

        /// <summary>A line to type in, with this name. Its button is a row with an act that starts with "typed".</summary>
        public string input = string.Empty;

        /// <summary>Nothing more to choose: the window closes by itself.</summary>
        public bool close;

        /// <summary>A timing bar of this many seconds, 0 for none. Its middle is the best moment; best and good are how many seconds beside it still count.</summary>
        public float bar;
        public float barBest;
        public float barGood;

        /// <summary>Another number is another bar: it starts from the beginning.</summary>
        public int barId;

        /// <summary>The wires of a car, drawn above the choices. No left side: nothing to draw.</summary>
        public WireView wires = new WireView();

        public MenuPage Line(string line)
        {
            rows.Add(new MenuRow { text = line });
            return this;
        }

        public MenuPage Button(string line, string act, bool sure = false)
        {
            rows.Add(new MenuRow { text = line, act = act, sure = sure });
            return this;
        }

        public MenuPage Item(string line, string act, ItemDef item)
        {
            rows.Add(new MenuRow { text = line, act = act, icon = item.icon, colour = item.colour });
            return this;
        }
    }

    /// <summary>Loose wires on the left and contacts on the right (numbers of <see cref="WireBook"/>), how many are joined, and the seconds that are left.</summary>
    [Serializable]
    public sealed class WireView
    {
        public int[] left = new int[0];
        public int[] right = new int[0];
        public int at;
        public float seconds;
    }

    [Serializable]
    public sealed class ItemsView
    {
        public int serial;
        public bool backpack;
        public int[] item = new int[0];
        public int[] count = new int[0];

        /// <summary>The number of a contract, or when food goes off.</summary>
        public int[] mark = new int[0];
    }

    [Serializable]
    public sealed class NeedsView
    {
        public int hunger = 100;
        public int thirst = 100;
        public int warn = 25;
    }

    /// <summary>What somebody is doing now, for the corner of the screen, and the place to go to.</summary>
    [Serializable]
    public sealed class TaskView
    {
        public string text = string.Empty;
        public bool marker;
        public float x;
        public float y;
        public float z;

        /// <summary>What E does there; the number goes back with LifeAsk.Spot. Empty for a place that is only pointed at.</summary>
        public string prompt = string.Empty;
        public int spot;

        /// <summary>Fines that are not paid yet.</summary>
        public int fines;

        /// <summary>The police radio works for this player.</summary>
        public bool radio;

        /// <summary>At work as a bus driver.</summary>
        public bool drives;
    }
}
