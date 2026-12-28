using CityGame.Characters;
using CityGame.Core;
using CityGame.Furniture;
using CityGame.Housing.UI;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Housing.Scene
{
    /// <summary>A piece of furniture to aim at: sit on it, open it, or play something.</summary>
    public sealed class HomePieceUse : Interactable
    {
        private long id;
        private int seats;
        private string prompt;

        public override string Prompt => HomePlacing.Active ? null : seats == 0 ? prompt : PlayerPose.Local != null && PlayerPose.Local.IsSeated ? "Stand up" : "Sit down";

        /// <summary>Cupboards, desks and tables. A chair is only meant when somebody looks at it.</summary>
        public override bool Forgiving => seats == 0;

        public void Set(HomePiece piece, FurnitureDesign d)
        {
            id = piece.id;
            seats = HomeSeats.CountOf(d);
            prompt = "E: " + d.name;
        }

        public override void Interact(bool repeat)
        {
            if (HomePlacing.Active || repeat)
            {
                return;
            }
            if (seats == 0)
            {
                LifeNet.Instance?.OpenPage("piece:" + id);
                return;
            }
            PlayerPose own = PlayerPose.Local;
            if (own != null && own.IsSeated)
            {
                own.RequestStand();
            }
            else
            {
                own?.RequestSit(Pick(own.transform.position));
            }
        }

        /// <summary>The nearest seat where nobody visibly sits; the server checks it again.</summary>
        private int Pick(Vector3 from)
        {
            int best = HomeSeats.Number(id, 0);
            float near = float.MaxValue;
            for (int i = 0; i < seats; i++)
            {
                int seat = HomeSeats.Number(id, i);
                if (Characters.Seats.SeatRegistry.TryGet(seat, out Characters.Seats.SeatInfo info))
                {
                    float far = (info.position - from).sqrMagnitude + (PlayerPose.SeenOccupied(seat) ? 100f : 0f);
                    if (far < near)
                    {
                        near = far;
                        best = seat;
                    }
                }
            }
            return best;
        }
    }
}
