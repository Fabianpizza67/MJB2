using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>
    /// Server: decides which commands of one player are run. A command says how long it lasts, so every player gets a time
    /// budget that fills up as fast as the real clock: sending more movement than time has passed gains nothing.
    /// In the air a player keeps falling when the client stops sending, so nobody can hang there.
    /// </summary>
    public class MoveAuthority
    {
        /// <summary>Commands that arrive in one go after a hiccup are accepted up to this much.</summary>
        public const float Burst = 0.35f;

        /// <summary>Clocks of two computers never run exactly alike.</summary>
        private const float ClockSlack = 1.02f;
        private const float MaxSilenceInAir = 0.3f;

        private readonly IMoveSimulator simulator;
        private float budget = Burst;
        private float behindInAir;
        private float highest;

        public MoveAuthority(IMoveSimulator simulator, MoveState start)
        {
            this.simulator = simulator;
            State = start;
            highest = start.position.y;
        }

        /// <summary>Raised when the player lands, with the metres between the highest point of the jump or fall and the ground.</summary>
        public event System.Action<float> Landed;

        /// <summary>The player lies on the ground: commands still count, but nobody walks or jumps.</summary>
        public bool Frozen { get; set; }

        /// <summary>The height of the water, as the simulator knows it.</summary>
        public float Water { get; set; } = float.NegativeInfinity;

        public MoveState State { get; private set; }

        public float Yaw { get; private set; }

        /// <summary>Number of the newest command that was handled (run or refused).</summary>
        public uint Handled { get; private set; }

        /// <summary>Total length of everything this player has moved. Other players are shown along this clock.</summary>
        public double MoveTime { get; private set; }

        /// <summary>Counts commands that walked or jumped: seats and emotes end when it changes.</summary>
        public int ActiveCommands { get; private set; }

        /// <summary>The newest run command asked to sprint.</summary>
        public bool Sprinting { get; private set; }

        /// <summary>Commands refused because the time budget was used up.</summary>
        public int Refused { get; private set; }

        /// <summary>Goes on after the commands another authority handled (stepping on board, or back on the street).</summary>
        public void Follow(uint handled)
        {
            Handled = handled > Handled ? handled : Handled;
        }

        /// <summary>Moves the player a little without a new start: a jolt of the vehicle.</summary>
        public void Shove(Vector3 to)
        {
            MoveState state = State;
            state.position = to;
            State = state;
        }

        /// <summary>The server put the player somewhere else.</summary>
        public void Place(Vector3 position, float yaw)
        {
            State = new MoveState(position);
            highest = position.y;
            Yaw = yaw;
            behindInAir = 0f;
        }

        /// <summary>Once per server frame.</summary>
        public void Elapse(float seconds)
        {
            budget = Mathf.Min(budget + seconds * ClockSlack, Burst + seconds);
            if (State.grounded)
            {
                behindInAir = 0f;
                return;
            }
            behindInAir += seconds;
            while (behindInAir > MaxSilenceInAir)
            {
                float part = Mathf.Min(behindInAir - MaxSilenceInAir + 0.001f, MoveCommand.MaxSeconds);
                budget = Mathf.Max(0f, budget - part);
                Run(new MoveCommand(0, part, Vector2.zero, Yaw, false, false));
                if (State.grounded)
                {
                    behindInAir = 0f;
                }
            }
        }

        /// <summary>Runs a received command. False when it is old or too much.</summary>
        public bool Handle(in MoveCommand command)
        {
            if (command.sequence <= Handled)
            {
                return false;
            }
            Handled = command.sequence;
            float seconds = command.Seconds;
            if (seconds > budget)
            {
                Refused++;
                return false;
            }
            budget -= seconds;
            Run(command);
            return true;
        }

        /// <summary>The host's own player: no network in between, so nothing to refuse.</summary>
        public void RunOwn(in MoveCommand command)
        {
            Run(command);
        }

        private void Run(in MoveCommand received)
        {
            MoveCommand command = Frozen ? new MoveCommand(received.sequence, received.Seconds, Vector2.zero, Yaw, false, false) : received;
            bool wasGrounded = State.grounded;
            highest = wasGrounded ? State.position.y : highest;
            State = simulator.Step(State, command);
            // Water breaks a fall.
            highest = SwimRules.Swimming(State.position.y, Water) ? State.position.y : Mathf.Max(highest, State.position.y);
            if (!wasGrounded && State.grounded)
            {
                Landed?.Invoke(highest - State.position.y);
            }
            Yaw = command.Yaw;
            Sprinting = command.Sprint;
            if (command.Jump || command.Move != Vector2.zero)
            {
                ActiveCommands++;
            }
            MoveTime += command.Seconds;
            behindInAir = Mathf.Max(0f, behindInAir - command.Seconds);
        }
    }
}
