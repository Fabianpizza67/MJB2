using CityGame.Player.Movement;
using UnityEngine;

namespace CityGame.Player.Deck
{
    /// <summary>
    /// Walking on board. Places are in the space of the vehicle, so what the vehicle does is simply not in the calculation. No physics engine and no
    /// Unity objects: the client and the server get exactly the same answer from the same command.
    /// </summary>
    public sealed class DeckSimulator : IMoveSimulator
    {
        public const float StepUp = 0.32f;
        private const float StepDown = 0.36f;
        /// <summary>In the air nobody is lifted onto something their feet do not reach.</summary>
        private const float AirStep = 0.03f;
        private const float LongestStep = 0.12f;

        private readonly float walk;
        private readonly float sprint;
        private readonly float jump;
        private readonly float gravity;

        public DeckSimulator(float walk, float sprint, float jumpHeight, float gravity)
        {
            this.walk = walk;
            this.sprint = sprint;
            this.gravity = gravity;
            jump = Mathf.Sqrt(2f * jumpHeight * gravity);
        }

        public DeckShape Shape { get; set; }

        /// <summary>How fast this person can go, as for walking on the street.</summary>
        public float Pace { get; set; } = 1f;

        public void Restore(in MoveState state)
        {
        }

        public MoveState Step(in MoveState state, in MoveCommand command)
        {
            float dt = command.Seconds;
            MoveState next = state;
            Vector2 move = command.Move;
            Vector3 way = Quaternion.Euler(0f, command.Yaw, 0f) * new Vector3(move.x, 0f, move.y);
            way *= (command.Sprint && Pace >= 1f ? sprint : walk) * Pace * Shape.pace * dt;
            float step = state.grounded ? StepUp : AirStep;
            Vector3 p = Shape.PushOut(state.position, step);
            int parts = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(way.x), Mathf.Abs(way.z)) / LongestStep));
            for (int i = 0; i < parts; i++)
            {
                p = Along(p, way.x / parts, 0, state.grounded, step);
                p = Along(p, way.z / parts, 2, state.grounded, step);
            }
            float floor = Shape.Floor(p, step);
            float up = state.verticalVelocity;
            bool grounded = state.grounded;
            if (grounded && command.Jump && Pace >= 0.7f)
            {
                up = jump;
                grounded = false;
            }
            if (grounded && p.y - floor <= StepDown)
            {
                p.y = floor;
                up = 0f;
            }
            else
            {
                // Looked up before the jump: a long frame would otherwise go through a low ceiling.
                float top = Shape.Ceiling(p) - Shape.height;
                up -= gravity * dt;
                p.y += up * dt;
                if (up > 0f && p.y > top)
                {
                    p.y = top;
                    up = 0f;
                }
                grounded = up <= 0f && p.y <= floor;
                if (grounded)
                {
                    p.y = floor;
                    up = 0f;
                }
            }
            next.position = p;
            next.verticalVelocity = up;
            next.grounded = grounded;
            return next;
        }

        /// <summary>One way, and up what is a step, unless there is no room for the head there.</summary>
        private Vector3 Along(Vector3 from, float by, int axis, bool walks, float step)
        {
            Vector3 to = Shape.Slide(from, by, axis, step);
            float under = walks ? Shape.Floor(to, step) : to.y;
            if (under <= to.y)
            {
                return to;
            }
            to.y = under;
            return Shape.Tight(to, step) ? from : to;
        }
    }
}
