using CityGame.Phones.UI;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// The lit screens in the car the local player sits in: one small texture for the centre screen and one for the instruments, drawn
    /// with the same controls as the phone, on two quads just in front of the dashboard. Every other car only has dark glass, so screens
    /// cost nothing there. The pictures are refreshed a few times per second (see <see cref="Interval"/>), not every frame.
    /// </summary>
    public sealed class CarDisplays
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private readonly PhoneUi ui = new PhoneUi();
        private readonly CarCluster cluster = new CarCluster();
        private RenderTexture screenTexture;
        private RenderTexture clusterTexture;
        private Material screenMaterial;
        private Material clusterMaterial;
        private GameObject root;
        private float nextPaint;
        private float shownBrightness = -1f;

        public VehicleNet Car { get; private set; }

        public bool HasScreen => screenTexture != null;

        public RenderTexture ScreenTexture => screenTexture;

        public RenderTexture ClusterTexture => clusterTexture;

        public int Paints { get; private set; }

        /// <summary>Seconds between two pictures: 5 per second on Low, 12 on Medium, 20 on High.</summary>
        public static float Interval => QualityTier.Current == GraphicsPreset.Low ? 0.2f : QualityTier.Current == GraphicsPreset.Medium ? 1f / 12f : 0.05f;

        public void Show(VehicleNet car)
        {
            Release();
            VehicleMaterials materials = VehicleMaterials.Get();
            if (car == null || car.VisualRoot == null || materials == null || materials.mirror == null)
            {
                return;
            }
            Car = car;
            VehicleModelConfig model = car.Model;
            VehicleStyle style = VehicleStyle.For(model, car.Layout);
            float sharp = QualityTier.Current == GraphicsPreset.Low ? 1f : 1.6f;
            root = new GameObject("Displays");
            root.transform.SetParent(car.VisualRoot, false);

            clusterTexture = NewTexture("Car instruments", CarCluster.Width, CarCluster.Height, sharp);
            clusterMaterial = NewMaterial(materials.mirror, clusterTexture);
            float dashBack = car.Layout.dashZ - 0.05f;
            float driver = car.Layout.seatTop[0].x;
            NewQuad("Instruments", clusterMaterial, new Vector3(driver, style.beltY + 0.03f, dashBack + 0.088f), 0.32f, 0.14f, 0f);

            VehicleScreen kind = model.Screen;
            if (kind != VehicleScreen.None)
            {
                Vector2 units = CarScreen.SizeOf(kind);
                screenTexture = NewTexture("Car screen", units.x, units.y, sharp);
                screenMaterial = NewMaterial(materials.mirror, screenTexture);
                float width = kind == VehicleScreen.Big ? 0.38f : kind == VehicleScreen.Small ? 0.17f : 0.27f;
                float height = width * units.y / units.x;
                float x = kind == VehicleScreen.Big ? 0.06f : 0.01f;
                NewQuad("CentreScreen", screenMaterial, new Vector3(x, style.beltY - 0.06f + height * 0.5f, dashBack + 0.085f), width, height, 12f);
            }
            shownBrightness = -1f;
            nextPaint = 0f;
        }

        private static RenderTexture NewTexture(string name, float width, float height, float sharp)
        {
            RenderTexture texture = new RenderTexture(Mathf.RoundToInt(width * sharp), Mathf.RoundToInt(height * sharp), 0, RenderTextureFormat.ARGB32)
            {
                name = name, antiAliasing = 1, useMipMap = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            texture.Create();
            return texture;
        }

        private static Material NewMaterial(Material like, Texture texture)
        {
            Material material = new Material(like) { name = like.name + " (screen)" };
            material.SetTexture(BaseMap, texture);
            return material;
        }

        /// <summary>A quad facing the back of the car, leaning back a little, with its picture the right way round for the people inside.</summary>
        private void NewQuad(string name, Material material, Vector3 at, float width, float height, float lean)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(lean, 0f, 0f);
            float w = width * 0.5f;
            float h = height * 0.5f;
            Mesh mesh = new Mesh
            {
                name = name,
                vertices = new[] { new Vector3(-w, -h, 0f), new Vector3(-w, h, 0f), new Vector3(w, h, 0f), new Vector3(w, -h, 0f) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                colors32 = new[] { (Color32)Color.white, (Color32)Color.white, (Color32)Color.white, (Color32)Color.white },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>From OnGUI, in the repaint: draws both pictures when it is time.</summary>
        public void Paint(CarScreen screen)
        {
            if (Car == null || Event.current.type != EventType.Repaint || Time.unscaledTime < nextPaint)
            {
                return;
            }
            nextPaint = Time.unscaledTime + Interval;
            Paints++;
            if (shownBrightness != CarScreenPrefs.Brightness)
            {
                shownBrightness = CarScreenPrefs.Brightness;
                Color colour = new Color(shownBrightness, shownBrightness, shownBrightness, 1f);
                clusterMaterial.SetColor(BaseColor, colour);
                screenMaterial?.SetColor(BaseColor, colour);
            }
            Matrix4x4 matrix = GUI.matrix;
            RenderTexture active = RenderTexture.active;
            GL.PushMatrix();
            Begin(clusterTexture, CarCluster.Width, CarCluster.Height);
            cluster.Draw(ui, screen, Car);
            ui.End();
            if (screenTexture != null)
            {
                Vector2 units = CarScreen.SizeOf(screen.Kind);
                Begin(screenTexture, units.x, units.y);
                screen.Draw(ui);
                ui.End();
            }
            RenderTexture.active = active;
            GL.PopMatrix();
            GUI.matrix = matrix;
        }

        /// <summary>From here on everything is drawn into the texture, in the display's own units.</summary>
        private void Begin(RenderTexture target, float width, float height)
        {
            RenderTexture.active = target;
            GL.Clear(false, true, Color.black);
            GL.LoadPixelMatrix(0f, target.width, target.height, 0f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(target.width / width, target.height / height, 1f));
            ui.Begin(new Rect(0f, 0f, width, height), false);
        }

        public void PaintNow()
        {
            nextPaint = 0f;
        }

        public void Release()
        {
            Car = null;
            if (root != null)
            {
                foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
                {
                    Object.Destroy(filter.sharedMesh);
                }
                Object.Destroy(root);
                root = null;
            }
            Free(ref screenTexture);
            Free(ref clusterTexture);
            Free(ref screenMaterial);
            Free(ref clusterMaterial);
        }

        private static void Free(ref RenderTexture texture)
        {
            if (texture != null)
            {
                texture.Release();
                Object.Destroy(texture);
            }
            texture = null;
        }

        private static void Free(ref Material material)
        {
            if (material != null)
            {
                Object.Destroy(material);
            }
            material = null;
        }
    }
}
