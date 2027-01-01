using System;
using CityGame.Characters;
using CityGame.Life;
using CityGame.Town;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>The parts of a show as bytes. The same parts are sent when it is live, kept when it is recorded, and sent again when it is replayed.</summary>
    public enum TvPart : byte
    {
        /// <summary>Another camera: where it stands and the furniture around it. Everything before it is over.</summary>
        Scene = 1,

        /// <summary>How one person or vehicle looks.</summary>
        Actor = 2,

        /// <summary>Somebody who is not in the picture any more.</summary>
        Gone = 3,

        /// <summary>Where the camera and everybody is now.</summary>
        Step = 4,

        /// <summary>A moment of a voice.</summary>
        Voice = 5,

        /// <summary>The title and the line of text on the screen.</summary>
        Text = 6,

        /// <summary>Only in a recording, never sent to a player: which account an actor is, for reports and for who muted whom.</summary>
        Who = 7,

        /// <summary>Only to a screen: what the channel shows now, see <see cref="TvHead"/>.</summary>
        Head = 8
    }

    public enum ActorKind : byte
    {
        Person = 0,
        TownPerson = 1,
        Vehicle = 2,
        TownVehicle = 3,
        Bike = 4
    }

    /// <summary>Writes small numbers after each other in a buffer that is used again and again.</summary>
    public sealed class TvWriter
    {
        public byte[] data = new byte[2048];
        public int length;

        public TvWriter Begin()
        {
            length = 0;
            return this;
        }

        private void Room(int more)
        {
            if (length + more > data.Length)
            {
                Array.Resize(ref data, Math.Max(data.Length * 2, length + more));
            }
        }

        public void U8(int v)
        {
            Room(1);
            data[length++] = (byte)v;
        }

        public void U16(int v)
        {
            Room(2);
            data[length++] = (byte)v;
            data[length++] = (byte)(v >> 8);
        }

        public void U32(uint v)
        {
            U16((int)(v & 0xFFFF));
            U16((int)(v >> 16));
        }

        public void I64(long v)
        {
            U32((uint)v);
            U32((uint)(v >> 32));
        }

        /// <summary>Centimetres, up to 327 metres.</summary>
        public void Cm(float metres)
        {
            U16((short)Mathf.Clamp(Mathf.RoundToInt(metres * 100f), short.MinValue, short.MaxValue));
        }

        public void At(Vector3 v)
        {
            Cm(v.x);
            Cm(v.y);
            Cm(v.z);
        }

        /// <summary>Hundredths of a degree and a bit.</summary>
        public void Angle(float degrees)
        {
            U16(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 65536f) & 0xFFFF);
        }

        public void Float(float v)
        {
            U32((uint)BitConverter.ToInt32(BitConverter.GetBytes(v), 0));
        }

        public void Text(string text)
        {
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text ?? string.Empty);
            U16(bytes.Length);
            Bytes(bytes, bytes.Length);
        }

        public void Bytes(byte[] bytes, int count)
        {
            Room(count);
            Buffer.BlockCopy(bytes, 0, data, length, count);
            length += count;
        }

        public byte[] Copy()
        {
            byte[] copy = new byte[length];
            Buffer.BlockCopy(data, 0, copy, 0, length);
            return copy;
        }
    }

    /// <summary>Reads what <see cref="TvWriter"/> wrote. Reading past the end gives zeros and sets <see cref="broken"/>.</summary>
    public struct TvReader
    {
        private readonly byte[] data;
        private readonly int end;
        public int at;
        public bool broken;

        public TvReader(byte[] data, int from, int count)
        {
            this.data = data;
            at = from;
            end = from + count;
            broken = false;
        }

        public int Left => end - at;

        public int U8()
        {
            if (at >= end)
            {
                broken = true;
                return 0;
            }
            return data[at++];
        }

        public int U16()
        {
            int low = U8();
            return low | U8() << 8;
        }

        public uint U32()
        {
            uint low = (uint)U16();
            return low | (uint)U16() << 16;
        }

        public long I64()
        {
            ulong low = U32();
            return (long)(low | (ulong)U32() << 32);
        }

        public float Cm()
        {
            return (short)U16() * 0.01f;
        }

        public Vector3 At()
        {
            float x = Cm();
            float y = Cm();
            return new Vector3(x, y, Cm());
        }

        public float Angle()
        {
            return U16() / 65536f * 360f;
        }

        public float Float()
        {
            return BitConverter.ToSingle(BitConverter.GetBytes((int)U32()), 0);
        }

        public string Text()
        {
            int count = U16();
            if (count > Left)
            {
                broken = true;
                return string.Empty;
            }
            string text = System.Text.Encoding.UTF8.GetString(data, at, count);
            at += count;
            return text;
        }

        public int Bytes(byte[] into)
        {
            int count = Mathf.Min(Left, into.Length);
            Buffer.BlockCopy(data, at, into, 0, count);
            at += count;
            return count;
        }
    }

    /// <summary>How somebody or something looks. Which fields count depends on the kind.</summary>
    public struct TvActor
    {
        public ushort id;
        public ActorKind kind;

        /// <summary>A player: the character.</summary>
        public CharacterLooks looks;

        /// <summary>Of the town.</summary>
        public TownLook town;

        /// <summary>A vehicle or bike of a player: the model, the paint and what was changed about it.</summary>
        public int model;
        public int paint;
        public ulong tuning;

        public void Write(TvWriter w)
        {
            w.U16(id);
            w.U8((int)kind);
            switch (kind)
            {
                case ActorKind.Person:
                    LooksBytes.Write(w, looks);
                    break;
                case ActorKind.TownPerson:
                case ActorKind.TownVehicle:
                    w.U16(town.id);
                    w.U8((int)town.kind);
                    w.U8(town.seed);
                    w.U8(town.variant);
                    w.U8(town.paint);
                    break;
                default:
                    w.U8(model);
                    w.U8(paint);
                    w.I64((long)tuning);
                    break;
            }
        }

        public static bool Read(ref TvReader r, out TvActor a)
        {
            a = new TvActor { id = (ushort)r.U16(), kind = (ActorKind)r.U8() };
            switch (a.kind)
            {
                case ActorKind.Person:
                    a.looks = LooksBytes.Read(ref r);
                    break;
                case ActorKind.TownPerson:
                case ActorKind.TownVehicle:
                    a.town.id = (ushort)r.U16();
                    a.town.kind = (TownKind)Mathf.Min(r.U8(), (int)TownKind.Spikes);
                    a.town.seed = (byte)r.U8();
                    a.town.variant = (byte)r.U8();
                    a.town.paint = (byte)r.U8();
                    break;
                case ActorKind.Vehicle:
                case ActorKind.Bike:
                    a.model = r.U8();
                    a.paint = r.U8();
                    a.tuning = (ulong)r.I64();
                    break;
                default:
                    return false;
            }
            return !r.broken;
        }
    }

    /// <summary>One person in one step of a show.</summary>
    public struct TvPersonStep
    {
        public const byte Seated = 1;

        /// <summary>Has something in the hand, also when it is no item.</summary>
        public const byte Holding = 2;

        public ushort id;

        /// <summary>Feet, measured from the scene's own point. For somebody who sits: the seat.</summary>
        public Vector3 at;
        public float yaw;
        public byte flags;

        /// <summary>An AnimPack.</summary>
        public uint anim;
        public byte stance;
        public byte emote;

        /// <summary>Changes with every punch, stroke and throw: the kind in the three high bits.</summary>
        public byte blow;

        /// <summary>The thing in the hand plus one, 0 for nothing.</summary>
        public byte item;

        public void Write(TvWriter w)
        {
            w.U16(id);
            w.At(at);
            w.Angle(yaw);
            w.U8(flags);
            w.U32(anim);
            w.U8(stance);
            w.U8(emote);
            w.U8(blow);
            w.U8(item);
        }

        public static TvPersonStep Read(ref TvReader r)
        {
            return new TvPersonStep
            {
                id = (ushort)r.U16(), at = r.At(), yaw = r.Angle(), flags = (byte)r.U8(), anim = r.U32(), stance = (byte)r.U8(), emote = (byte)r.U8(), blow = (byte)r.U8(), item = (byte)r.U8()
            };
        }
    }

    /// <summary>One vehicle in one step of a show.</summary>
    public struct TvVehicleStep
    {
        public ushort id;
        public Vector3 at;
        public Quaternion turn;

        /// <summary>Degrees that the front wheels are turned.</summary>
        public sbyte steer;

        /// <summary>One bit for each LampGroup.</summary>
        public byte lamps;

        public void Write(TvWriter w)
        {
            w.U16(id);
            w.At(at);
            Vector3 e = turn.eulerAngles;
            w.Angle(e.x);
            w.Angle(e.y);
            w.Angle(e.z);
            w.U8((byte)steer);
            w.U8(lamps);
        }

        public static TvVehicleStep Read(ref TvReader r)
        {
            TvVehicleStep v = new TvVehicleStep { id = (ushort)r.U16(), at = r.At() };
            float x = r.Angle();
            float y = r.Angle();
            v.turn = Quaternion.Euler(x, y, r.Angle());
            v.steer = (sbyte)r.U8();
            v.lamps = (byte)r.U8();
            return v;
        }
    }

    /// <summary>What a channel shows now.</summary>
    public enum TvKind : byte
    {
        /// <summary>Only its logo.</summary>
        Nothing = 0,
        Live = 1,
        Recording = 2,
        Video = 3
    }

    /// <summary>The first thing a screen hears about a channel.</summary>
    public struct TvHead
    {
        public TvKind kind;
        public string name;

        /// <summary>The logo, a picture of a player. 0: none.</summary>
        public long picture;

        /// <summary>For a web video: which one, its hash and ending, how large, how long, how many seconds ago it began, and whether it starts again.</summary>
        public long video;
        public string hash;
        public string ending;
        public int bytes;
        public float seconds;
        public float since;
        public bool again;

        public void Write(TvWriter w)
        {
            w.U8((int)kind);
            w.Text(name);
            w.I64(picture);
            if (kind == TvKind.Video)
            {
                w.I64(video);
                w.Text(hash);
                w.Text(ending);
                w.U32((uint)bytes);
                w.Float(seconds);
                w.Float(since);
                w.U8(again ? 1 : 0);
            }
        }

        public static bool Read(ref TvReader r, out TvHead h)
        {
            h = new TvHead { kind = (TvKind)Mathf.Min(r.U8(), (int)TvKind.Video), name = r.Text(), picture = r.I64(), hash = string.Empty, ending = string.Empty };
            if (h.kind == TvKind.Video)
            {
                h.video = r.I64();
                h.hash = r.Text();
                h.ending = r.Text();
                h.bytes = (int)r.U32();
                h.seconds = r.Float();
                h.since = r.Float();
                h.again = r.U8() != 0;
            }
            return !r.broken;
        }
    }

    /// <summary>A character as bytes: 35, and 24 more with own designs.</summary>
    public static class LooksBytes
    {
        public static void Write(TvWriter w, CharacterLooks looks)
        {
            w.I64((long)looks.PackBody());
            w.I64((long)looks.PackOutfit());
            w.U8(looks.uniform);
            w.U8(looks.width);
            w.I64((long)looks.clothes.first);
            w.I64((long)looks.clothes.second);
            w.U8(looks.clothes.HasDesign ? 1 : 0);
            if (looks.clothes.HasDesign)
            {
                w.I64((long)looks.clothes.designsA);
                w.I64((long)looks.clothes.designsB);
                w.I64((long)looks.clothes.designsC);
            }
        }

        public static CharacterLooks Read(ref TvReader r)
        {
            ulong body = (ulong)r.I64();
            ulong outfit = (ulong)r.I64();
            byte uniform = (byte)r.U8();
            CharacterLooks looks = CharacterLooks.Unpack(body, outfit, uniform, (byte)r.U8());
            looks.clothes.first = (ulong)r.I64();
            looks.clothes.second = (ulong)r.I64();
            if (r.U8() != 0)
            {
                looks.clothes.designsA = (ulong)r.I64();
                looks.clothes.designsB = (ulong)r.I64();
                looks.clothes.designsC = (ulong)r.I64();
            }
            return looks;
        }
    }
}
