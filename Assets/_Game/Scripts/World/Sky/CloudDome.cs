using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World
{
    /// <summary>
    /// The volumetric clouds of High and Ultra. They are painted into a round picture of the sky, a small strip at a time, so every frame costs about
    /// the same; the sky glides from one finished picture to the next while the wind moves both. Made and thrown away with the quality level.
    /// </summary>
    public sealed class CloudDome : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private const int Strips = 64;
        private const float CycleSeconds = 4f;
        private const float WindMetres = 9f;
        /// <summary>The clouds hang about this high; the wind on the sky is counted in this.</summary>
        private const float Height = 1700f;

        private static readonly int NoiseId = Shader.PropertyToID("_Noise");
        private static readonly int ShapeId = Shader.PropertyToID("_CloudShape");
        private static readonly int SunId = Shader.PropertyToID("_CloudSun");
        private static readonly int BlownId = Shader.PropertyToID("_CloudBlown");
        private static readonly int AId = Shader.PropertyToID("_CityCloudsA");
        private static readonly int BId = Shader.PropertyToID("_CityCloudsB");
        private static readonly int MixId = Shader.PropertyToID("_CityCloudsMix");
        private static readonly int WindId = Shader.PropertyToID("_CityCloudsWind");

        private readonly RenderTexture[] pictures = new RenderTexture[3];
        private readonly float[] takenAt = new float[3];
        private Material material;
        private CommandBuffer commands;
        private int size;
        private int strip;
        /// <summary>The oldest shown picture; the next one is newer and the third is being painted.</summary>
        private int oldest;
        private float progress;
        private float startedAt;
        private bool whole = true;

        /// <summary>Where the wind blows to, about east like most days.</summary>
        private static readonly Vector2 Wind = new Vector2(0.94f, 0.34f);

        /// <summary>For pictures: paint everything at once next frame.</summary>
        public void PaintWhole()
        {
            whole = true;
        }

        private void OnDisable()
        {
            Drop();
        }

        private void OnDestroy()
        {
            Drop();
            if (material != null)
            {
                Destroy(material);
            }
            commands?.Release();
        }

        private void Drop()
        {
            CityAtmosphere.Volumetric = false;
            size = 0;
            for (int i = 0; i < pictures.Length; i++)
            {
                if (pictures[i] != null)
                {
                    pictures[i].Release();
                    Destroy(pictures[i]);
                    pictures[i] = null;
                }
            }
        }

        private bool Prepare(int wanted)
        {
            if (material == null)
            {
                Material source = Resources.Load<Material>("World/Clouds");
                if (source == null || !source.shader.isSupported)
                {
                    return false;
                }
                material = new Material(source) { hideFlags = HideFlags.DontSave };
                commands = new CommandBuffer { name = "City clouds" };
            }
            if (size == wanted)
            {
                return true;
            }
            Drop();
            size = wanted;
            for (int i = 0; i < pictures.Length; i++)
            {
                pictures[i] = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "City clouds " + i, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave
                };
                pictures[i].Create();
            }
            whole = true;
            return true;
        }

        /// <summary>Paints a bit. Called by SkyController after the air of this frame is known.</summary>
        public void Step(Vector3 sunWay, bool ultra)
        {
            if (!Prepare(ultra ? 1536 : 896))
            {
                return;
            }
            float now = Time.time;
            if (whole)
            {
                whole = false;
                for (int i = 0; i < pictures.Length; i++)
                {
                    takenAt[i] = now;
                    Paint(pictures[i], 0, Strips, now, sunWay, ultra);
                }
                oldest = 0;
                strip = 0;
                progress = 0f;
                startedAt = now;
            }
            else
            {
                progress = Mathf.Min(1f, progress + Time.deltaTime / CycleSeconds);
                int until = Mathf.Min(Strips, Mathf.FloorToInt(progress * Strips));
                int painted = (oldest + 2) % 3;
                if (strip == 0)
                {
                    takenAt[painted] = startedAt;
                }
                if (until > strip)
                {
                    Paint(pictures[painted], strip, until, startedAt, sunWay, ultra);
                    strip = until;
                }
                if (progress >= 1f)
                {
                    oldest = (oldest + 1) % 3;
                    strip = 0;
                    progress = 0f;
                    startedAt = now;
                }
            }
            int newer = (oldest + 1) % 3;
            Shader.SetGlobalTexture(AId, pictures[oldest]);
            Shader.SetGlobalTexture(BId, pictures[newer]);
            Shader.SetGlobalVector(MixId, new Vector4(Mathf.SmoothStep(0f, 1f, progress), now - takenAt[oldest], now - takenAt[newer], 0f));
            Shader.SetGlobalVector(WindId, new Vector4(-Wind.x, -Wind.y, 0f, 0f) * (WindMetres / Height));
            CityAtmosphere.Volumetric = true;
        }

        private void Paint(RenderTexture target, int from, int until, float time, Vector3 sunWay, bool ultra)
        {
            float shut = CityAtmosphere.Overcast;
            material.SetVector(ShapeId, new Vector4(Mathf.Lerp(0.30f, 1f, shut), ultra ? 64f : 40f, ultra ? 6f : 4f, 1f));
            material.SetVector(SunId, sunWay);
            // The wind and the hour of the day: tomorrow the sky is another one.
            float day = System.DateTime.UtcNow.DayOfYear * 1733f;
            Vector2 blown = -Wind * (time * WindMetres) + new Vector2(day, day * 0.37f);
            material.SetVector(BlownId, new Vector4(blown.x, blown.y, time * 0.0008f, 0f));
            commands.Clear();
            commands.SetRenderTarget(target, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            int y = size * from / Strips;
            int high = size * until / Strips - y;
            commands.SetViewport(new Rect(0, 0, size, size));
            commands.EnableScissorRect(new Rect(0, y, size, high));
            commands.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
            commands.DisableScissorRect();
            Graphics.ExecuteCommandBuffer(commands);
        }
    }
}
