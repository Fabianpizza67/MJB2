using UnityEditor;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>Adds a Rebuild button to CanalHouse, PublicBuilding and any other ProceduralBuilding.</summary>
    [CustomEditor(typeof(ProceduralBuilding), true)]
    [CanEditMultipleObjects]
    public class ProceduralBuildingEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            if (GUILayout.Button("Rebuild", GUILayout.Height(28f)))
            {
                foreach (Object t in targets)
                {
                    CityMaterials.RebuildBuilding((ProceduralBuilding)t);
                }
            }
        }
    }
}
