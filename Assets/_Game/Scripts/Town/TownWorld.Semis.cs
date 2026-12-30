using System.Collections.Generic;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// Trucks with a trailer and tractors in the traffic. A semi is one vehicle with two halves, so it can never lose its trailer, and it only drives where
    /// SemiRoads says that it fits. This file: how many there are, and the trailer. TownWorld.SemiTurns.cs: how it takes a crossing.
    /// </summary>
    public sealed partial class TownWorld
    {
        public const string SemisPercentRule = "traffic_semis_percent";
        public const string SemisMostRule = "traffic_semis_most";
        public const string TractorsRule = "traffic_tractors_percent";

        private const float BendSemi = 3.7f;
        private const float SemisFrom = 70f;
        private const int SemisNear = 2;
        /// <summary>The space under the floor of a trailer stays free, like that of the trailers of players.</summary>
        private const float TrailerLow = 0.45f;
        /// <summary>From this limit on it is a country road, and there are more tractors.</summary>
        private const int CountryKmh = 60;

        private readonly List<TownAgent> rigs = new List<TownAgent>(8);
        private SemiRoads semis;

        public SemiRoads SemiRoads => semis;
        public int Semis => rigs.Count;

        private void AddTrafficRules()
        {
            life.TownRules.Add(SemisPercentRule, "Trucks with a trailer among the new cars of the town, in percent. 0 = none", 0d, 100d, () => Rules.semis_percent);
            life.TownRules.Add(SemisMostRule, "The most trucks with a trailer of the town in the whole city at once. 0 = none", 0d, 20d, () => Rules.semis_most);
            life.TownRules.Add(TractorsRule, "Tractors among the new cars of the town, in percent; three times as many on country roads. 0 = none", 0d, 100d, () => Rules.tractors_percent);
        }

        /// <summary>Who has a trailer now: a few at most, and everybody at a crossing looks at them.</summary>
        private void FindRigs()
        {
            rigs.Clear();
            for (int i = 0; i < agents.Count; i++)
            {
                if (!agents[i].gone && agents[i].drive != null && agents[i].drive.tow != null)
                {
                    rigs.Add(agents[i]);
                }
            }
        }

        // ---------------------------------------------------------------- tractors

        private static int TractorModel => System.Array.FindIndex(VehicleConfigStore.Current.models, m => m.kind == "tractor");

        private bool WantsTractor(Vector2 at)
        {
            float part = life.TownRules.Number(TractorsRule) / 100f;
            return part > 0f && Chance(SpeedZones.City.LimitAt(at.x, at.y) >= CountryKmh ? part * 3f : part) && TractorModel >= 0;
        }

        // ---------------------------------------------------------------- semis

        /// <summary>Now and then a whole semi, on a lane where all of it stands out of sight.</summary>
        private bool AddSemi(in TownWatcher w)
        {
            if (semis.lanes.Count == 0 || rigs.Count >= life.TownRules.Number(SemisMostRule) || !Chance(life.TownRules.Number(SemisPercentRule) / 100f))
            {
                return false;
            }
            int near = 0;
            for (int i = 0; i < rigs.Count; i++)
            {
                near += Flat(rigs[i].now.at, w.at) < CarsAway * CarsAway ? 1 : 0;
            }
            for (int tries = 0; tries < 12 && near < SemisNear; tries++)
            {
                int lane = semis.lanes[random.Next(semis.lanes.Count)];
                DrivePiece line = roads.lanes[lane];
                if (line.length < semis.whole + 8f)
                {
                    continue;
                }
                float s = Rand(semis.whole + 1f, line.length - 4f);
                float far = Flat(OnGround(line.At(s - semis.whole * 0.5f)), w.at);
                bool free = far > SemisFrom * SemisFrom && far < CarsTo * CarsTo;
                for (int i = 0; free && i < 4; i++)
                {
                    Vector3 at = OnGround(line.At(s - semis.whole * i / 3f));
                    free = Hidden(at, false) && !Crowded(at, 12f);
                }
                if (free)
                {
                    return PutSemi(lane, s, RandomTrailer()) != null;
                }
            }
            return false;
        }

        private static Vector3 OnGround(Vector2 p)
        {
            return new Vector3(p.x, 0f, p.y);
        }

        /// <summary>One of the four kinds, each as often.</summary>
        private int RandomTrailer()
        {
            VehicleModelConfig[] models = VehicleConfigStore.Current.models;
            int kinds = 0;
            for (int i = 0; i < models.Length; i++)
            {
                kinds += models[i].IsTrailer ? 1 : 0;
            }
            int which = kinds > 0 ? random.Next(kinds) : 0;
            for (int i = 0; i < models.Length; i++)
            {
                if (models[i].IsTrailer && which-- == 0)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>A truck with this trailer behind it, in line on a lane. Null when it cannot be.</summary>
        public TownAgent PutSemi(int lane, float s, int trailer)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            int truck = System.Array.FindIndex(config.models, m => m.IsSemi);
            if (truck < 0 || trailer < 0 || !config.models[trailer].IsTrailer || semis.Ways(lane) == null)
            {
                return null;
            }
            TownAgent a = AddVehicle(TownKind.Car, roads, lane, s, truck);
            if (a == null)
            {
                return null;
            }
            DriveBrain b = a.drive;
            VehicleModelConfig model = config.models[trailer];
            TownTow tow = new TownTow { model = trailer, rig = SemiRig.Of(config.models[truck], model) };
            Vector2 at = new Vector2(a.now.at.x, a.now.at.z);
            tow.axle = at + SemiRig.Way(a.now.yaw) * (tow.rig.plate - tow.rig.reach);
            if (Application.isPlaying)
            {
                tow.body = Box(a, TrailerLow, new Vector3(model.width, model.height, model.length));
            }
            b.tow = tow;
            b.push = 1.2f;
            b.eager = Mathf.Min(b.eager, 0.98f);
            b.slip = DriveSlip.None;
            a.look.trailer = (byte)(trailer + 1);
            a.now.pose = TownPose.Tows;
            Choose(b);
            Pose(a, b, 1f);
            rigs.Add(a);
            return a;
        }

        /// <summary>The trailer comes along behind the truck.</summary>
        private static void Pull(TownAgent a, TownTow tow, bool ghost)
        {
            tow.rig.Pull(new Vector2(a.now.at.x, a.now.at.z), a.now.yaw, ref tow.axle, out Vector2 at, out tow.yaw);
            tow.at = new Vector3(at.x, a.now.at.y, at.y);
            a.now.bend = Mathf.DeltaAngle(a.now.yaw, tow.yaw);
            if (tow.body != null)
            {
                tow.body.enabled = !ghost;
                tow.body.transform.SetPositionAndRotation(tow.at, Quaternion.Euler(0f, tow.yaw, 0f));
            }
        }

        // ---------------------------------------------------------------- how others see it

        /// <summary>A point is in this vehicle or its trailer, with some room around it.</summary>
        private static bool Takes(TownAgent o, float side, float along, Vector3 at)
        {
            DriveBrain d = o.drive;
            return Covers(o.now.at, o.now.yaw, d.width * 0.5f + side, d.length * 0.5f + along, at) || d.tow != null && Covers(d.tow.at, d.tow.yaw, d.tow.HalfWidth + side, d.tow.HalfLength + along, at);
        }

        /// <summary>A vehicle or its trailer is in a strip of the road.</summary>
        private static bool Next(TownAgent o, Vector3 at, float yaw, float halfWidth, float halfLength)
        {
            DriveBrain d = o.drive;
            return Covers(at, yaw, halfWidth, halfLength + d.length * 0.5f, o.now.at) || d.tow != null && Covers(at, yaw, halfWidth, halfLength + d.tow.HalfLength, d.tow.at);
        }

        private bool HiddenRig(Vector3 at, Vector3 half)
        {
            return Hidden(at, false) && Hidden(at - half, false) && Hidden(at + half, false);
        }

        /// <summary>For who wants to cross the road: the trailer stands in the way, or comes past in the next seconds.</summary>
        private static bool TrailerThere(TownAgent o, Vector3 from, Vector3 to)
        {
            TownTow tow = o.drive.tow;
            Vector3 at = tow.at + tow.Forward * o.now.speed;
            for (int i = 0; i <= 4; i++)
            {
                if (Covers(at, tow.yaw, tow.HalfWidth + 0.6f, tow.HalfLength + 0.8f + o.now.speed, Vector3.Lerp(from, to, i * 0.25f)))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
