using CityGame.Core;
using UnityEngine;

namespace CityGame.Characters.Seats
{
    /// <summary>
    /// A bench the own player can sit on with Interact (E). Picks the free seat nearest to the player and asks the server,
    /// which decides. Added to every bench by <see cref="SeatRegistry"/>.
    /// </summary>
    public sealed class BenchSeat : Interactable
    {
        private int left;
        private int right;

        public void Init(int leftSeat, int rightSeat)
        {
            left = leftSeat;
            right = rightSeat;
        }

        public override string Prompt => PlayerPose.Local != null && PlayerPose.Local.IsSeated ? "Stand up" : "Sit down";

        public override void Interact(bool repeat)
        {
            PlayerPose own = PlayerPose.Local;
            if (own == null || repeat)
            {
                return;
            }
            if (own.IsSeated)
            {
                own.RequestStand();
                return;
            }
            own.RequestSit(Pick(own.transform.position));
        }

        /// <summary>The nearer seat, or the other one if somebody visibly sits on it (the server checks again).</summary>
        public int Pick(Vector3 from)
        {
            SeatRegistry.TryGet(left, out SeatInfo a);
            SeatRegistry.TryGet(right, out SeatInfo b);
            int first = (from - a.standSpot).sqrMagnitude <= (from - b.standSpot).sqrMagnitude ? left : right;
            int second = first == left ? right : left;
            return PlayerPose.SeenOccupied(first) && !PlayerPose.SeenOccupied(second) ? second : first;
        }
    }
}
