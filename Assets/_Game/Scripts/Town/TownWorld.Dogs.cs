using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// A police dog. It runs faster than people while it sees somebody, and follows the way they walked when it does not. Getting into a car, swimming or
    /// staying ahead of it long enough ends the trail.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const float DogRuns = 7.6f;
        private const float DogSniffs = 4.6f;
        private const float DogSees = 32f;
        private const int LongestTrail = 60;
        private const double DogRests = 70d;

        private void Dogs(TownCase c, Vector3 at, bool drives, float dt, double now)
        {
            bool swims = at.y < -0.4f;
            if (drives || swims)
            {
                c.trail.Clear();
                c.trailFrom = 0;
            }
            else if (now > c.trailAt)
            {
                c.trailAt = now + 0.8d;
                if (c.trail.Count == 0 || Flat(c.trail[c.trail.Count - 1], at) > 1f)
                {
                    c.trail.Add(at);
                    if (c.trail.Count > LongestTrail)
                    {
                        // The oldest part of it is gone.
                        c.trail.RemoveAt(0);
                        c.trailFrom = Mathf.Max(0, c.trailFrom - 1);
                    }
                }
            }
            if (c.dog != null && c.dog.gone)
            {
                c.dog = null;
            }
            if (c.dog == null)
            {
                if (Rules.police_dogs > 0 && !drives && !swims && now > c.dogAgain && PoliceForce.Dog(c.level, c.ran) && c.trail.Count > 0)
                {
                    TownAgent car = Arrived(c, c.lastPlace, 45f);
                    c.dog = car != null ? StepOut(car, TownKind.Dog) : null;
                    if (c.dog != null)
                    {
                        c.dog.home = car;
                        c.dog.walk.route = new FootRoute();
                        c.trailFrom = Closest(c, c.dog.now.at);
                        c.dogAgain = now + DogRests;
                        life.Tell(c.client, "They have a dog! It follows your trail. Get into a vehicle or into the water.");
                    }
                }
                return;
            }
            WalkBrain b = c.dog.walk;
            float far = Flat(c.dog.now.at, at);
            if (drives && far > 9f || swims || c.trail.Count == 0)
            {
                DogHome(c);
                return;
            }
            if (far < DogSees * DogSees && LineOfSight(c.dog.now.at, at))
            {
                c.seenAt = now;
                c.trailFrom = c.trail.Count - 1;
                b.goal = at;
                b.hurry = DogRuns;
                c.caught += far < 2.2f ? dt * 1.5f : 0f;
                return;
            }
            // Nose down: from one place to the next.
            Vector3 next = c.trail[Mathf.Clamp(c.trailFrom, 0, c.trail.Count - 1)];
            b.goal = next;
            b.hurry = DogSniffs;
            if (Flat(c.dog.now.at, next) < 1.2f)
            {
                c.trailFrom = Mathf.Min(c.trailFrom + 1, c.trail.Count - 1);
                if (c.searching)
                {
                    // The others come along with the dog.
                    c.lastPlace = next;
                }
            }
            if (now > c.dogAgain)
            {
                DogHome(c);
                c.dogAgain = now + DogRests * 0.5d;
            }
        }

        private static int Closest(TownCase c, Vector3 at)
        {
            int best = 0;
            for (int i = 1; i < c.trail.Count; i++)
            {
                best = Flat(c.trail[i], at) < Flat(c.trail[best], at) ? i : best;
            }
            return best;
        }

        /// <summary>Back to a car; it jumps in there.</summary>
        private void DogHome(TownCase c)
        {
            TownAgent dog = c.dog;
            c.dog = null;
            TownAgent car = dog.home != null && !dog.home.gone ? dog.home : c.units.Count > 0 ? c.units[0] : null;
            if (car == null || car.drive == null || Flat(car.now.at, dog.now.at) < 9f)
            {
                Remove(dog);
                return;
            }
            dog.walk.goal = DoorOf(car);
            dog.walk.hurry = DogRuns;
            strays.Add(new Stray { dog = dog, car = car, until = Clock() + 25d });
        }

        // ---------------------------------------------------------------- a dog that walks with a player of the police

        /// <summary>Beside its officer, or to what it smells. Makes the dog when there is none yet.</summary>
        public TownAgent WalkDog(TownAgent dog, Vector3 officer, Vector3 goal, bool points)
        {
            if (!ready)
            {
                return null;
            }
            if (dog == null || dog.gone || Flat(dog.now.at, officer) > 40f * 40f)
            {
                DropDog(dog);
                Vector3 beside = officer + Vector3.right * 0.9f;
                dog = AddPerson(TownKind.Dog, beside, -1);
                if (dog == null)
                {
                    return null;
                }
                dog.walk.state = WalkState.Orders;
                dog.walk.route = new FootRoute();
                dog.busy = true;
            }
            float far = Flat(dog.now.at, goal);
            Vector3 way = dog.now.at - goal;
            way.y = 0f;
            float gap = points ? 0.8f : 1.1f;
            // It stops a little before the person instead of walking through them.
            dog.walk.goal = far < gap * gap ? dog.now.at : goal + way.normalized * gap;
            dog.walk.faceYaw = Yaw(goal - dog.now.at);
            dog.walk.hurry = far > 25f ? DogRuns : 2.6f;
            return dog;
        }

        public void DropDog(TownAgent dog)
        {
            if (dog != null)
            {
                Remove(dog);
            }
        }

        private struct Stray
        {
            public TownAgent dog;
            public TownAgent car;
            public double until;
        }

        private readonly System.Collections.Generic.List<Stray> strays = new System.Collections.Generic.List<Stray>();

        private void WatchStrays(double now)
        {
            for (int i = strays.Count - 1; i >= 0; i--)
            {
                Stray s = strays[i];
                if (!s.car.gone)
                {
                    s.dog.walk.goal = DoorOf(s.car);
                }
                bool there = !s.car.gone && Flat(s.dog.now.at, s.dog.walk.goal) < 4f;
                if (s.dog.gone || there || now > s.until && Hidden(s.dog) || now > s.until + 60d)
                {
                    Remove(s.dog);
                    strays.RemoveAt(i);
                }
            }
        }
    }
}
