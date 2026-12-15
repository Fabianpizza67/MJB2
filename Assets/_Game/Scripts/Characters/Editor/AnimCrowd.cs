using System.Collections.Generic;
using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Characters.EditorTools
{
    /// <summary>
    /// Editor helper for Play mode: animated stand-in characters without players or a network, for looking at the
    /// animations, the performance measurement and the play-mode tests. Each member walks, sprints, jumps, sits, emotes
    /// or turns by a small script and drives its own <see cref="AnimInputs"/>.
    /// </summary>
    public static class AnimCrowd
    {
        public enum Act
        {
            Idle,
            Walk,
            Sprint,
            Jump,
            Sit,
            Emote,
            Hold,
            Turn,
            Look,
            Mixed
        }

        public sealed class Member : IAnimSource
        {
            public readonly GameObject root;
            public readonly CharacterModel model;
            public Act act;
            public byte emoteId = Emotes.Wave;
            /// <summary>Not 0: always play this emote (again every 2.6 s) instead of going through all of them.</summary>
            public byte fixedEmote;
            private float time;
            private float vertical;
            private float height;
            private byte serial;
            private float nextEmote;
            private Vector3 home;

            public Member(Vector3 position, float yaw, CharacterLooks looks, Act act)
            {
                if (Physics.Raycast(position + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    position.y = hit.point.y;
                }
                root = new GameObject("CrowdMember");
                root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                GameObject visuals = new GameObject("Visuals");
                visuals.transform.SetParent(root.transform, false);
                model = CharacterModel.Create(visuals.transform, 0);
                model.Show(looks, true);
                this.act = act;
                home = position;
                time = Random.value * 10f;
            }

            public Transform Anchor => root != null ? root.transform : null;
            public bool IsLocal => false;
            public CharacterModel Model => model;

            public void FillInputs(ref AnimInputs inputs)
            {
                float dt = Time.deltaTime;
                time += dt;
                Act now = act == Act.Mixed ? (Act)((int)(time / 4f) % 9) : act;
                Transform t = root.transform;
                inputs.lookYaw = t.eulerAngles.y;
                inputs.velocity = Vector2.zero;
                inputs.grounded = true;
                inputs.verticalVelocity = 0f;
                inputs.sprint = false;
                inputs.seated = false;
                inputs.holding = now == Act.Hold;
                inputs.lookPitch = now == Act.Look ? Mathf.Sin(time * 1.3f) * 60f : 0f;
                inputs.emote = Emotes.None;
                switch (now)
                {
                    case Act.Walk:
                    case Act.Sprint:
                        float speed = now == Act.Walk ? 4f : 6.5f;
                        // Round in a circle of 4 m around the starting point.
                        t.Rotate(0f, speed / 4f * Mathf.Rad2Deg * dt, 0f);
                        t.position += t.forward * (speed * dt);
                        inputs.lookYaw = t.eulerAngles.y;
                        inputs.velocity = new Vector2(0f, speed);
                        inputs.sprint = now == Act.Sprint;
                        break;
                    case Act.Jump:
                        if (height <= 0f && vertical <= 0f && Mathf.Repeat(time, 1.6f) < dt)
                        {
                            vertical = Mathf.Sqrt(2f * 1.1f * 20f);
                        }
                        vertical -= 20f * dt;
                        height += vertical * dt;
                        if (height <= 0f)
                        {
                            height = 0f;
                            vertical = Mathf.Min(vertical, 0f);
                        }
                        inputs.grounded = height <= 0f && vertical <= 0f;
                        inputs.verticalVelocity = inputs.grounded ? 0f : vertical;
                        t.position = new Vector3(t.position.x, home.y + height, t.position.z);
                        break;
                    case Act.Sit:
                        inputs.seated = Mathf.Repeat(time, 6f) < 4.5f;
                        inputs.seatPosition = home - t.forward * 0.65f;
                        inputs.seatYaw = t.eulerAngles.y;
                        inputs.lookYaw = t.eulerAngles.y + Mathf.Sin(time * 0.7f) * 80f;
                        break;
                    case Act.Emote:
                        if (time >= nextEmote)
                        {
                            nextEmote = time + 2.6f;
                            serial = (byte)((serial + 1) & 31);
                            emoteId = fixedEmote != 0 ? fixedEmote : (byte)(emoteId % Emotes.Count + 1);
                        }
                        inputs.emote = emoteId;
                        break;
                    case Act.Turn:
                        inputs.lookYaw = t.eulerAngles.y + Mathf.Repeat(time * 40f, 360f);
                        break;
                }
                inputs.emoteSerial = serial;
                model.SetHolding(inputs.holding);
            }

            public void Destroy()
            {
                CharacterAnimSystem.Unregister(this);
                if (root != null)
                {
                    Object.Destroy(root);
                }
            }
        }

        private static readonly List<Member> Members = new List<Member>();

        public static IReadOnlyList<Member> All => Members;

        /// <summary>Spawns a grid of members (Play mode only) in front of a point, facing it.</summary>
        public static void Spawn(int count, Vector3 origin, float facingYaw, float spacing, Act act, int seed)
        {
            Random.InitState(seed);
            int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
            Quaternion turn = Quaternion.Euler(0f, facingYaw, 0f);
            for (int i = 0; i < count; i++)
            {
                int row = i / columns;
                int column = i % columns;
                Vector3 offset = new Vector3((column - (columns - 1) * 0.5f) * spacing, 0f, row * spacing);
                Vector3 position = origin + turn * offset;
                Member member = new Member(position, facingYaw + 180f, RandomLooks(i), act);
                Members.Add(member);
                CharacterAnimSystem.Register(member);
            }
        }

        public static Member Add(Vector3 position, float yaw, CharacterLooks looks, Act act)
        {
            Member member = new Member(position, yaw, looks, act);
            Members.Add(member);
            CharacterAnimSystem.Register(member);
            return member;
        }

        public static void Clear()
        {
            for (int i = 0; i < Members.Count; i++)
            {
                Members[i].Destroy();
            }
            Members.Clear();
        }

        /// <summary>A valid look that cycles through body types and heights, so every combination is covered.</summary>
        public static CharacterLooks RandomLooks(int index)
        {
            CharacterLooks looks = CharacterService.RandomLooks(new System.Random(index * 7919 + 13));
            looks.bodyType = (byte)(index % CharacterCatalog.BodyTypes.Length);
            looks.height = (byte)(index * 7 % CharacterCatalog.HeightSteps);
            return looks;
        }
    }
}
