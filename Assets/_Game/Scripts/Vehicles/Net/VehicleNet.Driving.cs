using CityGame.Core;
using CityGame.Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>The driver's prediction, the server's deciding simulation and the state messages for the driver and everybody else.</summary>
    public sealed partial class VehicleNet
    {
        private const int RepeatedMessages = 2;
        private const int RestMessages = 4;
        private const float SnapDistance = 3f;
        private const float GlideSeconds = 0.1f;
        private const float MaxSilence = 1f;

        private VehicleAuthority authority;
        private VehiclePredictor predictor;
        private VehiclePlayback playback;
        private VehiclePlayback hostPlayback;

        // Server.
        private byte driverSession;
        private byte placement;
        private double sentMoveTime = -1d;
        private Vector3 sentPosition;
        private byte sentPlacement;
        private int restCount;
        private float frameImpact;
        private Vector2 frameImpactLocal;
        private ulong frameImpactOther;
        private float frameEnergy;
        private float frameRecovered;
        private float frameDistance;
        private float frameSlidFront;
        private float frameSlidRear;

        // Driver's computer.
        private readonly uint[] sentUpTo = new uint[RepeatedMessages + 1];
        private byte predictorSession;
        private int newestTick;
        private int seenPlacement = -1;
        private Vector3 glide;
        private float heardAt;
        private InputAction throttleAction;
        private InputAction brakeAction;
        private InputAction steerAction;
        private InputAction handbrakeAction;
        /// <summary>The handbrake switch of the driver on this computer: one press sets it, the next releases it.</summary>
        private bool handbrakeOn;
        private InputAction hornAction;
        private InputAction lightsAction;
        private InputAction indicatorLeftAction;
        private InputAction indicatorRightAction;
        private InputAction hazardsAction;
        private InputAction sirenAction;
        private InputAction wailAction;
        private bool actionsOn;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Automatic test clients drive with these (NaN throttle = use the real input).</summary>
        public static float TestThrottle { get; set; } = float.NaN;
        public static float TestBrake { get; set; }
        public static float TestSteer { get; set; }
        public static bool TestHandbrake { get; set; }

        /// <summary>The test steering counts as a steering wheel's.</summary>
        public static bool TestDirect { get; set; }

        /// <summary>Plays a cheater: the own car's power is multiplied on the own computer. The server must not believe it.</summary>
        public static float TestPowerCheat { get; set; } = 1f;

        /// <summary>Server: cars without a driver drive in circles (performance measurements).</summary>
        public static bool TestAutopilot { get; set; }
#endif

        /// <summary>Server: the deciding simulation (tests and the service use it).</summary>
        public VehicleAuthority Authority => authority;

        /// <summary>The driver's prediction (null elsewhere).</summary>
        public VehiclePredictor Predictor => predictor;

        public static int ShownCorrections { get; private set; }

        private void OnDriverChanged()
        {
            if (IsServer)
            {
                driverSession++;
                authority.StartDriver(0);
                restCount = 0;
                sentMoveTime = -1d;
                if (Driver == VehicleSeats.Empty)
                {
                    // Nothing is parked or switched off for the player: only the pedals go back to rest.
                    authority.Unattend(cabin.Value.Handbrake);
                }
                if (VehicleService.Exists)
                {
                    VehicleService.Current.OnDriverChanged(this);
                }
            }
            if (IsLocalDriver && !IsServer)
            {
                predictor = null;
                for (int i = 0; i < sentUpTo.Length; i++)
                {
                    sentUpTo[i] = 0;
                }
                glide = Vector3.zero;
                heardAt = Time.unscaledTime;
            }
            else if (predictor != null)
            {
                // No longer driving here: show the server's car again, starting from where it is now.
                predictor = null;
                playback?.Clear();
                playback?.Add(0d, Shown, true, Time.unscaledTimeAsDouble);
            }
            if (IsLocalDriver)
            {
                // The handbrake is a switch: the driver finds it as the last driver left it.
                handbrakeOn = cabin.Value.Handbrake;
                aidsOff = false;
            }
            EnableActions(IsLocalDriver);
            RememberAutoLights();
            autoStartFor = 0;
            nextAutoStart = Time.unscaledTime + AutoStartDelay;
            cruise.Reset();
        }

        private void EndDriving()
        {
            predictor = null;
            EnableActions(false);
        }

        private void EnableActions(bool on)
        {
            if (controls == null || on == actionsOn)
            {
                return;
            }
            if (throttleAction == null)
            {
                throttleAction = controls.FindAction("Vehicle/Throttle", true);
                brakeAction = controls.FindAction("Vehicle/Brake", true);
                steerAction = controls.FindAction("Vehicle/Steer", true);
                handbrakeAction = controls.FindAction("Vehicle/Handbrake", true);
                hornAction = controls.FindAction("Vehicle/Horn", true);
                lightsAction = controls.FindAction("Vehicle/Lights", true);
                indicatorLeftAction = controls.FindAction("Vehicle/IndicatorLeft", true);
                indicatorRightAction = controls.FindAction("Vehicle/IndicatorRight", true);
                hazardsAction = controls.FindAction("Vehicle/Hazards", true);
                sirenAction = controls.FindAction("Vehicle/Siren", true);
                wailAction = controls.FindAction("Vehicle/SirenWail", true);
                gearInput = new GearInput(controls);
            }
            actionsOn = on;
            gearInput.Enable(on);
            InputAction[] all = { throttleAction, brakeAction, steerAction, handbrakeAction, hornAction, lightsAction, indicatorLeftAction, indicatorRightAction, hazardsAction, sirenAction, wailAction };
            for (int i = 0; i < all.Length; i++)
            {
                if (on)
                {
                    all[i].Enable();
                }
                else
                {
                    all[i].Disable();
                }
            }
        }

        private bool HasControl => (Cursor.lockState == CursorLockMode.Locked && !UiFocus.IsOpen) || PhoneFocus.CanMove;

        private DrivingInput ReadDriving()
        {
            DrivingInput input = default;
            if (actionsOn && HasControl)
            {
                float throttle = Mathf.Clamp01(VehicleInputProcessing.Read(throttleAction, out bool throttleIsKey));
                float brake = Mathf.Clamp01(VehicleInputProcessing.Read(brakeAction, out bool brakeIsKey));
                float steer = Mathf.Clamp(VehicleInputProcessing.Read(steerAction, out _), -1f, 1f);
                input = VehicleInputProcessing.Merge(throttle, throttleIsKey, brake, brakeIsKey, steer, Shown.speed, Time.deltaTime);
                if (handbrakeAction.WasPressedThisFrame())
                {
                    handbrakeOn = !handbrakeOn;
                }
            }
            else
            {
                VehicleInputProcessing.Forget();
            }
            input.handbrake = handbrakeOn;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!float.IsNaN(TestThrottle))
            {
                input = new DrivingInput { throttle = TestThrottle, brake = TestBrake, steer = TestSteer, handbrake = TestHandbrake, direct = TestDirect };
            }
#endif
            return input;
        }

        /// <summary>The driver's own computer, every frame: drive at once and show the result.</summary>
        private void DriveLocal()
        {
            DrivingInput input = ReadDriving();
            ReadGears(ref input);
            AssistDriver(ref input);
            AskAids(ref input);
            simulator.Detailed = VehicleTelemetryView.Visible || VehicleWheelInput.Instance.Device != null;
            ReadLampInput();
            if (IsServer)
            {
                // The host drives its own car directly: there is no network in between.
                GearShift once = input.shift;
                for (float left = Time.deltaTime; left > 0f; left -= VehicleCommand.MaxSeconds)
                {
                    authority.RunOwn(input.ToCommand(0, Mathf.Min(left, VehicleCommand.MaxSeconds), once));
                    once = GearShift.None;
                }
                ShowAids();
                ShowOnServer();
                ExplainGears(input);
                return;
            }
            if (predictor == null)
            {
                // Waiting for the server's first answer to this driver.
                ShowRemote();
                return;
            }
            if (Time.unscaledTime - heardAt > MaxSilence)
            {
                // The connection hangs: driving on would only end in a long jump back.
                input.throttle = 0f;
                input.brake = 1f;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            VehicleCondition condition = ConditionNow;
            if (TestPowerCheat != 1f)
            {
                condition.power *= TestPowerCheat;
                condition.topSpeed = 2f;
            }
            simulator.Condition = condition;
#endif
            predictor.Advance(Time.deltaTime, input);
            ShowAids();
            glide *= Mathf.Exp(-Time.unscaledDeltaTime / GlideSeconds);
            VehicleState s = predictor.Current;
            Shown = VehicleSnapshot.From(s, predictor.LastCommand, simulator.TyreSlip, simulator.EngineLoad, simulator.Scraping, simulator.MostHeardRpm);
            Place(s.position, s.Rotation, glide);
            ExplainGears(input);
        }

        private void ReadLampInput()
        {
            if (!actionsOn || !HasControl)
            {
                return;
            }
            ushort wanted = lamps.Value;
            if (lightsAction.WasPressedThisFrame())
            {
                wanted = VehicleLamps.NextLights(wanted);
                VehicleClientSettings.AutoLights = (wanted & VehicleLamps.Auto) != 0;
            }
            if (HasSiren && sirenAction.WasPressedThisFrame())
            {
                wanted = VehicleLamps.NextSiren(wanted, false);
            }
            if (HasSiren && wailAction.WasPressedThisFrame())
            {
                wanted = VehicleLamps.NextSiren(wanted, true);
            }
            // The same key again switches an indicator off.
            if (indicatorLeftAction.WasPressedThisFrame())
            {
                wanted = (ushort)((wanted & ~VehicleLamps.IndicatorRight) ^ VehicleLamps.IndicatorLeft);
            }
            if (indicatorRightAction.WasPressedThisFrame())
            {
                wanted = (ushort)((wanted & ~VehicleLamps.IndicatorLeft) ^ VehicleLamps.IndicatorRight);
            }
            if (hazardsAction.WasPressedThisFrame())
            {
                wanted ^= VehicleLamps.Hazards;
            }
            wanted = hornAction.IsPressed() ? (ushort)(wanted | VehicleLamps.Horn) : (ushort)(wanted & ~VehicleLamps.Horn);
            if (wanted != lamps.Value && wanted != requestedLamps)
            {
                requestedLamps = wanted;
                LampsRpc(wanted);
            }
        }

        private ushort requestedLamps = ushort.MaxValue;

        /// <summary>Whoever leaves the dial on automatic finds it there in every car.</summary>
        private void RememberAutoLights()
        {
            if (IsLocalDriver && VehicleClientSettings.AutoLights && VehicleLamps.LightsOf(lamps.Value) == 0)
            {
                RequestLamps((ushort)(lamps.Value | VehicleLamps.Auto));
            }
        }

        /// <summary>One turn of the light dial, from the dial itself or from the car's screen.</summary>
        public void RequestNextLights()
        {
            if (IsLocalDriver)
            {
                ushort wanted = VehicleLamps.NextLights(lamps.Value);
                VehicleClientSettings.AutoLights = (wanted & VehicleLamps.Auto) != 0;
                RequestLamps(wanted);
            }
        }

        /// <summary>The driver used a lamp button on the car's screen.</summary>
        public void RequestLamps(ushort wanted)
        {
            if (IsLocalDriver && wanted != lamps.Value)
            {
                requestedLamps = wanted;
                LampsRpc(wanted);
            }
        }

        // ---------------------------------------------------------------- driver to server

        private void ClientTick()
        {
            if (!IsLocalDriver || predictor == null)
            {
                return;
            }
            uint newest = predictor.Newest;
            if (newest == sentUpTo[0])
            {
                return;
            }
            uint first = sentUpTo[RepeatedMessages] + 1;
            if (first <= predictor.Answered && predictor.Answered < newest)
            {
                first = predictor.Answered + 1;
            }
            for (int i = RepeatedMessages; i > 0; i--)
            {
                sentUpTo[i] = sentUpTo[i - 1];
            }
            sentUpTo[0] = newest;
            CommandsRpc(VehicleBatch.Collect(predictor, first, newest), predictorSession);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        private void CommandsRpc(VehicleBatch batch, byte session, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != Driver || !RpcGuard.Allow(sender, RpcGuard.Kind.Input))
            {
                return;
            }
            if (batch.broken)
            {
                RpcGuard.Invalid(sender, "driving");
                return;
            }
            if (session != driverSession)
            {
                // Left over from an earlier time behind the wheel.
                return;
            }
            for (int i = 0; i < batch.count; i++)
            {
                authority.Handle(batch[i]);
            }
        }

        // ---------------------------------------------------------------- server

        private void ServerUpdate()
        {
            bool hasDriver = Driver != VehicleSeats.Empty;
            bool towed = ServerFollow(Time.unscaledDeltaTime) || IsCoupled;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!hasDriver && !towed && TestAutopilot)
            {
                // Performance tests: empty cars drive slow circles on the server as if someone drove them.
                simulator.Condition = ConditionNow;
                GearShift drive = authority.State.gear == 0 ? GearShift.Drive : GearShift.None;
                for (float left = Time.deltaTime; left > 0f; left -= VehicleCommand.MaxSeconds)
                {
                    authority.RunOwn(new VehicleCommand(0, Mathf.Min(left, VehicleCommand.MaxSeconds), 0.45f, 0f, 0.35f, false, false, drive));
                }
                hasDriver = true;
            }
            else
#endif
            if (!towed && !(hasDriver && Driver == NetworkManager.LocalClientId))
            {
                authority.Elapse(Time.unscaledDeltaTime, hasDriver, cabin.Value.Handbrake || Model.IsTrailer, cabin.Value.EngineOn);
            }
            if (VehicleService.Exists)
            {
                VehicleService.Current.ServerFrame(this, frameImpact, frameImpactLocal, frameImpactOther, frameEnergy, frameRecovered, frameDistance,
                    Time.unscaledDeltaTime);
                VehicleService.Current.WearTyres(this, frameDistance, frameSlidFront, frameSlidRear);
            }
            frameSlidFront = 0f;
            frameSlidRear = 0f;
            frameImpact = 0f;
            frameImpactOther = 0;
            frameEnergy = 0f;
            frameRecovered = 0f;
            frameDistance = 0f;
        }

        /// <summary>After every server simulation step: collect what happened for damage, fuel and people who were hit.</summary>
        private void OnServerStepped(VehicleSimulator sim, Vector3 moved)
        {
            if (sim.LastImpact > frameImpact)
            {
                frameImpact = sim.LastImpact;
                frameImpactLocal = sim.LastImpactLocal;
                frameImpactOther = sim.LastImpactOther;
            }
            if (sim.TrailerImpact > 0f)
            {
                Trailer?.HitBehind(sim);
            }
            frameEnergy += sim.EnergyUsed;
            frameRecovered += sim.EnergyRecovered;
            frameSlidFront += sim.WearFront;
            frameSlidRear += sim.WearRear;
            frameDistance += new Vector2(moved.x, moved.z).magnitude;
            if (sim.PedestrianCount > 0 && VehicleService.Exists)
            {
                VehicleService.Current.PedestriansTouched(this, sim);
            }
        }

        /// <summary>The trailer bumped into something: counted as its own damage.</summary>
        private void HitBehind(VehicleSimulator truck)
        {
            if (truck.TrailerImpact > frameImpact)
            {
                frameImpact = truck.TrailerImpact;
                frameImpactLocal = truck.TrailerImpactLocal;
                frameImpactOther = truck.TrailerImpactOther;
            }
        }

        /// <summary>Server: moves the car somewhere (admin teleport, a reset). The driver's prediction starts again from there.</summary>
        public void ServerPlace(Vector3 position, float yaw)
        {
            if (!IsServer)
            {
                return;
            }
            if (haul.Value.partner != 0)
            {
                (Model.IsTrailer ? Truck : this)?.ServerUncouple();
            }
            placement++;
            VehicleState placed = new VehicleState(position, yaw);
            VehicleState before = authority.State;
            if (Driver != VehicleSeats.Empty && before.gear != 0)
            {
                // The lever stays where the driver had it.
                placed.selector = before.selector;
                placed.byHand = before.byHand;
                placed.gear = (sbyte)(before.gear < 0 ? -1 : 1);
            }
            authority.Place(placed);
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        private void ServerTick()
        {
            ulong driver = Driver;
            bool remoteDriver = driver != VehicleSeats.Empty && driver != NetworkManager.ServerClientId && driver != NetworkManager.LocalClientId;
            if (remoteDriver)
            {
                OwnerStateRpc(new VehicleOwnerState
                {
                    tick = NetworkManager.NetworkTickSystem.ServerTime.Tick, handled = authority.Handled, placement = placement, state = authority.State
                }, driverSession, RpcTarget.Single(driver, RpcTargetUse.Temp));
            }
            if (IsCoupled)
            {
                // Everybody sees it from its truck.
                return;
            }
            if (authority.MoveTime == sentMoveTime && placement == sentPlacement)
            {
                // Nothing was simulated since the last tick (a parked car): nothing new to show.
                return;
            }
            VehicleState s = authority.State;
            bool moved = (s.position - sentPosition).sqrMagnitude > 0.000001f || placement != sentPlacement || s.velocity.sqrMagnitude > 0.0001f;
            restCount = moved ? 0 : restCount + 1;
            if (restCount > RestMessages && restCount % (int)NetworkManager.NetworkTickSystem.TickRate != 0)
            {
                return;
            }
            VehicleSnapshot snapshot = VehicleSnapshot.From(s, authority.Last, simulator.TyreSlip, simulator.EngineLoad, simulator.Scraping, simulator.MostHeardRpm);
            VehicleOtherState message = new VehicleOtherState(authority.MoveTime, snapshot, placement);
            hostPlayback?.Add(message.Time, message.Snapshot, placement != sentPlacement, Time.unscaledTimeAsDouble);
            sentMoveTime = authority.MoveTime;
            sentPosition = s.position;
            sentPlacement = placement;
            OtherStateRpc(message, remoteDriver ? RpcTarget.Not(driver, RpcTargetUse.Temp) : RpcTarget.NotServer);
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        private void OwnerStateRpc(VehicleOwnerState message, byte session, RpcParams rpcParams = default)
        {
            if (IsServer || !IsLocalDriver || !message.state.IsFinite())
            {
                return;
            }
            heardAt = Time.unscaledTime;
            heard = true;
            if (predictor == null || session != predictorSession)
            {
                // First answer to this time behind the wheel: start predicting from the server's car.
                predictorSession = session;
                predictor = new VehiclePredictor(simulator, message.state, message.handled);
                newestTick = message.tick;
                seenPlacement = message.placement;
                for (int i = 0; i < sentUpTo.Length; i++)
                {
                    sentUpTo[i] = message.handled;
                }
                glide = Shown.position - message.state.position;
                if (glide.sqrMagnitude > SnapDistance * SnapDistance)
                {
                    glide = Vector3.zero;
                }
                return;
            }
            if (message.tick <= newestTick)
            {
                return;
            }
            newestTick = message.tick;
            bool placed = message.placement != seenPlacement;
            seenPlacement = message.placement;
            Vector3 correction = predictor.Answer(message.handled, message.state, placed);
            if (correction != Vector3.zero)
            {
                ShownCorrections++;
            }
            glide += correction;
            if (placed || glide.sqrMagnitude > SnapDistance * SnapDistance)
            {
                glide = Vector3.zero;
            }
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        private void OtherStateRpc(VehicleOtherState message, RpcParams rpcParams = default)
        {
            if (IsServer || playback == null || !message.IsValid || (IsLocalDriver && predictor != null))
            {
                return;
            }
            bool placed = message.placement != sentPlacement;
            sentPlacement = message.placement;
            heard = true;
            playback.Add(message.Time, message.Snapshot, placed, Time.unscaledTimeAsDouble);
        }
    }
}
