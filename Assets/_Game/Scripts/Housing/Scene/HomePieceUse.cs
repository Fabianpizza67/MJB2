using CityGame.Characters;
using CityGame.Core;
using CityGame.Furniture;
using CityGame.Housing.UI;
using CityGame.Life;
using CityGame.Player;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Housing.Scene
{
    /// <summary>A piece of furniture to aim at: sit or lie on it, open it, switch it, play something. Who lives there can also change it with one key.</summary>
    public sealed class HomePieceUse : Interactable
    {
        private static InputAction change;

        private FurnitureDesign design;
        private long id;
        private int number;
        private int seats;
        private string prompt;
        private bool shownOn;
        private bool shownMine;
        private bool shownUp;

        /// <summary>Its number, for build mode and the test client.</summary>
        public long Id => id;

        public override string Prompt
        {
            get
            {
                if (Placing)
                {
                    return null;
                }
                HomePiece p = HomeScene.Find(number, id);
                bool on = p != null && p.on;
                bool mine = HomeScene.IsMine(number);
                bool up = seats > 0 && PlayerPose.Local != null && PlayerPose.Local.IsSeated;
                if (prompt == null || on != shownOn || mine != shownMine || up != shownUp)
                {
                    shownOn = on;
                    shownMine = mine;
                    shownUp = up;
                    prompt = Text();
                }
                return prompt.Length > 0 ? prompt : null;
            }
        }

        /// <summary>It can be switched by this player: a camera or microphone only by who lives or works there.</summary>
        private bool Turns => design.Switches && (design.kind != "camera" && design.kind != "mic" || HomeScene.IsMine(number));

        /// <summary>Somebody sits or lies on it.</summary>
        public bool IsSeat => seats > 0;

        private static bool Placing => BuildMode.Active;

        /// <summary>There is something to choose besides using it: the channel, the picture. An empty moving box can be thrown away.</summary>
        private bool Sets => design.kind == "screen" || design.kind == "camera" || design.kind == "picture" || design.id == FurnitureBook.MovingBox;

        private bool Opens => design.Stores || design.kind == "music" || design.kind == "picture";

        private string Text()
        {
            string use = seats > 0 ? shownUp ? design.Lies ? "Get up" : "Stand up" : design.Lies ? "Lie down" : "Sit down" : Turns ? "E: " + PieceTalk.Verb(design, shownOn) + " (" + design.name.ToLowerInvariant() + ")"
                : Opens ? "E: " + design.name : string.Empty;
            string own = shownMine && !shownUp && Sets ? InputLabels.Key("Placing/Change") + ": settings of the " + design.name.ToLowerInvariant() : string.Empty;
            return use.Length > 0 && own.Length > 0 ? use + "   " + own : use + own;
        }

        /// <summary>Cupboards, desks and tables. A chair, a rug or a vase is only meant when somebody looks at it.</summary>
        public override bool Forgiving => seats == 0 && !design.Small && !design.Flat && (Opens || design.Switches);

        public void Set(HomePiece piece, FurnitureDesign d)
        {
            id = piece.id;
            number = piece.number;
            design = d;
            seats = HomeSeats.CountOf(d);
        }

        /// <summary>Every frame: the key that opens the page of the own piece that is aimed at.</summary>
        public static void Listen()
        {
            if (change == null)
            {
                InputActionAsset controls = VehicleControlsWindow.Controls;
                change = controls != null ? controls.FindAction("Placing/Change", true) : null;
                change?.Enable();
                return;
            }
            if (change.WasPressedThisFrame() && !Placing && PlayerInteractor.Local != null && PlayerInteractor.Local.Target is HomePieceUse aimed && HomeScene.IsMine(aimed.number) && aimed.Sets)
            {
                LifeNet.Instance?.OpenPage("own:" + aimed.id);
            }
        }

        public override void Interact(bool repeat)
        {
            if (Placing || repeat)
            {
                return;
            }
            if (seats == 0)
            {
                if (Turns)
                {
                    LifeNet.Instance?.Ask(LifeAsk.SwitchPiece, id);
                }
                else if (Opens)
                {
                    LifeNet.Instance?.OpenPage("piece:" + id);
                }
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
