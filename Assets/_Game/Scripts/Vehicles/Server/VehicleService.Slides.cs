using System.Collections.Generic;
using CityGame.Health;
using CityGame.Network;
using CityGame.Phones;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Getting out of a car that drives: the fall and the stumble afterwards, decided on the server.</summary>
    public sealed partial class VehicleService
    {
        private const float SlideStepSeconds = 0.05f;
        private const float SlideFriction = 3f;
        private const float StumbleBaseSeconds = 0.6f;
        private const float StumbleMaxSeconds = 2.5f;

        private sealed class Slide
        {
            public ulong client;
            public Vector2 velocity;
            public float seconds;
            public float step;
        }

        private readonly List<Slide> slides = new List<Slide>();

        /// <summary>Somebody is falling or stumbling after a jump out of a car (for the tests).</summary>
        public int SlidingPlayers => slides.Count;

        /// <summary>
        /// The player left a moving car: damage by speed (none below the minimum, never deadly for a healthy player below the safe speed),
        /// then they are carried on with part of the car's speed while they stumble and cannot walk for a moment. Returns the words to show.
        /// </summary>
        private string JumpOut(ulong clientId, float kmh, Vector2 carVelocity)
        {
            HealthConfig health = PlayerConfigStore.Current.health;
            float damage = HealthRules.JumpOut(health, kmh);
            if (damage > 0f)
            {
                PlayerHealth.Hurt(clientId, damage, "jumping out of a car at " + kmh.ToString("0") + " km/h");
            }
            if (!PlayerHealth.IsCollapsed(clientId) && ServerChecks.TryGetPlayer(clientId, out NetworkObject player))
            {
                PlayerController controller = player.GetComponent<PlayerController>();
                controller.Authority.Frozen = true;
                slides.Add(new Slide
                {
                    client = clientId, velocity = carVelocity * health.jump_out_speed_share,
                    seconds = Mathf.Min(StumbleMaxSeconds, StumbleBaseSeconds + kmh / 40f)
                });
            }
            Log("jump out of a car at " + kmh.ToString("0") + " km/h: damage " + damage.ToString("0.0") + " (" + clientId + ")");
            return damage > 0f ? "You fell out of the car at " + kmh.ToString("0") + " km/h." : "You stumbled out of the car.";
        }

        /// <summary>Every frame on the server: moves the people who are stumbling, a step at a time, and lets them go when it is over.</summary>
        private void TickSlides(float dt)
        {
            for (int i = slides.Count - 1; i >= 0; i--)
            {
                Slide slide = slides[i];
                slide.seconds -= dt;
                slide.step += dt;
                slide.velocity *= Mathf.Max(0f, 1f - SlideFriction * dt);
                bool over = slide.seconds <= 0f || !ServerChecks.TryGetPlayer(slide.client, out NetworkObject player);
                if (!over && slide.step >= SlideStepSeconds && ServerChecks.TryGetPlayer(slide.client, out player))
                {
                    float elapsed = slide.step;
                    slide.step = 0f;
                    PlayerController controller = player.GetComponent<PlayerController>();
                    Vector3 target = player.transform.position + new Vector3(slide.velocity.x, 0f, slide.velocity.y) * elapsed;
                    if (slide.velocity.sqrMagnitude > 0.04f && Free(target, out Vector3 ground))
                    {
                        controller.ServerTeleport(ground, player.transform.eulerAngles.y);
                    }
                }
                if (over)
                {
                    if (ServerChecks.TryGetPlayer(slide.client, out NetworkObject done) && !PlayerHealth.IsCollapsed(slide.client))
                    {
                        done.GetComponent<PlayerController>().Authority.Frozen = false;
                    }
                    slides.RemoveAt(i);
                }
            }
        }
    }
}
