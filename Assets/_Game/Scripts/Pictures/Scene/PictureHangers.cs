using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Pictures.Scene
{
    /// <summary>
    /// Shows the pictures of one room, and the televisions that show a camera (a number below 0). Every picture is one small mesh with the material of that picture, which <see cref="PictureClient"/> keeps as long as it hangs somewhere.
    /// </summary>
    public sealed class PictureHangers : MonoBehaviour
    {
        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        private struct Corner
        {
            public Vector3 position;
            public Color32 colour;
            public Vector2 uv;
        }

        private sealed class Hanger
        {
            public long picture;
            public List<PicturePlace> places;
            public Mesh mesh;
            public MeshRenderer renderer;
            public Vector2Int size;
        }

        private readonly List<Hanger> hangers = new List<Hanger>();

        /// <summary>Null when there are none.</summary>
        public static PictureHangers Show(Transform parent, List<PicturePlace> places)
        {
            PictureHangers all = null;
            for (int i = 0; i < places.Count; i++)
            {
                if (places[i].picture == 0)
                {
                    continue;
                }
                if (all == null)
                {
                    GameObject go = new GameObject("Pictures");
                    go.transform.SetParent(parent, false);
                    all = go.AddComponent<PictureHangers>();
                }
                all.Add(places[i]);
            }
            all?.Begin();
            return all;
        }

        private void Add(PicturePlace place)
        {
            Hanger h = hangers.Find(o => o.picture == place.picture);
            if (h == null)
            {
                hangers.Add(h = new Hanger { picture = place.picture, places = new List<PicturePlace>() });
            }
            h.places.Add(place);
        }

        private void Begin()
        {
            for (int i = 0; i < hangers.Count; i++)
            {
                Hanger h = hangers[i];
                GameObject go = new GameObject("Picture " + h.picture);
                go.transform.SetParent(transform, false);
                h.renderer = go.AddComponent<MeshRenderer>();
                h.renderer.sharedMaterial = h.picture < 0 ? CameraFeeds.Hold(-h.picture, h.places) : PictureClient.Hold(h.picture);
                h.renderer.shadowCastingMode = ShadowCastingMode.Off;
                h.renderer.receiveShadows = false;
                h.renderer.lightProbeUsage = LightProbeUsage.Off;
                h.renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                h.mesh = new Mesh { name = "Picture", hideFlags = HideFlags.DontSave };
                go.AddComponent<MeshFilter>().sharedMesh = h.mesh;
                Fit(h);
            }
            PictureClient.Came += OnCame;
        }

        private void OnCame(long picture)
        {
            for (int i = 0; i < hangers.Count; i++)
            {
                if (hangers[i].picture == picture)
                {
                    Fit(hangers[i]);
                }
            }
        }

        /// <summary>The middle of the picture, as much as fits in the frame without stretching it.</summary>
        private static void Fit(Hanger h)
        {
            Texture2D picture = h.picture < 0 ? null : PictureClient.Loaded(h.picture);
            Vector2Int size = h.picture < 0 ? CameraFeeds.Shape : picture != null ? new Vector2Int(picture.width, picture.height) : Vector2Int.one;
            if (h.size == size)
            {
                return;
            }
            h.size = size;
            Corner[] corners = new Corner[h.places.Count * 4];
            ushort[] triangles = new ushort[h.places.Count * 6];
            for (int i = 0; i < h.places.Count; i++)
            {
                PicturePlace p = h.places[i];
                float frame = p.wide / Mathf.Max(0.01f, p.high);
                float own = picture != null || h.picture < 0 ? (float)size.x / size.y : frame;
                float u = own > frame ? 0.5f * (1f - frame / own) : 0f;
                float v = own < frame ? 0.5f * (1f - own / frame) : 0f;
                int at = i * 4;
                corners[at] = Make(p.a, p.light.x, p.glow, u, v);
                corners[at + 1] = Make(p.b, p.light.y, p.glow, 1f - u, v);
                corners[at + 2] = Make(p.c, p.light.z, p.glow, 1f - u, 1f - v);
                corners[at + 3] = Make(p.d, p.light.w, p.glow, u, 1f - v);
                int t = i * 6;
                triangles[t] = (ushort)at;
                triangles[t + 1] = (ushort)(at + 2);
                triangles[t + 2] = (ushort)(at + 1);
                triangles[t + 3] = (ushort)at;
                triangles[t + 4] = (ushort)(at + 3);
                triangles[t + 5] = (ushort)(at + 2);
            }
            h.mesh.Clear();
            h.mesh.SetVertexBufferParams(corners.Length, Layout);
            h.mesh.SetVertexBufferData(corners, 0, 0, corners.Length);
            h.mesh.SetTriangles(triangles, 0);
            h.mesh.RecalculateBounds();
        }

        private static Corner Make(Vector3 at, float light, float glow, float u, float v)
        {
            return new Corner { position = at, colour = new Color32((byte)(Mathf.Clamp01(light) * 255f), (byte)(Mathf.Clamp01(glow) * 255f), 0, 255), uv = new Vector2(u, v) };
        }

        private void OnDestroy()
        {
            PictureClient.Came -= OnCame;
            for (int i = 0; i < hangers.Count; i++)
            {
                if (hangers[i].picture < 0)
                {
                    CameraFeeds.Release(-hangers[i].picture, hangers[i].places);
                }
                else
                {
                    PictureClient.Release(hangers[i].picture);
                }
                Destroy(hangers[i].mesh);
            }
        }
    }
}
