using CityGame.Boats;
using CityGame.Life;
using CityGame.World;
using CityGame.World.Expansion;
using CityGame.World.Island;
using TMPro;
using UnityEngine;

namespace CityGame.Farms.Scene
{
    /// <summary>
    /// The polder as it is farmed now: what grows on the fifteen fields, their gates, the trees and animals, the ditches between them and the windmill.
    /// Each field is one mesh that is only made again when it looks different.
    /// </summary>
    public static class PolderScenery
    {
        private static readonly FieldLook[] Looks = new FieldLook[PolderPlan.Count];
        private static readonly GameObject[] Drawn = new GameObject[PolderPlan.Count];
        private static readonly bool[] Stale = new bool[PolderPlan.Count];
        private static readonly TextMeshPro[] Names = new TextMeshPro[PolderPlan.Count];
        private static GameObject root;

        /// <summary>The part of the windmill that is solid, on the server and every client.</summary>
        public static void Solids(Transform parent, CityPalette p)
        {
            Vector3 m = PolderPlan.Mill + new Vector3(0f, 0f, -4.2f);
            PropKit.Block(parent, "MillBase_Brick", m.x - 2.9f, m.x + 2.9f, 0f, 3.4f, m.z - 2.9f, m.z + 2.9f, p.Get("Stone_Quay"));
            PropKit.Block(parent, "MillTower_Wood", m.x - 2.2f, m.x + 2.2f, 3.4f, 9.4f, m.z - 2.2f, m.z + 2.2f, p.Get("Boat_Wood"));
            PropKit.Block(parent, "MillCap_Wood", m.x - 1.8f, m.x + 1.8f, 9.4f, 11.2f, m.z - 2.4f, m.z + 2.0f, p.Get("Wood_Bench"));
            PropKit.Block(parent, "MillDoor_Wood", m.x - 0.6f, m.x + 0.6f, 0f, 2.2f, m.z + 2.9f, m.z + 2.96f, p.Get("Trim_White"));
        }

        /// <summary>From the server: how a field looks.</summary>
        public static void Set(FieldLook look)
        {
            if (look.field < Looks.Length)
            {
                Stale[look.field] |= !Looks[look.field].Same(look) || Drawn[look.field] == null;
                Looks[look.field] = look;
            }
        }

        /// <summary>What this computer knows of a field.</summary>
        public static FieldLook LookOf(int field)
        {
            return Looks[field];
        }

        /// <summary>Called once a second on the computer of a player.</summary>
        public static void Make()
        {
            if (root == null)
            {
                root = new GameObject("Polder");
                Mill();
                Ditches();
                for (int i = 0; i < PolderPlan.Count; i++)
                {
                    Gate(i);
                    Stale[i] = true;
                }
            }
            int budget = 2;
            for (int i = 0; i < PolderPlan.Count && budget > 0; i++)
            {
                if (Stale[i])
                {
                    Stale[i] = false;
                    // An empty field is one plate; those go all at once.
                    budget -= Looks[i].low == 0UL && Looks[i].high == 0UL ? 0 : 1;
                    Draw(i);
                }
            }
        }

        private static void Use(Transform parent, string key, string prompt, Vector3 at, Vector3 size)
        {
            GameObject go = new GameObject(key);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            go.AddComponent<PageUse>().Set(key, prompt);
        }

        private static GameObject Seen(Transform parent, string name, CityMesh mesh, bool shadows)
        {
            return IslandWorld.MeshObject(parent, name, mesh.ToMesh(name), IslandWorld.Material, shadows);
        }

        // ---------------------------------------------------------------- what stands there

        private static void Gate(int field)
        {
            Vector3 at = PolderPlan.Sign(field);
            CityMesh m = new CityMesh();
            Color32 wood = new Color32(120, 88, 58, 0);
            Color32 board = new Color32(58, 92, 62, 0);
            m.Place(at, 0f);
            m.Box(new Vector3(-0.85f, 0f, -0.05f), new Vector3(-0.75f, 1.5f, 0.05f), wood);
            m.Box(new Vector3(0.75f, 0f, -0.05f), new Vector3(0.85f, 1.5f, 0.05f), wood);
            m.Box(new Vector3(-0.95f, 0.9f, 0.05f), new Vector3(0.95f, 1.5f, 0.1f), board);
            // Two crates beside it, where the harvest is loaded.
            m.Box(new Vector3(1.4f, 0f, -0.4f), new Vector3(2.3f, 0.6f, 0.3f), wood);
            m.Box(new Vector3(1.5f, 0.6f, -0.35f), new Vector3(2.2f, 1.1f, 0.25f), new Color32(142, 106, 70, 0));
            Seen(root.transform, "Gate " + (field + 1), m, true);
            Use(root.transform, "field:" + field, "E: " + PolderPlan.Name(field), at + new Vector3(0.6f, 0.9f, 0f), new Vector3(3.6f, 1.8f, 1.2f));
            Names[field] = WorldSign.Make(root.transform, PolderPlan.Name(field), at + new Vector3(0f, 1.2f, 0.13f), 0f, 0.2f);
        }

        private static void Ditches()
        {
            CityMesh m = new CityMesh();
            m.Place(Vector3.zero, 0f);
            Color32 bank = new Color32(92, 116, 62, 0);
            Color32 water = new Color32(66, 84, 88, 0);
            float[] west = { -112f, -89f, -66f, 3f, 26f };
            for (int i = 0; i < west.Length; i++)
            {
                for (int part = 0; part < 2; part++)
                {
                    float z0 = part == 0 ? -318f : -268f;
                    float x = west[i];
                    m.Box(new Vector3(x + 0.35f, 0f, z0), new Vector3(x + 2.65f, 0.035f, z0 + 40f), bank);
                    m.Box(new Vector3(x + 0.75f, 0f, z0 + 0.4f), new Vector3(x + 2.25f, 0.05f, z0 + 39.6f), water);
                }
            }
            Seen(root.transform, "Ditches", m, false);
        }

        private static void Mill()
        {
            Vector3 door = PolderPlan.Mill;
            CityMesh m = new CityMesh();
            Color32 wood = new Color32(96, 70, 46, 0);
            Color32 cloth = new Color32(226, 218, 200, 0);
            m.Place(Vector3.zero, 0f);
            for (int arm = 0; arm < 4; arm++)
            {
                bool up = arm % 2 == 0;
                float s = arm < 2 ? 1f : -1f;
                Vector3 a = up ? new Vector3(-0.12f, 0.2f * s, -0.08f) : new Vector3(0.2f * s, -0.12f, -0.08f);
                Vector3 b = up ? new Vector3(0.12f, 6.4f * s, 0.08f) : new Vector3(6.4f * s, 0.12f, 0.08f);
                m.Box(Vector3.Min(a, b), Vector3.Max(a, b), wood);
                Vector3 c = up ? new Vector3(0.12f * s, 1.4f * s, -0.03f) : new Vector3(1.4f * s, -0.12f * s, -0.03f);
                Vector3 d = up ? new Vector3(1.3f * s, 6.2f * s, 0.03f) : new Vector3(6.2f * s, -1.3f * s, 0.03f);
                m.Box(Vector3.Min(c, d), Vector3.Max(c, d), cloth);
            }
            GameObject sails = Seen(root.transform, "Mill sails", m, true);
            sails.transform.position = door + new Vector3(0f, 9.9f, -1.75f);
            sails.AddComponent<MillSails>();
            Use(root.transform, "windmill", "E: Windmill", door + new Vector3(0f, 1.1f, -1f), new Vector3(1.8f, 2.2f, 1.2f));
            WorldSign.Make(root.transform, "Windmill", door + new Vector3(0f, 2.7f, -1.2f), 0f, 0.35f);
        }

        // ---------------------------------------------------------------- the fields

        private static readonly Color32 Grass = new Color32(120, 150, 80, 0);
        private static readonly Color32 Stubble = new Color32(176, 154, 98, 0);

        private static void Draw(int field)
        {
            if (Drawn[field] != null)
            {
                foreach (MeshFilter old in Drawn[field].GetComponentsInChildren<MeshFilter>())
                {
                    if (old.GetComponent<FieldAnimal>() == null)
                    {
                        Object.Destroy(old.sharedMesh);
                    }
                }
                Object.Destroy(Drawn[field]);
            }
            FieldLook look = Looks[field];
            CropEntry crop = look.crop > 0 && look.crop <= Rules.crops.Length ? Rules.crops[look.crop - 1] : null;
            GameObject go = new GameObject(PolderPlan.Name(field));
            go.transform.SetParent(root.transform, false);
            Drawn[field] = go;
            string renter = look.renter.ToString();
            Names[field].text = PolderPlan.Name(field) + "\n<size=60%>" + (renter.Length > 0 ? renter : "for rent");
            CityMesh m = new CityMesh();
            Rect area = PolderPlan.Area(field);
            if (crop == null || crop.kind != "crop")
            {
                // Under trees and animals, and on a field that nobody ploughed, there is grass.
                Flat(m, area.xMin, area.xMax, area.yMin, area.yMax, Grass);
            }
            if (crop != null && crop.kind == "tree")
            {
                for (int t = 0; t < PolderPlan.Trees; t++)
                {
                    TreeAt(m, PolderPlan.Tree(field, t), look.step, look.step == 10 && look.Cell(t) == CellState.Sown, crop.id == "pear");
                    Use(go.transform, "tree:" + field + "." + t, "E: Tree", PolderPlan.Tree(field, t) + Vector3.up * 1.1f, new Vector3(1.6f, 2.2f, 1.6f));
                }
            }
            else if (crop == null || crop.kind == "crop")
            {
                for (int i = 0; i < PolderPlan.Cells; i++)
                {
                    Square(m, PolderPlan.Middle(field, i), look.Cell(i), look.step, crop, crop == null);
                }
            }
            if (!m.Empty)
            {
                Seen(go.transform, "Ground", m, crop != null && crop.kind == "tree");
            }
            for (int i = 0; crop != null && crop.kind == "animal" && i < look.animals; i++)
            {
                FieldAnimal.Make(go.transform, area, crop.id == "cow", field * 97 + i * 13);
            }
        }

        private static FarmRules Rules => rules ?? (rules = new FarmRules());
        private static FarmRules rules;

        private static void Flat(CityMesh m, float x0, float x1, float z0, float z1, Color32 colour)
        {
            m.Place(Vector3.zero, 0f);
            m.Box(new Vector3(x0, 0f, z0), new Vector3(x1, 0.03f, z1), colour);
        }

        private static void Square(CityMesh m, Vector3 at, CellState state, int step, CropEntry crop, bool grass)
        {
            const float h = PolderPlan.Square * 0.5f;
            float x0 = at.x - h;
            float x1 = at.x + h;
            float z0 = at.z - h;
            float z1 = at.z + h;
            switch (state)
            {
                case CellState.Rough:
                    if (!grass)
                    {
                        Flat(m, x0, x1, z0, z1, Grass);
                    }
                    break;
                case CellState.Picked:
                    m.Place(Vector3.zero, 0f);
                    m.Box(new Vector3(x0, 0f, z0), new Vector3(x1, 0.05f, z1), Stubble);
                    break;
                case CellState.Ploughed:
                    GroundBuilder.Cover(m, GroundKind.Soil, x0, x1, z0, z1);
                    break;
                default:
                    GroundBuilder.Cover(m, step < 4 ? GroundKind.Soil : crop != null && crop.id == "wheat" && step >= 8 ? GroundKind.Wheat : GroundKind.Greens, x0, x1, z0, z1);
                    if (step == 10 && crop != null && crop.id != "wheat")
                    {
                        Fruit(m, at, crop);
                    }
                    break;
            }
        }

        /// <summary>A few spots of colour between the leaves, so a ripe field is seen from the road.</summary>
        private static void Fruit(CityMesh m, Vector3 at, CropEntry crop)
        {
            ItemDef def = Items.Find(crop.item);
            if (def == null || !ColorUtility.TryParseHtmlString(def.colour, out Color colour))
            {
                return;
            }
            colour.a = 0f;
            m.Place(at, 0f);
            for (int i = 0; i < 4; i++)
            {
                float x = -1.4f + i * 0.9f;
                float z = (i * 7 % 4 - 1.5f) * 0.9f;
                m.Box(new Vector3(x, 0.36f, z), new Vector3(x + 0.16f, 0.5f, z + 0.16f), colour);
            }
        }

        private static void TreeAt(CityMesh m, Vector3 at, int step, bool fruit, bool pear)
        {
            m.Place(at, at.x * 31f + at.z * 17f);
            m.Post(Vector3.zero, 0.13f, 1.5f, new Color32(104, 78, 54, 0), 6, false);
            byte green = (byte)(118 + step * 3);
            Color32 leaves = new Color32(74, green, 52, 0);
            m.Box(new Vector3(-1.1f, 1.2f, -1.1f), new Vector3(1.1f, 2.5f, 1.1f), leaves);
            m.Box(new Vector3(-0.8f, 2.5f, -0.8f), new Vector3(0.8f, 3.2f, 0.8f), new Color32(84, (byte)(green + 8), 58, 0));
            for (int i = 0; fruit && i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(a) * 1.12f, 1.4f + i * 3 % 4 * 0.3f, Mathf.Cos(a) * 1.12f);
                p.x = Mathf.Clamp(p.x, -1.12f, 1.12f);
                m.Box(p - Vector3.one * 0.08f, p + Vector3.one * 0.08f, pear ? new Color32(190, 196, 84, 0) : new Color32(200, 58, 46, 0));
            }
        }
    }
}
