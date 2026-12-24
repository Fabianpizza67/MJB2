using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Companies;
using CityGame.Farms;
using CityGame.Farms.Scene;
using CityGame.Life.UI;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>The polder in the real world: the windmill, renting a field at its gate, and how the fields change on the screen.</summary>
    public static partial class LifePlayTest
    {
        private static async Task Farm()
        {
            LifePlayer me = Life.Players[0];
            Give("wheat", 5);
            Life.Companies.Found(me, "Hoeve Test", out Company c);
            Check(c != null, "farm: a company for the farm");
            c.type = CompanyTypes.Find("farm");
            Life.Admin("Test", "givecompany", new List<string> { c.id.ToString(), "2000" });
            await GoTo(PolderPlan.Mill + new Vector3(5f, 0.2f, 14f), 200f);
            await Picture("farm-mill");
            await GoTo(PolderPlan.Mill + new Vector3(0f, 0.2f, 1.5f), 180f);
            await Open("windmill");
            await Choose("Mill all the wheat");
            await Until(() => Life.Items.PackOf(me.owner).Count("flour") == 5, "the miller gives flour");
            LifeWindow.Close();
            await GoTo(PolderPlan.Sign(0) + new Vector3(1.5f, 0.2f, 3f), 190f);
            await Open("field:0");
            await Picture("farm-gate");
            await Choose("Rent it for");
            await Until(() => Life.Farms.Field(0).company == c.id, "the field is rented at the gate");
            LifeWindow.Close();
            FarmField f = Life.Farms.Field(0);
            Life.Farms.SetTool(me, FarmTool.Plough);
            for (int i = 0; i < PolderPlan.Cells; i++)
            {
                Life.Farms.Drive(me.client, PolderPlan.Middle(0, i) + Vector3.forward * 2.6f, 0f, 8f);
            }
            Life.Farms.Choose(me, f, "tomato");
            Life.Farms.SetTool(me, FarmTool.Sow);
            for (int i = 0; i < 40; i++)
            {
                Life.Farms.Drive(me.client, PolderPlan.Middle(0, i) + Vector3.forward * 2.6f, 0f, 8f);
            }
            Life.Admin("Test", "growfield", new List<string> { "1" });
            Life.Farms.Rent(me, c, 1);
            Life.Farms.Choose(me, Life.Farms.Field(1), "cow");
            await Until(() => PolderScenery.LookOf(0).step == 10 && PolderScenery.LookOf(1).animals == 1, "the computer of the player hears it");
            await Task.Delay(2500);
            await GoTo(PolderPlan.Sign(0) + new Vector3(12f, 0.2f, 6f), 165f);
            await Picture("farm-field");
        }
    }
}
