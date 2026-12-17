using System.Collections.Generic;
using CityGame.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Builds the car test area from code when the game starts (server and clients alike, so the colliders match): grass, an oval
    /// track with a 320 m straight, the car lot with a kiosk, two petrol pumps and a charger, a garage, gates, signs and street lamps. Everything
    /// visible is two meshes with the shared car material (vertex colours); colliders are plain boxes plus the track mesh.
    /// Surface grip comes from the object names (track = asphalt, infield = paving, outside = grass).
    /// </summary>
    public static class VehicleTestArea
    {
        private static GameObject root;
        private static GameObject citySide;

        private static readonly Color32 Grass = new Color32(86, 112, 64, 0);
        private static readonly Color32 Asphalt = new Color32(74, 76, 80, 10);
        private static readonly Color32 Paving = new Color32(150, 146, 138, 0);
        private static readonly Color32 LotGrey = new Color32(92, 94, 98, 10);
        private static readonly Color32 White = new Color32(230, 230, 226, 10);
        private static readonly Color32 Concrete = new Color32(176, 174, 168, 0);
        private static readonly Color32 Brick = new Color32(140, 70, 52, 0);
        private static readonly Color32 Metal = new Color32(90, 94, 100, 120);
        private static readonly Color32 PumpRed = new Color32(170, 34, 30, 160);
        private static readonly Color32 ChargeGreen = new Color32(40, 130, 80, 160);
        private static readonly Color32 SignBlue = new Color32(30, 70, 140, 80);
        private static readonly Color32 Dark = new Color32(36, 36, 40, 20);

        public static bool Built => root != null;

        public static void Ensure()
        {
            if (root != null)
            {
                return;
            }
            VehicleMaterials materials = VehicleMaterials.Get();
            Material material = materials != null ? materials.body : null;
            root = new GameObject("VehicleTestArea");
            root.transform.position = L.Centre;
            CarMeshBuilder b = new CarMeshBuilder();

            // Ground: grass everywhere, paving in the middle, the lot, then the walls around it all.
            Collider(root.transform, "TestAreaGrass", new Vector3(0f, -0.5f, 0f), new Vector3(L.GroundHalfX * 2f, 1f, L.GroundHalfZ * 2f));
            b.Quad(new Vector3(-L.GroundHalfX, 0f, -L.GroundHalfZ), new Vector3(-L.GroundHalfX, 0f, L.GroundHalfZ), new Vector3(L.GroundHalfX, 0f, L.GroundHalfZ),
                new Vector3(L.GroundHalfX, 0f, -L.GroundHalfZ), Grass);
            Slab(b, root.transform, "TestAreaPaving", -L.PavingHalf.x, L.PavingHalf.x, -L.PavingHalf.y, L.PavingHalf.y, L.PavingTop, Paving);
            Slab(b, root.transform, "TestLotAsphalt", L.LotMin.x, L.LotMax.x, L.LotMin.y, L.LotMax.y, L.LotTop, LotGrey);
            for (int side = -1; side <= 1; side += 2)
            {
                Collider(root.transform, "TestAreaWall", new Vector3(side * (L.GroundHalfX + 0.5f), 1.5f, 0f), new Vector3(1f, 3f, L.GroundHalfZ * 2f + 2f));
                Collider(root.transform, "TestAreaWall", new Vector3(0f, 1.5f, side * (L.GroundHalfZ + 0.5f)), new Vector3(L.GroundHalfX * 2f + 2f, 3f, 1f));
                b.Box(new Vector3(side < 0 ? -L.GroundHalfX - 1f : L.GroundHalfX, 0f, -L.GroundHalfZ), new Vector3(side < 0 ? -L.GroundHalfX : L.GroundHalfX + 1f, 0.8f, L.GroundHalfZ), Concrete);
                b.Box(new Vector3(-L.GroundHalfX, 0f, side < 0 ? -L.GroundHalfZ - 1f : L.GroundHalfZ), new Vector3(L.GroundHalfX, 0.8f, side < 0 ? -L.GroundHalfZ : L.GroundHalfZ + 1f), Concrete);
            }

            // Parking bays: white lines between the spots.
            for (int row = -1; row <= 1; row += 2)
            {
                for (int i = 0; i <= L.SpotsPerRow; i++)
                {
                    float x = L.SpotFirstX - L.SpotSpacing * 0.5f + i * L.SpotSpacing;
                    float z0 = row * (L.SpotRowZ - 3f);
                    float z1 = row * (L.SpotRowZ + 3.2f);
                    b.Quad(new Vector3(x - 0.06f, L.LotTop + 0.004f, Mathf.Min(z0, z1)), new Vector3(x - 0.06f, L.LotTop + 0.004f, Mathf.Max(z0, z1)),
                        new Vector3(x + 0.06f, L.LotTop + 0.004f, Mathf.Max(z0, z1)), new Vector3(x + 0.06f, L.LotTop + 0.004f, Mathf.Min(z0, z1)), White);
                }
            }

            BuildTrack(root.transform, material);
            BuildKiosk(b, root.transform);
            BuildStation(b, root.transform);
            BuildGarage(b, root.transform);
            BuildGate(b, root.transform, L.PadGateMinLocal, L.PadGateMaxLocal, "To the city by car");
            Sign(b, root.transform, L.ToCitySignLocal, 90f, "Back to the city\n(on foot)", VehicleTravelPoint.Kind.ToCity);
            Label(root.transform, "Test straight 320 m", new Vector3(-150f, 4f, 78f), new Vector2(14f, 3f), 0f, 3f);
            Label(root.transform, "Test straight 320 m", new Vector3(150f, 4f, 78f), new Vector2(14f, 3f), 0f, 3f);

            VehicleTestAreaLamps.Build(root.transform, b, materials != null ? materials.headOn : null, materials != null ? materials.smoke : null);

            Mesh mesh = b.ToMesh("Test area");
            Renderer(root.transform, "TestAreaVisual", mesh, material);
            BuildCitySide(material);
        }

        // ---------------------------------------------------------------- track

        /// <summary>The oval: two 320 m straights and two half circles, 14 m wide, with white edge lines and a dashed middle.</summary>
        private static void BuildTrack(Transform parent, Material material)
        {
            List<Vector3> centre = new List<Vector3>(160);
            for (float x = -L.TrackStraightHalf; x < L.TrackStraightHalf; x += 10f)
            {
                centre.Add(new Vector3(x, 0f, L.TrackRadius));
            }
            for (int i = 0; i < 36; i++)
            {
                float a = Mathf.PI * 0.5f - i * Mathf.PI / 36f;
                centre.Add(new Vector3(L.TrackStraightHalf + Mathf.Cos(a) * L.TrackRadius, 0f, Mathf.Sin(a) * L.TrackRadius));
            }
            for (float x = L.TrackStraightHalf; x > -L.TrackStraightHalf; x -= 10f)
            {
                centre.Add(new Vector3(x, 0f, -L.TrackRadius));
            }
            for (int i = 0; i < 36; i++)
            {
                float a = -Mathf.PI * 0.5f - i * Mathf.PI / 36f;
                centre.Add(new Vector3(-L.TrackStraightHalf + Mathf.Cos(a) * L.TrackRadius, 0f, Mathf.Sin(a) * L.TrackRadius));
            }

            CarMeshBuilder road = new CarMeshBuilder();
            CarMeshBuilder lines = new CarMeshBuilder();
            float half = L.TrackWidth * 0.5f;
            for (int i = 0; i < centre.Count; i++)
            {
                Vector3 a = centre[i];
                Vector3 c = centre[(i + 1) % centre.Count];
                Vector3 dirA = (c - centre[(i - 1 + centre.Count) % centre.Count]).normalized;
                Vector3 dirC = (centre[(i + 2) % centre.Count] - a).normalized;
                Vector3 outA = new Vector3(dirA.z, 0f, -dirA.x);
                Vector3 outC = new Vector3(dirC.z, 0f, -dirC.x);
                Vector3 y = Vector3.up * L.TrackTop;
                road.Quad(a - outA * half + y, c - outC * half + y, c + outC * half + y, a + outA * half + y, Asphalt);
                Vector3 ly = Vector3.up * (L.TrackTop + 0.005f);
                for (int edge = -1; edge <= 1; edge += 2)
                {
                    float e0 = edge * (half - 0.5f);
                    float e1 = edge * (half - 0.3f);
                    lines.Quad(a + outA * Mathf.Min(e0, e1) + ly, c + outC * Mathf.Min(e0, e1) + ly, c + outC * Mathf.Max(e0, e1) + ly, a + outA * Mathf.Max(e0, e1) + ly, White);
                }
                if ((i & 1) == 0)
                {
                    lines.Quad(a - outA * 0.1f + ly, Vector3.Lerp(a, c, 0.6f) - outC * 0.1f + ly, Vector3.Lerp(a, c, 0.6f) + outC * 0.1f + ly, a + outA * 0.1f + ly, White);
                }
            }
            // Start and 100 m marks across the north straight.
            for (int m = 0; m <= 3; m++)
            {
                float x = -150f + m * 100f;
                Vector3 ly = Vector3.up * (L.TrackTop + 0.006f);
                lines.Quad(new Vector3(x - 0.3f, 0f, L.TrackRadius - half) + ly, new Vector3(x - 0.3f, 0f, L.TrackRadius + half) + ly,
                    new Vector3(x + 0.3f, 0f, L.TrackRadius + half) + ly, new Vector3(x + 0.3f, 0f, L.TrackRadius - half) + ly, White);
            }
            Mesh roadMesh = road.ToMesh("Test track");
            GameObject track = Renderer(parent, "TestTrackRoad", roadMesh, material);
            MeshCollider collider = track.AddComponent<MeshCollider>();
            collider.sharedMesh = roadMesh;
            GameObject lineObject = Renderer(parent, "TestTrackLines", lines.ToMesh("Test track lines"), material);
            lineObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- buildings

        private static void BuildKiosk(CarMeshBuilder b, Transform parent)
        {
            Vector3 k = L.KioskLocal;
            b.Box(k + new Vector3(-0.8f, 0f, -1.3f), k + new Vector3(0.8f, 1.1f, 1.3f), Brick);
            b.Box(k + new Vector3(-0.9f, 1.1f, -1.4f), k + new Vector3(0.9f, 1.16f, 1.4f), Concrete);
            b.Box(k + new Vector3(-0.05f, 1.16f, -1.2f), k + new Vector3(0.05f, 3.2f, -1.1f), Metal);
            b.Box(k + new Vector3(-0.05f, 1.16f, 1.1f), k + new Vector3(0.05f, 3.2f, 1.2f), Metal);
            b.Box(k + new Vector3(-0.12f, 2.4f, -1.4f), k + new Vector3(0.02f, 3.3f, 1.4f), SignBlue);
            GameObject desk = Collider(parent, "TestCarKiosk", k + new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 1.2f, 2.8f));
            desk.AddComponent<VehicleDesk>().kind = VehicleDesk.Kind.CarLot;
            Label(parent, "Test cars - free\nE to choose", k + new Vector3(-0.15f, 2.85f, 0f), new Vector2(2.6f, 0.9f), 270f, 1f);
        }

        private static void BuildStation(CarMeshBuilder b, Transform parent)
        {
            // Canopy over both pumps on four posts.
            Vector3 c0 = new Vector3(-2f, 0f, 20f);
            Vector3 c1 = new Vector3(30f, 0f, 32f);
            b.Box(new Vector3(c0.x, 5f, c0.z), new Vector3(c1.x, 5.5f, c1.z), Concrete);
            b.Box(new Vector3(c0.x, 5.5f, c0.z), new Vector3(c1.x, 5.6f, c1.z), PumpRed);
            Vector3[] posts = { new Vector3(c0.x + 0.5f, 0f, c0.z + 0.5f), new Vector3(c1.x - 0.5f, 0f, c0.z + 0.5f), new Vector3(c0.x + 0.5f, 0f, c1.z - 0.5f), new Vector3(c1.x - 0.5f, 0f, c1.z - 0.5f) };
            for (int i = 0; i < posts.Length; i++)
            {
                b.Box(posts[i] + new Vector3(-0.2f, 0f, -0.2f), posts[i] + new Vector3(0.2f, 5f, 0.2f), Metal);
                Collider(parent, "TestStationPost", posts[i] + new Vector3(0f, 2.5f, 0f), new Vector3(0.4f, 5f, 0.4f));
            }
            Pump(b, parent, L.PumpALocal, PumpRed, VehicleDesk.Kind.Petrol, "Petrol\nE to fill up");
            Pump(b, parent, L.PumpBLocal, PumpRed, VehicleDesk.Kind.Petrol, "Petrol\nE to fill up");
            Pump(b, parent, L.ChargerLocal, ChargeGreen, VehicleDesk.Kind.Charger, "Charger\nE to charge");
        }

        private static void Pump(CarMeshBuilder b, Transform parent, Vector3 p, Color32 color, VehicleDesk.Kind kind, string text)
        {
            b.Box(p + new Vector3(-1.4f, 0f, -0.7f), p + new Vector3(1.4f, 0.18f, 0.7f), Concrete);
            b.Box(p + new Vector3(-0.4f, 0.18f, -0.3f), p + new Vector3(0.4f, 1.8f, 0.3f), color);
            b.Box(p + new Vector3(-0.3f, 1.2f, 0.3f), p + new Vector3(0.3f, 1.6f, 0.32f), Dark);
            GameObject pump = Collider(parent, "TestPump", p + new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 1.8f, 0.6f));
            pump.AddComponent<VehicleDesk>().kind = kind;
            Label(parent, text, p + new Vector3(0f, 2.3f, 0.35f), new Vector2(1.6f, 0.6f), 0f, 0.5f);
        }

        private static void BuildGarage(CarMeshBuilder b, Transform parent)
        {
            // A brick workshop with an open front toward the north and a counter beside the door.
            float x0 = 70f;
            float x1 = 100f;
            float z0 = -45f;
            float z1 = -15f;
            b.Box(new Vector3(x0, 0f, z0), new Vector3(x1, 5f, z0 + 0.4f), Brick);
            b.Box(new Vector3(x0, 0f, z0), new Vector3(x0 + 0.4f, 5f, z1), Brick);
            b.Box(new Vector3(x1 - 0.4f, 0f, z0), new Vector3(x1, 5f, z1), Brick);
            b.Box(new Vector3(x0, 5f, z0), new Vector3(x1, 5.3f, z1), Concrete);
            b.Box(new Vector3(x0, 3.8f, z1 - 0.4f), new Vector3(x1, 5f, z1), Brick);
            Collider(parent, "TestGarageWall", new Vector3((x0 + x1) * 0.5f, 2.5f, z0 + 0.2f), new Vector3(x1 - x0, 5f, 0.4f));
            Collider(parent, "TestGarageWall", new Vector3(x0 + 0.2f, 2.5f, (z0 + z1) * 0.5f), new Vector3(0.4f, 5f, z1 - z0));
            Collider(parent, "TestGarageWall", new Vector3(x1 - 0.2f, 2.5f, (z0 + z1) * 0.5f), new Vector3(0.4f, 5f, z1 - z0));
            Collider(parent, "TestGarageRoof", new Vector3((x0 + x1) * 0.5f, 5.15f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.3f, z1 - z0));
            Vector3 c = L.GarageCounterLocal;
            b.Box(c + new Vector3(-1.2f, 0f, -0.4f), c + new Vector3(1.2f, 1.05f, 0.4f), Metal);
            GameObject counter = Collider(parent, "TestGarageCounter", c + new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 1.1f, 0.8f));
            counter.AddComponent<VehicleDesk>().kind = VehicleDesk.Kind.Garage;
            Label(parent, "GARAGE", new Vector3((x0 + x1) * 0.5f, 4.4f, z1 + 0.02f), new Vector2(12f, 1.1f), 0f, 1.6f);
            Label(parent, "Repairs and repair kits\nE at the counter", c + new Vector3(0f, 1.8f, 0.45f), new Vector2(2.6f, 0.7f), 0f, 0.6f);
        }

        private static void BuildGate(CarMeshBuilder b, Transform parent, Vector3 min, Vector3 max, string text)
        {
            float x = (min.x + max.x) * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side < 0 ? min.z - 0.4f : max.z + 0.4f;
                b.Box(new Vector3(x - 0.2f, 0f, z - 0.2f), new Vector3(x + 0.2f, 5f, z + 0.2f), SignBlue);
                Collider(parent, "TestGatePost", new Vector3(x, 2.5f, z), new Vector3(0.4f, 5f, 0.4f));
            }
            b.Box(new Vector3(x - 0.2f, 4.4f, min.z - 0.6f), new Vector3(x + 0.2f, 5.2f, max.z + 0.6f), SignBlue);
            Label(parent, text, new Vector3(x + 0.25f, 4.8f, (min.z + max.z) * 0.5f), new Vector2((max.z - min.z) + 1f, 0.7f), 90f, 0.6f);
        }

        /// <summary>A free-standing sign that sends a walking player elsewhere with E.</summary>
        private static void Sign(CarMeshBuilder b, Transform parent, Vector3 p, float yaw, string text, VehicleTravelPoint.Kind kind)
        {
            Quaternion r = Quaternion.Euler(0f, yaw, 0f);
            b.Box(p + new Vector3(-0.06f, 0f, -0.06f), p + new Vector3(0.06f, 2.2f, 0.06f), Metal);
            Vector3 a = p + r * new Vector3(-0.8f, 1.5f, 0.07f);
            Vector3 c = p + r * new Vector3(0.8f, 2.4f, 0.07f);
            b.Box(Vector3.Min(a, c) - new Vector3(0.03f, 0f, 0.03f), Vector3.Max(a, c) + new Vector3(0.03f, 0f, 0.03f), SignBlue);
            GameObject sign = Collider(parent, "TravelSign", p + new Vector3(0f, 1.6f, 0f), new Vector3(1.7f, 1.8f, 1.7f));
            sign.AddComponent<VehicleTravelPoint>().kind = kind;
            Label(parent, text, p + r * new Vector3(0f, 1.95f, 0.12f), new Vector2(1.5f, 0.8f), yaw, 0.6f);
            Label(parent, text, p + r * new Vector3(0f, 1.95f, -0.12f), new Vector2(1.5f, 0.8f), yaw + 180f, 0.6f);
        }

        // ---------------------------------------------------------------- city side

        /// <summary>In the city: the walking sign on the town hall square and the car gate at the west end of the north road.</summary>
        private static void BuildCitySide(Material material)
        {
            citySide = new GameObject("VehicleTestAreaCity");
            CarMeshBuilder b = new CarMeshBuilder();
            Sign(b, citySide.transform, L.CitySign, 270f, "Car test area\n(E to go)", VehicleTravelPoint.Kind.ToTestArea);
            BuildGate(b, citySide.transform, L.CityGateMin, L.CityGateMax, "Car test area");
            Renderer(citySide.transform, "CitySideVisual", b.ToMesh("Test area signs"), material);
        }

        // ---------------------------------------------------------------- helpers

        private static void Slab(CarMeshBuilder b, Transform parent, string name, float x0, float x1, float z0, float z1, float top, Color32 color)
        {
            Collider(parent, name, new Vector3((x0 + x1) * 0.5f, top - 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 1f, z1 - z0));
            b.Quad(new Vector3(x0, top, z0), new Vector3(x0, top, z1), new Vector3(x1, top, z1), new Vector3(x1, top, z0), color);
        }

        private static GameObject Collider(Transform parent, string name, Vector3 localCentre, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCentre;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            return go;
        }

        private static GameObject Renderer(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.lightProbeUsage = LightProbeUsage.Off;
            if (HeadlessMode.Active)
            {
                r.enabled = false;
            }
            return go;
        }

        private static void Label(Transform parent, string text, Vector3 localPosition, Vector2 size, float yaw, float maxSize)
        {
            if (HeadlessMode.Active)
            {
                return;
            }
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            // A TextMeshPro label reads from -Z, so it gets half a turn on top of the yaw it should face.
            go.transform.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f);
            go.layer = 10;
            TextMeshPro label = go.AddComponent<TextMeshPro>();
            label.text = text;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.2f;
            label.fontSizeMax = maxSize;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.rectTransform.sizeDelta = size;
            label.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
