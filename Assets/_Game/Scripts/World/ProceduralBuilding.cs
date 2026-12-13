using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Base for buildings generated from primitives.
    /// Local space: the front facade's outside face is at z = 0 and faces -Z (towards the street),
    /// the building extends to +Z, x = 0 is the middle of the facade, y = 0 is ground level.
    /// Rebuild() deletes the generated children and builds them again, so it never duplicates.
    /// </summary>
    public abstract class ProceduralBuilding : MonoBehaviour
    {
        public const string GeneratedName = "Generated";
        public const string InteriorAnchorName = "InteriorAnchor";
        protected const float WallThickness = 0.3f;
        protected const float GroundFloorTop = 0.15f;
        protected const float SlabThickness = 0.2f;

        [SerializeField, HideInInspector] protected BuildingMaterialSet materials = new BuildingMaterialSet();

        /// <summary>Main wall colour. The editor turns it into a shared material per colour.</summary>
        public abstract Color WallColor { get; }

        /// <summary>Colour for signs and other accents.</summary>
        public virtual Color AccentColor => new Color(0.2f, 0.2f, 0.22f);

        /// <summary>A short name used for the wall material asset (e.g. "Brick" or "Stone").</summary>
        public virtual string WallMaterialPrefix => "Wall";

        public BuildingMaterialSet Materials
        {
            get => materials;
            set => materials = value;
        }

        /// <summary>The generated InteriorAnchor child (null until built).</summary>
        public Transform InteriorAnchor => transform.Find(InteriorAnchorName);

        public void Rebuild()
        {
            if (materials == null || !materials.IsComplete)
            {
                Debug.LogWarning("Building '" + name + "' has no materials assigned. Use the Rebuild button or a City menu.", this);
                return;
            }

            Transform generated = BuildingKit.ResetChild(transform, GeneratedName);
            BuildingKit.RemoveChild(transform, InteriorAnchorName);

            float doorX = Build(generated);

            GameObject anchor = new GameObject(InteriorAnchorName);
            anchor.transform.SetParent(transform, false);
            anchor.transform.localPosition = new Vector3(doorX, GroundFloorTop, 0.6f);
            anchor.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Builds all geometry under <paramref name="root"/> and returns the local X of the front door.</summary>
        protected abstract float Build(Transform root);

        /// <summary>Ground slab plus one slab per floor, the last one being the top ceiling.</summary>
        protected void BuildSlabs(Transform root, float width, float depth, int floors, float floorHeight)
        {
            float innerWidth = width - 2f * WallThickness;
            float innerDepth = depth - 2f * WallThickness;
            BuildingKit.Box(root, "GroundSlab", new Vector3(0f, GroundFloorTop * 0.5f, depth * 0.5f),
                new Vector3(innerWidth, GroundFloorTop, innerDepth), materials.slab, true);

            for (int f = 1; f <= floors; f++)
            {
                float top = f * floorHeight;
                BuildingKit.Box(root, "Slab_" + f, new Vector3(0f, top - SlabThickness * 0.5f, depth * 0.5f),
                    new Vector3(innerWidth, SlabThickness, innerDepth), materials.slab, true);
            }
        }

        /// <summary>Plain side walls between the front and back walls.</summary>
        protected void BuildSideWalls(Transform root, float width, float depth, float height)
        {
            float innerDepth = depth - 2f * WallThickness;
            float x = width * 0.5f - WallThickness * 0.5f;
            BuildingKit.Box(root, "SideWallLeft", new Vector3(-x, height * 0.5f, depth * 0.5f),
                new Vector3(WallThickness, height, innerDepth), materials.wall, true);
            BuildingKit.Box(root, "SideWallRight", new Vector3(x, height * 0.5f, depth * 0.5f),
                new Vector3(WallThickness, height, innerDepth), materials.wall, true);
        }

        /// <summary>Flat roof with a front parapet and a white cornice.</summary>
        protected void BuildFlatRoof(Transform root, float width, float depth, float height)
        {
            // Kept inside the front and back parapets so no faces share a plane (no z-fighting).
            BuildingKit.Box(root, "Roof", new Vector3(0f, height + 0.075f, depth * 0.5f),
                new Vector3(width, 0.15f, depth - 2f * WallThickness), materials.roof, true);
            BuildingKit.Box(root, "Parapet", new Vector3(0f, height + 0.4f, WallThickness * 0.5f),
                new Vector3(width, 0.8f, WallThickness), materials.wall, true);
            BuildingKit.Box(root, "Cornice", new Vector3(0f, height + 0.86f, WallThickness * 0.5f - 0.08f),
                new Vector3(width, 0.14f, WallThickness + 0.16f), materials.trim, true);
            BuildingKit.Box(root, "BackParapet", new Vector3(0f, height + 0.25f, depth - WallThickness * 0.5f),
                new Vector3(width, 0.5f, WallThickness), materials.wall, true);
        }
    }
}
