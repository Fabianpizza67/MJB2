using CityGame.Core;
using CityGame.Network;
using UnityEngine;

namespace CityGame.UI
{
    /// <summary>
    /// The tab of F10 that gives and takes money (admins only). Two steps: the server looks up who is meant and asks, and only Confirm moves the money.
    /// </summary>
    public partial class AdminPanel
    {
        private static readonly string[] MoneyPlaces = { "Bank", "Cash" };

        private string moneyName = string.Empty;
        private string moneyAmount = string.Empty;
        private int moneyPlace;

        /// <summary>The server's question with exactly what it is about; null when there is nothing to confirm.</summary>
        private string[] moneyQuestion;

        /// <summary>False when the answer is not about money.</summary>
        private bool OnMoneyAnswer(AdminRequest request, string[] answer)
        {
            if (request == AdminRequest.MoneyCheck)
            {
                // "ok", username, question, what, amount. Anything else is the reason why not.
                moneyQuestion = answer.Length == 5 && answer[0] == "ok" ? answer : null;
                result = moneyQuestion != null ? string.Empty : string.Join(" ", answer);
                return true;
            }
            if (request == AdminRequest.MoneyMove)
            {
                result = string.Join(" ", answer);
                return true;
            }
            return false;
        }

        private void DrawMoney()
        {
            GUILayout.Label("Players who are online. Somebody who is offline can be typed below.");
            scroll = GUILayout.BeginScrollView(scroll, GUI.skin.box, GUILayout.ExpandHeight(true));
            for (int i = 0; i < lines.Length; i++)
            {
                string name = lines[i].Split('\t')[0];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Select", GUILayout.Width(70f)))
                {
                    moneyName = name;
                }
                GUILayout.Label(name);
                GUILayout.EndHorizontal();
            }
            if (lines.Length == 0)
            {
                GUILayout.Label("Nobody is online.");
            }
            GUILayout.EndScrollView();

            GUI.enabled = moneyQuestion == null;
            GUILayout.BeginHorizontal();
            moneyName = Field("Username or character name", moneyName, 45, 300f);
            moneyAmount = Field("Euros (like 12.50)", moneyAmount, 16, 160f);
            GUILayout.BeginVertical();
            GUILayout.Label(" ");
            GUILayout.BeginHorizontal();
            moneyPlace = GUILayout.Toolbar(moneyPlace, MoneyPlaces, UiTheme.Choice, GUILayout.Width(140f));
            if (GUILayout.Button("Give", GUILayout.Width(80f)))
            {
                AskMoney("give");
            }
            if (GUILayout.Button("Take", GUILayout.Width(80f)))
            {
                AskMoney("take");
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            GUILayout.BeginHorizontal(GUI.skin.box, GUILayout.Height(34f));
            if (moneyQuestion != null)
            {
                GUILayout.Label(moneyQuestion[2]);
                if (GUILayout.Button("Confirm", GUILayout.Width(100f)))
                {
                    Send(AdminRequest.MoneyMove, moneyQuestion[1], moneyQuestion[3], moneyQuestion[4]);
                    moneyQuestion = null;
                }
                if (GUILayout.Button("Do nothing", GUILayout.Width(100f)))
                {
                    moneyQuestion = null;
                }
            }
            else
            {
                GUILayout.Label("Give and Take first ask you to confirm.");
            }
            GUILayout.EndHorizontal();
        }

        private void AskMoney(string direction)
        {
            result = string.Empty;
            Send(AdminRequest.MoneyCheck, moneyName, direction + (moneyPlace == 0 ? " bank" : " cash"), moneyAmount);
        }
    }
}
