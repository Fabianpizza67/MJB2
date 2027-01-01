using System.Collections.Generic;
using CityGame.Housing;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>
    /// What a screen has to build before it can show a camera: the place, and the furniture in it. Sent again when another camera is chosen, when somebody with a
    /// video camera walks in or out of a building, and when the furniture changes.
    /// </summary>
    public sealed class TvScene
    {
        /// <summary>Counts up, so steps of an earlier camera are not mixed with this one.</summary>
        public byte serial;

        /// <summary>A video camera in the hand, not one on a wall.</summary>
        public bool hand;

        /// <summary>The home or business that it is in (HomeBook), 0 outside.</summary>
        public int place;

        /// <summary>All places in the steps are measured from here, in the world.</summary>
        public Vector3 from;
        public float angle;

        /// <summary>Only what is put down, each with its place in the building.</summary>
        public readonly List<HomePiece> pieces = new List<HomePiece>();

        public void Write(TvWriter w)
        {
            w.U8(serial);
            w.U8(hand ? 1 : 0);
            w.U32((uint)place);
            w.Float(from.x);
            w.Float(from.y);
            w.Float(from.z);
            w.U8(Mathf.RoundToInt(angle));
            w.U16(pieces.Count);
            for (int i = 0; i < pieces.Count; i++)
            {
                HomePiece p = pieces[i];
                w.Text(p.item);
                w.At(new Vector3(p.x, p.y, p.z));
                w.U16(p.turn);
                w.U8(p.colour);
                w.U8(p.cloth);
                w.U8(p.on ? 1 : 0);
                w.I64(p.picture);
            }
        }

        public static TvScene Read(ref TvReader r)
        {
            TvScene s = new TvScene { serial = (byte)r.U8(), hand = r.U8() != 0, place = (int)r.U32(), from = new Vector3(r.Float(), r.Float(), r.Float()), angle = r.U8() };
            int count = r.U16();
            for (int i = 0; i < count && !r.broken; i++)
            {
                HomePiece p = new HomePiece { id = -1 - i, number = s.place, item = r.Text(), state = PieceState.Placed };
                Vector3 at = r.At();
                p.x = at.x;
                p.y = at.y;
                p.z = at.z;
                p.turn = (short)r.U16();
                p.colour = r.U8();
                p.cloth = r.U8();
                p.on = r.U8() != 0;
                p.picture = r.I64();
                if (Furniture.FurnitureBook.Of(p.item) != null)
                {
                    s.pieces.Add(p);
                }
            }
            return r.broken ? null : s;
        }
    }

    /// <summary>One moment of a show, as it was read.</summary>
    public sealed class TvStep
    {
        public byte serial;

        /// <summary>Milliseconds since the show or the recording began.</summary>
        public uint time;
        public Vector3 eye;
        public float yaw;
        public float pitch;
        public readonly List<TvPersonStep> people = new List<TvPersonStep>();
        public readonly List<TvVehicleStep> vehicles = new List<TvVehicleStep>();

        public void Clear()
        {
            people.Clear();
            vehicles.Clear();
        }

        public void Write(TvWriter w)
        {
            w.U8(serial);
            w.U32(time);
            w.At(eye);
            w.Angle(yaw);
            w.Angle(pitch);
            w.U8(people.Count);
            for (int i = 0; i < people.Count; i++)
            {
                people[i].Write(w);
            }
            w.U8(vehicles.Count);
            for (int i = 0; i < vehicles.Count; i++)
            {
                vehicles[i].Write(w);
            }
        }

        public bool Read(ref TvReader r)
        {
            Clear();
            serial = (byte)r.U8();
            time = r.U32();
            eye = r.At();
            yaw = r.Angle();
            pitch = Mathf.DeltaAngle(0f, r.Angle());
            for (int n = r.U8(); n > 0 && !r.broken; n--)
            {
                people.Add(TvPersonStep.Read(ref r));
            }
            for (int n = r.U8(); n > 0 && !r.broken; n--)
            {
                vehicles.Add(TvVehicleStep.Read(ref r));
            }
            return !r.broken;
        }
    }
}
