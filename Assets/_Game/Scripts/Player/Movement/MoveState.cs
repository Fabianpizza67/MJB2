using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>Everything that is needed to continue a movement from some moment.</summary>
    public struct MoveState
    {
        public Vector3 position;
        public float verticalVelocity;
        public bool grounded;

        public MoveState(Vector3 position)
        {
            this.position = position;
            verticalVelocity = 0f;
            grounded = false;
        }
    }

    /// <summary>
    /// Moves one thing by commands. Client and server run the same simulator, and MovePredictor and MoveAuthority know
    /// nothing else about what moves: walking is WalkSimulator, a vehicle can be another one later.
    /// </summary>
    public interface IMoveSimulator
    {
        /// <summary>Puts the body at a state, to calculate again from there.</summary>
        void Restore(in MoveState state);

        /// <summary>Runs one command from a state. The body must be at that state (after Restore or the previous Step).</summary>
        MoveState Step(in MoveState state, in MoveCommand command);
    }
}
