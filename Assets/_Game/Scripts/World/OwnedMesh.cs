using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Destroys the mesh that was generated for this object when the object goes away (scene unload, leaving
    /// play mode). Without it every load would leave its merged meshes behind in memory.
    /// </summary>
    public class OwnedMesh : MonoBehaviour
    {
        private Mesh mesh;

        public static void Attach(GameObject target, Mesh generated)
        {
            target.AddComponent<OwnedMesh>().mesh = generated;
        }

        private void OnDestroy()
        {
            if (mesh != null)
            {
                Destroy(mesh);
            }
        }
    }
}
