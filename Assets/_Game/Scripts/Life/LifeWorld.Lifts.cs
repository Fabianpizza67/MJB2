using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The buttons in the lifts of the hospital.</summary>
    public sealed partial class LifeWorld
    {
        private static readonly string[] Storeys =
        {
            "0 - Hall, pharmacy, emergency room, X-ray, scan", "1 - Operating rooms, intensive care, laboratory", "2 - Patient rooms, staff room, office of the chief"
        };

        /// <summary>Sends a lift to a storey. Replaceable for the self-tests.</summary>
        public System.Func<int, int, bool> SendLift = (lift, floor) => CityDoorsNet.Instance != null && CityDoorsNet.Instance.SendLift(lift, floor);

        private void AddLifts()
        {
            AddMenu("lift", (p, a) => LiftOf(p) >= 0 ? null : "Step into the lift first.", LiftPage, (p, a, act, typed) => LiftAct(p, act));
        }

        private int LiftOf(LifePlayer player)
        {
            Vector3? here = Where(player.client);
            return here.HasValue ? HospitalPlaces.LiftOf(here.Value) : -1;
        }

        private MenuPage LiftPage(LifePlayer player, string argument)
        {
            MenuPage page = new MenuPage { title = "Lift" };
            int floor = HospitalPlaces.StoreyOf(Where(player.client) ?? Vector3.zero);
            for (int i = Storeys.Length - 1; i >= 0; i--)
            {
                if (i == floor)
                {
                    page.Line(Storeys[i] + " (you are here)");
                }
                else
                {
                    page.Button(Storeys[i], "go " + i);
                }
            }
            return page;
        }

        private string LiftAct(LifePlayer player, string act)
        {
            if (!act.StartsWith("go ", System.StringComparison.Ordinal) || !int.TryParse(act.Substring(3), out int floor) || floor < 0 || floor >= Storeys.Length)
            {
                return null;
            }
            if (!SendLift(LiftOf(player), floor))
            {
                return "One moment, the lift is busy.";
            }
            GoTo(string.Empty);
            return null;
        }
    }
}
