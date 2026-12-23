using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using CityGame.Core.EditorTools;
using CityGame.World.Coast;
using CityGame.World.Expansion;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>The coast: old numbers of buildings stay, no holes, a closed end of the world, roads and parking places on dry ground, safe places and waves.</summary>
    public static class SelfTestsCoast
    {
        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "coast: " + what);
        }

        public static void Run()
        {
            Order();
            Waves();
            CityExpansion expansion = Object.FindFirstObjectByType<CityExpansion>();
            bool mine = expansion.Generated == null;
            if (mine)
            {
                expansion.Build(true);
            }
            Physics.SyncTransforms();
            Ground();
            Limits();
            Roads();
            Spots();
            Water();
            Safe();
        }

        /// <summary>
        /// Rented shops and apartments are stored by the number of the building. The fingerprint is of the 437 buildings of build 9; when it changes on
        /// purpose, only because something was added at the end, the count here stays 437.
        /// </summary>
        private static void Order()
        {
            const int count = 437;
            IslandBuilding[] all = IslandData.Current.buildings;
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < count && i < all.Length; i++)
            {
                IslandBuilding b = all[i];
                text.Append(b.kind).Append('|').Append(b.street).Append('|').Append(b.number).Append('|').Append(Mathf.RoundToInt(b.x * 10f)).Append('|').Append(Mathf.RoundToInt(b.z * 10f)).Append(';');
            }
            using (MD5 md5 = MD5.Create())
            {
                string print = System.BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-", string.Empty);
                Check(all.Length >= count && print == Print, "the buildings that stored data points at keep their number (" + all.Length + ", " + print + ")");
            }
        }

        private const string Print = "BE91AB54E358379D3DDD7DD804139B6A";

        private static void Waves()
        {
            float most = 0f;
            float jump = 0f;
            SeaWaves.Set(SeaWaves.Storm);
            for (float t = 0f; t < 20f; t += 0.5f)
            {
                most = Mathf.Max(most, Mathf.Abs(SeaWaves.At(500f, -740f, t)));
            }
            for (float x = -500f; x < 1200f; x += 170f)
            {
                jump = Mathf.Max(jump, Mathf.Abs(SeaWaves.At(x, -760f, 0f) - SeaWaves.At(x, -760f, 1000f)));
            }
            Check(most > 0.3f && most <= SeaWaves.Storm, "a storm makes waves of " + most.ToString("0.00") + " m, never more than their height");
            Check(jump < 0.01f, "the clock of the waves starts again without a jump (" + jump.ToString("0.000") + ")");
            Check(SeaWaves.At(0f, 0f, 3f) == 0f && SeaWaves.At(-156f, 50f, 3f) == 0f, "canals stay flat");
            Check(SeaWaves.HeightFor(false, 0f) < SeaWaves.HeightFor(true, 0f) && SeaWaves.HeightFor(true, 0f) < SeaWaves.HeightFor(true, 1f), "waves follow the weather");
            SeaWaves.Set(SeaWaves.Calm);
        }

        private static bool Down(float x, float z, out RaycastHit hit)
        {
            return Physics.Raycast(new Vector3(x, 50f, z), Vector3.down, out hit, 70f, ~0, QueryTriggerInteraction.Ignore);
        }

        private static void Ground()
        {
            int samples = 0;
            int holes = 0;
            int wrong = 0;
            int land = 0;
            string first = string.Empty;
            Rect r = CoastData.Limits;
            for (float x = r.xMin + 3.1f; x < r.xMax; x += 7f)
            {
                for (float z = r.yMin + 2.3f; z < r.yMax; z += 7f)
                {
                    samples++;
                    if (!Down(x, z, out RaycastHit hit))
                    {
                        holes++;
                        first = " first at " + x + ", " + z;
                    }
                    else if (!CoastData.IsOld(x, z) && hit.collider.name.StartsWith("Grass_Coast") && Mathf.Abs(hit.point.y - CoastData.Current.HeightAt(x, z)) > 0.03f)
                    {
                        wrong++;
                        first = " height at " + x + ", " + z;
                    }
                    land += CoastData.OnLand(x, z) ? 49 : 0;
                }
            }
            Check(holes == 0 && wrong == 0, "no holes, and the ground is where the data says (" + holes + " and " + wrong + " of " + samples + ")" + first);
            Check(land > 300000, "there are " + land + " square metres of new land");
            // The seam between the old and the new land, stepped over from both sides.
            string step = string.Empty;
            foreach (Vector2 p in new[] { new Vector2(-162f, -250f), new Vector2(100f, -365f), new Vector2(620f, -365f), new Vector2(900f, -365f), new Vector2(1020f, -300f), new Vector2(450f, 105f), new Vector2(640f, 105f), new Vector2(1020f, -36f) })
            {
                Vector2 side = Mathf.Abs(p.x + 162f) < 1f || Mathf.Abs(p.x - 1020f) < 1f ? Vector2.right : Vector2.up;
                bool both = Down(p.x + side.x * 0.8f, p.y + side.y * 0.8f, out RaycastHit a) & Down(p.x - side.x * 0.8f, p.y - side.y * 0.8f, out RaycastHit b);
                step += both && Mathf.Abs(a.point.y - b.point.y) < 0.2f ? string.Empty : " at " + p + " (" + a.point.y.ToString("0.00") + ", " + b.point.y.ToString("0.00") + ")";
            }
            Check(step.Length == 0, "people and cars go from the old to the new land without a step" + step);
        }

        private static void Limits()
        {
            Rect r = CoastData.Limits;
            int open = 0;
            for (float t = 0.02f; t < 1f; t += 0.04f)
            {
                float x = Mathf.Lerp(r.xMin, r.xMax, t);
                float z = Mathf.Lerp(r.yMin, r.yMax, t);
                open += Physics.Raycast(new Vector3(x, 0f, r.yMin + 5f), Vector3.back, 8f) ? 0 : 1;
                open += Physics.Raycast(new Vector3(x, 0f, r.yMax - 5f), Vector3.forward, 8f) ? 0 : 1;
                open += Physics.Raycast(new Vector3(r.xMin + 5f, 0f, z), Vector3.left, 8f) ? 0 : 1;
                open += Physics.Raycast(new Vector3(r.xMax - 5f, 0f, z), Vector3.right, 8f) ? 0 : 1;
            }
            Check(open == 0, "the end of the world is closed (" + open + " open)");
            // The way of a boat from the main canal through the river mouth to the open sea, and of the ferry to its quay.
            bool river = !Physics.SphereCast(new Vector3(-130f, 0.6f, 0f), 0.7f, Vector3.left, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore);
            Check(river, "a boat gets from the canal to the sea" + (river ? string.Empty : ", but not past " + hit.collider.name));
            bool ferry = true;
            for (float z = 110f; z < 300f; z += 10f)
            {
                ferry &= CoastData.SeaDepth(Harbour.FerryX - 7f, z) > 1f && CoastData.SeaDepth(Harbour.FerryX + 7f, z) > 1f && CoastData.SeaDepth(1024f, z) > 0.8f && CoastData.SeaDepth(1042f, z) > 0.8f;
            }
            Check(ferry, "the ferry and the cargo ship still have water all the way");
        }

        private static void Roads()
        {
            string bad = string.Empty;
            int points = 0;
            foreach (StreetLine s in IslandData.Current.streets)
            {
                for (int i = 0; s.coast && i + 1 < s.points.Length; i += 2)
                {
                    points++;
                    Vector2 at = new Vector2(s.points[i], s.points[i + 1]);
                    if (!Down(at.x, at.y, out RaycastHit hit) || hit.point.y < -0.01f || hit.point.y > 0.2f || !MapLayout.InPlayArea(new Vector3(at.x, 0f, at.y)))
                    {
                        bad += " " + s.name + " at " + at + (hit.collider != null ? " (" + hit.collider.name + " " + hit.point.y.ToString("0.00") + ")" : string.Empty);
                    }
                }
            }
            Check(bad.Length == 0 && points > 200, "the new roads lie on dry, flat and free ground (" + points + " places)" + bad);
            float[] t = CoastData.Current.track;
            bad = string.Empty;
            for (int i = 0; i + 1 < t.Length; i += 2)
            {
                for (float side = -14f; side <= 14f; side += 7f)
                {
                    Vector2 r = CoastPart.Right(t, i / 2, true) * side;
                    bad += Mathf.Abs(CoastData.Current.HeightAt(t[i] + r.x, t[i + 1] + r.y)) < 0.06f ? string.Empty : " " + t[i] + "," + t[i + 1];
                }
            }
            Check(bad.Length == 0, "the racetrack and its edges are flat" + bad);
            string trees = string.Empty;
            float[] trunk = IslandData.Current.trees;
            for (int i = 0; i + 3 <= trunk.Length; i += 3)
            {
                Vector2 p = new Vector2(trunk[i], trunk[i + 1]);
                for (int k = 0; k + 1 < t.Length; k += 2)
                {
                    trees += (new Vector2(t[k], t[k + 1]) - p).sqrMagnitude < 11f * 11f ? " " + p : string.Empty;
                }
            }
            Check(trees.Length == 0, "no tree beside the racetrack" + trees);
        }

        private static void Spots()
        {
            foreach (string name in new[] { "Land kept for an airport (west)", "Land kept for an airport (east)", "Land kept for council buildings" })
            {
                NamedPlace place = System.Array.Find(IslandData.Current.places, p => p.name == name);
                bool empty = place != null;
                foreach (IslandBuilding b in IslandData.Current.buildings)
                {
                    empty &= place == null || Mathf.Abs(b.x - place.x) > 30f || Mathf.Abs(b.z - place.z) > 14f;
                }
                Check(empty, name + " is still empty");
            }
        }

        private static void Water()
        {
            float[] d = CoastData.Current.docks;
            string bad = string.Empty;
            for (int i = 0; i + 5 <= d.Length; i += 5)
            {
                float need = d[i + 3] > 10f ? 0.85f : 0.55f;
                bad += CoastData.SeaDepth(d[i], d[i + 1]) >= need ? string.Empty : " " + d[i] + ", " + d[i + 1];
            }
            Check(bad.Length == 0 && d.Length / 5 >= 36, "all " + d.Length / 5 + " places for boats have enough water" + bad);
        }

        private static void Safe()
        {
            bool dry = SafeSpots.ForThing(new Vector3(20f, -1.9f, 0f), out Vector3 a) && a.y > -0.1f && (a - new Vector3(20f, 0f, 0f)).magnitude < 12f;
            bool sea = SafeSpots.ForThing(new Vector3(-250f, -3f, 5f), out Vector3 b) && b.y > -0.4f && MapLayout.InPlayArea(b);
            Check(dry && sea, "a thing in a canal or the sea comes ashore near where it was: " + a + " " + b);
            bool car = SafeSpots.ForCar(new Vector3(-250f, -3f, -10f), p => false, out Vector3 spot, out _) && Mathf.Abs(spot.z + 53f) < 2f;
            HashSet<Vector3> used = new HashSet<Vector3> { spot };
            car &= SafeSpots.ForCar(new Vector3(-250f, -3f, -10f), p => used.Contains(p), out Vector3 other, out _) && other != spot;
            Check(car, "a car in the sea gets the nearest free parking place: " + spot + ", the next one " + other);
            Net.SavedPosition saved = new Net.SavedPosition { exists = true, x = -240f, y = -3f, z = 0f };
            bool person = Network.SpawnRules.TryUse(saved, out Vector3 at, out _) && at.y > -0.4f && (at - new Vector3(-240f, 0f, 0f)).magnitude < 60f;
            saved = new Net.SavedPosition { exists = true, x = -7f, y = 0.2f, z = 9f };
            bool stays = Network.SpawnRules.TryUse(saved, out Vector3 same, out _) && same == new Vector3(-7f, 0.2f, 9f);
            Check(person && stays, "somebody stored in the sea wakes up on the shore (" + at + "), somebody on dry land where they were");
        }
    }
}
