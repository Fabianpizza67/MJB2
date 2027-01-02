using System;
using System.Globalization;
using System.Text;

namespace CityGame.Vehicles
{
    /// <summary>
    /// One car as it is stored: who owns it, where it is parked and how it is. Cars never despawn; the server keeps every one of them
    /// and restores them all after a restart or a crash. The plate is linked to the owner's citizen number.
    /// </summary>
    [Serializable]
    public class SavedVehicle
    {
        public long id;
        /// <summary>0 = nobody (an admin's spawned car).</summary>
        public long ownerAccountId;
        public string ownerCitizen = string.Empty;
        public string model = string.Empty;
        public string plate = string.Empty;
        public int paint;
        public float x;
        public float y;
        public float z;
        public float yaw;
        /// <summary>Litres in the tank.</summary>
        public float fuel;
        /// <summary>kWh in the battery.</summary>
        public float charge;
        public bool locked;
        /// <summary>Health of every part group, 0..100 (see <see cref="VehicleParts"/>).</summary>
        public byte[] damage = VehicleParts.Full();
        /// <summary>One bit for every part that fell off (see <see cref="VehicleLooseParts"/>).</summary>
        public ushort missingParts;
        /// <summary>The owner's brand app opens the car when they walk up to it.</summary>
        public bool autoUnlock;
        /// <summary>What the inside is made of (see <see cref="CarInterior"/>); empty is the model's standard.</summary>
        public string interior = string.Empty;
        /// <summary>What a garage changed (see CarTuning); empty is a car as it left the factory.</summary>
        public string tuning = string.Empty;
        /// <summary>The engine broke in a rollover: it does not start until a garage (or an admin) repaired it.</summary>
        public bool engineBroken;
        /// <summary>The handbrake is set: it stays set when the driver gets out, and after a restart.</summary>
        public bool handbrake;
        /// <summary>What is left of the tyres in percent, 100 = new.</summary>
        public float tyreFront = 100f;
        public float tyreRear = 100f;
        public DateTime createdAt = DateTime.UtcNow;

        public SavedVehicle Copy()
        {
            SavedVehicle copy = (SavedVehicle)MemberwiseClone();
            copy.damage = (byte[])(damage ?? VehicleParts.Full()).Clone();
            return copy;
        }
    }

    /// <summary>The part groups that take damage on their own. Health 0..100 each; 0 still always repairable.</summary>
    public static class VehicleParts
    {
        public const int Engine = 0;
        public const int Front = 1;
        public const int Rear = 2;
        public const int Left = 3;
        public const int Right = 4;
        public const int WheelFrontLeft = 5;
        public const int WheelFrontRight = 6;
        public const int WheelRearLeft = 7;
        public const int WheelRearRight = 8;
        public const int Lights = 9;
        public const int Windows = 10;

        /// <summary>Every window by itself: 100 is whole, below that it has cracks, 0 is a hole with some splinters in the frame.</summary>
        public const int WindowFront = 11;
        public const int WindowRear = 12;
        public const int WindowFrontLeft = 13;
        public const int WindowFrontRight = 14;
        public const int WindowRearLeft = 15;
        public const int WindowRearRight = 16;
        public const int FirstWindow = WindowFront;
        public const int Count = 17;
        /// <summary>The number of groups before every window had its own.</summary>
        private const int CountBefore19 = 11;

        public static readonly string[] Names =
        {
            "engine", "front", "rear", "left side", "right side", "front left wheel", "front right wheel", "rear left wheel", "rear right wheel",
            "lights", "windows", "windscreen", "rear window", "front left window", "front right window", "rear left window", "rear right window"
        };

        public static byte[] Full()
        {
            byte[] parts = new byte[Count];
            for (int i = 0; i < Count; i++)
            {
                parts[i] = 100;
            }
            return parts;
        }

        /// <summary>"100,100,...": how damage is stored in one database column, so new part groups need no migration.</summary>
        public static string ToText(byte[] parts)
        {
            StringBuilder text = new StringBuilder(Count * 4);
            for (int i = 0; i < Count; i++)
            {
                if (i > 0)
                {
                    text.Append(',');
                }
                text.Append((parts != null && i < parts.Length ? parts[i] : 100).ToString(CultureInfo.InvariantCulture));
            }
            return text.ToString();
        }

        /// <summary>Reads <see cref="ToText"/>; missing or broken entries count as undamaged.</summary>
        public static byte[] FromText(string text)
        {
            byte[] parts = Full();
            if (string.IsNullOrEmpty(text))
            {
                return parts;
            }
            string[] items = text.Split(',');
            for (int i = 0; i < items.Length && i < Count; i++)
            {
                if (int.TryParse(items[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                {
                    parts[i] = (byte)Math.Max(0, Math.Min(100, value));
                }
            }
            if (items.Length <= CountBefore19)
            {
                // Stored before every window had its own number.
                parts[WindowFront] = parts[WindowRear] = parts[Windows];
            }
            return parts;
        }

        /// <summary>Health points missing over all parts (what a full repair restores).</summary>
        public static int Missing(byte[] parts)
        {
            int missing = 0;
            for (int i = 0; i < Count; i++)
            {
                missing += 100 - (parts != null && i < parts.Length ? parts[i] : 100);
            }
            return missing;
        }
    }

    /// <summary>A key: whoever holds it can lock, unlock and drive the car. One per car for now (a locksmith comes later).</summary>
    [Serializable]
    public class SavedVehicleKey
    {
        public long id;
        public long vehicleId;
        public long holderAccountId;
    }

    /// <summary>A stack of a simple item an account owns (for now only repair kits).</summary>
    [Serializable]
    public class SavedItem
    {
        public long accountId;
        public string item = string.Empty;
        public int count;
    }

    /// <summary>Everything about vehicles that is loaded when the server starts.</summary>
    [Serializable]
    public class SavedVehicles
    {
        public System.Collections.Generic.List<SavedVehicle> vehicles = new System.Collections.Generic.List<SavedVehicle>();
        public System.Collections.Generic.List<SavedVehicleKey> keys = new System.Collections.Generic.List<SavedVehicleKey>();
        public System.Collections.Generic.List<SavedItem> items = new System.Collections.Generic.List<SavedItem>();
    }
}
