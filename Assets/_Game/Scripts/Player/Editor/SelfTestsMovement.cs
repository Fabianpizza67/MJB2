using CityGame.Core.EditorTools;
using CityGame.Player.Movement;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.Player.EditorTools
{
    /// <summary>The movement rules on a simple flat world without a network: prediction, time budget, playback, messages.</summary>
    public static class SelfTestsMovement
    {
        private const float Speed = 4f;
        private const float Frame = 1f / 60f;

        /// <summary>A flat floor at height 0, an optional wall, and gravity. Same rules as walking, without physics.</summary>
        private class FlatWorld : IMoveSimulator
        {
            public float wallZ = float.MaxValue;
            public float speed = Speed;

            public void Restore(in MoveState state)
            {
            }

            public MoveState Step(in MoveState state, in MoveCommand command)
            {
                MoveState next = state;
                next.verticalVelocity = command.Jump && state.grounded ? 6.6f : state.grounded ? 0f : state.verticalVelocity - 20f * command.Seconds;
                next.position += new Vector3(command.Move.x * speed, next.verticalVelocity, command.Move.y * speed) * command.Seconds;
                next.position.z = Mathf.Min(next.position.z, wallZ);
                next.grounded = next.position.y <= 0f;
                next.position.y = Mathf.Max(0f, next.position.y);
                return next;
            }
        }

        public static void Run()
        {
            Commands();
            Prediction();
            Budget();
            Falling();
            Playback(0f);
            Playback(0.02f);
            Meter();
            Prefab();
        }

        private static void Check(bool condition, string text)
        {
            SelfTests.Check(condition, "movement: " + text);
        }

        private static void Commands()
        {
            MoveCommand command = new MoveCommand(7, 0.0167f, new Vector2(3f, 4f), -90f, true, true);
            Check(command.Move.magnitude <= 1f && command.Move.magnitude > 0.98f, "keys longer than 1 are cut to 1");
            Check(Mathf.Abs(command.Yaw - 270f) < 0.01f && command.Jump && command.Sprint && command.IsValid, "a command keeps its direction and keys");
            Check(Mathf.Abs(new MoveCommand(1, 5f, Vector2.zero, 0f, false, false).Seconds - MoveCommand.MaxSeconds) < 0.0001f, "one command never lasts longer than 50 ms");

            MovePredictor predictor = new MovePredictor(new FlatWorld(), new MoveState(Vector3.zero));
            for (int i = 0; i < 40; i++)
            {
                predictor.Advance(Frame, Vector2.up, 45f, i == 3, false);
            }
            MoveBatch sent = MoveBatch.Collect(predictor, 1, predictor.Newest, -33.4f);
            Check(sent.count == MoveBatch.MaxCommands && sent[sent.count - 1].sequence == predictor.Newest, "a message holds at most the newest 32 commands");
            using (FastBufferWriter writer = new FastBufferWriter(1024, Allocator.Temp))
            {
                writer.WriteNetworkSerializable(sent);
                Check(writer.Length < 240, "a full message is small (" + writer.Length + " bytes)");
                using (FastBufferReader reader = new FastBufferReader(writer, Allocator.Temp))
                {
                    reader.ReadNetworkSerializable(out MoveBatch received);
                    Check(!received.broken && received.count == sent.count && received[0].sequence == predictor.Newest - 31 && Mathf.Abs(received[5].Yaw - 45f) < 0.01f
                        && received.pitch == -33, "a message arrives as it was sent (with the look pitch)");
                }
                using (FastBufferReader cut = new FastBufferReader(writer, Allocator.Temp, 20))
                {
                    cut.ReadNetworkSerializable(out MoveBatch broken);
                    Check(broken.broken && broken.count == 0, "a message that is cut off is recognised as broken");
                }
            }
        }

        private static void Prediction()
        {
            foreach (int rate in new[] { 30, 45, 60, 144, 400 })
            {
                FlatWorld world = new FlatWorld();
                MoveState start = new MoveState(Vector3.zero) { grounded = true };
                MovePredictor client = new MovePredictor(world, start);
                MoveAuthority server = new MoveAuthority(new FlatWorld(), start);
                client.Advance(1f / rate, Vector2.up, 0f, false, false);
                bool first = client.Current.position.z > 0f;
                for (int i = 1; i < rate; i++)
                {
                    client.Advance(1f / rate, Vector2.up, 0f, i == rate / 2, false);
                }
                Check(first && Mathf.Abs(client.Current.position.z - Speed) < 0.02f && client.Newest <= 67,
                    rate + " fps: moves in the first frame, right speed, at most 67 commands per second (" + client.Newest + ")");
                for (uint i = 1; i <= client.Newest; i++)
                {
                    server.Elapse(client.Get(i).Seconds);
                    server.Handle(client.Get(i));
                }
                Check(client.Answer(server.Handled, server.State, false) == Vector3.zero && client.Corrections == 0, rate + " fps: the server ends at the same place");
            }

            // The server knows a wall that the client does not see.
            FlatWorld open = new FlatWorld();
            MovePredictor own = new MovePredictor(open, new MoveState(Vector3.zero) { grounded = true });
            MoveAuthority wall = new MoveAuthority(new FlatWorld { wallZ = 1f }, new MoveState(Vector3.zero) { grounded = true });
            for (int i = 0; i < 60; i++)
            {
                own.Advance(Frame, Vector2.up, 0f, false, false);
            }
            for (uint i = 1; i <= 50; i++)
            {
                wall.Elapse(Frame);
                wall.Handle(own.Get(i));
            }
            Vector3 moved = own.Answer(50, wall.State, false);
            Check(own.Corrections == 1 && moved.z > 2f && Mathf.Abs(own.Current.position.z - (1f + 10f * Frame * Speed)) < 0.02f,
                "a correction starts at the server's place and repeats the newer commands");
            Check(own.Answer(40, new MoveState(Vector3.one * 9f), false) == Vector3.zero, "an old answer is ignored");
        }

        private static void Budget()
        {
            MoveState start = new MoveState(Vector3.zero) { grounded = true };
            MoveAuthority honest = new MoveAuthority(new FlatWorld(), start);
            MoveAuthority cheater = new MoveAuthority(new FlatWorld(), start);
            uint a = 0;
            uint b = 0;
            for (int frame = 0; frame < 600; frame++)
            {
                honest.Elapse(Frame);
                cheater.Elapse(Frame);
                honest.Handle(new MoveCommand(++a, Frame * 1.005f, Vector2.up, 0f, false, false));
                for (int i = 0; i < 3; i++)
                {
                    cheater.Handle(new MoveCommand(++b, Frame, Vector2.up, 0f, false, false));
                }
            }
            Check(honest.Refused == 0, "a clock that runs 0.5% fast is no cheat");
            Check(cheater.State.position.z < 10f * Speed * 1.02f + MoveAuthority.Burst * Speed + 0.1f && cheater.Refused > 0,
                "a clock that runs 3 times too fast gains nothing (" + cheater.State.position.z.ToString("F1") + " m in 10 s)");
            Check(!honest.Handle(new MoveCommand(a, Frame, Vector2.up, 0f, false, false)), "a repeated command is not run twice");

            MoveAuthority late = new MoveAuthority(new FlatWorld(), start);
            late.Elapse(0.3f);
            for (uint i = 1; i <= 18; i++)
            {
                late.Handle(new MoveCommand(i, Frame, Vector2.up, 0f, false, false));
            }
            Check(late.Refused == 0, "input that arrives together after a hiccup of 0.3 s is accepted");
        }

        private static void Falling()
        {
            MoveAuthority server = new MoveAuthority(new FlatWorld(), new MoveState(Vector3.up * 5f));
            for (int i = 0; i < 120; i++)
            {
                server.Elapse(Frame);
            }
            Check(server.State.grounded, "a player whose client stops sending in the air still falls");
            MoveAuthority slow = new MoveAuthority(new FlatWorld(), new MoveState(Vector3.up * 5f));
            for (uint i = 1; i <= 120; i++)
            {
                slow.Elapse(Frame);
                slow.Handle(new MoveCommand(i, 0.0001f, Vector2.zero, 0f, false, false));
            }
            Check(slow.State.grounded, "a client that pretends time stands still cannot hang in the air");
        }

        /// <summary>Another player walks for 3 s and stands still for 2 s; messages arrive irregularly and some are lost.</summary>
        private static void Playback(float loss)
        {
            System.Random random = new System.Random(5);
            RemotePlayback playback = new RemotePlayback(0.1f, 1f / 30f);
            float worst = 0f;
            float largestGap = 0f;
            float previous = 0f;
            int message = 0;
            int resting = 0;
            for (int frame = 0; frame < 600; frame++)
            {
                double now = 100d + frame / 120d;
                while (message / 30d + 0.05d + random.NextDouble() * 0.03d < frame / 120d)
                {
                    float time = message / 30f;
                    bool still = time > 3f;
                    resting = still ? resting + 1 : 0;
                    if (resting <= 4 && random.NextDouble() >= loss)
                    {
                        playback.Add(time, Vector3.forward * Mathf.Min(time, 3f) * Speed, 0f, still, false, now);
                    }
                    message++;
                }
                if (playback.Read(now, 1f / 120f, out Vector3 position, out _))
                {
                    float shown = frame / 120f;
                    if (shown > 0.5f && shown < 3f)
                    {
                        worst = Mathf.Max(worst, Mathf.Abs(position.z - previous - Speed / 120f));
                        largestGap = Mathf.Max(largestGap, shown * Speed - position.z);
                    }
                    previous = position.z;
                }
            }
            string name = "other players with " + loss * 100f + "% loss: ";
            Check(worst < 0.005f, name + "every frame the same step (worst error " + (worst * 1000f).ToString("F1") + " mm)");
            Check(largestGap < 0.25f * Speed && Mathf.Abs(previous - 3f * Speed) < 0.001f, name + "shown at most 0.25 s late and stops at the right place");

            playback.Add(1000d, Vector3.right * 50f, 0f, false, true, 200d);
            playback.Add(1000.033d, Vector3.right * 50f, 0f, false, false, 200.033d);
            playback.Read(200.05d, 0.016f, out Vector3 jumped, out _);
            Check(Mathf.Abs(jumped.x) < 0.001f || Mathf.Abs(jumped.x - 50f) < 0.001f, name + "a player who is put elsewhere does not slide there");

            RemotePlayback starts = new RemotePlayback(0.1f, 1f / 30f);
            starts.Add(0d, Vector3.zero, 0f, true, false, 0d);
            starts.Add(2d, Vector3.forward * 0.133f, 0f, false, false, 2d);
            starts.Read(2.05d, 0.016f, out Vector3 before, out _);
            Check(before.z == 0f, name + "no slow creeping before somebody really starts to walk");
        }

        private static void Meter()
        {
            MoveDelayMeter meter = new MoveDelayMeter();
            for (int i = 0; i < 30; i++)
            {
                meter.Sample(false, Vector3.zero, i, i * 0.016f, 0.016f);
            }
            meter.Sample(true, Vector3.forward * 0.06f, 30, 0.48f, 0.016f);
            Check(meter.Count == 1 && meter.Frames == 0, "meter: movement in the same frame is zero delay");
            for (int i = 31; i < 60; i++)
            {
                meter.Sample(false, Vector3.forward * 0.06f, i, i * 0.016f, 0.016f);
            }
            for (int i = 60; i < 64; i++)
            {
                meter.Sample(true, Vector3.forward * 0.06f, i, i * 0.016f, 0.016f);
            }
            meter.Sample(true, Vector3.forward * 0.1f, 64, 64 * 0.016f, 0.016f);
            Check(meter.Count == 2 && meter.Frames == 4, "meter: a late start is counted in frames");
        }

        private static void Prefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player.prefab");
            Check(prefab.GetComponent<Unity.Netcode.Components.NetworkTransform>() == null, "the player has no NetworkTransform that fights with the prediction");
            SerializedObject controller = new SerializedObject(prefab.GetComponent<PlayerController>());
            SerializedObject view = new SerializedObject(prefab.GetComponent<PlayerView>());
            Check(controller.FindProperty("visual").objectReferenceValue != null && view.FindProperty("controller").objectReferenceValue != null, "the player prefab is wired");
        }
    }
}
