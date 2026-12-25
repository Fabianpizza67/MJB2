using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.Island
{
    /// <summary>
    /// Puts all texts of a cell or a room in one mesh, so a street full of names and house numbers is one draw call. One hidden text object lays
    /// the letters out; a few texts are done per frame.
    /// </summary>
    public sealed class SignTexts
    {
        private static TextMeshPro writer;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color32> colours = new List<Color32>();
        private readonly List<Vector4> uv0 = new List<Vector4>();
        private readonly List<Vector2> uv1 = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();
        private readonly List<SignText> texts;
        private int next;

        public SignTexts(List<SignText> texts)
        {
            this.texts = texts;
        }

        public bool Done => next >= texts.Count;

        public static Material Material => Writer().fontSharedMaterial;

        private static TextMeshPro Writer()
        {
            if (writer == null)
            {
                GameObject go = new GameObject("SignWriter") { hideFlags = HideFlags.HideAndDontSave };
                writer = go.AddComponent<TextMeshPro>();
                writer.alignment = TextAlignmentOptions.Center;
                writer.fontStyle = FontStyles.Bold;
                writer.textWrappingMode = TextWrappingModes.NoWrap;
                writer.overflowMode = TextOverflowModes.Overflow;
                writer.rectTransform.sizeDelta = new Vector2(20f, 4f);
                writer.GetComponent<MeshRenderer>().enabled = false;
                go.SetActive(Application.isPlaying);
            }
            return writer;
        }

        /// <summary>
        /// The letters are drawn with the numbers of a colour as they are, which makes every colour but white come out too light: dark ink looks grey. This is the
        /// colour to give to a text that must really look like <paramref name="c"/>.
        /// </summary>
        public static Color32 Ink(Color32 c)
        {
            Color lin = ((Color)c).linear;
            lin.a = c.a / 255f;
            return lin;
        }

        /// <summary>Lays out at most <paramref name="count"/> more texts.</summary>
        public void Step(int count)
        {
            for (; count > 0 && next < texts.Count; count--, next++)
            {
                Add(texts[next]);
            }
        }

        private void Add(SignText sign)
        {
            TextMeshPro w = Writer();
            w.text = sign.text;
            w.fontSize = sign.size.y * 9f;
            w.color = sign.colour;
            w.ForceMeshUpdate(true, true);
            TMP_TextInfo info = w.textInfo;
            float width = w.textBounds.size.x;
            float scale = width > sign.size.x && width > 0.001f ? sign.size.x / width : 1f;
            Vector3 middle = w.textBounds.center;
            // A text reads from -z; the signs look towards +z.
            Quaternion turn = Quaternion.Euler(0f, sign.yaw + 180f, 0f);
            Vector3 normal = turn * Vector3.back;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo letter = info.characterInfo[i];
                if (!letter.isVisible || letter.materialReferenceIndex != 0)
                {
                    continue;
                }
                TMP_MeshInfo mesh = info.meshInfo[0];
                int from = letter.vertexIndex;
                int first = vertices.Count;
                for (int v = 0; v < 4; v++)
                {
                    vertices.Add(sign.position + turn * ((mesh.vertices[from + v] - middle) * scale));
                    normals.Add(normal);
                    colours.Add(sign.colour);
                    uv0.Add(mesh.uvs0[from + v]);
                    uv1.Add(mesh.uvs2[from + v]);
                }
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
                triangles.Add(first);
            }
        }

        public GameObject ToObject(Transform parent)
        {
            if (vertices.Count == 0)
            {
                return null;
            }
            Mesh mesh = new Mesh { name = "Texts", hideFlags = HideFlags.DontSave };
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(true);
            return IslandWorld.MeshObject(parent, "Texts", mesh, Material, false);
        }
    }
}
