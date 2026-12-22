using CityGame.Network;
using UnityEngine;

namespace CityGame.UI
{
    /// <summary>The Apartments tab of F10: who lives where, give, take, new lock and open a door. The server does the work of the console commands.</summary>
    public partial class AdminPanel
    {
        private string homeName = string.Empty;
        private string homeNumber = string.Empty;
        private string takeArmedFor;
        private float takeArmedUntil;
        private bool homeListAsked;

        private void RefreshHomes()
        {
            homeListAsked = true;
            Send(AdminRequest.Apartment, "apartments", string.Empty, string.Empty);
        }

        /// <summary>False when the answer is not about apartments. The list was asked for by this panel; everything else is a result.</summary>
        private bool OnHomeAnswer(AdminRequest request, string[] answer)
        {
            if (request != AdminRequest.Apartment)
            {
                return false;
            }
            if (homeListAsked)
            {
                homeListAsked = false;
                if (tab == HomesTab)
                {
                    lines = answer;
                }
                return true;
            }
            result = string.Join(" ", answer);
            if (tab == HomesTab)
            {
                RefreshHomes();
            }
            return true;
        }

        private void AskHome(string line)
        {
            homeListAsked = false;
            Send(AdminRequest.Apartment, line, string.Empty, string.Empty);
        }

        private void DrawHomes()
        {
            scroll = GUILayout.BeginScrollView(scroll, GUI.skin.box, GUILayout.ExpandHeight(true));
            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Split('\t');
                if (parts.Length < 5)
                {
                    GUILayout.Label(lines[i]);
                    continue;
                }
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Select", GUILayout.Width(70f)))
                {
                    homeNumber = parts[0];
                    homeName = parts[1];
                }
                GUILayout.Label(parts[0], GUILayout.Width(60f));
                GUILayout.Label(parts[1], GUILayout.Width(200f));
                GUILayout.Label(parts[2], GUILayout.Width(120f));
                GUILayout.Label(parts[3], GUILayout.Width(90f));
                GUILayout.Label(parts[4]);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            homeName = Field("Username", homeName, 32, 240f);
            homeNumber = Field("Number (empty = first free)", homeNumber, 4, 200f);
            GUILayout.EndHorizontal();
            string name = homeName.Trim();
            string number = homeNumber.Trim();
            GUILayout.BeginHorizontal();
            GUI.enabled = name.Length > 0;
            if (GUILayout.Button("Give"))
            {
                AskHome("apartment give " + name + " " + number);
            }
            GUI.enabled = number.Length > 0;
            bool armed = takeArmedFor == number && Time.unscaledTime < takeArmedUntil;
            if (GUILayout.Button(armed ? "CONFIRM take away" : "Take away"))
            {
                if (armed)
                {
                    takeArmedFor = null;
                    AskHome("apartment take " + number);
                }
                else
                {
                    takeArmedFor = number;
                    takeArmedUntil = Time.unscaledTime + 30f;
                }
            }
            if (GUILayout.Button("New lock and key"))
            {
                AskHome("apartment reset " + number);
            }
            if (GUILayout.Button("Open the door"))
            {
                AskHome("apartment open " + number);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
    }
}
