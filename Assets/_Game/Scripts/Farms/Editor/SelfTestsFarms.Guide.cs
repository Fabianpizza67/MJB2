using CityGame.Companies;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Farms.EditorTools
{
    /// <summary>The help for farmers: from an empty farm to a harvest there is always a line that says what to do, with a place, and a reason when a tool does nothing.</summary>
    public static partial class SelfTestsFarms
    {
        private static bool Says(LifeRig rig, string words, Vector3? place = null)
        {
            TaskView view = rig.life.TaskOf(1);
            string todo = string.Join("\n", view.todo);
            bool ok = view.text.Length == 0 && todo.Contains(words) && (!place.HasValue || view.marker && (new Vector3(view.x, 0f, view.z) - new Vector3(place.Value.x, 0f, place.Value.z)).magnitude < 0.1f);
            Check(ok, "the Help app says '" + words + "': " + todo + (view.marker ? " at " + view.x + ", " + view.z : " without a place"));
            return ok;
        }

        private static void Guide()
        {
            LifeRig rig = Open(out _, out Company c, out FarmWorld farms, "2");
            LifePlayer ann = rig.life.Player(Ann);
            Says(rig, "needs money");
            ann.wayFarm = true;
            rig.life.Admin("Tester", "givecompany", new System.Collections.Generic.List<string> { c.id.ToString(), "500" });
            Says(rig, "Rent a field", PolderPlan.Sign(0));
            Check(rig.life.TaskOf(2).todo.Count == 0, "somebody without a farm is not asked anything");
            farms.Rent(ann, c, 0);
            Says(rig, "Choose what grows", PolderPlan.Sign(0));
            farms.Choose(ann, farms.Field(0), "wheat");
            Vector3? tractor = null;
            bool drives = false;
            farms.TractorNear = (who, from) => tractor;
            farms.OnTractor = client => drives;
            Says(rig, "You need a tractor");
            Check(rig.life.TaskOf(1).marker, "with the way to the car dealer");
            tractor = new Vector3(80f, 0f, -201f);
            Says(rig, "Get in the tractor", tractor);
            drives = true;
            Says(rig, "put the tool down");
            farms.SetTool(ann, FarmTool.Plough);
            Says(rig, "Plough Field 1: 50 squares");
            Vector3 square = PolderPlan.Middle(0, 0) + Vector3.forward * 2.6f;
            rig.told.Clear();
            farms.Drive(Ann, square, 0f, 35f);
            Check(rig.told.Exists(t => t.Contains("Too fast")), "too fast: the driver hears why nothing happens");
            farms.Drive(Ann, square, 0f, 35f);
            Check(rig.told.Count == 1, "but not all the time");
            rig.Pass(5f);
            farms.SetTool(ann, FarmTool.Sow);
            farms.Drive(Ann, square, 0f, 8f);
            Check(rig.told.Exists(t => t.Contains("not ploughed yet")), "sowing too early: the driver hears why");
            Tractor(rig, farms, 0, FarmTool.Plough);
            Check(rig.told.Exists(t => t.Contains("is ploughed. Now sow")), "ploughed: what comes next");
            farms.SetTool(ann, FarmTool.Sow);
            Says(rig, "Sow Field 1: 50 squares");
            Tractor(rig, farms, 0, FarmTool.Sow);
            Check(rig.told.Exists(t => t.Contains("is sown.") && t.Contains("ripe in about")), "sown: how long it takes");
            Check(rig.life.TaskOf(1).todo.Count == 0, "while it grows there is nothing to do");
            rig.Pass(5f);
            farms.SetTool(ann, FarmTool.Harvest);
            farms.Drive(Ann, square, 0f, 8f);
            Check(rig.told.Exists(t => t.Contains("not ripe yet")), "harvesting too early: the driver hears why");
            rig.life.Admin("Tester", "growfield", new System.Collections.Generic.List<string> { "1" });
            Says(rig, "Harvest Field 1: 50 squares");
            Tractor(rig, farms, 0, FarmTool.Harvest);
            Check(rig.told.Exists(t => t.Contains("is harvested: 200 pieces")), "harvested: where it is and what to do with it");
            Says(rig, "200 pieces wait", PolderPlan.Sign(0));
            Check(rig.Read(Ann, "welcome").Contains("200 pieces wait"), "the first page of the Help app has it");
            rig.Choose(Ann, "farm", "Stop showing");
            Check(!rig.life.TaskOf(1).marker, "the column of light can be put away");
            rig.Choose(Ann, "welcome", "Farm: show me where");
            Check(rig.life.TaskOf(1).marker, "and asked for in the Help app");
            Says(rig, "200 pieces wait");
        }
    }
}
