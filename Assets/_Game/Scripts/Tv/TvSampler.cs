using System.Collections.Generic;
using CityGame.Bikes;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Housing;
using CityGame.Life;
using CityGame.Player;
using CityGame.Town;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>
    /// Server: what a camera sees, as movements and not as a picture. Only people and vehicles in front of the camera, the nearest first. Nothing in another room or home is
    /// ever sent: what a wall hides stays hidden.
    /// </summary>
    internal static class TvSampler
    {
        private const float GoneSeconds = 3f;
        private const float FarthestFrom = 200f;
        private const int TownKey = 1;
        private const int VehicleKey = 2;
        private const int BikeKey = 3;

        private struct Found
        {
            public float away;
            public NetworkObject player;
            public TownAgent agent;
            public VehicleNet vehicle;
            public BikeNet bike;
        }

        private static readonly List<Found> People = new List<Found>();
        private static readonly List<Found> Vehicles = new List<Found>();
        private static readonly System.Comparison<Found> Nearest = (a, b) => a.away.CompareTo(b.away);
        private static readonly TvStep Step = new TvStep();
        private static readonly TvWriter Writer = new TvWriter();
        private static readonly List<ushort> Old = new List<ushort>();

        /// <summary>The key of a player in TvShow.numbers.</summary>
        internal static long KeyOf(ulong client)
        {
            return (long)client;
        }

        internal static Vector2 LookOf(ulong client)
        {
            NetworkObject body = PlayerRegistry.Get(client);
            PlayerController walker = body != null ? body.GetComponent<PlayerController>() : null;
            return walker != null ? new Vector2(YawOf(walker), walker.LookPitch) : Vector2.zero;
        }

        private static float YawOf(PlayerController walker)
        {
            return walker.OnDeck != null ? walker.OnDeck.Vehicle.eulerAngles.y + walker.OnDeck.Yaw : walker.Mount != null ? walker.Mount.SeatYaw : walker.Authority != null ? walker.Authority.Yaw : walker.transform.eulerAngles.y;
        }

        // ---------------------------------------------------------------- one step

        public static void Take(TvWorld world, TvShow show)
        {
            if (!world.EyeOf(show, out TvEye eye))
            {
                return;
            }
            double now = world.Life.Clock();
            Setup(world, show, eye);
            Gather(world, show, eye);
            Step.Clear();
            Step.serial = show.scene.serial;
            Step.time = (uint)((now - show.began) * 1000d);
            Step.eye = eye.at - show.scene.from;
            Step.yaw = eye.yaw;
            Step.pitch = eye.pitch;
            show.seen.Clear();
            for (int i = 0; i < People.Count && i < world.Rules.most_people; i++)
            {
                Person(world, show, People[i], now);
            }
            for (int i = 0; i < Vehicles.Count && i < world.Rules.most_vehicles; i++)
            {
                Vehicle(show, Vehicles[i], now);
            }
            Forget(show, now);
            Writer.Begin();
            Step.Write(Writer);
            show.hub.Part(TvPart.Step, Writer.Copy());
            People.Clear();
            Vehicles.Clear();
        }

        /// <summary>Another camera, another room, other furniture, or very far from where it began: a new scene.</summary>
        internal static void Setup(TvWorld world, TvShow show, TvEye eye)
        {
            bool hand = show.camera.holder != 0;
            if (show.scene != null && !show.piecesChanged && show.scene.place == eye.place && show.scene.hand == hand && (eye.at - show.scene.from).sqrMagnitude < FarthestFrom * FarthestFrom)
            {
                return;
            }
            show.piecesChanged = false;
            show.scene = new TvScene { serial = (byte)++show.serial, hand = hand, place = eye.place, angle = eye.angle, from = new Vector3(Mathf.Round(eye.at.x), Mathf.Round(eye.at.y), Mathf.Round(eye.at.z)) };
            if (eye.place != 0 && HomeBook.Of(eye.place) != null)
            {
                List<HomePiece> pieces = world.Life.Housing.HomeAt(eye.place).pieces;
                for (int i = 0; i < pieces.Count; i++)
                {
                    if (pieces[i].state == PieceState.Placed)
                    {
                        show.scene.pieces.Add(pieces[i]);
                    }
                }
            }
            show.known.Clear();
            Writer.Begin();
            show.scene.Write(Writer);
            show.hub.Part(TvPart.Scene, Writer.Copy());
        }

        // ---------------------------------------------------------------- who and what is in front of the camera

        private static bool InFront(Vector3 at, TvEye eye, Vector3 way, float far, out float away)
        {
            Vector3 to = at - eye.at;
            away = to.magnitude;
            return away < far && (away < 3f || Vector3.Dot(to, way) > away * 0.25f);
        }

        private static void Gather(TvWorld world, TvShow show, TvEye eye)
        {
            People.Clear();
            Vehicles.Clear();
            float far = world.Rules.film_metres;
            Vector3 way = Quaternion.Euler(eye.pitch, eye.yaw, 0f) * Vector3.forward;
            HomeSpot room = eye.place != 0 ? HomeBook.Of(eye.place) : null;
            foreach (KeyValuePair<ulong, NetworkObject> pair in PlayerRegistry.All)
            {
                if (pair.Value == null || pair.Key == eye.carrier || world.Life.Player(pair.Key) == null)
                {
                    continue;
                }
                Vector3 at = pair.Value.transform.position;
                if (InFront(at + Vector3.up, eye, way, far, out float away) && world.PlaceOf(pair.Key, at) == eye.place)
                {
                    People.Add(new Found { away = away, player = pair.Value });
                }
            }
            IReadOnlyList<TownAgent> agents = world.Life.Town.Agents;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.gone || !a.look.IsPerson && !a.look.IsCar || !InFront(a.now.at + Vector3.up, eye, way, far, out float away) || room != null && !HomeBook.Inside(room, a.now.at))
                {
                    continue;
                }
                (a.look.IsPerson ? People : Vehicles).Add(new Found { away = away, agent = a });
            }
            if (room == null)
            {
                for (int i = 0; i < VehicleNet.All.Count; i++)
                {
                    if (InFront(VehicleNet.All[i].transform.position, eye, way, far, out float away))
                    {
                        Vehicles.Add(new Found { away = away, vehicle = VehicleNet.All[i] });
                    }
                }
                for (int i = 0; i < BikeNet.All.Count; i++)
                {
                    if (InFront(BikeNet.All[i].transform.position, eye, way, far, out float away))
                    {
                        Vehicles.Add(new Found { away = away, bike = BikeNet.All[i] });
                    }
                }
            }
            People.Sort(Nearest);
            Vehicles.Sort(Nearest);
        }

        /// <summary>Tells the screens how somebody looks, the first time and when it changes.</summary>
        private static TvKnown Know(TvShow show, long key, ulong looks, in TvActor actor, double now, Vector3 at)
        {
            bool is_new = !show.known.TryGetValue(actor.id, out TvKnown k);
            if (is_new)
            {
                show.known.Add(actor.id, k = new TvKnown { key = key, at = at, atTime = now });
            }
            if (is_new || k.looks != looks)
            {
                k.looks = looks;
                Writer.Begin();
                actor.Write(Writer);
                show.hub.Part(TvPart.Actor, Writer.Copy());
            }
            k.last = now;
            return k;
        }

        private static void Forget(TvShow show, double now)
        {
            Old.Clear();
            foreach (KeyValuePair<ushort, TvKnown> pair in show.known)
            {
                if (now - pair.Value.last > GoneSeconds)
                {
                    Old.Add(pair.Key);
                }
            }
            for (int i = 0; i < Old.Count; i++)
            {
                show.numbers.Remove(show.known[Old[i]].key);
                show.known.Remove(Old[i]);
                show.told.Remove(Old[i]);
                Writer.Begin();
                Writer.U16(Old[i]);
                show.hub.Part(TvPart.Gone, Writer.Copy());
            }
        }

        private static Vector3 VelocityOf(TvKnown k, Vector3 at, double now)
        {
            float dt = (float)(now - k.atTime);
            Vector3 v = dt > 0.001f ? Vector3.ClampMagnitude((at - k.at) / dt, 12f) : Vector3.zero;
            k.at = at;
            k.atTime = now;
            return v;
        }

        private static void Person(TvWorld world, TvShow show, in Found f, double now)
        {
            if (f.agent != null)
            {
                TownPerson(show, f.agent, now);
                return;
            }
            ulong client = f.player.OwnerClientId;
            PlayerCharacter character = f.player.GetComponent<PlayerCharacter>();
            PlayerPose pose = f.player.GetComponent<PlayerPose>();
            if (character == null || pose == null)
            {
                return;
            }
            LifeStatus status = character.Life != null ? character.Life.Status : default;
            long key = KeyOf(client);
            TvActor actor = new TvActor { id = show.NumberOf(key), kind = ActorKind.Person, looks = character.Looks };
            actor.looks.uniform = status.uniform;
            Vector3 at = f.player.transform.position;
            CharacterLooks l = actor.looks;
            TvKnown k = Know(show, key, l.PackBody() * 31 ^ l.PackOutfit() * 17 ^ l.clothes.Hash ^ ((ulong)l.uniform << 8 | l.width), actor, now, at);
            TvWorld.TellWho(show, actor.id, world.Life.OwnerOf(client));
            TvPersonStep s = new TvPersonStep { id = actor.id, at = at, item = status.item, stance = (byte)status.Stance, blow = (byte)((int)status.blowKind << 5 | status.blow & 31) };
            pose.FillTv(ref s, VelocityOf(k, at, now));
            s.at -= show.scene.from;
            Step.people.Add(s);
            show.seen.Add(client);
        }

        private static void TownPerson(TvShow show, TownAgent a, double now)
        {
            long key = (long)TownKey << 56 | (long)a.look.id << 24 | (long)a.look.seed << 16 | (long)a.look.variant << 8 | (byte)a.look.kind;
            TvActor actor = new TvActor { id = show.NumberOf(key), kind = ActorKind.TownPerson, town = a.look };
            TvKnown k = Know(show, key, 0, actor, now, a.now.at);
            Vector3 v = Quaternion.Euler(0f, -a.now.yaw, 0f) * VelocityOf(k, a.now.at, now);
            TownPose p = a.now.pose;
            bool still = p == TownPose.Down || p == TownPose.Sit || p == TownPose.Bed;
            Stance stance = p == TownPose.Down ? Stance.Down : p == TownPose.Bed ? Stance.Bed : p == TownPose.HandsUp ? Stance.HandsUp : p == TownPose.Aim ? Stance.Aim : p == TownPose.Kneel ? Stance.Carry : Stance.None;
            Step.people.Add(new TvPersonStep
            {
                id = actor.id, at = a.now.at - show.scene.from, yaw = a.now.yaw, flags = (byte)((p == TownPose.Sit ? TvPersonStep.Seated : 0) | (p == TownPose.Phone ? TvPersonStep.Holding : 0)),
                anim = AnimPack.From(still ? Vector2.zero : new Vector2(v.x, v.z), 0f, true, a.now.speed > 4f, p == TownPose.Kneel ? 52f : p == TownPose.Phone ? 14f : 3f).ToUInt(),
                stance = (byte)stance, emote = a.now.extra
            });
        }

        private static void Vehicle(TvShow show, in Found f, double now)
        {
            TvActor actor = new TvActor();
            TvVehicleStep s = new TvVehicleStep();
            long key;
            ulong looks;
            if (f.vehicle != null)
            {
                VehicleNet v = f.vehicle;
                key = (long)VehicleKey << 56 | (long)v.NetworkObjectId;
                actor = new TvActor { kind = ActorKind.Vehicle, model = v.ModelIndex, paint = v.Paint, tuning = v.Tuning.Pack() };
                looks = actor.tuning * 31 ^ (ulong)(actor.model << 8 | actor.paint);
                s.at = v.transform.position;
                s.turn = v.transform.rotation;
                s.steer = (sbyte)Mathf.Clamp(Mathf.RoundToInt(v.Shown.steer * v.Model.max_steer_deg), -90, 90);
                s.lamps = TvLamps.Of(v.EffectiveLamps, v.Shown.Braking);
            }
            else if (f.bike != null)
            {
                BikeNet b = f.bike;
                key = (long)BikeKey << 56 | (long)b.NetworkObjectId;
                actor = new TvActor { kind = ActorKind.Bike, model = BikeSpec.IndexOf(b.Kind.id), paint = b.Paint };
                looks = (ulong)(actor.model << 8 | actor.paint);
                s.at = b.transform.position;
                s.turn = b.transform.rotation;
                s.lamps = b.Lights ? (byte)1 : (byte)0;
            }
            else
            {
                TownAgent a = f.agent;
                key = (long)TownKey << 56 | (long)a.look.id << 24 | (long)a.look.seed << 16 | (long)a.look.variant << 8 | (byte)a.look.kind;
                actor = new TvActor { kind = ActorKind.TownVehicle, town = a.look };
                looks = a.look.paint;
                s.at = a.now.at;
                s.turn = Quaternion.Euler(0f, a.now.yaw, 0f);
                s.lamps = TvLamps.OfTown(a.now.extra);
            }
            actor.id = show.NumberOf(key);
            Know(show, key, looks, actor, now, s.at);
            s.id = actor.id;
            s.at -= show.scene.from;
            Step.vehicles.Add(s);
        }
    }

    /// <summary>The lamps of a vehicle in one byte: what matters on a screen.</summary>
    public static class TvLamps
    {
        public const byte Head = 1;
        public const byte Brake = 2;
        public const byte Left = 4;
        public const byte Right = 8;
        public const byte Blue = 16;

        public static byte Of(ushort lamps, bool brakes)
        {
            bool all = (lamps & VehicleLamps.Hazards) != 0;
            return (byte)(((lamps & VehicleLamps.Headlights) != 0 ? Head : 0) | (brakes ? Brake : 0) | (all || (lamps & VehicleLamps.IndicatorLeft) != 0 ? Left : 0)
                | (all || (lamps & VehicleLamps.IndicatorRight) != 0 ? Right : 0) | ((lamps & VehicleLamps.AnySiren) != 0 ? Blue : 0));
        }

        public static byte OfTown(byte extra)
        {
            bool all = (extra & TownLamps.Hazard) != 0;
            return (byte)(((extra & TownLamps.Brake) != 0 ? Brake : 0) | (all || (extra & TownLamps.Left) != 0 ? Left : 0) | (all || (extra & TownLamps.Right) != 0 ? Right : 0)
                | ((extra & (TownLamps.Blue | TownLamps.Siren)) != 0 ? Blue : 0));
        }
    }
}
