using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Named shared materials for scenery that is generated at runtime (expansion districts, detail props).
    /// The asset is filled by the editor (City/Build Expansion) from <see cref="CityMaterialSpecs"/>, so a
    /// build includes every material and the runtime code never needs Shader.Find.
    /// </summary>
    [CreateAssetMenu(menuName = "City/City Palette")]
    public class CityPalette : ScriptableObject
    {
        [Serializable]
        public struct Named
        {
            public string name;
            public Material material;
        }

        [SerializeField] private List<Named> materials = new List<Named>();

        [NonSerialized] private Dictionary<string, Material> lookup;

        public int Count => materials.Count;

        public void SetMaterials(List<Named> list)
        {
            materials = list;
            lookup = null;
        }

        /// <summary>The material with this name; logs an error and returns null when it is missing.</summary>
        public Material Get(string name)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, Material>();
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i].material != null)
                    {
                        lookup[materials[i].name] = materials[i].material;
                    }
                }
            }
            if (lookup.TryGetValue(name, out Material material))
            {
                return material;
            }
            Debug.LogError("CityPalette has no material '" + name + "'. Run City/Build Expansion again.");
            return null;
        }

        /// <summary>Building material set for a wall colour, sharing all other materials.</summary>
        public BuildingMaterialSet BuildingSet(string wallPrefix, Color wall, Color accent, bool shopGlass)
        {
            return new BuildingMaterialSet
            {
                wall = Get(CityMaterialSpecs.ColorName(wallPrefix, wall)),
                trim = Get("Trim_White"),
                glass = Get("Glass_Dark"),
                door = Get("Door_DarkGreen"),
                roof = Get("Roof_Anthracite"),
                slab = Get("Slab_Concrete"),
                stone = Get("Stone_Light"),
                accent = Get(CityMaterialSpecs.ColorName("Accent", accent)),
                shopGlass = shopGlass ? Get("Glass_Shop_Low") : null
            };
        }
    }
}
