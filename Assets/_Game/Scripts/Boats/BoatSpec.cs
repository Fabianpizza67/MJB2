using System;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>What every boat of one kind has in common. Prices are in life.config.json.</summary>
    public sealed class BoatSpec
    {
        public string id;
        public string name;
        public float length;
        public float width;

        /// <summary>How much of it is above and under the water, for bumping into quays and bridges.</summary>
        public float height;
        public float draft;

        /// <summary>Metres per second, and per second squared.</summary>
        public float topSpeed;
        public float acceleration;

        /// <summary>Degrees per second at a good speed.</summary>
        public float turn;

        /// <summary>How well it holds its line in a turn, per second: a deep hull slides less.</summary>
        public float keel;

        /// <summary>The speed at which it climbs onto its own wave and starts to plane, 0 for a boat that never does.</summary>
        public float climbs;

        /// <summary>Degrees it leans into a turn for every degree per second at full speed. Below 0 it leans outwards, like a heavy boat.</summary>
        public float lean;

        /// <summary>How quickly it follows the waves, per second.</summary>
        public float lively;

        /// <summary>0 = rowed.</summary>
        public float fuelLitres;
        public float litresPerMinute;
        public bool capsizes;

        /// <summary>Where the feet are; the first is the helm.</summary>
        public Vector3[] seats;

        /// <summary>Which way the seats look, null when all look ahead.</summary>
        public float[] yaws;

        /// <summary>How many people can walk around on board, 0 for a boat one only sits in.</summary>
        public int walkers;

        public int Places => seats.Length + walkers;
        public bool UsesFuel => fuelLitres > 0f;

        public static readonly BoatSpec[] All =
        {
            new BoatSpec
            {
                id = "rowboat", name = "Rowing boat", length = 3.6f, width = 1.4f, height = 0.8f, draft = 0.2f, topSpeed = 2.4f, acceleration = 1.1f, turn = 45f, keel = 2.2f, lean = 0.08f, lively = 7f, capsizes = true,
                seats = new[] { new Vector3(0f, -0.12f, 0.05f), new Vector3(0f, -0.12f, -1.05f), new Vector3(0f, -0.12f, 1.0f) }
            },
            new BoatSpec
            {
                id = "motorboat", name = "Small motorboat", length = 5.6f, width = 2.1f, height = 1.3f, draft = 0.35f, topSpeed = 11f, acceleration = 3f, turn = 42f, keel = 3.2f, climbs = 4.5f, lean = 0.42f, lively = 8f, fuelLitres = 60f,
                litresPerMinute = 1.5f, capsizes = true,
                seats = new[] { new Vector3(-0.45f, 0f, 0.1f), new Vector3(0.45f, 0f, 0.1f), new Vector3(-0.45f, 0f, -1.35f), new Vector3(0.45f, 0f, -1.35f) }
            },
            new BoatSpec
            {
                id = "yacht", name = "Yacht with a cabin", length = 12.9f, width = 4f, height = 3.4f, draft = 0.55f, topSpeed = 9f, acceleration = 1.1f, turn = 20f, keel = 2.6f, lean = -0.16f, lively = 2.6f, fuelLitres = 300f,
                litresPerMinute = 4f, seats = YachtPlan.Seats, yaws = YachtPlan.Yaws, walkers = 12
            }
        };

        public static int IndexOf(string id)
        {
            return Array.FindIndex(All, s => s.id == id);
        }

        public static BoatSpec Of(string id)
        {
            int i = IndexOf(id);
            return i < 0 ? null : All[i];
        }
    }

    public static class BoatPaints
    {
        public static readonly string[] Names = { "White", "Blue", "Red", "Green", "Black" };
        public static readonly Color32[] Colours =
        {
            new Color32(228, 230, 226, 0), new Color32(38, 74, 122, 0), new Color32(150, 44, 38, 0), new Color32(44, 92, 66, 0), new Color32(40, 42, 46, 0)
        };
    }
}
