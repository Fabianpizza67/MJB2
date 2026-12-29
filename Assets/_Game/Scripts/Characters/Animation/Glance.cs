using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>The eyes of somebody of the computer behind a wheel: mostly on the road, now and then to a mirror or a side window, and to the side they turn to.</summary>
    public struct Glance
    {
        private const float Ahead = 4f;
        private float until;
        private bool aside;
        private int turned;

        /// <summary>Degrees from straight ahead, right is positive.</summary>
        public float Yaw { get; private set; }

        /// <summary>Degrees, down is positive.</summary>
        public float Pitch { get; private set; }

        public void Begin(float now)
        {
            until = now + Random.Range(0.5f, 5f);
            aside = false;
            turned = 0;
            Yaw = 0f;
            Pitch = Ahead;
        }

        /// <param name="turns">-1 when they are about to turn left, 1 to the right, 0 straight on.</param>
        public void Step(float now, int turns)
        {
            if (turns != turned)
            {
                turned = turns;
                if (turns != 0)
                {
                    // Before a bend: over the shoulder, where the bikes come from.
                    aside = true;
                    until = now + Random.Range(0.9f, 1.5f);
                    Yaw = turns * Random.Range(45f, 70f);
                    Pitch = Ahead;
                    return;
                }
            }
            if (now < until)
            {
                return;
            }
            aside = !aside;
            if (!aside)
            {
                until = now + Random.Range(2.5f, 8f);
                Yaw = Random.Range(-4f, 4f);
                Pitch = Ahead;
                return;
            }
            until = now + Random.Range(0.6f, 1.6f);
            float what = Random.value;
            // The dashboard, the mirror in the middle, or a side window.
            Yaw = what < 0.2f ? 0f : what < 0.45f ? 26f : (Random.value < 0.5f ? -1f : 1f) * Random.Range(24f, 55f);
            Pitch = what < 0.2f ? 24f : what < 0.45f ? -6f : Random.Range(0f, 9f);
        }
    }
}
