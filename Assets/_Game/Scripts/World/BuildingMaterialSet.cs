using System;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// The shared materials a procedural building uses. All buildings share the same assets
    /// except the wall and accent materials, which are one shared asset per colour.
    /// Filled in by the editor tools (BuildingMaterialLibrary) before a rebuild.
    /// </summary>
    [Serializable]
    public class BuildingMaterialSet
    {
        public Material wall;
        public Material trim;
        public Material glass;
        public Material door;
        public Material roof;
        public Material slab;
        public Material stone;
        public Material accent;

        public bool IsComplete =>
            wall != null && trim != null && glass != null && door != null &&
            roof != null && slab != null && stone != null && accent != null;
    }
}
