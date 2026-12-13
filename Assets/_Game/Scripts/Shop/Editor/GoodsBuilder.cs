using CityGame.World.EditorTools;
using UnityEditor;
using UnityEngine;

namespace CityGame.Shop.EditorTools
{
    /// <summary>
    /// City/Create Shop Goods: creates (or updates) the 8 goods, their shared materials and the catalog.
    /// No brand names: every good is a plain product type.
    /// </summary>
    public static class GoodsBuilder
    {
        public const string Folder = "Assets/_Game/Data/Goods";
        public const string CatalogPath = "Assets/_Game/Data/ItemCatalog.asset";

        private struct Spec
        {
            public string id;
            public string name;
            public int cost;
            public int price;
            public ItemShape shape;
            public Color color;
            public Vector3 size;

            public Spec(string id, string name, int cost, int price, ItemShape shape, Color color, Vector3 size)
            {
                this.id = id;
                this.name = name;
                this.cost = cost;
                this.price = price;
                this.shape = shape;
                this.color = color;
                this.size = size;
            }
        }

        private static readonly Spec[] Specs =
        {
            new Spec("bread", "Bread", 120, 229, ItemShape.Box, new Color(0.70f, 0.47f, 0.24f), new Vector3(0.24f, 0.11f, 0.12f)),
            new Spec("milk", "Milk", 70, 129, ItemShape.Box, new Color(0.94f, 0.94f, 0.92f), new Vector3(0.08f, 0.19f, 0.08f)),
            new Spec("water", "Water", 30, 79, ItemShape.Cylinder, new Color(0.55f, 0.75f, 0.92f), new Vector3(0.075f, 0.26f, 0.075f)),
            new Spec("soda", "Soda", 50, 119, ItemShape.Cylinder, new Color(0.78f, 0.12f, 0.14f), new Vector3(0.066f, 0.12f, 0.066f)),
            new Spec("chips", "Chips", 80, 179, ItemShape.Box, new Color(0.95f, 0.78f, 0.20f), new Vector3(0.17f, 0.24f, 0.06f)),
            new Spec("apples", "Apples", 25, 59, ItemShape.Sphere, new Color(0.45f, 0.70f, 0.22f), new Vector3(0.08f, 0.08f, 0.08f)),
            new Spec("canned_soup", "Canned soup", 90, 189, ItemShape.Cylinder, new Color(0.85f, 0.45f, 0.15f), new Vector3(0.075f, 0.105f, 0.075f)),
            new Spec("cookies", "Cookies", 100, 199, ItemShape.Box, new Color(0.25f, 0.38f, 0.70f), new Vector3(0.20f, 0.06f, 0.10f)),
        };

        [MenuItem("City/Create Shop Goods", priority = 22)]
        public static ItemCatalog CreateGoods()
        {
            EnsureFolder("Assets/_Game", "Data");
            EnsureFolder("Assets/_Game/Data", "Goods");

            ItemDefinition[] definitions = new ItemDefinition[Specs.Length];
            for (int i = 0; i < Specs.Length; i++)
            {
                Spec spec = Specs[i];
                string path = Folder + "/" + ToAssetName(spec.name) + ".asset";
                ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
                if (definition == null)
                {
                    definition = ScriptableObject.CreateInstance<ItemDefinition>();
                    AssetDatabase.CreateAsset(definition, path);
                }
                Material material = CityMaterials.Get("Item_" + ToAssetName(spec.name), spec.color, 0.3f);
                definition.Configure(spec.id, spec.name, spec.cost, spec.price, spec.shape, spec.color, spec.size,
                    PrimitiveMesh(spec.shape), material);
                EditorUtility.SetDirty(definition);
                definitions[i] = definition;
            }

            ItemCatalog catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ItemCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.SetItems(definitions);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("Shop goods created: " + definitions.Length);
            return catalog;
        }

        private static Mesh PrimitiveMesh(ItemShape shape)
        {
            PrimitiveType type = shape == ItemShape.Cylinder ? PrimitiveType.Cylinder
                : shape == ItemShape.Sphere ? PrimitiveType.Sphere : PrimitiveType.Cube;
            GameObject temp = GameObject.CreatePrimitive(type);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            return mesh;
        }

        private static string ToAssetName(string name)
        {
            return name.Replace(" ", string.Empty);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
