using System;
using CityGame.Rides;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>What every bike of one kind has in common. Prices are in life.config.json.</summary>
    public sealed class BikeSpec
    {
        public string id;
        public string name;
        public string about;
        public RideSpec ride;

        /// <summary>Straight handlebars and a sloping back, instead of sitting upright.</summary>
        public bool sporty;
        public bool basket;
        public bool battery;

        public const string Rental = "rental";

        public static readonly BikeSpec[] All =
        {
            new BikeSpec { id = "granny", name = "Granny bike", about = "Simple and strong. It squeaks a little.", ride = Rides(5f, 1.5f) },
            new BikeSpec { id = "city", name = "Town bike", about = "Light, with a basket at the front.", ride = Rides(6f, 1.9f), basket = true },
            new BikeSpec { id = "sport", name = "Sports bike", about = "Fast, and it turns well.", ride = Rides(7.4f, 2.4f), sporty = true },
            new BikeSpec { id = "electric", name = "Electric bike", about = "The fastest one. Bridges feel flat.", ride = Rides(8.3f, 3f, 1.2f), battery = true, basket = true },
            // Always the last one: not for sale.
            new BikeSpec { id = Rental, name = "Rental bike", about = "Take it at one rack, leave it at another.", ride = Rides(5.6f, 1.7f), basket = true }
        };

        private static RideSpec Rides(float top, float push, float hills = 3f)
        {
            return new RideSpec
            {
                topSpeed = top, reverseSpeed = 1.1f, acceleration = push, braking = 5f, roll = 0.45f, hills = hills, front = 0.55f, rear = -0.55f, maxSteer = 38f, steerSpeed = 150f, sideGrip = 4.2f,
                footTurn = 95f, width = 0.5f, height = 1.6f, back = -0.6f, nose = 0.7f, stepUp = 0.34f, stepDown = 0.7f, falls = true, wobble = 0.5f
            };
        }

        /// <summary>The same bike with somebody on the back: slower, and it sways.</summary>
        public RideSpec WithFriend => withFriend ?? (withFriend = MakeWithFriend());

        private RideSpec withFriend;

        private RideSpec MakeWithFriend()
        {
            RideSpec k = Rides(ride.topSpeed * 0.85f, ride.acceleration * 0.75f, ride.hills);
            k.wobble = 3.2f;
            k.sideGrip = 3.2f;
            return k;
        }

        public static int IndexOf(string id)
        {
            return Array.FindIndex(All, s => s.id == id);
        }

        public static BikeSpec Of(string id)
        {
            int i = IndexOf(id);
            return i < 0 ? null : All[i];
        }
    }

    public static class BikePaints
    {
        public static readonly string[] Names = { "Black", "Blue", "Red", "Green", "Cream" };
        public static readonly Color32[] Colours =
        {
            new Color32(34, 36, 40, 0), new Color32(38, 82, 128, 0), new Color32(156, 46, 40, 0), new Color32(52, 104, 78, 0), new Color32(214, 204, 176, 0)
        };
        public static readonly Color32 RentalColour = new Color32(232, 126, 32, 0);
    }
}
