using System.Collections.Generic;
using CityGame.Core.EditorTools;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// The test area's lamps without Play mode: the whole oval lies inside the light pools, the lot's kiosk, arrival and bays are lit,
    /// and no pole stands on the track, in a parking bay, in the way in from the car gate or outside the walls.
    /// </summary>
    public static class SelfTestsVehicleLamps
    {
        /// <summary>A point counts as lit when it is this far into a pool (the pool's edge fades out).</summary>
        private const float LitFraction = 0.9f;

        public static void Run()
        {
            List<VehicleTestAreaLamps.Lamp> lamps = VehicleTestAreaLamps.Layout();
            SelfTests.Check(lamps.Count >= 40 && lamps.Count <= 64, "lamps: " + lamps.Count + " lamps on the test pad");

            List<Vector3> centre = Centreline(4f);
            int dark = 0;
            Vector3 firstDark = Vector3.zero;
            for (int i = 0; i < centre.Count; i++)
            {
                if (!Lit(lamps, centre[i]))
                {
                    if (dark == 0)
                    {
                        firstDark = centre[i];
                    }
                    dark++;
                }
            }
            SelfTests.Check(dark == 0, "lamps: the whole oval is lit at night (" + dark + " of " + centre.Count + " points dark"
                + (dark > 0 ? ", first at " + firstDark.ToString("F0") : string.Empty) + ")");

            Vector3 spot0;
            L.Spot(0, out spot0, out _);
            Vector3 spotLast;
            L.Spot(L.SpotCount - 1, out spotLast, out _);
            bool lotLit = Lit(lamps, L.KioskLocal) && Lit(lamps, L.ArrivalLocal) && Lit(lamps, spot0 - L.Centre) && Lit(lamps, spotLast - L.Centre)
                && Lit(lamps, new Vector3(-100f, 0f, 0f)) && Lit(lamps, L.PumpALocal) && Lit(lamps, L.ChargerLocal) && Lit(lamps, L.GarageCounterLocal);
            SelfTests.Check(lotLit, "lamps: the kiosk, arrival, bays, pumps, charger and garage are lit");

            float half = L.TrackWidth * 0.5f;
            bool clear = true;
            string problem = string.Empty;
            for (int i = 0; i < lamps.Count && clear; i++)
            {
                Vector3 p = lamps[i].pole;
                if (float.IsNaN(p.x))
                {
                    continue;
                }
                float fromTrack = DistanceToCentreline(p);
                bool inBay = p.x > L.SpotFirstX - L.SpotSpacing && p.x < L.SpotFirstX + L.SpotsPerRow * L.SpotSpacing
                    && Mathf.Abs(p.z) > L.SpotRowZ - 4f && Mathf.Abs(p.z) < L.SpotRowZ + 4f;
                bool inGateWay = p.x > L.PadGateMaxLocal.x && p.x < L.ArrivalLocal.x && Mathf.Abs(p.z) < 8f;
                bool outside = Mathf.Abs(p.x) > L.GroundHalfX - 1f || Mathf.Abs(p.z) > L.GroundHalfZ - 1f;
                if (fromTrack < half + 1.5f || inBay || inGateWay || outside)
                {
                    clear = false;
                    problem = " (pole at " + p.ToString("F0") + ")";
                }
            }
            SelfTests.Check(clear, "lamps: no pole on the track, in a bay, in the way from the gate or outside the walls" + problem);
        }

        private static bool Lit(List<VehicleTestAreaLamps.Lamp> lamps, Vector3 local)
        {
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 d = lamps[i].pool - local;
                d.y = 0f;
                if (d.magnitude <= lamps[i].poolRadius * LitFraction)
                {
                    return true;
                }
            }
            return false;
        }

        private static List<Vector3> Centreline(float step)
        {
            List<Vector3> points = new List<Vector3>();
            for (float x = -L.TrackStraightHalf; x <= L.TrackStraightHalf; x += step)
            {
                points.Add(new Vector3(x, 0f, L.TrackRadius));
                points.Add(new Vector3(x, 0f, -L.TrackRadius));
            }
            float arc = step / L.TrackRadius;
            for (float a = -Mathf.PI * 0.5f; a <= Mathf.PI * 0.5f; a += arc)
            {
                points.Add(new Vector3(L.TrackStraightHalf + Mathf.Cos(a) * L.TrackRadius, 0f, Mathf.Sin(a) * L.TrackRadius));
                points.Add(new Vector3(-L.TrackStraightHalf - Mathf.Cos(a) * L.TrackRadius, 0f, Mathf.Sin(a) * L.TrackRadius));
            }
            return points;
        }

        private static float DistanceToCentreline(Vector3 p)
        {
            float x = Mathf.Clamp(p.x, -L.TrackStraightHalf, L.TrackStraightHalf);
            if (Mathf.Abs(p.x) <= L.TrackStraightHalf)
            {
                return Mathf.Abs(Mathf.Abs(p.z) - L.TrackRadius);
            }
            Vector3 centre = new Vector3(x, 0f, 0f);
            return Mathf.Abs(Vector3.Distance(new Vector3(p.x, 0f, p.z), centre) - L.TrackRadius);
        }
    }
}
