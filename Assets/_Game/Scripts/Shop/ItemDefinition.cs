using UnityEngine;

namespace CityGame.Shop
{
    public enum ItemShape
    {
        Box,
        Cylinder,
        Sphere
    }

    /// <summary>
    /// One kind of goods. Money is in euro cents. The visual is one primitive mesh with one shared,
    /// instanced material, so every item of a kind is drawn in a single instanced call.
    /// </summary>
    [CreateAssetMenu(menuName = "City/Item Definition", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string id = "item";
        [SerializeField] private string displayName = "Item";
        [SerializeField, Min(1), Tooltip("What the shop pays per item when ordering (cents).")]
        private int importCostCents = 100;
        [SerializeField, Min(1), Tooltip("Selling price a new shelf slot starts with (cents).")]
        private int defaultPriceCents = 200;
        [SerializeField] private ItemShape shape = ItemShape.Box;
        [SerializeField] private Color color = Color.white;
        [SerializeField, Tooltip("Width, height, depth in metres.")]
        private Vector3 size = new Vector3(0.1f, 0.2f, 0.1f);
        [SerializeField] private Mesh mesh;
        [SerializeField] private Material material;

        public string Id => id;
        public string DisplayName => displayName;
        public int ImportCostCents => importCostCents;
        public int DefaultPriceCents => defaultPriceCents;
        public ItemShape Shape => shape;
        public Color Color => color;
        public Vector3 Size => size;
        public Mesh Mesh => mesh;
        public Material Material => material;

        /// <summary>Scale for the unit primitive so it gets <see cref="Size"/> (Unity's cylinder is 2 units tall).</summary>
        public Vector3 MeshScale => shape == ItemShape.Cylinder ? new Vector3(size.x, size.y * 0.5f, size.z) : size;

        public void Configure(string id, string displayName, int importCostCents, int defaultPriceCents,
            ItemShape shape, Color color, Vector3 size, Mesh mesh, Material material)
        {
            this.id = id;
            this.displayName = displayName;
            this.importCostCents = importCostCents;
            this.defaultPriceCents = defaultPriceCents;
            this.shape = shape;
            this.color = color;
            this.size = size;
            this.mesh = mesh;
            this.material = material;
        }
    }
}
