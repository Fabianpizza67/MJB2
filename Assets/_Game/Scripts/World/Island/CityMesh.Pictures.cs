using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>A flat place with a picture of a player on it, or with what a camera sees. In world metres.</summary>
    public struct PicturePlace
    {
        /// <summary>The number of the picture. Below 0: the camera with that number.</summary>
        public long picture;

        /// <summary>Left below, right below, right above, left above, for somebody who looks at it.</summary>
        public Vector3 a;
        public Vector3 b;
        public Vector3 c;
        public Vector3 d;

        /// <summary>The lamp light on every corner, and how much it shines by itself.</summary>
        public Vector4 light;
        public float glow;

        /// <summary>The part of the picture that is shown, so that it is never stretched.</summary>
        public float wide;
        public float high;
    }

    /// <summary>Places for pictures. They are not in the mesh, because every picture has a texture of its own.</summary>
    public sealed partial class CityMesh
    {
        public readonly List<PicturePlace> pictures = new List<PicturePlace>();

        /// <summary>Four corners in place space, in the order of <see cref="PicturePlace"/>.</summary>
        public void Picture(long picture, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float glow)
        {
            if (OnlySolids || picture == 0)
            {
                return;
            }
            pictures.Add(new PicturePlace
            {
                picture = picture, a = World(a), b = World(b), c = World(c), d = World(d), glow = glow,
                light = Light == null ? Vector4.one : new Vector4(Light(a, normal), Light(b, normal), Light(c, normal), Light(d, normal)), wide = (b - a).magnitude, high = (d - a).magnitude
            });
        }
    }
}
