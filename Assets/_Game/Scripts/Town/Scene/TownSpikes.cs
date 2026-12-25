using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>A strip of nails over one half of the road, with yellow ends so that one can still see it in time.</summary>
    public sealed class TownSpikes : TownView
    {
        private static Mesh mesh;

        public override bool MakesSound => false;
        protected override float Follow => 20f;
        protected override float IdleFrom => 200f;
        public override Vector2 Footprint => Vector2.zero;

        protected override void Made()
        {
            if (transform.childCount == 0)
            {
                IslandWorld.MeshObject(transform, "Strip", StripMesh, IslandWorld.Material, false).layer = CityLayers.Props;
            }
        }

        protected override void Gone()
        {
        }

        protected override void Show(float dt)
        {
        }

        private static Mesh StripMesh
        {
            get
            {
                if (mesh == null)
                {
                    CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
                    m.Place(Vector3.zero, 0f);
                    Color32 black = new Color32(26, 26, 28, 0);
                    Color32 steel = new Color32(196, 200, 206, 0);
                    Color32 yellow = new Color32(244, 200, 30, 0);
                    m.Box(new Vector3(-1.65f, 0f, -0.2f), new Vector3(1.65f, 0.035f, 0.2f), black);
                    m.Box(new Vector3(-1.8f, 0f, -0.28f), new Vector3(-1.6f, 0.1f, 0.28f), yellow);
                    m.Box(new Vector3(1.6f, 0f, -0.28f), new Vector3(1.8f, 0.1f, 0.28f), yellow);
                    for (int i = 0; i < 20; i++)
                    {
                        float x = -1.5f + i * 3f / 19f;
                        float z = i % 2 == 0 ? -0.1f : 0.1f;
                        Vector3 top = new Vector3(x, 0.13f, z);
                        Vector3 a = new Vector3(x - 0.022f, 0.03f, z - 0.022f);
                        Vector3 b = new Vector3(x + 0.022f, 0.03f, z - 0.022f);
                        Vector3 c = new Vector3(x, 0.03f, z + 0.03f);
                        m.Triangle(a, b, top, new Vector3(0f, 0.3f, -1f), steel);
                        m.Triangle(b, c, top, new Vector3(1f, 0.3f, 0.6f), steel);
                        m.Triangle(c, a, top, new Vector3(-1f, 0.3f, 0.6f), steel);
                    }
                    mesh = m.ToMesh("SpikeStrip");
                }
                return mesh;
            }
        }
    }
}
