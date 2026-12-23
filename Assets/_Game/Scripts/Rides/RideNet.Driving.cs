using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Rides
{
    /// <summary>The steps of the driver: numbered commands, done at once on their own computer and again on the server, never faster than real time.</summary>
    public abstract partial class RideNet
    {
        private const int Kept = 64;
        private const int MostWaiting = 12;
        private const float SilentSeconds = 0.6f;
        private const float MostBehind = 0.4f;
        private const float ForgetPerSecond = 9f;

        // Server.
        private readonly ushort[] waiting = new ushort[MostWaiting];
        private int waitingCount;
        private int lastNumber;
        private float budget;
        private float heardAt;

        // The driver's own computer.
        private readonly ushort[] sent = new ushort[Kept];
        private readonly RideState[] after = new RideState[Kept];
        private RideState predicted;
        private RideState before;
        private Vector3 error;
        private float yawError;
        private int number;
        private float collected;

        public bool IsLocalDriver => IsClient && Driver == NetworkManager.LocalClientId && applied != null && applied[0] == Driver;

        // ---------------------------------------------------------------- server

        private void BeginDriver()
        {
            waitingCount = 0;
            lastNumber = 0;
            budget = 0f;
            heardAt = Time.unscaledTime;
            now.handled = 0;
            state.Value = now;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        private void DriveRpc(int last, ushort c0, ushort c1, ushort c2, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != Driver || !RpcGuard.Allow(sender, RpcGuard.Kind.Input))
            {
                return;
            }
            heardAt = Time.unscaledTime;
            // The last three are in every message, so a lost one does no harm.
            Queue(last - 2, c2);
            Queue(last - 1, c1);
            Queue(last, c0);
        }

        private void Queue(int n, ushort command)
        {
            if (n <= lastNumber || n <= 0)
            {
                return;
            }
            if (waitingCount == MostWaiting)
            {
                // Too many at once: the oldest is not driven.
                System.Array.Copy(waiting, 1, waiting, 0, --waitingCount);
            }
            waiting[waitingCount++] = command;
            lastNumber = n;
        }

        private void ServerSteps(float dt)
        {
            budget = Mathf.Min(budget + dt, MostBehind);
            bool silent = Time.unscaledTime - heardAt > SilentSeconds;
            while (budget >= RideMotion.Step && (waitingCount > 0 || silent))
            {
                budget -= RideMotion.Step;
                RideCommand command = default;
                if (waitingCount > 0)
                {
                    command = RideCommand.Unpack(waiting[0]);
                    System.Array.Copy(waiting, 1, waiting, 0, --waitingCount);
                }
                RideMotion.Move(ref now, Spec, Allowed(command), City);
                now.handled = lastNumber - waitingCount;
            }
        }

        /// <summary>Nobody drives: it rolls out and stands still.</summary>
        protected void StepAlone(float dt)
        {
            if (now.speed == 0f && now.steer == 0f)
            {
                return;
            }
            budget = Mathf.Min(budget + dt, MostBehind);
            while (budget >= RideMotion.Step)
            {
                budget -= RideMotion.Step;
                RideMotion.Move(ref now, Spec, new RideCommand { brake = true }, City);
            }
        }

        /// <summary>A computer driver moved it.</summary>
        protected void ServerSet(in RideState at)
        {
            now = at;
        }

        /// <summary>What of a command counts now, the same on both sides (a bus with open doors stands still).</summary>
        protected virtual RideCommand Allowed(RideCommand command)
        {
            return command;
        }

        // ---------------------------------------------------------------- the driver's own computer

        private void BeginLocal()
        {
            predicted = before = IsServer ? now : state.Value;
            number = 0;
            collected = 0f;
            error = Vector3.zero;
            yawError = 0f;
        }

        private RideState LocalSteps(float dt)
        {
            collected = Mathf.Min(collected + dt, MostBehind);
            while (collected >= RideMotion.Step)
            {
                collected -= RideMotion.Step;
                ushort packed = RideControls.Read().Pack();
                number++;
                before = predicted;
                RideMotion.Move(ref predicted, Spec, Allowed(RideCommand.Unpack(packed)), City);
                sent[number % Kept] = packed;
                after[number % Kept] = predicted;
                DriveRpc(number, packed, number > 1 ? sent[(number - 1) % Kept] : (ushort)0, number > 2 ? sent[(number - 2) % Kept] : (ushort)0);
            }
            float fade = Mathf.Exp(-ForgetPerSecond * dt);
            error *= fade;
            yawError *= fade;
            float t = collected / RideMotion.Step;
            RideState view = predicted;
            view.x = Mathf.Lerp(before.x, predicted.x, t) + error.x;
            view.y = Mathf.Lerp(before.y, predicted.y, t) + error.y;
            view.z = Mathf.Lerp(before.z, predicted.z, t) + error.z;
            view.yaw = Mathf.LerpAngle(before.yaw, predicted.yaw, t) + yawError;
            view.pitch = Mathf.LerpAngle(before.pitch, predicted.pitch, t);
            return view;
        }

        /// <summary>The server did our steps up to a number. Somewhere else than we thought: go on from there with the steps it did not do yet.</summary>
        private void Correct(in RideState server)
        {
            int n = server.handled;
            if (n > number || number - n >= Kept || n < 0)
            {
                return;
            }
            RideState mine = n == 0 ? predicted : after[n % Kept];
            if (n == 0 && number > 0 || n > 0 && (mine.Position - server.Position).sqrMagnitude < 0.0004f && Mathf.Abs(Mathf.DeltaAngle(mine.yaw, server.yaw)) < 0.3f && Mathf.Abs(mine.speed - server.speed) < 0.05f)
            {
                return;
            }
            Vector3 was = predicted.Position;
            float wasYaw = predicted.yaw;
            predicted = server;
            for (int i = n + 1; i <= number; i++)
            {
                RideMotion.Move(ref predicted, Spec, Allowed(RideCommand.Unpack(sent[i % Kept])), City);
                after[i % Kept] = predicted;
            }
            Vector3 jump = was - predicted.Position;
            before.x -= jump.x;
            before.y -= jump.y;
            before.z -= jump.z;
            before.yaw -= Mathf.DeltaAngle(predicted.yaw, wasYaw);
            if (jump.sqrMagnitude > 9f)
            {
                before = predicted;
                error = Vector3.zero;
                yawError = 0f;
                return;
            }
            error += jump;
            yawError += Mathf.DeltaAngle(predicted.yaw, wasYaw);
        }
    }
}
