using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;
using UnityEngine.Rendering;
using GraphicsSettings = CityGame.Settings.GraphicsSettings;

namespace CityGame.Freight.Scene
{
    /// <summary>
    /// The crates on the ground, on every computer with a picture. A street can have hundreds, so they are not things of their own: all crates in a square of
    /// some metres are one shape in one material, simpler when it is far away, and only the few within reach can be pointed at.
    /// </summary>
    public sealed class CrateScene : MonoBehaviour
    {
        /// <summary>The side of a square that is drawn at once.</summary>
        public const float TileMetres = 16f;
        private const float PlainFrom = 34f;
        private const float PlainBack = 30f;
        private const float ReachMetres = 4.2f;
        private const int Reachable = 24;

        private struct Spot
        {
            public long cell;
            public Vector3 at;
            public float yaw;
            public bool flat;
            public long tile;
        }

        private sealed class Tile
        {
            public readonly List<long> crates = new List<long>();
            public GameObject go;
            public MeshRenderer look;
            public Mesh mesh;
            public Vector3 middle;
            public bool plain;
            public bool dirty = true;
        }

        private static readonly Dictionary<long, Spot> Shown = new Dictionary<long, Spot>();
        private static readonly Dictionary<long, Tile> Tiles = new Dictionary<long, Tile>();
        private static readonly List<long> Left = new List<long>();
        private static CrateScene runner;

        private readonly CrateUse[] uses = new CrateUse[Reachable];
        private readonly List<KeyValuePair<long, float>> close = new List<KeyValuePair<long, float>>();
        private float look;
        private float reach;

        public static int Count => Shown.Count;

        /// <summary>A crate stands here now, also when it stood somewhere else.</summary>
        public static void Set(long id, long cell, Vector3 at, float yaw, bool flat)
        {
            Ensure();
            long tile = ((long)Mathf.FloorToInt(at.x / TileMetres) << 32) ^ (uint)Mathf.FloorToInt(at.z / TileMetres);
            if (Shown.TryGetValue(id, out Spot before))
            {
                Forget(id, before.tile, before.tile != tile);
            }
            Shown[id] = new Spot { cell = cell, at = at, yaw = yaw, flat = flat, tile = tile };
            if (!Tiles.TryGetValue(tile, out Tile t))
            {
                Tiles.Add(tile, t = new Tile { middle = new Vector3((Mathf.Floor(at.x / TileMetres) + 0.5f) * TileMetres, at.y, (Mathf.Floor(at.z / TileMetres) + 0.5f) * TileMetres) });
            }
            if (!t.crates.Contains(id))
            {
                t.crates.Add(id);
            }
            t.dirty = true;
            runner.reach = 0f;
        }

        /// <summary>The crates that stand in a room, in the space of its building.</summary>
        public static void Inside(HomeSpot spot, List<StandingCrate> into)
        {
            into.Clear();
            foreach (Spot s in Shown.Values)
            {
                if ((s.at - spot.building.Origin).sqrMagnitude < 3600f && HomeBook.Inside(spot, s.at + Vector3.up * 0.1f))
                {
                    into.Add(FreightWorld.Standing(spot, s.at, s.yaw, s.flat));
                }
            }
        }

        public static void Remove(long id)
        {
            if (Shown.TryGetValue(id, out Spot s))
            {
                Shown.Remove(id);
                Forget(id, s.tile, true);
            }
        }

        private static void Forget(long id, long tile, bool gone)
        {
            if (Tiles.TryGetValue(tile, out Tile t))
            {
                t.dirty = true;
                if (gone)
                {
                    t.crates.Remove(id);
                }
            }
            if (runner != null)
            {
                runner.reach = 0f;
            }
        }

        /// <summary>The player went away from this square of the map.</summary>
        public static void RemoveCell(long cell)
        {
            Left.Clear();
            foreach (KeyValuePair<long, Spot> pair in Shown)
            {
                if (pair.Value.cell == cell)
                {
                    Left.Add(pair.Key);
                }
            }
            for (int i = 0; i < Left.Count; i++)
            {
                Remove(Left[i]);
            }
        }

        public static void Clear()
        {
            foreach (Tile t in Tiles.Values)
            {
                Drop(t);
            }
            Tiles.Clear();
            Shown.Clear();
            if (runner != null)
            {
                Destroy(runner.gameObject);
                runner = null;
            }
        }

        private static void Drop(Tile t)
        {
            if (t.go != null)
            {
                Destroy(t.go);
            }
            if (t.mesh != null)
            {
                Destroy(t.mesh);
            }
        }

        private static void Ensure()
        {
            if (runner == null)
            {
                runner = new GameObject("Crates").AddComponent<CrateScene>();
            }
        }

        private void Awake()
        {
            for (int i = 0; i < uses.Length; i++)
            {
                uses[i] = CrateUse.Make(transform);
            }
        }

        /// <summary>Crates further away than this are not drawn.</summary>
        private static float Far => Mathf.Clamp(GraphicsSettings.Instance != null ? GraphicsSettings.Instance.ViewDistance * 0.5f : 150f, 70f, 220f);

        private void LateUpdate()
        {
            Camera eye = Camera.main;
            if (eye == null)
            {
                return;
            }
            Vector3 here = eye.transform.position;
            look -= Time.deltaTime;
            if (look <= 0f)
            {
                look = 0.2f;
                Draw(here);
            }
            reach -= Time.deltaTime;
            if (reach <= 0f)
            {
                reach = 0.25f;
                Reach(here);
            }
        }

        private static readonly List<long> Empty = new List<long>();

        /// <summary>At most two shapes are made at a time, the closest ones first.</summary>
        private void Draw(Vector3 here)
        {
            float far = Far;
            Empty.Clear();
            for (int made = 0; made < 2; made++)
            {
                Tile next = null;
                float nearest = float.MaxValue;
                foreach (KeyValuePair<long, Tile> pair in Tiles)
                {
                    Tile t = pair.Value;
                    if (t.crates.Count == 0)
                    {
                        if (made == 0)
                        {
                            Empty.Add(pair.Key);
                        }
                        continue;
                    }
                    float away = new Vector2(t.middle.x - here.x, t.middle.z - here.z).magnitude;
                    bool plain = away > (t.plain ? PlainBack : PlainFrom);
                    if (t.look != null && t.look.enabled != away < far)
                    {
                        t.look.enabled = away < far;
                    }
                    if (away < far && (t.dirty || plain != t.plain) && away < nearest)
                    {
                        nearest = away;
                        next = t;
                    }
                }
                if (next == null)
                {
                    break;
                }
                Build(next, nearest > (next.plain ? PlainBack : PlainFrom));
            }
            for (int i = 0; i < Empty.Count; i++)
            {
                Drop(Tiles[Empty[i]]);
                Tiles.Remove(Empty[i]);
            }
        }

        private void Build(Tile t, bool plain)
        {
            t.dirty = false;
            t.plain = plain;
            CombineInstance[] parts = new CombineInstance[t.crates.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                Spot s = Shown[t.crates[i]];
                parts[i].mesh = CrateShapes.Of(s.flat, plain);
                parts[i].transform = Matrix4x4.TRS(s.at - t.middle, Quaternion.Euler(0f, s.yaw, 0f), Vector3.one);
            }
            if (t.go == null)
            {
                t.go = new GameObject("Crates");
                t.go.transform.SetParent(transform, false);
                t.go.transform.position = t.middle;
                t.mesh = new Mesh { name = "Crates", hideFlags = HideFlags.HideAndDontSave };
                t.go.AddComponent<MeshFilter>().sharedMesh = t.mesh;
                t.look = t.go.AddComponent<MeshRenderer>();
                t.look.sharedMaterial = CharacterMeshCache.WorldMaterial;
                t.look.shadowCastingMode = ShadowCastingMode.Off;
            }
            t.mesh.Clear();
            t.mesh.indexFormat = parts.Length > 400 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            t.mesh.CombineMeshes(parts, true, true, false);
        }

        private static int Nearer(KeyValuePair<long, float> a, KeyValuePair<long, float> b)
        {
            return a.Value.CompareTo(b.Value);
        }

        private static readonly System.Comparison<KeyValuePair<long, float>> ByDistance = Nearer;

        /// <summary>Only what is within arm's length can be pointed at.</summary>
        private void Reach(Vector3 here)
        {
            close.Clear();
            int x = Mathf.FloorToInt(here.x / TileMetres);
            int z = Mathf.FloorToInt(here.z / TileMetres);
            for (int i = -1; i <= 1; i++)
            {
                for (int k = -1; k <= 1; k++)
                {
                    if (!Tiles.TryGetValue(((long)(x + i) << 32) ^ (uint)(z + k), out Tile t))
                    {
                        continue;
                    }
                    for (int n = 0; n < t.crates.Count; n++)
                    {
                        float away = (Shown[t.crates[n]].at - here).sqrMagnitude;
                        if (away < ReachMetres * ReachMetres)
                        {
                            close.Add(new KeyValuePair<long, float>(t.crates[n], away));
                        }
                    }
                }
            }
            if (close.Count > uses.Length)
            {
                close.Sort(ByDistance);
            }
            for (int i = 0; i < uses.Length; i++)
            {
                if (i < close.Count)
                {
                    Spot s = Shown[close[i].Key];
                    uses[i].Set(close[i].Key, s.at, s.yaw, s.flat);
                }
                else
                {
                    uses[i].Off();
                }
            }
        }
    }
}
