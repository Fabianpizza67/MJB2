using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>The textures of the houses: walls, roofs and wood for close by, and the pictures of the rooms behind closed windows.</summary>
    public static partial class LookAssets
    {
        private const int WallSize = 512;
        private const int RoomSize = 256;

        /// <summary>In the order of the shader CityGame/Island (WallScale and so on).</summary>
        private static readonly SurfaceTextures.Sampler[] WallSamplers = { SurfaceTextures.Brick, SurfaceTextures.RoofTiles, SurfaceTextures.WoodPlanks, SurfaceTextures.Plaster, Rough };

        [MenuItem("City/Make Wall Textures", priority = 43)]
        public static void Walls()
        {
            Texture2DArray array = new Texture2DArray(WallSize, WallSize, WallSamplers.Length, TextureFormat.BC7, true, true)
            {
                name = "WallTextures", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            for (int layer = 0; layer < WallSamplers.Length; layer++)
            {
                Color[] pixels = new Color[WallSize * WallSize];
                SurfaceTextures.Sampler sampler = WallSamplers[layer];
                System.Threading.Tasks.Parallel.For(0, WallSize, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, y =>
                {
                    for (int x = 0; x < WallSize; x++)
                    {
                        sampler((x + 0.5f) / WallSize, (y + 0.5f) / WallSize, out Color albedo, out float height);
                        pixels[y * WallSize + x] = new Color(albedo.r, albedo.g, albedo.b, Mathf.Clamp01(height));
                    }
                });
                // Around middle grey, so that the colour of a house stays its own.
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < pixels.Length; i++)
                {
                    sum += new Vector3(pixels[i].r * pixels[i].r, pixels[i].g * pixels[i].g, pixels[i].b * pixels[i].b);
                }
                float middle = (sum.x + sum.y + sum.z) / (3f * pixels.Length);
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color c = pixels[i];
                    float f = 0.5f / middle;
                    pixels[i] = new Color(Mathf.Clamp01(c.r * c.r * f), Mathf.Clamp01(c.g * c.g * f), Mathf.Clamp01(c.b * c.b * f), c.a);
                }
                Texture2D one = new Texture2D(WallSize, WallSize, TextureFormat.RGBA32, true, true);
                one.SetPixels(pixels);
                Into(array, one, layer);
            }
            array.Apply(false, true);
            Texture2DArray saved = Keep(array, Folder + "WallTextures.asset");
            Material island = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Island.mat");
            island.SetTexture("_Walls", saved);
            EditorUtility.SetDirty(island);
            // Another scene is opened after this: what is not saved would be forgotten.
            AssetDatabase.SaveAssets();
        }

        private static void Into(Texture2DArray array, Texture2D one, int layer)
        {
            one.Apply(true);
            EditorUtility.CompressTexture(one, TextureFormat.BC7, TextureCompressionQuality.Normal);
            for (int mip = 0; mip < one.mipmapCount; mip++)
            {
                array.SetPixelData(one.GetPixelData<byte>(mip), mip, layer);
            }
            Object.DestroyImmediate(one);
        }

        /// <summary>Sand, soil and old concrete: grains and shallow dips.</summary>
        private static void Rough(float u, float v, out Color albedo, out float height)
        {
            float large = TextureGen.Fbm(u, v, 6, 4, 201);
            float small = TextureGen.Fbm(u, v, 64, 3, 203);
            float grain = TextureGen.Noise(u, v, 256, 205);
            float tone = 0.72f + 0.22f * (large - 0.5f) + 0.18f * (small - 0.5f) + 0.08f * (grain - 0.5f);
            albedo = new Color(tone, tone, tone, 1f);
            height = large * 0.45f + small * 0.4f + grain * 0.15f;
        }

        [MenuItem("City/Make Pictures Behind Windows", priority = 44)]
        public static void Rooms()
        {
            const int count = MadeUpRooms.Homes + MadeUpRooms.Work;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            float lines = Shader.GetGlobalFloat("_CityLines");
            Shader.SetGlobalFloat("_CityLines", 1f);
            Shader.SetGlobalFloat("_CityFlicker", 1f);
            Shader.DisableKeyword(QualityMaterials.LightKeyword);
            RenderSettings.fog = false;
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 20f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            // Exactly the open front of the room, from four metres before it.
            camera.transform.SetPositionAndRotation(new Vector3(0f, MapLayout.SidewalkTop + MadeUpRooms.High * 0.5f, 4f), Quaternion.Euler(0f, 180f, 0f));
            camera.projectionMatrix = Matrix4x4.Frustum(-0.25f, 0.25f, -0.25f * MadeUpRooms.High / MadeUpRooms.Wide, 0.25f * MadeUpRooms.High / MadeUpRooms.Wide, 0.5f, 20f);
            RenderTexture target = new RenderTexture(RoomSize * 4, RoomSize * 4, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            RenderTexture small = new RenderTexture(RoomSize, RoomSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture half = new RenderTexture(RoomSize * 2, RoomSize * 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            Texture2DArray array = new Texture2DArray(RoomSize, RoomSize, count, TextureFormat.BC7, true, false)
            {
                name = "WindowRooms", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2
            };
            RenderTexture before = RenderTexture.active;
            for (int i = 0; i < count; i++)
            {
                Mesh mesh = MadeUpRooms.Make(i).ToMesh("Room");
                GameObject room = IslandWorld.MeshObject(null, "Room", mesh, IslandWorld.Material, false);
                camera.Render();
                Graphics.Blit(target, half);
                Graphics.Blit(half, small);
                RenderTexture.active = small;
                Texture2D one = new Texture2D(RoomSize, RoomSize, TextureFormat.RGBA32, true, false);
                one.ReadPixels(new Rect(0f, 0f, RoomSize, RoomSize), 0, 0);
                RenderTexture.active = before;
                Into(array, one, i);
                Object.DestroyImmediate(room);
                Object.DestroyImmediate(mesh);
            }
            array.Apply(false, true);
            camera.targetTexture = null;
            Shader.SetGlobalFloat("_CityLines", lines);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(small);
            Object.DestroyImmediate(half);
            Texture2DArray saved = Keep(array, Folder + "WindowRooms.asset");
            Material island = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Island.mat");
            island.SetTexture("_Rooms", saved);
            EditorUtility.SetDirty(island);
            Material window = MaterialFor("Window", "CityGame/Window");
            window.SetTexture("_Rooms", saved);
            EditorUtility.SetDirty(window);
            MaterialFor("Pane", "CityGame/Pane");
        }
    }
}
