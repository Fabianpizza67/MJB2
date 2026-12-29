using CityGame.Boats;
using CityGame.Core.EditorTools;
using CityGame.Player.Deck;
using CityGame.Player.Movement;
using CityGame.Transit;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Player.EditorTools
{
    /// <summary>Walking on board of something: walls, steps, doors, and the client and the server that agree.</summary>
    public static class SelfTestsDeck
    {
        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "deck: " + what);
        }

        public static void Run()
        {
            Blocks();
            Corrections();
            Wander(BusDeck.Make(), new Vector3(0.5f, BusBody.Floor, 0.1f), BusBody.Floor, "the bus");
            Aisle();
            Van();
            Yacht();
        }

        private static void Yacht()
        {
            DeckShape shape = YachtPlan.Shape();
            foreach (Vector3 at in new[] { YachtPlan.AfterBoarding, YachtPlan.AfterSwimming, YachtPlan.BesideBed, YachtPlan.Beside[0], YachtPlan.Beside[1], YachtPlan.Beside[2], YachtPlan.Beside[3], YachtPlan.Beside[4], YachtPlan.Beside[5] })
            {
                Check(shape.Free(at, DeckSimulator.StepUp) && Mathf.Abs(shape.Floor(at, 0.05f) - at.y) < 0.001f, "one can stand at " + at + " on the yacht");
            }
            // The way over the whole boat: through the salon, down to the bed, back, around over the side deck to the bow.
            DeckSimulator sim = On(shape);
            MoveState s = new MoveState(YachtPlan.AfterBoarding);
            s = Go(sim, s, 0f, -3.2f, 0f, -2f, 0.3f, 0.3f, 0.85f, 0.6f, 0.85f, 2.6f, 0f, 3f);
            Check(YachtPlan.InBedroom(s.position), "down to the bed: " + s.position);
            s = Go(sim, s, 0.85f, 2.6f, 0.85f, 0.5f, 0.2f, 0f, 0f, -3.2f, 1.65f, -3.2f, 1.65f, 1.9f, 1.2f, 3f, 0f, 4.4f);
            Check(s.position.y == YachtPlan.Fore && s.position.z > 4.2f, "over the side deck to the bow: " + s.position);
            s = Go(sim, s, 1.2f, 3f, 1.65f, 1.9f, 1.65f, -3.2f, 1.15f, -4.4f, 1.15f, -6.1f);
            Check(s.position.y == YachtPlan.Platform, "down to the platform: " + s.position);
            // Nobody gets over the side by walking; the platform is closed here, there one steps into the water.
            shape.Add(-2.3f, 2.3f, 0f, 4f, -5.7f, YachtPlan.Stern, 1);
            foreach (Vector3 at in new[] { YachtPlan.AfterBoarding, YachtPlan.BesideBed, new Vector3(0f, YachtPlan.Fore, 4.4f) })
            {
                Wander(shape, at, YachtPlan.Cabin, "the yacht from " + at, false);
            }
        }

        private static MoveState Go(DeckSimulator sim, MoveState s, params float[] places)
        {
            for (int i = 0; i < places.Length; i += 2)
            {
                for (int k = 0; k < 400; k++)
                {
                    Vector3 way = new Vector3(places[i] - s.position.x, 0f, places[i + 1] - s.position.z);
                    if (way.magnitude < 0.1f)
                    {
                        break;
                    }
                    s = sim.Step(s, new MoveCommand(1, 0.02f, Vector2.up, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, false, false));
                }
            }
            return s;
        }

        private static void Van()
        {
            VehicleModelConfig van = System.Array.Find(VehicleConfig.Parse(System.IO.File.ReadAllText("server/vehicles.config.example.json")).models, m => m.kind == "van");
            if (van == null)
            {
                Check(false, "there is a van");
                return;
            }
            Check(VanCargo.Room(van, 0) == 4 && VanCargo.Room(van, 4) == 2 && VanCargo.Room(van, van.crates) == 0, "room for " + VanCargo.Room(van, 0) + ", " + VanCargo.Room(van, 4) + ", 0 people");
            for (int crates = 0; crates <= 9; crates += 3)
            {
                DeckShape shape = VanCargo.Shape(van);
                VanCargo.Crates(shape, van, crates);
                Wander(shape, VanCargo.Start(van, crates / 3), VanCargo.Floor, "the van with " + crates + " crates");
            }
            DeckShape open = VanCargo.Shape(van);
            VanCargo.Doors(open, true);
            MoveState s = Walk(On(open), new MoveState(VanCargo.Start(van, 0)), 180f, 1f);
            Check(!open.inside.Contains(s.position), "out through the open doors: " + s.position);
        }

        private static DeckSimulator On(DeckShape shape)
        {
            return new DeckSimulator(4f, 6.5f, 1.1f, 20f) { Shape = shape };
        }

        private static MoveState Walk(DeckSimulator sim, MoveState s, float yaw, float seconds, bool jump = false, bool sprint = false)
        {
            for (float t = 0f; t < seconds; t += 0.02f)
            {
                s = sim.Step(s, new MoveCommand(1, 0.02f, Vector2.up, yaw, jump, sprint));
                jump = false;
            }
            return s;
        }

        private static void Blocks()
        {
            DeckShape room = new DeckShape();
            room.Add(-3f, 3f, -1f, 0f, -3f, 3f).Add(3f, 3.1f, 0f, 3f, -3f, 3f).Add(-3f, -1f, 0f, 0.25f, 1f, 3f).Add(-3f, -2f, 0f, 0.5f, 1f, 3f).Add(-0.5f, 0.5f, 0f, 1f, 1.5f, 2f, 1);
            DeckSimulator sim = On(room);
            MoveState s = Walk(sim, new MoveState(Vector3.zero), 90f, 2f, false, true);
            Check(Mathf.Abs(s.position.x - 2.799f) < 0.002f && s.grounded && s.position.y == 0f, "a wall stops a runner: " + s.position);
            s = Walk(sim, new MoveState(new Vector3(0f, 0f, 1.2f)), -90f, 0.4f);
            Check(Mathf.Abs(s.position.y - 0.25f) < 0.001f, "one step up: " + s.position);
            s = Walk(sim, s, -90f, 0.3f);
            Check(Mathf.Abs(s.position.y - 0.5f) < 0.001f, "two steps up: " + s.position);
            s = Walk(sim, s, 90f, 0.6f);
            Check(s.position.y == 0f && s.grounded, "and down again: " + s.position);
            s = Walk(sim, new MoveState(new Vector3(0f, 0f, 0.5f)), 0f, 1f);
            Check(s.position.z < 1.31f, "a crate stops somebody: " + s.position);
            room.Show(1, false);
            s = Walk(sim, new MoveState(new Vector3(0f, 0f, 0.5f)), 0f, 0.4f);
            Check(s.position.z > 2f, "not when it is gone: " + s.position);
            room.Show(1, true);
            s = sim.Step(new MoveState(new Vector3(0.3f, 0f, 1.75f)), new MoveCommand(1, 0.02f, Vector2.zero, 0f, false, false));
            Check(s.position.x > 0.69f, "who stands where a crate comes is beside it: " + s.position);
            float top = 0f;
            s = new MoveState(new Vector3(0f, 0f, -1f));
            for (int i = 0; i < 60; i++)
            {
                s = sim.Step(s, new MoveCommand(1, 0.02f, Vector2.zero, 0f, i == 5, false));
                top = Mathf.Max(top, s.position.y);
            }
            Check(top > 0.9f && top < 1.2f && s.grounded && s.position.y == 0f, "a jump of " + top);
            s = Walk(sim, new MoveState(new Vector3(0f, 0f, -2f)), 180f, 1.5f);
            Check(!s.grounded && s.position.y < -1f, "past the edge there is nothing: " + s.position);
        }

        /// <summary>The client walks ahead, the server answers later; both count alike, also around a change of vehicle.</summary>
        private static void Corrections()
        {
            DeckShape bus = BusDeck.Make();
            DeckSimulator mine = On(bus);
            DeckSimulator theirs = On(BusDeck.Make());
            MoveState start = new MoveState(new Vector3(0.5f, BusBody.Floor, 0.1f));
            MovePredictor predictor = new MovePredictor(mine, new MoveState(new Vector3(500f, 0f, 500f)));
            for (int i = 0; i < 30; i++)
            {
                predictor.Advance(0.02f, Vector2.up, 0f, false, false);
            }
            uint before = predictor.Newest;
            predictor.Switch(mine, start);
            MoveAuthority authority = new MoveAuthority(theirs, start);
            authority.Follow(before - 5);
            float worst = 0f;
            System.Random random = new System.Random(5);
            for (int i = 0; i < 900; i++)
            {
                float yaw = i / 40 * 73f;
                float dt = 0.012f + (float)random.NextDouble() * 0.02f;
                predictor.Advance(dt, Vector2.up, yaw, i % 90 == 0, i % 200 < 60);
                authority.Elapse(dt);
                if (i % 3 == 0 && predictor.Newest > before + 8)
                {
                    for (uint k = System.Math.Max(authority.Handled, before) + 1; k <= predictor.Newest - 6; k++)
                    {
                        authority.Handle(predictor.Get(k));
                    }
                    worst = Mathf.Max(worst, predictor.Answer(authority.Handled, authority.State, false).magnitude);
                }
            }
            Check(worst == 0f && predictor.Corrections == 0, "no corrections, the largest " + worst);
            MoveState moved = authority.State;
            Vector3 old = predictor.Answer(before - 3, moved, false);
            Check(old == Vector3.zero, "an answer from before stepping on board changes nothing");
        }

        /// <summary>Somebody runs and jumps around for a long time. They never get out and never sink.</summary>
        public static void Wander(DeckShape shape, Vector3 start, float lowest, string what, bool jumps = true)
        {
            DeckSimulator sim = On(shape);
            System.Random random = new System.Random(11);
            MoveState s = new MoveState(start);
            int wrong = 0;
            int seen = 0;
            Bounds walked = new Bounds(start, Vector3.zero);
            float yaw = 0f;
            for (int i = 0; i < 40000; i++)
            {
                if (random.Next(25) == 0)
                {
                    yaw = random.Next(360);
                }
                s = sim.Step(s, new MoveCommand(1, 0.005f + (float)random.NextDouble() * 0.045f, Vector2.up, yaw, jumps && random.Next(80) == 0, random.Next(2) == 0));
                walked.Encapsulate(s.position);
                wrong += !shape.inside.Contains(s.position) || s.position.y < lowest - 0.001f ? 1 : 0;
                seen += s.grounded ? 1 : 0;
            }
            Check(wrong == 0 && seen > 20000, what + ": never out in 40000 steps, walked over " + walked.size + ", wrong " + wrong);
        }

        private static void Aisle()
        {
            DeckSimulator sim = On(BusDeck.Make());
            MoveState s = Walk(sim, new MoveState(new Vector3(0f, BusBody.Floor, 2.4f)), 180f, 4f);
            Check(s.position.z < -3.9f, "the whole aisle of the bus can be walked: " + s.position);
            DeckShape open = BusDeck.Make();
            BusDeck.Doors(open, true);
            sim = On(open);
            s = Walk(sim, new MoveState(new Vector3(0.5f, BusBody.Floor, 0.1f)), 90f, 0.7f);
            Check(!open.inside.Contains(s.position), "out through an open door: " + s.position);
        }
    }
}
