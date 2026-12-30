using Unity.Netcode;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>The messages of the town as bytes: small, because everybody gets them all the time.</summary>
    public static class TownWire
    {
        /// <summary>Reliable: who is there now (look and place).</summary>
        public const string CameMessage = "CityTownCame";
        /// <summary>Reliable: who is not there any more.</summary>
        public const string WentMessage = "CityTownWent";
        /// <summary>Unreliable: the newest places.</summary>
        public const string MovesMessage = "CityTownMoves";

        public const int LookBytes = 7;
        public const int MoveBytes = 9;
        /// <summary>A truck with a trailer has one more.</summary>
        public const int MostMoveBytes = MoveBytes + 1;
        private const float BendStep = 0.7f;

        /// <summary>Fits in one packet, also on a phone line: nothing has to be cut in pieces.</summary>
        public const int MostMoves = 95;
        public const int MostCame = 60;

        private const float Step = 0.025f;
        private const float West = -400f;
        private const float South = -482f;
        private const float Low = -4f;
        private const float YStep = 0.06f;
        private const float SpeedStep = 0.2f;

        public static void Write(ref FastBufferWriter w, in TownLook look)
        {
            w.WriteValueSafe(look.id);
            w.WriteValueSafe((byte)look.kind);
            w.WriteValueSafe(look.seed);
            w.WriteValueSafe(look.variant);
            w.WriteValueSafe(look.paint);
            w.WriteValueSafe(look.trailer);
        }

        public static TownLook ReadLook(ref FastBufferReader r)
        {
            TownLook look = default;
            r.ReadValueSafe(out look.id);
            r.ReadValueSafe(out byte kind);
            look.kind = (TownKind)Mathf.Min(kind, (byte)TownKind.Spikes);
            r.ReadValueSafe(out look.seed);
            r.ReadValueSafe(out look.variant);
            r.ReadValueSafe(out look.paint);
            r.ReadValueSafe(out look.trailer);
            return look;
        }

        public static void Write(ref FastBufferWriter w, in TownMove move)
        {
            w.WriteValueSafe(Pack(move.at.x, West));
            w.WriteValueSafe(Pack(move.at.z, South));
            w.WriteValueSafe((byte)Mathf.Clamp(Mathf.RoundToInt((move.at.y - Low) / YStep), 0, 255));
            // Twelve bits for the direction (0.09 degrees), four for the pose.
            int yaw = Mathf.RoundToInt(Mathf.Repeat(move.yaw, 360f) / 360f * 4096f) & 4095;
            w.WriteValueSafe((ushort)(yaw << 4 | (int)move.pose));
            w.WriteValueSafe((byte)Mathf.Clamp(Mathf.RoundToInt(move.speed / SpeedStep), 0, 255));
            w.WriteValueSafe(move.extra);
            if (move.pose == TownPose.Tows)
            {
                w.WriteValueSafe((sbyte)Mathf.Clamp(Mathf.RoundToInt(move.bend / BendStep), -127, 127));
            }
        }

        public static TownMove ReadMove(ref FastBufferReader r)
        {
            TownMove move = default;
            r.ReadValueSafe(out ushort x);
            r.ReadValueSafe(out ushort z);
            r.ReadValueSafe(out byte y);
            r.ReadValueSafe(out ushort yaw);
            r.ReadValueSafe(out byte speed);
            r.ReadValueSafe(out move.extra);
            move.at = new Vector3(West + x * Step, Low + y * YStep, South + z * Step);
            move.yaw = (yaw >> 4) / 4096f * 360f;
            move.pose = (TownPose)(yaw & 15);
            move.speed = speed * SpeedStep;
            if (move.pose == TownPose.Tows)
            {
                r.ReadValueSafe(out sbyte bend);
                move.bend = bend * BendStep;
            }
            return move;
        }

        private static ushort Pack(float value, float from)
        {
            return (ushort)Mathf.Clamp(Mathf.RoundToInt((value - from) / Step), 0, ushort.MaxValue);
        }
    }
}
