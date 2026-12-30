using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Rides;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>
    /// Every bend of the city, for cars and for bikes: nothing solid may stand where they drive. One pole too close to a corner is enough to stop everybody
    /// who comes there. Also what happens to somebody of the town who walks on from a place without a pavement.
    /// </summary>
    public static class SelfTestsBends
    {
        private const float HalfCar = 1.4f;
        private const float HalfBike = 0.28f;
        private static readonly Collider[] Found = new Collider[16];

        public static void Run()
        {
            using (TownRig rig = TownRig.Make())
            {
                if (rig == null)
                {
                    return;
                }
                rig.Town.Prepare();
                Bends(rig.Town.Roads, HalfCar, "cars");
                Bends(rig.Town.BikeLanes, HalfBike, "bikes");
                FarFromPavement(rig);
            }
        }

        private static void Bends(TownRoads roads, float half, string who)
        {
            List<string> bad = new List<string>();
            int bends = 0;
            for (int i = 0; i < roads.all.Count; i++)
            {
                int from = roads.all[i];
                for (int k = 0; k < roads.Choices(from); k++)
                {
                    DrivePiece bend = roads.Bend(from, roads.Next(from, k));
                    bends++;
                    string hit = Hit(bend, half);
                    if (hit != null)
                    {
                        bad.Add(from + " to " + bend.to + ": " + hit);
                    }
                }
            }
            SelfTests.Check(bad.Count == 0, "bends: nothing stands in the way of " + who + " in " + bends + " bends" + (bad.Count > 0 ? ":\n    " + string.Join("\n    ", bad) : string.Empty));
        }

        private static string Hit(DrivePiece bend, float half)
        {
            for (float s = 0f; s <= bend.length; s += 0.5f)
            {
                Vector2 p = bend.At(s);
                Vector2 way = (bend.At(s + 0.2f) - bend.At(s - 0.2f)).normalized;
                if (!StandSpots.Floor(new Vector3(p.x, 2.2f, p.y), 1f, 3.4f, out float y))
                {
                    continue;
                }
                int n = Physics.OverlapBoxNonAlloc(new Vector3(p.x, y + 1.05f, p.y), new Vector3(half, 0.5f, 0.7f), Found, Quaternion.LookRotation(new Vector3(way.x, 0f, way.y)), VehiclePhysicsWorld.Mask,
                    QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (!(Found[i] is CharacterController) && !VehiclePhysicsWorld.IsVehicle(Found[i]))
                    {
                        Vector3 c = Found[i].bounds.center;
                        return Found[i].name + " at " + c.x.ToString("0.0") + ", " + c.z.ToString("0.0");
                    }
                }
            }
            return null;
        }

        /// <summary>An officer who got out of a car far from every pavement has no place to walk on from. That once stopped the whole town, frame after frame.</summary>
        private static void FarFromPavement(TownRig rig)
        {
            Vector3 far = Vector3.zero;
            for (float x = 380f; x < 1100f && far == Vector3.zero; x += 20f)
            {
                for (float z = -500f; z < 500f; z += 20f)
                {
                    if (rig.Town.Walks.Nearest(new Vector3(x, 0f, z), 45f) < 0)
                    {
                        far = new Vector3(x, 0f, z);
                        break;
                    }
                }
            }
            TownAgent officer = rig.Town.TestOfficer(far);
            SelfTests.Check(far != Vector3.zero && officer != null && officer.walk.from >= 0 && officer.walk.to >= 0, "town: an officer in the middle of a field finds a place to walk to (" + far + ")");
        }
    }
}
