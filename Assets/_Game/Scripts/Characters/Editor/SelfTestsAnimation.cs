using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using CityGame.Characters.Seats;
using CityGame.Player.Movement;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using Check = CityGame.Core.EditorTools.SelfTests;

namespace CityGame.Characters.EditorTools
{
    /// <summary>
    /// Self-tests of the animation: state choice from movement values, no pops, every body type and height, head limits,
    /// emotes, distance levels, the network values, seat rules and no allocations per frame.
    /// </summary>
    public static class SelfTestsAnimation
    {
        private const float Frame = 1f / 60f;

        public static void Run()
        {
            States();
            Continuity();
            Bodies();
            HeadLook();
            SeatLooks();
            EmotePlayback();
            Levels();
            Network();
            Seats();
            NoAllocations();
        }

        private static AnimInputs Standing()
        {
            return new AnimInputs { grounded = true, lookYaw = 0f };
        }

        private static void Advance(CharacterAnimator animator, float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                animator.Update(Frame, false);
            }
        }

        private static void States()
        {
            CharacterAnimator a = new CharacterAnimator(1f) { Inputs = Standing() };
            Advance(a, 0.5f);
            Check.Check(a.State == AnimState.Idle, "animation: standing still is idle");
            a.Inputs.velocity = new Vector2(0f, 4f);
            Advance(a, 0.5f);
            Check.Check(a.State == AnimState.Walk, "animation: 4 m/s is walking");
            a.Inputs.velocity = new Vector2(0f, 6.5f);
            a.Inputs.sprint = true;
            Advance(a, 0.5f);
            Check.Check(a.State == AnimState.Sprint, "animation: 6.5 m/s with sprint is sprinting");
            a.Inputs.velocity = new Vector2(-4f, 0f);
            a.Inputs.sprint = false;
            Advance(a, 0.5f);
            Check.Check(a.State == AnimState.Walk, "animation: walking sideways is walking");

            // A short drop from a kerb is not a jump.
            a.Inputs.velocity = new Vector2(0f, 4f);
            a.Inputs.grounded = false;
            a.Inputs.verticalVelocity = -2f;
            a.Update(0.05f, false);
            Check.Check(a.State == AnimState.Walk, "animation: a step down a kerb stays walking");
            a.Inputs.grounded = true;
            a.Inputs.verticalVelocity = 0f;
            Advance(a, 0.3f);

            a.Inputs.velocity = Vector2.zero;
            Advance(a, 0.5f);
            a.Inputs.grounded = false;
            a.Inputs.verticalVelocity = 6.6f;
            a.Update(Frame, false);
            Check.Check(a.State == AnimState.JumpStart, "animation: leaving the ground upwards starts a jump");
            Advance(a, 0.3f);
            Check.Check(a.State == AnimState.InAir, "animation: then it is in the air");
            a.Inputs.verticalVelocity = -8f;
            Advance(a, 0.3f);
            Check.Check(a.State == AnimState.Fall, "animation: falling fast is falling");
            a.Inputs.grounded = true;
            a.Inputs.verticalVelocity = 0f;
            a.Update(Frame, false);
            Check.Check(a.State == AnimState.Land, "animation: touching down after a jump lands");
            Advance(a, CharacterAnimator.LandSeconds + 0.05f);
            Check.Check(a.State == AnimState.Idle, "animation: after landing it is idle again");

            a.Inputs.seated = true;
            a.Inputs.seatYaw = 90f;
            Advance(a, 0.5f);
            Check.Check(a.State == AnimState.Sit && a.SitWeight >= 1f && Mathf.Abs(Mathf.DeltaAngle(a.BodyYaw, 90f)) < 1f,
                "animation: seated sits, facing the seat");
            a.Inputs.seated = false;
            Advance(a, 0.5f);
            Check.Check(a.State == AnimState.Idle && a.SitWeight <= 0f, "animation: standing up again");
        }

        /// <summary>A long random walk through every state at 60 fps: no bone may jump between two frames.</summary>
        private static void Continuity()
        {
            CharacterAnimator a = new CharacterAnimator(1f) { Inputs = Standing() };
            PoseBuffer previous = new PoseBuffer();
            System.Random random = new System.Random(5);
            float largest = 0f;
            float largestHips = 0f;
            a.Update(Frame, false);
            previous.CopyFrom(a.Pose);
            for (int i = 0; i < 60 * 40; i++)
            {
                if (i % 50 == 0)
                {
                    RandomInputs(ref a.Inputs, random);
                }
                a.Update(Frame, false);
                largest = Mathf.Max(largest, a.Pose.LargestDifference(previous));
                largestHips = Mathf.Max(largestHips, (a.Pose.hipsOffset - previous.hipsOffset).magnitude);
                previous.CopyFrom(a.Pose);
            }
            Check.Check(largest < 25f, "animation: no bone turns more than 25 degrees between two frames (largest " + largest.ToString("F1") + ")");
            Check.Check(largestHips < 0.05f, "animation: the hips never jump (largest " + (largestHips * 100f).ToString("F1") + " cm per frame)");
        }

        private static void RandomInputs(ref AnimInputs inputs, System.Random random)
        {
            int kind = random.Next(8);
            inputs.velocity = kind == 1 ? new Vector2(0f, 4f) : kind == 2 ? new Vector2(0f, 6.5f) : kind == 3 ? new Vector2(3f, -2f) : Vector2.zero;
            inputs.sprint = kind == 2;
            inputs.grounded = kind != 4 && kind != 5;
            inputs.verticalVelocity = kind == 4 ? 6f : kind == 5 ? -9f : 0f;
            inputs.seated = kind == 6;
            inputs.seatYaw = 45f;
            inputs.lookYaw = random.Next(360);
            inputs.lookPitch = random.Next(-85, 86);
            inputs.holding = random.Next(2) == 0;
            if (kind == 7)
            {
                inputs.emote = (byte)(random.Next(Emotes.Count) + 1);
                inputs.emoteSerial++;
            }
            else if (random.Next(3) == 0)
            {
                inputs.emote = Emotes.None;
            }
        }

        /// <summary>Every body type at the shortest, middle and tallest height: skinned mesh and every state without errors.</summary>
        private static void Bodies()
        {
            bool meshesOk = true;
            bool posesOk = true;
            bool verticesOk = true;
            Vector3[] pivots = new Vector3[CharacterBones.Count];
            for (byte type = 0; type < CharacterCatalog.BodyTypes.Length; type++)
            {
                CharacterMeshBuilder.BonePivots(type, pivots);
                meshesOk &= pivots[(int)Bone.ShinLeft].y < pivots[(int)Bone.ThighLeft].y && pivots[(int)Bone.Head].y > pivots[(int)Bone.Spine].y
                    && pivots[(int)Bone.UpperArmRight].x > 0f && pivots[(int)Bone.UpperArmLeft].x < 0f;
                CharacterLooks looks = AnimCrowd.RandomLooks(type);
                looks.bodyType = type;
                Mesh mesh = CharacterMeshBuilder.Create(looks);
                BoneWeight[] weights = mesh.boneWeights;
                bool weightsOk = weights.Length == mesh.vertexCount && mesh.bindposes.Length == CharacterBones.Count;
                bool[] used = new bool[CharacterBones.Count];
                for (int i = 0; i < weights.Length && weightsOk; i++)
                {
                    weightsOk = weights[i].boneIndex0 >= 0 && weights[i].boneIndex0 < CharacterBones.Count && Mathf.Approximately(weights[i].weight0, 1f);
                    used[weights[i].boneIndex0] = true;
                }
                for (int i = 0; i < used.Length; i++)
                {
                    weightsOk &= used[i];
                }
                meshesOk &= weightsOk;
                Object.DestroyImmediate(mesh);
                for (byte face = 0; face < 8; face++)
                {
                    looks.faceShape = face;
                    Mesh faceMesh = CharacterMeshBuilder.Create(looks);
                    foreach (Vector3 v in faceMesh.vertices)
                    {
                        verticesOk &= !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.x + v.y + v.z);
                    }
                    Object.DestroyImmediate(faceMesh);
                }
                foreach (byte height in new byte[] { 0, CharacterCatalog.HeightSteps / 2, CharacterCatalog.HeightSteps - 1 })
                {
                    float scale = CharacterMeshBuilder.Scale(height).y;
                    CharacterAnimator a = new CharacterAnimator(scale) { Inputs = Standing() };
                    System.Random random = new System.Random(type * 31 + height);
                    for (int i = 0; i < 60 * 8; i++)
                    {
                        if (i % 40 == 0)
                        {
                            RandomInputs(ref a.Inputs, random);
                        }
                        a.Update(Frame, i % 3 == 0);
                        posesOk &= Valid(a.Pose);
                    }
                }
            }
            Check.Check(meshesOk, "animation: every body type has a skinned mesh with all 11 bones and sensible pivots");
            Check.Check(verticesOk, "body: every face shape of every body type has valid vertices (no NaN)");
            Check.Check(posesOk, "animation: every body type and height plays every state without broken values");

            // Strides grow with height, so feet slide about as little for everyone: a tall person takes fewer steps.
            CharacterAnimator shortOne = new CharacterAnimator(CharacterMeshBuilder.Scale(0).y) { Inputs = Standing() };
            CharacterAnimator tallOne = new CharacterAnimator(CharacterMeshBuilder.Scale(CharacterCatalog.HeightSteps - 1).y) { Inputs = Standing() };
            shortOne.Inputs.velocity = tallOne.Inputs.velocity = new Vector2(0f, 4f);
            float shortCycles = 0f, tallCycles = 0f, lastShort = 0f, lastTall = 0f;
            for (int i = 0; i < 120; i++)
            {
                shortOne.Update(Frame, false);
                tallOne.Update(Frame, false);
                shortCycles += Mathf.Repeat(shortOne.GaitPhase - lastShort, 1f);
                tallCycles += Mathf.Repeat(tallOne.GaitPhase - lastTall, 1f);
                lastShort = shortOne.GaitPhase;
                lastTall = tallOne.GaitPhase;
            }
            Check.Check(tallCycles < shortCycles * 0.95f, "animation: a tall character takes fewer, longer steps at the same speed");
        }

        private static bool Valid(PoseBuffer pose)
        {
            for (int i = 0; i < pose.rotations.Length; i++)
            {
                Quaternion q = pose.rotations[i];
                if (float.IsNaN(q.x) || float.IsNaN(q.w) || Mathf.Abs(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w - 1f) > 0.01f)
                {
                    return false;
                }
            }
            return !float.IsNaN(pose.hipsOffset.y) && pose.hipsOffset.magnitude < 0.6f;
        }

        private static void HeadLook()
        {
            CharacterAnimator a = new CharacterAnimator(1f) { Inputs = Standing() };
            Advance(a, 0.3f);
            a.Inputs.lookYaw = 50f;
            Advance(a, 1f);
            Check.Check(Mathf.Abs(a.BodyYaw) < 1f && Mathf.Abs(a.HeadYaw - 50f) < 1f, "look: a small turn moves only the head and spine");
            a.Inputs.lookYaw = 150f;
            Advance(a, 0.1f);
            Check.Check(a.HeadYaw <= Look.HeadYawLimit + Look.SpineYawLimit + 0.01f, "look: the head never turns past its limit");
            Check.Check(a.State == AnimState.Turn, "look: a large turn makes the body turn on the spot");
            Advance(a, 1.5f);
            Check.Check(Mathf.Abs(Mathf.DeltaAngle(a.BodyYaw, 150f)) < 5f && a.State == AnimState.Idle, "look: the body catches up with the look");
            a.Inputs.lookPitch = 85f;
            Advance(a, 0.1f);
            float down = a.HeadPitch;
            a.Inputs.lookPitch = -85f;
            Advance(a, 0.1f);
            Check.Check(down <= Look.HeadPitchDown + 12.01f && a.HeadPitch >= Look.HeadPitchUp - 8.01f, "look: pitch is clamped to natural limits");
            a.Inputs.seated = true;
            a.Inputs.seatYaw = 150f;
            a.Inputs.lookYaw = 150f + 170f;
            Advance(a, 1f);
            Check.Check(Mathf.Abs(Mathf.DeltaAngle(a.BodyYaw, 150f)) < 1f && Mathf.Abs(a.HeadYaw) <= Look.HeadYawLimit + Look.SpineYawLimit + 0.01f,
                "look: seated, the body stays on the seat and the head stays within its limits");
        }

        /// <summary>In a vehicle: two bytes over the network, the head goes along, the hands stay on the wheel and the head turns with the vehicle.</summary>
        private static void SeatLooks()
        {
            for (int yaw = -150; yaw <= 150; yaw += 25)
            {
                ushort p = SeatLook.Pack(yaw, yaw * 0.4f);
                Check.Check(Mathf.Abs(SeatLook.Yaw(p) - yaw) <= 1.01f && Mathf.Abs(SeatLook.Pitch(p) - yaw * 0.4f) <= 1.01f, "seat look: " + yaw + " degrees survives two bytes");
            }
            for (int i = 0; i <= ushort.MaxValue; i += 257)
            {
                ushort limited = SeatLook.Limit((ushort)i);
                Check.Check(Mathf.Abs(SeatLook.Yaw(limited)) <= SeatLook.MostYaw && Mathf.Abs(SeatLook.Pitch(limited)) <= SeatLook.MostPitch, "seat look: whatever a client sends stays a look");
            }
            Check.Check(SeatLook.Pack(float.NaN, 0f) == 0 && SeatLook.Pack(0f, 0f) == 0, "seat look: nothing is straight ahead");
            CityGame.Vehicles.VehicleConfig cars = CityGame.Vehicles.VehicleConfigStore.Current;
            for (int m = 0; m < cars.models.Length; m += 3)
            {
                if (cars.models[m].OpenSeat)
                {
                    continue;
                }
                CityGame.Vehicles.CabinLayout cabin = new CityGame.Vehicles.CabinLayout(cars.models[m]);
                for (byte body = 0; body < 3; body++)
                {
                    SeatPose fit = new SeatPose();
                    CityGame.Vehicles.SeatFit.Solve(cabin, 0, body, Vector3.one, fit);
                    CharacterAnimator a = new CharacterAnimator(1f) { Inputs = Standing() };
                    a.Inputs.seated = true;
                    a.Inputs.fit = fit;
                    a.Inputs.seatTurn = Quaternion.identity;
                    a.Snap();
                    float slip = 0f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        a.Inputs.lookYaw = side * 80f;
                        Advance(a, 1f);
                        slip = Mathf.Max(slip, Mathf.Max(fit.Slipped(a.Pose, 0), fit.Slipped(a.Pose, 1)));
                        Check.Check(Mathf.Abs(a.HeadYaw - side * 80f) < 1f, "seat look: the head turns to the side window");
                        Check.Check(Quaternion.Angle(a.Pose.rotations[(int)Bone.Spine], fit.pose.rotations[(int)Bone.Spine]) > 5f, "seat look: the upper body goes along a little");
                    }
                    Check.Check(slip < 0.05f, "seat look: the hands stay on the wheel in " + cars.models[m].id + " (" + (slip * 100f).ToString("0.0") + " cm)");
                }
            }
            // A bend: the seat turns 60 degrees a second, somebody who looks straight ahead keeps doing that.
            CharacterAnimator bend = new CharacterAnimator(1f) { Inputs = Standing() };
            bend.Inputs.seated = true;
            bend.Snap();
            float worst = 0f;
            for (int i = 0; i < 120; i++)
            {
                bend.Inputs.seatYaw = Mathf.Repeat(bend.Inputs.seatYaw + 60f * Frame, 360f);
                bend.Inputs.lookYaw = bend.Inputs.seatYaw;
                bend.Update(Frame, false);
                worst = Mathf.Max(worst, Mathf.Abs(bend.HeadYaw));
            }
            Check.Check(worst < 0.5f, "seat look: the head does not stay behind in a bend (" + worst.ToString("0.0") + " degrees)");
            Glance glance = new Glance();
            glance.Begin(0f);
            int looks = 0;
            float before = 0f;
            for (float t = 0f; t < 120f; t += 0.05f)
            {
                glance.Step(t, t > 100f ? 1 : 0);
                looks += Mathf.Abs(glance.Yaw) > 20f && Mathf.Abs(before) <= 20f ? 1 : 0;
                before = glance.Yaw;
                Check.Check(Mathf.Abs(glance.Yaw) <= 70f, "glance: never further than a head turns");
            }
            Check.Check(looks >= 5 && looks <= 45, "glance: a driver looks aside now and then (" + looks + " times in two minutes)");
        }

        private static void EmotePlayback()
        {
            CharacterAnimator a = new CharacterAnimator(1f) { Inputs = Standing() };
            Advance(a, 0.2f);
            a.Inputs.emote = Emotes.Wave;
            a.Inputs.emoteSerial = 1;
            Advance(a, 0.5f);
            Check.Check(a.PlayingEmote == Emotes.Wave, "emote: a new emote plays");
            Advance(a, Emotes.Duration(Emotes.Wave) + 0.5f);
            Check.Check(a.PlayingEmote == Emotes.None, "emote: it stops after its time");
            a.Inputs.emote = Emotes.Shrug;
            a.Inputs.emoteSerial = 2;
            Advance(a, 0.3f);
            a.Inputs.emote = Emotes.None;
            Advance(a, 0.4f);
            Check.Check(a.PlayingEmote == Emotes.None, "emote: cancelled when the server clears it (walking)");
            Check.Check(Emotes.Cooldown >= 1f && !Emotes.IsValid(0) && !Emotes.IsValid(7) && Emotes.IsValid(6), "emote: six ids and a cooldown");
        }

        private static void Levels()
        {
            AnimLevel level = AnimLevel.Near;
            level = CharacterAnimSystem.PickLevel(level, 10f, 25f, 60f);
            Check.Check(level == AnimLevel.Near, "levels: close by is near");
            level = CharacterAnimSystem.PickLevel(level, 30f, 25f, 60f);
            Check.Check(level == AnimLevel.Medium, "levels: past the medium distance is medium");
            level = CharacterAnimSystem.PickLevel(level, 23.5f, 25f, 60f);
            Check.Check(level == AnimLevel.Medium, "levels: a little closer stays medium (no flicker)");
            level = CharacterAnimSystem.PickLevel(level, 21f, 25f, 60f);
            Check.Check(level == AnimLevel.Near, "levels: clearly closer is near again");
            level = CharacterAnimSystem.PickLevel(level, 65f, 25f, 60f);
            Check.Check(level == AnimLevel.Far, "levels: past the far distance is far");
            level = CharacterAnimSystem.PickLevel(level, 58f, 25f, 60f);
            Check.Check(level == AnimLevel.Far, "levels: just inside the far distance stays far");
            for (int i = 0; i < 3; i++)
            {
                Check.Check(AnimDistanceSettings.MediumDistance[i] < AnimDistanceSettings.FarDistance[i], "levels: medium before far on every preset");
            }
            Check.Check(AnimDistanceSettings.FarDistance[0] < AnimDistanceSettings.FarDistance[1] && AnimDistanceSettings.MediumDistance[0] < AnimDistanceSettings.MediumDistance[1],
                "levels: shorter distances on Low");
        }

        private static void Network()
        {
            AnimPack pack = AnimPack.From(new Vector2(-1.23f, 6.49f), 4f, false, true, -33.4f);
            AnimPack back = AnimPack.FromUInt(pack.ToUInt());
            Check.Check(Mathf.Abs(back.Velocity.x + 1.2f) < 0.01f && Mathf.Abs(back.Velocity.y - 6.5f) < 0.01f && !back.IsGrounded && back.IsSprinting
                && back.VerticalVelocity > AnimPack.RisingSpeed && Mathf.Approximately(back.Pitch, -33f), "network: the animation bytes keep speed, flags and pitch");
            Check.Check(AnimPack.FromUInt(0).IsGrounded, "network: nothing received yet counts as standing");
            Check.Check(AnimPack.From(Vector2.zero, -9f, false, false, 200f).Pitch == Look.MaxPitch && AnimPack.From(Vector2.zero, -9f, false, false, 0f).VerticalVelocity < AnimPack.FallingSpeed,
                "network: pitch is clamped and falling survives the trip");
            OtherState state = new OtherState(12.5, new Vector3(1f, 2f, 3f), 90f, 3, false, pack);
            using (FastBufferWriter writer = new FastBufferWriter(64, Allocator.Temp))
            {
                writer.WriteNetworkSerializable(state);
                Check.Check(writer.Length == 25, "network: a state message is 25 bytes (" + writer.Length + "), 4 of them animation and 1 for the vehicle one walks in");
                using (FastBufferReader reader = new FastBufferReader(writer, Allocator.Temp))
                {
                    reader.ReadNetworkSerializable(out OtherState received);
                    Check.Check(received.anim.ToUInt() == pack.ToUInt() && received.position == state.position, "network: a state message arrives with its animation bytes");
                }
            }
        }

        private static void Seats()
        {
            SeatService.Clear();
            int count = SeatRegistry.Count;
            Check.Check(count >= 20 && count % 2 == 0, "seats: the benches give seats, two each (" + count + ")");
            if (count < 4)
            {
                return;
            }
            SeatRegistry.TryGet(0, out SeatInfo first);
            SeatRegistry.TryGet(1, out SeatInfo second);
            Check.Check(Vector3.Distance(first.position, second.position) < 1f && Mathf.Abs(Mathf.DeltaAngle(first.yaw, second.yaw)) < 0.1f,
                "seats: the two seats of a bench sit side by side");
            Check.Check(SeatService.TrySit(1, 0, first.standSpot) == null && SeatService.OccupantOf(0) == 1, "seats: a free seat close by can be taken");
            Check.Check(SeatService.TrySit(2, 0, first.standSpot) != null, "seats: an occupied seat is refused");
            Check.Check(SeatService.TrySit(2, 1, first.standSpot + Vector3.right * 20f) != null, "seats: a seat too far away is refused");
            Check.Check(SeatService.TrySit(2, count + 5, first.standSpot) != null, "seats: a seat that does not exist is refused");
            Check.Check(SeatService.TrySit(1, 1, second.standSpot) == null && SeatService.IsFree(0), "seats: moving to another seat frees the first");
            Check.Check(SeatService.Free(1) && SeatService.IsFree(1) && SeatService.SeatOfPlayer(1) < 0, "seats: leaving frees the seat");
            Check.Check(SeatService.TrySit(2, 0, first.standSpot) == null, "seats: a freed seat can be taken by someone else");
            SeatService.Clear();
        }

        /// <summary>Steady state: animating a crowd allocates nothing.</summary>
        private static void NoAllocations()
        {
            CharacterAnimator[] crowd = new CharacterAnimator[32];
            System.Random random = new System.Random(9);
            for (int i = 0; i < crowd.Length; i++)
            {
                crowd[i] = new CharacterAnimator(1f) { Inputs = Standing() };
                RandomInputs(ref crowd[i].Inputs, random);
                crowd[i].Update(Frame, false);
            }
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int frame = 0; frame < 300; frame++)
            {
                for (int i = 0; i < crowd.Length; i++)
                {
                    crowd[i].Update(Frame, (i & 1) == 0);
                }
            }
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Check.Check(allocated == 0, "animation: 32 characters for 300 frames allocate nothing (" + allocated + " bytes)");
        }
    }
}
