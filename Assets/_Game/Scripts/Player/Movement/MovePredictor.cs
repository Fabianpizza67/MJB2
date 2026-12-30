using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>
    /// Client: moves the own player immediately and remembers every command until the server has answered it.
    /// When the server ended up somewhere else, it goes back to the server's state and runs the newer commands again.
    ///
    /// Frames are collected into commands of at least MinSeconds, so a very fast screen does not mean more work for the
    /// server. The unfinished command is simply run again every frame, so movement is still visible in every frame.
    /// </summary>
    public class MovePredictor
    {
        public const int Capacity = 256;
        private const float MinSeconds = 0.015f;
        private const float LongestFrame = 0.25f;

        /// <summary>Smaller differences with the server are rounding and are left alone.</summary>
        public const float Tolerance = 0.01f;

        private IMoveSimulator simulator;
        private readonly MoveCommand[] commands = new MoveCommand[Capacity];
        private readonly MoveState[] states = new MoveState[Capacity];

        private MoveState finished;
        private MoveCommand open;
        private float openSeconds;
        private bool openJump;
        private bool hasOpen;
        private uint switchedAt;

        public MovePredictor(IMoveSimulator simulator, MoveState start)
        {
            this.simulator = simulator;
            Reset(start);
        }

        /// <summary>Where the player is now, including the unfinished command.</summary>
        public MoveState Current { get; private set; }

        /// <summary>Number of the newest finished command.</summary>
        public uint Newest { get; private set; }

        /// <summary>Number of the newest command the server has answered.</summary>
        public uint Answered { get; private set; }

        /// <summary>Corrections so far, for the overlay and the tests.</summary>
        public int Corrections { get; private set; }

        /// <summary>A finished command that the server may not have yet.</summary>
        public MoveCommand Get(uint sequence)
        {
            return commands[sequence % Capacity];
        }

        /// <summary>
        /// Goes on in another space (on board of something, or back on the street). Commands from before it are never run again: they were meant for the
        /// other space.
        /// </summary>
        public void Switch(IMoveSimulator next, in MoveState start)
        {
            simulator = next;
            switchedAt = Newest;
            Answered = Newest;
            Reset(start);
        }

        private void Reset(in MoveState start)
        {
            finished = start;
            Current = start;
            states[Newest % Capacity] = start;
            hasOpen = false;
            openSeconds = 0f;
            openJump = false;
        }

        /// <summary>Runs this frame's input. The player has moved when this returns.</summary>
        public void Advance(float seconds, Vector2 move, float yaw, bool jump, bool sprint, bool climb = false)
        {
            openJump |= jump;
            float left = Mathf.Min(seconds, LongestFrame);
            while (left > 0f)
            {
                float part = Mathf.Min(left, MoveCommand.MaxSeconds - openSeconds);
                left -= part;
                openSeconds += part;
                if (hasOpen)
                {
                    simulator.Restore(finished);
                }
                open = new MoveCommand(Newest + 1, openSeconds, move, yaw, openJump, sprint, climb);
                hasOpen = true;
                Current = simulator.Step(finished, open);
                if (openSeconds >= MinSeconds)
                {
                    Finish();
                }
            }
        }

        private void Finish()
        {
            Newest++;
            commands[Newest % Capacity] = open;
            states[Newest % Capacity] = Current;
            finished = Current;
            // What rounding left over goes to the next command, so no time gets lost.
            openSeconds = Mathf.Max(0f, openSeconds - open.Seconds);
            openJump = false;
            hasOpen = false;
        }

        /// <summary>
        /// The server's state after a command. Returns how far the player was moved by it (old minus new position), so the
        /// camera can glide instead of jump. Zero when both agree.
        /// </summary>
        public Vector3 Answer(uint sequence, in MoveState server, bool force)
        {
            if (sequence > Newest || (sequence < Answered && !force))
            {
                return Vector3.zero;
            }
            if (sequence < switchedAt)
            {
                if (!force)
                {
                    return Vector3.zero;
                }
                sequence = switchedAt;
            }
            Vector3 before = Current.position;
            if (Newest - sequence >= Capacity)
            {
                // So far behind that the commands in between are gone: start over from the server.
                Answered = Newest;
                Reset(server);
                simulator.Restore(server);
                Corrections++;
                return before - Current.position;
            }
            Answered = sequence;
            if (!force && (states[sequence % Capacity].position - server.position).sqrMagnitude <= Tolerance * Tolerance)
            {
                return Vector3.zero;
            }

            simulator.Restore(server);
            MoveState state = server;
            states[sequence % Capacity] = state;
            for (uint i = sequence + 1; i <= Newest; i++)
            {
                state = simulator.Step(state, commands[i % Capacity]);
                states[i % Capacity] = state;
            }
            finished = state;
            Current = hasOpen ? simulator.Step(finished, open) : finished;
            Corrections++;
            return before - Current.position;
        }
    }
}
