using CityGame.Characters.Animation;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>
    /// The cab of the ambulance: real windows, so the people in it are seen. The seat, the wheel and the floor stand as in the ambulance that players drive, a
    /// little higher and further forward, so the same made-to-measure pose fits.
    /// </summary>
    public static partial class AmbulanceMesh
    {
        /// <summary>The wall between the cab and the room behind it.</summary>
        private const float Wall = 0.36f;
        private const float Edge = 0.88f;
        private const float WindowTop = 1.98f;
        private const float ScreenFoot = 2.05f;

        /// <summary>From a place in the cab of the players' ambulance to the same place here.</summary>
        public static readonly Vector3 CabOffset = new Vector3(-0.04f, 0.2f, 0.2f);

        /// <summary>Feet of the medic who sits with the patient, and where they look: at the patient's face.</summary>
        public static readonly Vector3 MedicSeat = new Vector3(0.52f, 0.83f, -1.05f);
        public static readonly Vector2 MedicLooks = new Vector2(24f, 20f);

        /// <summary>The medic beside the patient: both hands on the lap.</summary>
        public static bool OnLap(byte bodyType, Vector3 size, SeatPose into)
        {
            into.AtWheel(bodyType, size, new Vector3(-0.1f, 0.67f, 0.27f), new Vector3(0.1f, 0.67f, 0.27f));
            return true;
        }

        private static Mesh cabMesh;
        private static Mesh glassMesh;

        /// <summary>Seats, dashboard and lining: only drawn close by.</summary>
        public static Mesh Cab => cabMesh != null ? cabMesh : cabMesh = MakeCab().ToMesh("Ambulance_Cab");
        public static Mesh Glass => glassMesh != null ? glassMesh : glassMesh = MakeGlass().ToMesh("Ambulance_Glass");

        /// <summary>The model whose cab is used for the seat and the wheel.</summary>
        public static int CabModel
        {
            get
            {
                VehicleConfig config = VehicleConfigStore.Current;
                int own = config.ModelIndex(VehicleModelConfig.AmbulanceId);
                return own >= 0 ? own : Mathf.Max(0, config.ModelIndex(Life.LifeWorld.PoliceModel));
            }
        }

        /// <summary>A point on the sloping front: 0 at the hood, 1 at the roof.</summary>
        private static Vector3 Slope(float x, float t)
        {
            return new Vector3(x, Belt + t * (Roof - 0.04f - Belt), Mathf.Lerp(ScreenFoot, ScreenFoot - 1f, t));
        }

        /// <summary>The outside of the cab above the floor: doors, posts and the frame of the windscreen.</summary>
        private static void CabShell(CityMesh m)
        {
            const float roofFront = ScreenFoot - 1f;
            m.Box(new Vector3(-X, 0.8f, Wall), new Vector3(X, Belt, ScreenFoot), Yellow, false, Faces.Top | Faces.Front | Faces.Back);
            Box(m, -X, X, Roof - 0.05f, Roof, Wall, roofFront, Yellow);
            Vector3 out1 = new Vector3(0f, 1f, 1f);
            m.Face(Slope(-X, 0f), Slope(-X, 1f), Slope(-Edge, 1f), Slope(-Edge, 0f), out1, Yellow);
            m.Face(Slope(Edge, 0f), Slope(Edge, 1f), Slope(X, 1f), Slope(X, 0f), out1, Yellow);
            m.Face(Slope(-Edge, 0.9f), Slope(-Edge, 1f), Slope(Edge, 1f), Slope(Edge, 0.9f), out1, Yellow);
            m.Face(Slope(-Edge, 0f), Slope(-Edge, 0.05f), Slope(Edge, 0.05f), Slope(Edge, 0f), out1, Black);
            for (int s = -1; s <= 1; s += 2)
            {
                float a = s > 0 ? X - 0.05f : -X;
                float b = s > 0 ? X : -X + 0.05f;
                Box(m, a, b, WindowTop, Roof - 0.05f, Wall, roofFront, Yellow);
                Box(m, a, b, Belt, WindowTop, Wall, Wall + 0.08f, Yellow);
                Box(m, a, b, Belt, WindowTop, 0.98f, 1.07f, Yellow);
                // The post beside the windscreen, outside and inside.
                Vector3 foot = Slope(s * X, 0f);
                Vector3 top = Slope(s * X, 1f);
                Vector3 topIn = top + Vector3.down * 0.14f;
                Vector3 footIn = foot + Vector3.back * 0.14f;
                m.Face(foot, top, topIn, footIn, new Vector3(s, 0f, 0f), Yellow);
                Vector3 inward = new Vector3(-s * 0.05f, 0f, 0f);
                m.Face(foot + inward, top + inward, topIn + inward, footIn + inward, new Vector3(-s, 0f, 0f), Grey);
                m.Face(topIn, footIn, footIn + inward, topIn + inward, new Vector3(0f, -1f, -1f), Grey);
            }
        }

        private static CarMeshBuilder MakeGlass()
        {
            CarMeshBuilder b = new CarMeshBuilder();
            Color32 white = new Color32(255, 255, 255, 255);
            b.Quad(Slope(-Edge, 0.05f), Slope(-Edge, 0.9f), Slope(Edge, 0.9f), Slope(Edge, 0.05f), white);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (X - 0.02f);
                Vector3 to = new Vector3(s, 0f, 0f);
                b.Face(new Vector3(x, Belt, Wall + 0.08f), new Vector3(x, WindowTop, Wall + 0.08f), new Vector3(x, WindowTop, 0.98f), new Vector3(x, Belt, 0.98f), to, white);
                Vector3 foot = Slope(x, 0f) + Vector3.back * 0.14f;
                Vector3 top = Slope(x, 1f) + Vector3.down * 0.14f;
                // Up to the slope of the post, and flat where the post in the middle ends.
                float front = 1.07f;
                float y = Mathf.Lerp(foot.y, top.y, Mathf.InverseLerp(foot.z, top.z, front));
                b.Tri(new Vector3(x, Belt, front), new Vector3(x, y, front), foot, to, white);
            }
            return b;
        }

        private static CityMesh MakeCab()
        {
            CityMesh m = New();
            const float x = 0.95f;
            const float floor = 0.805f;
            const float dash = 1.62f;
            Color32 lining = new Color32(150, 154, 156, 0);
            Color32 low = new Color32(58, 62, 68, 0);
            Color32 cloth = new Color32(44, 52, 66, 0);
            Box(m, -x, x, floor - 0.02f, floor, Wall, ScreenFoot, new Color32(48, 50, 54, 0));
            Box(m, -x, x, Roof - 0.09f, Roof - 0.06f, Wall, ScreenFoot - 1f, lining);
            // The wall behind the seats. Its hatch is dark from this side: the room behind it is only drawn for who is in there.
            const float w = Wall + 0.032f;
            Vector3 ahead = Vector3.forward;
            Plate(m, -x, x, floor, 1.42f, w, ahead, lining);
            Plate(m, -x, x, 2.02f, Roof - 0.06f, w, ahead, lining);
            Plate(m, -x, -0.42f, 1.42f, 2.02f, w, ahead, lining);
            Plate(m, 0.42f, x, 1.42f, 2.02f, w, ahead, lining);
            Plate(m, -0.42f, 0.42f, 1.42f, 2.02f, Wall + 0.004f, ahead, new Color32(30, 34, 38, 0));
            for (int s = -1; s <= 1; s += 2)
            {
                float a = s > 0 ? x : -x - 0.01f;
                Box(m, a, a + 0.01f, floor, Belt, Wall, 1.95f, low);
                Box(m, s > 0 ? x - 0.05f : -x, s > 0 ? x : -x + 0.05f, 1.14f, 1.2f, 0.55f, 1.1f, Black);
                // A seat: cushion, back and headrest.
                float c = s * 0.42f;
                Box(m, c - 0.24f, c + 0.24f, 0.93f, 1.055f, 0.68f, 1.14f, cloth);
                Box(m, c - 0.18f, c + 0.18f, floor, 0.93f, 0.72f, 1.06f, Black);
                Box(m, c - 0.23f, c + 0.23f, 1.03f, 1.7f, 0.56f, 0.7f, cloth);
                Box(m, c - 0.12f, c + 0.12f, 1.73f, 1.92f, 0.55f, 0.64f, cloth);
            }
            // The dashboard with a hood over the instruments, a screen, and the column of the wheel.
            Box(m, -x, x, 1.08f, 1.34f, dash, ScreenFoot - 0.02f, Black);
            Box(m, -x, x, floor, 1.08f, 1.84f, 1.86f, low);
            Box(m, -0.64f, -0.2f, 1.34f, 1.43f, dash + 0.04f, dash + 0.22f, low);
            Box(m, -0.12f, 0.16f, 1.34f, 1.52f, dash + 0.05f, dash + 0.09f, new Color32(20, 26, 32, 0));
            Box(m, -0.46f, -0.38f, 1.2f, 1.38f, 1.46f, dash + 0.05f, Black);
            return m;
        }

        /// <summary>One flat side, seen from one way only.</summary>
        private static void Plate(CityMesh m, float x0, float x1, float y0, float y1, float z, Vector3 outward, Color32 colour)
        {
            m.Face(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), outward, colour);
        }
    }
}
