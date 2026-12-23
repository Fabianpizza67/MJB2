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

        private readonly PhoneUi ui = new PhoneUi { Dials = true };
        /// <summary>The centre screen keeps its own: it remembers what is being typed.</summary>
        private readonly PhoneUi screenUi = new PhoneUi { CarScreen = true };
        private readonly CarCluster cluster = new CarCluster();
        private RenderTexture screenTexture;
        private RenderTexture clusterTexture;
        private Material screenMaterial;
        private Material clusterMaterial;
        private GameObject root;
        private float nextPaint;
        private float shownBrightness = -1f;
        private const float PointSeconds = 0.05f;
        private const float OffScreen = 0.02f;
        private const float OffDials = 0.22f;
        private bool shownOn = true;
        private bool pointInside;
        private Vector2 pointAt;
        private bool pointHeld;
        private Vector2 pointDownAt;
        private bool pointClick;
        private Vector2 pointDrag;
        private float pointWheel;

        public VehicleNet Car { get; private set; }

        public bool HasScreen => screenTexture != null;

        public RenderTexture ScreenTexture => screenTexture;

        public RenderTexture ClusterTexture => clusterTexture;

        public int Paints { get; private set; }

        /// <summary>Seconds between two pictures: 5 per second on Low, 12 on Medium, 20 on High.</summary>
        public static float Interval => QualityTier.Current == GraphicsPreset.Low ? 0.2f : QualityTier.Current == GraphicsPreset.Medium ? 1f / 12f : 0.05f;

        /// <summary>Pixels per unit of the pictures: 1 on Low, 1.5 on Medium, 2 on High.</summary>
        public static float Sharpness => QualityTier.Current == GraphicsPreset.Low ? 1f : QualityTier.Current == GraphicsPreset.Medium ? 1.5f : 2f;

        /// <summary>Between two pictures the looks, drags and clicks of several frames come together; a click is drawn (and used) at once.</summary>
        public void Point(bool inside, Vector2 at, bool held, Vector2 downAt, bool click, Vector2 drag, float wheel)
        {
            bool changed = inside != pointInside || click || wheel != 0f || held != pointHeld || drag != Vector2.zero;
            pointInside = inside;
            pointAt = at;
            pointHeld = held;
            pointDownAt = downAt;
            pointClick |= click;
            pointDrag += drag;
            pointWheel += wheel;
            if (changed)
            {
                nextPaint = Mathf.Min(nextPaint, Time.unscaledTime + (click ? 0f : PointSeconds));
            }
        }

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
            CabinLayout cabin = new CabinLayout(model, car.Layout);
            float sharp = Sharpness;
            root = new GameObject("Displays");
            root.transform.SetParent(car.VisualRoot, false);

            clusterTexture = NewTexture("Car instruments", CarCluster.Width, CarCluster.Height, sharp);
            clusterMaterial = NewMaterial(materials.mirror, clusterTexture);
            NewQuad("Instruments", clusterMaterial, cabin.instruments);

            VehicleScreen kind = model.Screen;
            if (kind != VehicleScreen.None)
            {
                Vector2 units = CarScreen.SizeOf(kind);
                screenTexture = NewTexture("Car screen", units.x, units.y, sharp);
                screenMaterial = NewMaterial(materials.mirror, screenTexture);
                NewQuad("CentreScreen", screenMaterial, cabin.screen);
            }
            shownBrightness = -1f;
            shownOn = !car.Cabin.Powered;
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

        /// <summary>A quad facing the back of the car, at its place in the dashboard, with its picture the right way round for the people inside.</summary>
        private void NewQuad(string name, Material material, CabinPanel place)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = place.centre;
            go.transform.localRotation = place.rotation;
            float w = place.size.x * 0.5f;
            float h = place.size.y * 0.5f;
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
            if (Car == null || Event.current.type != EventType.Repaint)
            {
                return;
            }
            bool on = Car.Cabin.Powered;
            if (on != shownOn)
            {
                shownOn = on;
                shownBrightness = -1f;
                nextPaint = 0f;
            }
            if (Time.unscaledTime < nextPaint)
            {
                return;
            }
            nextPaint = Time.unscaledTime + Interval;
            if (!on)
            {
                Darken();
                return;
            }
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
            ui.Begin(new Rect(0f, 0f, CarCluster.Width, CarCluster.Height), false);
            cluster.Draw(ui, screen, Car);
            ui.End();
            if (screenTexture != null)
            {
                Vector2 units = CarScreen.SizeOf(screen.Kind);
                Begin(screenTexture, units.x, units.y);
                screenUi.BeginPointed(new Rect(0f, 0f, units.x, units.y), pointInside, pointAt, pointHeld, pointDownAt, pointClick, pointDrag, pointWheel);
                screen.Draw(screenUi);
                if (pointInside)
                {
                    DrawPoint();
                }
                screenUi.End();
                // Once used, a click does not count for the next picture.
                pointClick = false;
                pointDrag = Vector2.zero;
                pointWheel = 0f;
            }
            RenderTexture.active = active;
            GL.PopMatrix();
            GUI.matrix = matrix;
        }

        /// <summary>Without power the screens are black and dials are only just there; nothing is drawn.</summary>
        private void Darken()
        {
            if (shownBrightness == 0f)
            {
                return;
            }
            shownBrightness = 0f;
            float dials = Car.Model.driver_display ? OffScreen : OffDials;
            clusterMaterial.SetColor(BaseColor, new Color(dials, dials, dials, 1f));
            screenMaterial?.SetColor(BaseColor, new Color(OffScreen, OffScreen, OffScreen, 1f));
        }

        /// <summary>From here on everything is drawn into the texture, in the display's own units.</summary>
        private void Begin(RenderTexture target, float width, float height)
        {
            RenderTexture.active = target;
            GL.Clear(false, true, Color.black);
            GL.LoadPixelMatrix(0f, target.width, target.height, 0f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(target.width / width, target.height / height, 1f));
        }

        /// <summary>A soft ring where the look hits the screen.</summary>
        private void DrawPoint()
        {
            screenUi.Fill(new Rect(pointAt.x - 6f, pointAt.y - 6f, 12f, 12f), new Color(0f, 0f, 0f, 0.35f), 6f);
            screenUi.Fill(new Rect(pointAt.x - 4f, pointAt.y - 4f, 8f, 8f), new Color(1f, 1f, 1f, 0.8f), 4f);
        }

        public PhoneUi ScreenUi => screenUi;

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
