using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What somebody does with their hands: the held item, hands up, spots in the world. The jobs and the police add to it.</summary>
    public sealed partial class LifeWorld
    {
        partial void UseGear(LifePlayer player, ItemDef held, ref string answer);
        partial void AtSpot(LifePlayer player, int spot, ref string answer);
        partial void FillTask(LifePlayer player, TaskView view);

        public string UseHeld(ulong clientId)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            LifePlayer player = Player(clientId);
            ItemDef held = Held(player);
            if (held == null)
            {
                return null;
            }
            if (held.Eatable)
            {
                string answer = Items.Use(clientId, player.heldSlot);
                if (answer == null)
                {
                    Act(player);
                }
                return answer;
            }
            string result = null;
            UseGear(player, held, ref result);
            return result;
        }

        /// <summary>Everybody sees and hears it.</summary>
        public void Act(LifePlayer player)
        {
            player.action++;
            ShowStatus(player);
        }

        public string HandsUp(ulong clientId)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            LifePlayer player = Player(clientId);
            if (player.crate)
            {
                return "Your hands are full.";
            }
            player.handsUp = !player.handsUp;
            player.heldSlot = -1;
            ShowStatus(player);
            return null;
        }

        public string UseSpot(ulong clientId, int spot)
        {
            string no = Blocked(clientId);
            if (no != null)
            {
                return no;
            }
            string answer = null;
            AtSpot(Player(clientId), spot, ref answer);
            return answer;
        }

        public TaskView TaskOf(long owner)
        {
            TaskView view = new TaskView();
            LifePlayer player = Player(ClientOf(owner));
            if (player != null)
            {
                FillTask(player, view);
                // Where E does something the marker stays: without it the work cannot be done.
                view.marker &= !player.noColumns || view.prompt.Length > 0;
            }
            return view;
        }

        private static void Mark(TaskView view, Vector3 place, int spot = 0, string prompt = "")
        {
            view.spot = spot;
            view.prompt = prompt;
            view.marker = true;
            view.x = place.x;
            view.y = place.y;
            view.z = place.z;
        }
    }
}
