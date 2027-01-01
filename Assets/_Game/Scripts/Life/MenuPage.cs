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

        /// <summary>The number of a picture of a player, drawn small before the text. 0: none.</summary>
        public long picture;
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

        /// <summary>A picture of a player, drawn large above the rows. 0: none.</summary>
        public long picture;

        /// <summary>A line to type in, with this name. Its button is a row with an act that starts with "typed".</summary>
        public string input = string.Empty;

        /// <summary>The most letters that can be typed there.</summary>
        public int inputMost = 60;

        /// <summary>Nothing more to choose: the window closes by itself.</summary>
        public bool close;

        /// <summary>A timing bar of this many seconds, 0 for none. Its middle is the best moment; best and good are how many seconds beside it still count.</summary>
        public float bar;
        public float barBest;
        public float barGood;

        /// <summary>Where on the bar the best moment is: 0.5 = the middle.</summary>
        public float barAt = 0.5f;

        /// <summary>Another number is another bar: it starts from the beginning.</summary>
        public int barId;

        /// <summary>A picture of a body, with how bad every part is (0 to 3, head, chest, arms, legs). Empty: nothing to draw.</summary>
        public int[] scan = new int[0];

        /// <summary>The window asks for the same page again after this many seconds, as long as it is open. 0: never.</summary>
        public float refresh;

        /// <summary>The screen beside a hospital bed.</summary>
        public MonitorView monitor = new MonitorView();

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

        /// <summary>Goods by their key, so that an own design on clothes is shown too.</summary>
        public MenuPage Item(string line, string act, string item)
        {
            Item(line, act, Items.Find(item));
            rows[rows.Count - 1].picture = Characters.DesignItem.Of(item);
            return this;
        }

        public MenuPage Item(string line, string act, ItemDef item)
        {
            rows.Add(new MenuRow { text = line, act = act, icon = item.icon, colour = item.colour });
            return this;
        }
    }

    /// <summary>The numbers on the screen beside a hospital bed, and how the line has to look.</summary>
    [Serializable]
    public sealed class MonitorView
    {
        public bool on;
        public int pulse;
        public int high;
        public int low;
        public int oxygen;
        public int breath;
        public float heat;

        /// <summary>0 normal, 1 irregular, 2 chaos, 3 a flat line.</summary>
        public int rhythm;
        public bool alarm;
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

    /// <summary>The own body, as the server sees it. The effects on the screen are made from this.</summary>
    [Serializable]
    public sealed class BodyView
    {
        /// <summary>What is wrong, one line for every thing.</summary>
        public string[] lines = new string[0];

        /// <summary>0 to 100.</summary>
        public int blur;

        /// <summary>Tenths of a degree that the hands shake.</summary>
        public int shake;

        /// <summary>Breath for running, 0 to 10.</summary>
        public int breath = 10;
        public bool bleeds;

        /// <summary>On the ground: seconds until the hospital comes, and until giving up is possible.</summary>
        public bool down;
        public float downLeft;
        public float giveUpIn;

        /// <summary>What happens now: who comes, or what the doctor does.</summary>
        public string note = string.Empty;
        public bool bed;

        /// <summary>1 and up: the drug that works now (see DrugBook), its seconds, and the seconds of the crash after it.</summary>
        public int drug;
        public float boost;
        public float crash;

        /// <summary>Seconds of a wave of withdrawal.</summary>
        public float wave;

        /// <summary>Time.unscaledTime at which this came; set on this computer.</summary>
        [NonSerialized] public float came;
    }

    /// <summary>What goes on now, for the corner of the screen, what there is to do, for the Help app, and the place to go to.</summary>
    [Serializable]
    public sealed class TaskView
    {
        /// <summary>Only what is running and has to be seen now: a clock, a meter, the police. Never something to do.</summary>
        public string text = string.Empty;

        /// <summary>Things to do. They are in the Help app and never on the screen.</summary>
        public List<string> todo = new List<string>();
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

        public void Say(string line)
        {
            text += (text.Length > 0 ? "\n" : string.Empty) + line;
        }

        public void Todo(string task)
        {
            todo.Add(task);
        }
    }
}
