using System;
using CityGame.Core.EditorTools;
using CityGame.Net;
using CityGame.Phones;
using CityGame.Phones.EditorTools;
using CityGame.Player.Movement;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Health.EditorTools
{
    /// <summary>Health without a running game: damage, recovery, collapsing and getting up, real fall heights, and saving (also on MariaDB).</summary>
    public static class SelfTestsHealth
    {
        private const float Step = 0.02f;

        /// <summary>Gravity and flat ground at height 0.</summary>
        private sealed class Ground : IMoveSimulator
        {
            public void Restore(in MoveState state)
            {
            }

            public MoveState Step(in MoveState state, in MoveCommand command)
            {
                MoveState next = state;
                next.verticalVelocity = command.Jump && state.grounded ? 6.6f : state.grounded ? 0f : state.verticalVelocity - 20f * command.Seconds;
                next.position += new Vector3(command.Move.x * 4f, next.verticalVelocity, command.Move.y * 4f) * command.Seconds;
                next.grounded = next.position.y <= 0f;
                next.position.y = Mathf.Max(0f, next.position.y);
                return next;
            }
        }

        public static void Run()
        {
            Damage();
            Recovery();
            Collapsing();
            Falls();
            MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
            RunOn(memory, () => memory, "[-nodb] ");
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "health: " + what);
        }

        private static void Damage()
        {
            HealthConfig c = new HealthConfig();
            Check(HealthRules.CarHit(c, 3f) == 0f && HealthRules.CarHit(c, 6f) < 1f, "a car at walking pace hurts (almost) nothing");
            Check(Mathf.Abs(HealthRules.CarHit(c, 50f) - 50f) < 0.01f && HealthRules.CarHit(c, 30f) < 20f, "a car at 50 km/h takes half, at 30 much less");
            Check(HealthRules.CarHit(c, 200f) > 5f * c.max_health, "a supercar at full speed is far more than anybody has");
            Check(HealthRules.Crash(c, c.crash_min_kmh) == 0f && HealthRules.Crash(c, 20f) == 0f && Mathf.Abs(HealthRules.Crash(c, 80f) - 42f) < 0.01f,
                "people in a car are only hurt above the crash threshold");
            Check(HealthRules.Fall(c, 1.1f) == 0f && HealthRules.Fall(c, 3f) == 0f && Mathf.Abs(HealthRules.Fall(c, 8f) - 40f) < 0.01f, "a jump is free, a fall of 8 m is not");
            HealthState s = new HealthState(c, 80f);
            Check(!s.Damage(30f) && s.Value == 50f && !s.Damage(-5f) && !s.Damage(float.NaN) && s.Value == 50f, "damage is taken off, nonsense is ignored");
        }

        private static void Recovery()
        {
            HealthConfig c = new HealthConfig();
            HealthState fed = new HealthState(c, 50f);
            HealthState hungry = new HealthState(c, 50f);
            fed.Damage(10f);
            hungry.Damage(10f);
            Pass(fed, c, c.regen_wait_seconds, true);
            Pass(hungry, c, c.regen_wait_seconds, false);
            Check(Mathf.Abs(fed.Value - 40f) < 0.2f && Mathf.Abs(hungry.Value - 40f) < 0.2f, "no recovery right after being hurt");
            Pass(fed, c, 40f, true);
            Pass(hungry, c, 40f, false);
            Check(Mathf.Abs(hungry.Value - 50f) < 0.3f && Mathf.Abs(fed.Value - 60f) < 0.3f, "then slowly, and twice as fast when fed");
            Pass(fed, c, 1000f, true);
            Check(fed.Value == c.max_health, "recovery stops at the maximum");
            Check(Nutrition.IsFed(1), "without hunger in the game everybody counts as fed");
        }

        private static void Collapsing()
        {
            HealthConfig c = new HealthConfig();
            HealthState s = new HealthState(c, 20f);
            Check(s.Damage(500f) && s.Collapsed && s.Value == 0f, "nothing left = collapse");
            Check(!s.Damage(10f) && !s.Set(c, 80f) && s.Collapsed, "a collapsed player cannot be hurt or healed again");
            Check(!s.Tick(c, c.collapse_seconds - 0.5f, true) && s.Value == 0f && s.Tick(c, 0.6f, true), "getting up takes the set time");
            s.GetUp(c);
            Check(!s.Collapsed && s.Value == c.respawn_health, "and gives the set health");
            Check(s.Set(c, 0f) && s.Collapsed, "an admin can let a player collapse");
            Check(new HealthState(c, 0f).Value == c.respawn_health && new HealthState(c, 900f).Value == c.max_health, "a stored 0 or too much is corrected at login");
        }

        private static void Pass(HealthState state, HealthConfig config, float seconds, bool fed)
        {
            for (float t = 0f; t < seconds; t += 0.25f)
            {
                state.Tick(config, 0.25f, fed);
            }
        }

        private static void Falls()
        {
            float landed = -1f;
            MoveAuthority body = new MoveAuthority(new Ground(), new MoveState(Vector3.up * 8f));
            body.Landed += metres => landed = metres;
            Fall(body);
            Check(Mathf.Abs(landed - 8f) < 0.05f, "falling from 8 m counts as 8 m (" + landed.ToString("0.00") + ")");
            landed = -1f;
            body.RunOwn(new MoveCommand(0, Step, Vector2.zero, 0f, true, false));
            Fall(body);
            Check(landed > 0.8f && landed < 1.4f, "a jump counts from its highest point (" + landed.ToString("0.00") + " m)");
            body.Place(new Vector3(0f, 30f, 0f), 0f);
            body.RunOwn(new MoveCommand(0, Step, Vector2.zero, 0f, false, false));
            body.Place(new Vector3(0f, 0.5f, 0f), 0f);
            landed = -1f;
            Fall(body);
            Check(landed >= 0f && landed < 0.6f, "being put somewhere lower is not a fall");
            Vector3 before = body.State.position;
            body.Frozen = true;
            body.RunOwn(new MoveCommand(0, Step, Vector2.up, 0f, true, true));
            Check(body.State.position == before && body.State.grounded, "on the ground after collapsing: walking and jumping are ignored by the server");
        }

        private static void Fall(MoveAuthority body)
        {
            for (int i = 0; i < 500 && !body.State.grounded; i++)
            {
                body.RunOwn(new MoveCommand(0, Step, Vector2.zero, 0f, false, false));
            }
        }

        /// <summary>Health is stored together with the place.</summary>
        public static void RunOn(IGameStore store, Func<IGameStore> reopen, string mode)
        {
            using (PhoneRig rig = new PhoneRig(store, reopen))
            {
                long id = rig.Account("He_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                rig.Store();
                Check(reopen().LoadPlayer(id).health == 100f, mode + "a new player is healthy");
                SavedPosition place = new SavedPosition { exists = true, x = 1f, y = 2f, z = 3f, yaw = 4f };
                rig.queue.Add(new PositionJob { accountId = id, position = place, health = 37.5f });
                rig.Store();
                StoredPlayer loaded = reopen().LoadPlayer(id);
                Check(Mathf.Abs(loaded.health - 37.5f) < 0.01f && loaded.position.x == 1f, mode + "saved and loaded with the place");
                place.x = 9f;
                rig.queue.Add(new PositionJob { accountId = id, position = place });
                rig.Store();
                loaded = reopen().LoadPlayer(id);
                Check(Mathf.Abs(loaded.health - 37.5f) < 0.01f && loaded.position.x == 9f, mode + "a place without health leaves the stored health alone");
            }
        }
    }
}
