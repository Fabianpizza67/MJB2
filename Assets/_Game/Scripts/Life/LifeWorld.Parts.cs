using System.Collections.Generic;

namespace CityGame.Life
{
    /// <summary>Puts the parts together: which of them hear that somebody comes, leaves, waits a second or uses something.</summary>
    public sealed partial class LifeWorld
    {
        partial void LoadParts(LifeData data)
        {
            LoadJobs(data);
            AddShops();
            AddJobMenus();
        }

        partial void OnJoin(LifePlayer player)
        {
            JobsJoin(player);
        }

        partial void OnLeave(LifePlayer player)
        {
            JobsLeave(player);
        }

        partial void OnSecond()
        {
            JobsSecond();
            WorkSecond();
        }

        partial void AtSpot(LifePlayer player, int spot, ref string answer)
        {
            answer = WorkSpot(player, spot);
        }

        partial void FillTask(LifePlayer player, TaskView view)
        {
            WorkTask(player, view);
        }

        partial void MoreAdmin(string by, string name, List<string> args, ref string answer)
        {
            answer = JobAdmin(by, name, args);
        }

        partial void MoreSummary(ref string text)
        {
            text += ", " + members.Count + " with a job";
        }
    }
}
