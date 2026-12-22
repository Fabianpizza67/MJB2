using System;
using System.Reflection;
using System.Threading.Tasks;
using CityGame.Life.UI;
using CityGame.World;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>The harbour part of the daily life play test: the quay, both kinds of ship and the ferry ride.</summary>
    public static partial class LifePlayTest
    {
        private static async Task Harbours()
        {
            await GoTo(Harbour.Landing, 0f);
            ArrivalRide.Play(false);
            FieldInfo time = typeof(ArrivalRide).GetField("time", BindingFlags.Instance | BindingFlags.NonPublic);
            float[] at = { 3f, 22f, 42f, 54f };
            for (int i = 0; i < at.Length; i++)
            {
                await Frames(3);
                time.SetValue(UnityEngine.Object.FindFirstObjectByType<ArrivalRide>(), at[i]);
                await Task.Delay(1500);
                await Picture("ride" + (i + 1));
            }
            ArrivalRide.Skip();
            await Until(() => !ArrivalRide.IsRunning, "the end of the ride");
            await Frames(3);
            Check((Camera.main.transform.position - Player.transform.position).magnitude < 3f && !Core.UiFocus.IsOpen, "ride: the own view is back");
            await Picture("landing");
            HarbourShips ships = UnityEngine.Object.FindFirstObjectByType<HarbourShips>();
            ships.enabled = false;
            await GoTo(new Vector3(998f, 0.3f, 50f), 60f);
            ships.Refresh(new DateTime(2026, 12, 22, 7, 0, 0, DateTimeKind.Utc));
            await Picture("quay");
            await GoTo(new Vector3(985f, 0.3f, 74f), 80f);
            ships.Refresh(new DateTime(2026, 12, 26, 15, 0, 0, DateTimeKind.Utc));
            await Picture("quay-big");
            ships.Refresh(new DateTime(2026, 12, 22, 12, 3, 0, DateTimeKind.Utc));
            await GoTo(new Vector3(780f, 0.3f, 92f), 60f);
            await Picture("ferry");
            ships.enabled = true;
        }
    }
}
