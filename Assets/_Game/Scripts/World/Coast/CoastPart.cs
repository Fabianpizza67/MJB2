using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Coast
{
    /// <summary>
    /// The solid part of the coast: ground and sea bed to walk, drive and sail over, the grass, the roads and car parks on it, the piers, and the invisible
    /// end of the world out at sea. Built once at load on the server and every client; the beaches and the water you see come from CoastWorld.
    /// </summary>
    public static class CoastPart
    {
        /// <summary>Squares of the height map in one piece.</summary>
        public const int Cells = 20;

        /// <summary>Ground with less sand than this is drawn as grass.</summary>
        public const float Grass = 0.12f;
        private const float RoadLift = 0.02f;

        public static void Build(Transform root, CityPalette p)
        {
            Transform coast = PropKit.Group(root, "Coast");
            Ground(PropKit.Group(coast, "Grass_Coast"), p);
            Transform roads = PropKit.Group(coast, "Roads");
            Roads(roads, p);
            Pads(roads, p);
            Boats.BoatPlaces.Build(PropKit.Group(coast, "BoatPlaces"), p);
            Farms.Scene.PolderScenery.Solids(PropKit.Group(coast, "PolderMill"), p);
            Bikes.BikePlaces.Build(PropKit.Group(coast, "BikePlaces"), p);
            Companies.Scene.MarketScene.Solids(PropKit.Group(coast, "Market"), p);
            Transit.BusPlaces.Build(PropKit.Group(coast, "BusPlaces"), p);
            Races.RacePlaces.Build(PropKit.Group(coast, "Racetrack"), p);
            Piers(PropKit.Group(coast, "Piers"), p);
            Limits(PropKit.Group(coast, "Limits"));
        }

        /// <summary>True when nothing of this square is drawn: it lies on the old ground.</summary>
        public static bool Skips(CoastData d, int i, int k)
        {
            return CoastData.IsOld((d.xs[i] + d.xs[i + 1]) * 0.5f, (d.zs[k] + d.zs[k + 1]) * 0.5f);
        }

        public static bool IsGrass(CoastData d, int i, int k)
        {
            return d.Sand(i, k) < Grass && d.Sand(i + 1, k) < Grass && d.Sand(i, k + 1) < Grass && d.Sand(i + 1, k + 1) < Grass && d.Height(i, k) > MapLayout.WaterLevel;
        }

        private static void Ground(Transform parent, CityPalette p)
        {
            CoastData d = CoastData.Current;
            Material grass = p.Get("Ground_GreyGreen");
            for (int k = 0; k < d.Rows - 1; k += Cells)
            {
                for (int i = 0; i < d.Columns - 1; i += Cells)
                {
                    Mesh solid = Patch(d, i, k, false);
                    if (solid != null)
                    {
                        GameObject go = new GameObject("Grass_Coast_" + i + "_" + k);
                        go.transform.SetParent(parent, false);
                        go.AddComponent<MeshCollider>().sharedMesh = solid;
                    }
                    Mesh green = Core.HeadlessMode.Active ? null : Patch(d, i, k, true);
                    if (green != null)
                    {
                        Seen(parent, "Green", green, grass);
                    }
                }
            }
            PropKit.Block(parent, "SeaBed", CoastData.Limits.xMin - 20f, CoastData.Limits.xMax + 20f, CoastData.Deep - 1f, CoastData.Deep, CoastData.Limits.yMin - 20f, CoastData.Limits.yMax + 20f, grass)
                .GetComponent<MeshRenderer>().enabled = false;
        }

        private static void Seen(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public static Vector3 NormalAt(CoastData d, int i, int k)
        {
            int i0 = Mathf.Max(0, i - 1);
            int i1 = Mathf.Min(d.Columns - 1, i + 1);
            int k0 = Mathf.Max(0, k - 1);
            int k1 = Mathf.Min(d.Rows - 1, k + 1);
            return new Vector3((d.Height(i0, k) - d.Height(i1, k)) / (d.xs[i1] - d.xs[i0]), 1f, (d.Height(i, k0) - d.Height(i, k1)) / (d.zs[k1] - d.zs[k0])).normalized;
        }

        /// <summary>One piece of the ground, or only the grass of it. Null when there is nothing in it.</summary>
        private static Mesh Patch(CoastData d, int i0, int k0, bool onlyGrass)
        {
            int i1 = Mathf.Min(d.Columns - 1, i0 + Cells);
            int k1 = Mathf.Min(d.Rows - 1, k0 + Cells);
            int wide = i1 - i0 + 1;
            List<int> t = new List<int>();
            for (int k = k0; k < k1; k++)
            {
                for (int i = i0; i < i1; i++)
                {
                    bool deep = d.Height(i, k) <= CoastData.Deep && d.Height(i + 1, k) <= CoastData.Deep && d.Height(i, k + 1) <= CoastData.Deep && d.Height(i + 1, k + 1) <= CoastData.Deep;
                    if (Skips(d, i, k) || deep || onlyGrass && !IsGrass(d, i, k))
                    {
                        continue;
                    }
                    int a = (k - k0) * wide + i - i0;
                    t.Add(a); t.Add(a + wide + 1); t.Add(a + 1);
                    t.Add(a); t.Add(a + wide); t.Add(a + wide + 1);
                }
            }
            if (t.Count == 0)
            {
                return null;
            }
            Vector3[] v = new Vector3[wide * (k1 - k0 + 1)];
            Vector3[] n = new Vector3[v.Length];
            for (int k = k0; k <= k1; k++)
            {
                for (int i = i0; i <= i1; i++)
                {
                    int a = (k - k0) * wide + i - i0;
                    v[a] = new Vector3(d.xs[i], d.Height(i, k), d.zs[k]);
                    n[a] = NormalAt(d, i, k);
                }
            }
            Mesh mesh = new Mesh { name = "CoastPatch" };
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = new Vector2[v.Length];
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Roads(Transform parent, CityPalette p)
        {
            Material asphalt = p.Get("Asphalt");
            Material path = p.Get("Paving_Park");
            Material paint = p.Get("Road_Paint");
            StreetLine[] all = IslandData.Current.streets;
            for (int i = 0; i < all.Length; i++)
            {
                if (!all[i].coast)
                {
                    continue;
                }
                bool road = all[i].kind == "road";
                Ribbon(parent, road ? "Road_" + all[i].name : "Paving_" + all[i].name, all[i].points, all[i].width, road ? RoadLift : 0.04f, road ? asphalt : path, false, true);
                if (road && !Core.HeadlessMode.Active)
                {
                    Dashes(parent, all[i].points, paint);
                }
            }
        }

        private static Vector2 At(float[] line, int i, bool closed)
        {
            int n = line.Length / 2;
            i = closed ? (i % n + n) % n : Mathf.Clamp(i, 0, n - 1);
            return new Vector2(line[i * 2], line[i * 2 + 1]);
        }

        /// <summary>To the right of a line, seen along it.</summary>
        public static Vector2 Right(float[] line, int i, bool closed)
        {
            Vector2 along = (At(line, i + 1, closed) - At(line, i - 1, closed)).normalized;
            return new Vector2(along.y, -along.x);
        }

        /// <summary>A flat band along a line of points, in pieces of about 40 m, from <paramref name="from"/> to <paramref name="to"/> metres right of its middle.</summary>
        public static void Band(Transform parent, string name, float[] line, float from, float to, float lift, Material material, bool closed, bool solid, int every = 8)
        {
            int count = closed ? line.Length / 2 : line.Length / 2 - 1;
            for (int start = 0; start < count; start += every)
            {
                int end = Mathf.Min(count, start + every);
                Vector3[] v = new Vector3[(end - start + 1) * 2];
                Vector3[] n = new Vector3[v.Length];
                int[] t = new int[(end - start) * 6];
                for (int i = start; i <= end; i++)
                {
                    Vector2 c = At(line, i, closed);
                    Vector2 r = Right(line, i, closed);
                    int a = (i - start) * 2;
                    v[a] = OnGround(c + r * from, lift);
                    v[a + 1] = OnGround(c + r * to, lift);
                    n[a] = n[a + 1] = Vector3.up;
                    if (i < end)
                    {
                        int q = (i - start) * 6;
                        t[q] = a; t[q + 1] = a + 2; t[q + 2] = a + 1;
                        t[q + 3] = a + 1; t[q + 4] = a + 2; t[q + 5] = a + 3;
                    }
                }
                Mesh mesh = new Mesh { name = name };
                mesh.vertices = v;
                mesh.normals = n;
                mesh.uv = new Vector2[v.Length];
                mesh.triangles = t;
                mesh.RecalculateBounds();
                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                if (solid)
                {
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
        }

        public static void Ribbon(Transform parent, string name, float[] line, float width, float lift, Material material, bool closed, bool solid)
        {
            Band(parent, name, line, -width * 0.5f, width * 0.5f, lift, material, closed, solid);
        }

        private static Vector3 OnGround(Vector2 at, float lift)
        {
            float ground = CoastData.IsOld(at.x, at.y) ? 0f : Mathf.Max(0f, CoastData.Current.HeightAt(at.x, at.y));
            return new Vector3(at.x, ground + lift, at.y);
        }

        private static void Dashes(Transform parent, float[] line, Material paint)
        {
            for (int i = 1; i < line.Length / 2 - 1; i++)
            {
                Vector2 a = At(line, i, false);
                Vector2 along = (At(line, i + 1, false) - a).normalized;
                float[] piece = { a.x, a.y, a.x + along.x * 3f, a.y + along.y * 3f };
                Ribbon(parent, "Dash", piece, 0.12f, RoadLift + 0.008f, paint, false, false);
            }
        }

        private static void Pads(Transform parent, CityPalette p)
        {
            float[] pads = CoastData.Current.pads;
            for (int i = 0; i + 5 <= pads.Length; i += 5)
            {
                bool asphalt = (GroundKind)(int)pads[i] == GroundKind.Road;
                PropKit.Block(parent, asphalt ? "Plain_CarPark" : "Paving_Quay", pads[i + 1], pads[i + 2], -0.3f, asphalt ? 0.03f : 0.05f, pads[i + 3], pads[i + 4], p.Get(asphalt ? "Asphalt" : "Slab_Concrete"));
            }
        }

        private static void Piers(Transform parent, CityPalette p)
        {
            Material wood = p.Get("Wood_Bench");
            Material post = p.Get("Boat_Wood");
            float[] piers = CoastData.Current.piers;
            for (int i = 0; i + 3 <= piers.Length; i += 3)
            {
                float x0 = piers[i];
                float x1 = piers[i + 1];
                float z = piers[i + 2];
                PropKit.Block(parent, "Pier_Wood", x0, x1, -0.1f, 0.1f, z - 1.2f, z + 1.2f, wood);
                for (float x = x0 + 4f; x < x1; x += 8f)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        PropKit.Block(parent, "Post_Wood", x - 0.12f, x + 0.12f, CoastData.Deep, 0.9f, z + s * 1.2f - 0.12f, z + s * 1.2f + 0.12f, post);
                    }
                }
                // A ladder at the end, for swimmers.
                for (float y = -1.6f; y < 0.1f; y += 0.3f)
                {
                    PropKit.Block(parent, "Ladder_Wood", x1, x1 + 0.3f, y, y + 0.06f, z - 0.4f, z + 0.4f, post, false);
                }
            }
        }

        private static void Limits(Transform parent)
        {
            Rect r = CoastData.Limits;
            const float height = 80f;
            const float middle = 30f;
            BuildingKit.Blocker(parent, "WorldLimit", new Vector3(r.xMin - 1f, middle, r.center.y), new Vector3(2f, height, r.height + 4f), Quaternion.identity);
            BuildingKit.Blocker(parent, "WorldLimit", new Vector3(r.xMax + 1f, middle, r.center.y), new Vector3(2f, height, r.height + 4f), Quaternion.identity);
            BuildingKit.Blocker(parent, "WorldLimit", new Vector3(r.center.x, middle, r.yMin - 1f), new Vector3(r.width + 4f, height, 2f), Quaternion.identity);
            BuildingKit.Blocker(parent, "WorldLimit", new Vector3(r.center.x, middle, r.yMax + 1f), new Vector3(r.width + 4f, height, 2f), Quaternion.identity);
        }
    }
}
