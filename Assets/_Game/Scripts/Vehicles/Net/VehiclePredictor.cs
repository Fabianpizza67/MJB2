using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Driver's client: drives the car at once and remembers every command until the server has answered it. When the server ended up
    /// somewhere else it goes back to the server's state and runs the newer commands again (the same idea as walking, see MovePredictor).
    /// </summary>
    public sealed class VehiclePredictor
    {
        public const int Capacity = 256;
        private const float MinSeconds = 0.015f;
        private const float LongestFrame = 0.25f;

        /// <summary>Smaller differences are rounding between two computers and are left alone.</summary>
        public const float PositionTolerance = 0.05f;
        public const float YawTolerance = 0.5f;
        public const float SpeedTolerance = 0.3f;
        public const float RollTolerance = 4f;

        private readonly VehicleSimulator simulator;
        private readonly VehicleCommand[] commands = new VehicleCommand[Capacity];
        private readonly VehicleState[] states = new VehicleState[Capacity];

        private VehicleState finished;
        private VehicleCommand open;
        private float openSeconds;
        private bool hasOpen;
        private GearShift pendingShift;

        public VehiclePredictor(VehicleSimulator simulator, VehicleState start, uint firstSequence)
        {
            this.simulator = simulator;
            Newest = firstSequence;
            Answered = firstSequence;
            finished = start;
            Current = start;
            states[Newest % Capacity] = start;
        }

        public VehicleState Current { get; private set; }
        public uint Newest { get; private set; }
        public uint Answered { get; private set; }
        public int Corrections { get; private set; }
        public float LargestCorrection { get; private set; }

        /// <summary>The newest command, for the lamps (brake, reverse) of the own car.</summary>
        public VehicleCommand LastCommand => hasOpen ? open : commands[Newest % Capacity];

        public VehicleCommand Get(uint sequence)
        {
            return commands[sequence % Capacity];
        }

        /// <summary>Runs this frame's input; the car has moved when this returns.</summary>
        public void Advance(float seconds, in DrivingInput input)
        {
            if (input.shift != GearShift.None)
            {
                // Kept until the command it belongs to is finished: the open one is made again every frame.
                pendingShift = input.shift;
            }
            float left = Mathf.Min(seconds, LongestFrame);
            while (left > 0f)
            {
                float part = Mathf.Min(left, VehicleCommand.MaxSeconds - openSeconds);
                left -= part;
                openSeconds += part;
                open = input.ToCommand(Newest + 1, openSeconds, pendingShift);
                hasOpen = true;
                Current = simulator.Step(finished, open);
                if (openSeconds >= MinSeconds)
                {
                    Newest++;
                    commands[Newest % Capacity] = open;
                    states[Newest % Capacity] = Current;
                    finished = Current;
                    openSeconds = Mathf.Max(0f, openSeconds - open.Seconds);
                    hasOpen = false;
                    pendingShift = GearShift.None;
                }
            }
        }

        /// <summary>
        /// The server's state after a command. Returns how far the car was moved by it (old minus new position) so the picture can glide.
        /// </summary>
        public Vector3 Answer(uint sequence, in VehicleState server, bool force)
        {
            if (sequence > Newest || (sequence < Answered && !force))
            {
                return Vector3.zero;
            }
            Vector3 before = Current.position;
            if (Newest - sequence >= Capacity)
            {
                Answered = Newest;
                finished = server;
                Current = server;
                hasOpen = false;
                Corrections++;
                return before - Current.position;
            }
            Answered = sequence;
            VehicleState predicted = states[sequence % Capacity];
            if (!force && Close(predicted, server))
            {
                return Vector3.zero;
            }
            VehicleState state = server;
            states[sequence % Capacity] = state;
            for (uint i = sequence + 1; i <= Newest; i++)
            {
                state = simulator.Step(state, commands[i % Capacity]);
                states[i % Capacity] = state;
            }
            finished = state;
            Current = hasOpen ? simulator.Step(finished, open) : finished;
            Corrections++;
            Vector3 moved = before - Current.position;
            if (!force)
            {
                LargestCorrection = Mathf.Max(LargestCorrection, moved.magnitude);
            }
            return moved;
        }

        private static bool Close(in VehicleState a, in VehicleState b)
        {
            return (a.position - b.position).sqrMagnitude <= PositionTolerance * PositionTolerance
                && Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) <= YawTolerance
                && (a.velocity - b.velocity).sqrMagnitude <= SpeedTolerance * SpeedTolerance
                && a.gear == b.gear && a.selector == b.selector && a.stalled == b.stalled
                && a.tumbling == b.tumbling && a.righting == b.righting && (!a.tumbling || Mathf.Abs(Mathf.DeltaAngle(a.roll, b.roll)) <= RollTolerance);
        }
    }

    /// <summary>
    /// Server: decides which of the driver's commands are run. A command holds pedals, steering and how long it lasts, never a place or a
    /// speed, so a hacked client cannot drive faster or teleport: it can only ask. Sending more driving than real time has passed is refused
    /// (time budget). When the driver goes silent the car rolls on without throttle, so freezing the connection gains nothing.
    /// The simulation itself is checked too: impossible speeds and jumps are thrown away (counted in <see cref="Violations"/>).
    /// </summary>
    public sealed class VehicleAuthority
    {
        public const float Burst = 0.35f;
        private const float ClockSlack = 1.02f;
        private const float MaxSilence = 0.3f;

        private readonly VehicleSimulator simulator;
        private float budget = Burst;
        private float silent;

        public VehicleAuthority(VehicleSimulator simulator, VehicleState start)
        {
            this.simulator = simulator;
            State = start;
        }

        public VehicleState State { get; private set; }
        public uint Handled { get; private set; }
        public double MoveTime { get; private set; }
        public int Refused { get; private set; }
        public int Violations { get; private set; }
        public VehicleCommand Last { get; private set; }
        public VehicleSimulator Simulator => simulator;

        /// <summary>After every step that ran (simulator with its results, how far the car moved).</summary>
        public event System.Action<VehicleSimulator, Vector3> Stepped;

        /// <summary>A push from outside (another car hit this one): changes the velocity, the next steps carry it on.</summary>
        public void Push(Vector2 velocityChange)
        {
            VehicleState s = State;
            s.velocity += velocityChange;
            s.grounded &= !s.tumbling;
            simulator.Jolt(ref s, velocityChange);
            State = s;
            silent = Mathf.Min(silent, 0.3f);
        }

        /// <summary>Back onto its wheels (pushed by players, later a tow truck). The next steps turn it.</summary>
        public void Upright()
        {
            VehicleState s = State;
            VehicleSimulator.StartRighting(ref s);
            State = s;
        }

        /// <summary>The server put the car somewhere else (teleportcar, a reset), or a new driver starts from here.</summary>
        public void Place(in VehicleState state)
        {
            State = state;
            silent = 0f;
        }

        /// <summary>Nobody is behind the wheel any more: the lever goes to P and the car holds still.</summary>
        public void Park()
        {
            VehicleState s = State;
            s.selector = GearSelector.Park;
            s.gear = 0;
            s.stalled = false;
            State = s;
            Last = default;
        }

        /// <summary>A new driver: their command numbers start again from this one.</summary>
        public void StartDriver(uint sequence)
        {
            Handled = sequence;
            budget = Burst;
            silent = 0f;
        }

        /// <summary>Once per server frame. Returns true when it rolled the car on by itself.</summary>
        public bool Elapse(float seconds, bool hasDriver)
        {
            budget = Mathf.Min(budget + seconds * ClockSlack, Burst + seconds);
            silent += seconds;
            if (hasDriver && silent <= MaxSilence)
            {
                return false;
            }
            bool moving = State.velocity.sqrMagnitude > 0.0004f || !State.grounded;
            if (!moving)
            {
                silent = Mathf.Min(silent, MaxSilence + 1f);
                return false;
            }
            float part = Mathf.Min(seconds, VehicleCommand.MaxSeconds);
            if (hasDriver)
            {
                budget = Mathf.Max(0f, budget - part);
                Run(new VehicleCommand(0, part, 0f, 0f, Last.Steer, false, Last.Direct, GearShift.None, Last.Mode, 1f));
            }
            else
            {
                // Nobody inside: the parking brake holds the car.
                Run(new VehicleCommand(0, part, 0f, 1f, 0f, true));
            }
            return true;
        }

        /// <summary>Runs a received command. False when it is old or too much.</summary>
        public bool Handle(in VehicleCommand command)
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
            silent = 0f;
            Run(command);
            return true;
        }

        /// <summary>The host's own car: no network in between.</summary>
        public void RunOwn(in VehicleCommand command)
        {
            silent = 0f;
            Run(command);
        }

        private void Run(in VehicleCommand command)
        {
            VehicleState before = State;
            VehicleState next = simulator.Step(before, command);
            float seconds = command.Seconds;
            float top = simulator.Tuning.topSpeed * 1.2f + 3f;
            Vector2 flatMove = new Vector2(next.position.x - before.position.x, next.position.z - before.position.z);
            float allowed = Mathf.Max(before.velocity.magnitude, next.velocity.magnitude) * seconds + 2f;
            if (!next.IsFinite() || flatMove.magnitude > allowed)
            {
                Violations++;
                next = before;
                next.velocity = Vector2.zero;
                next.yawRate = 0f;
            }
            else if (next.velocity.magnitude > top)
            {
                Violations++;
                next.velocity = next.velocity.normalized * top;
            }
            State = next;
            Last = command;
            MoveTime += seconds;
            Stepped?.Invoke(simulator, next.position - before.position);
        }
    }
}
