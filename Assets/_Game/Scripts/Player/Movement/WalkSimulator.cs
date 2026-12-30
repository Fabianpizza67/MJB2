using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>Walking, sprinting, jumping, falling and swimming (<see cref="SwimRules"/>) with a CharacterController. Runs on the client and the server.</summary>
    public class WalkSimulator : IMoveSimulator
    {
        private const float GroundStickVelocity = 2f;

        private readonly CharacterController body;
        private readonly Transform transform;
        private readonly float walkSpeed;
        private readonly float sprintSpeed;
        private readonly float jumpVelocity;
        private readonly float gravity;

        public WalkSimulator(CharacterController body, float walkSpeed, float sprintSpeed, float jumpHeight, float gravity)
        {
            this.body = body;
            transform = body.transform;
            this.walkSpeed = walkSpeed;
            this.sprintSpeed = sprintSpeed;
            this.gravity = gravity;
            jumpVelocity = Mathf.Sqrt(2f * jumpHeight * gravity);
        }

        /// <summary>Speed factor. Always 1, except in tests that play a cheater on their own computer.</summary>
        public float Cheat { get; set; } = 1f;

        /// <summary>How fast this person can go: 1 normal, less with a heavy load (then without sprinting), 0 = held in place.</summary>
        public float Pace { get; set; } = 1f;

        /// <summary>The height of the water. Without water (the default) nobody swims.</summary>
        public float Water { get; set; } = float.NegativeInfinity;

        public void Restore(in MoveState state)
        {
            // A CharacterController only accepts a new place while it is switched off.
            body.enabled = false;
            transform.position = state.position;
            body.enabled = true;
        }

        public MoveState Step(in MoveState state, in MoveCommand command)
        {
            float seconds = command.Seconds;
            MoveState next = state;
            if (state.grounded && next.verticalVelocity < 0f)
            {
                next.verticalVelocity = -GroundStickVelocity;
            }
            if (command.Jump && state.grounded && Pace >= 0.7f)
            {
                next.verticalVelocity = jumpVelocity;
            }
            bool swims = SwimRules.Swimming(state.position.y, Water);
            next.verticalVelocity = swims ? SwimRules.Vertical(state, command, Water, gravity) : next.verticalVelocity - gravity * seconds;

            if (command.Climb && !swims && Pace >= 0.7f)
            {
                float climbs = ClimbRules.Speed(state.position, command);
                next.verticalVelocity = climbs != 0f ? climbs : next.verticalVelocity;
            }

            Vector2 move = command.Move;
            Vector3 velocity = Quaternion.Euler(0f, command.Yaw, 0f) * new Vector3(move.x, 0f, move.y);
            velocity *= (command.Sprint && Pace >= 1f && !swims ? sprintSpeed : walkSpeed) * SwimRules.Pace(state.position.y, Water) * Pace * Cheat;
            velocity.y = next.verticalVelocity;
            body.Move(velocity * seconds);

            next.position = transform.position;
            next.grounded = body.isGrounded && !SwimRules.Swimming(next.position.y, Water);
            return next;
        }
    }
}
