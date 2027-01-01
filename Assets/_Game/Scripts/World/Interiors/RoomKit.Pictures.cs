using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Pictures of players in a room: in a frame, as a poster or as a rug, and screens.</summary>
    public sealed partial class RoomKit
    {
        /// <summary>Upright, seen from +z.</summary>
        public void Picture(long picture, float x0, float x1, float y0, float y1, float z, float glow = 0f)
        {
            mesh.Picture(picture, new Vector3(x1, y0, z), new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), Vector3.forward, glow);
        }

        /// <summary>Lying, seen from above; its top is at the back.</summary>
        public void PictureFlat(long picture, float x0, float x1, float z0, float z1, float y)
        {
            mesh.Picture(picture, new Vector3(x1, y, z1), new Vector3(x0, y, z1), new Vector3(x0, y, z0), new Vector3(x1, y, z0), Vector3.up, 0f);
        }
    }
}
