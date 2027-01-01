using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Core;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Housing.Scene;
using CityGame.Settings;
using CityGame.World;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CityGame.Pictures.Scene
{
    /// <summary>
    /// What televisions show of the cameras in the same building. One small camera for everything goes from one to the next: at most one picture in a frame, a
    /// few each second, and only of cameras whose television somebody can see now. The numbers are in <see cref="LimitsOf"/>. Nothing is kept.
    /// </summary>
    public sealed class CameraFeeds : MonoBehaviour, IVisualOnly
    {
        public struct Limits
        {
            /// <summary>Pictures each second, for all televisions together.</summary>
            public int rate;

            /// <summary>How many cameras at the same time. Others stand still.</summary>
            public int cameras;
            public int wide;
        }

        /// <summary>All pictures are 16 to 9.</summary>
        public static readonly Vector2Int Shape = new Vector2Int(16, 9);

        private const float LookEvery = 0.2f;
        private const float SeenFrom = 14f;
        private const float FarPlane = 45f;

        private sealed class Feed
        {
            public long camera;
            public int users;
            public readonly List<List<PicturePlace>> screens = new List<List<PicturePlace>>();
            public Material material;
            public RenderTexture picture;
            public bool drawn;
            public float away;

            /// <summary>The channel of a player instead of a camera, or 0.</summary>
            public long channel;
            public bool seen;
        }

        private static readonly List<Feed> Feeds = new List<Feed>();
        private static readonly List<Feed> Now = new List<Feed>();
        private static readonly Plane[] Sides = new Plane[6];
        private static readonly RaycastHit[] Hits = new RaycastHit[8];
        private static CameraFeeds instance;
        private static Material source;
        private static Texture2D nothing;
        private Camera eye;
        private RenderTexture work;
        private RenderPipeline.StandardRequest request;
        private float nextLook;
        private float nextPicture;
        private int turn;

        /// <summary>Pictures drawn since the start, for measuring.</summary>
        public static int Drawn { get; private set; }

        /// <summary>How many cameras are drawn now.</summary>
        public static int Active => Now.Count;

        public static Limits LimitsOf(GraphicsPreset level)
        {
            switch (level)
            {
                case GraphicsPreset.Low: return new Limits { rate = 5, cameras = 1, wide = 192 };
                case GraphicsPreset.Medium: return new Limits { rate = 12, cameras = 2, wide = 256 };
                case GraphicsPreset.High: return new Limits { rate = 24, cameras = 3, wide = 384 };
                default: return new Limits { rate = 40, cameras = 4, wide = 512 };
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Feeds.Clear();
            Now.Clear();
            instance = null;
            Drawn = 0;
        }

        /// <summary>The material of every television that shows this camera. Call <see cref="Release"/> when it goes.</summary>
        internal static Material Hold(long camera, List<PicturePlace> screens)
        {
            Feed f = Feeds.Find(o => o.camera == camera);
            if (f == null)
            {
                if (source == null)
                {
                    source = Resources.Load<Material>("World/Picture");
                }
                f = new Feed { camera = camera, channel = (camera & HomePieces.ChannelBit) != 0 ? camera & ~HomePieces.ChannelBit : 0, material = new Material(source) { name = "Camera " + camera, hideFlags = HideFlags.DontSave, mainTexture = Nothing() } };
                Feeds.Add(f);
            }
            f.users++;
            f.screens.Add(screens);
            if (instance == null && Application.isPlaying)
            {
                GameObject go = new GameObject("CameraFeeds");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<CameraFeeds>();
            }
            return f.material;
        }

        internal static void Release(long camera, List<PicturePlace> screens)
        {
            Feed f = Feeds.Find(o => o.camera == camera);
            if (f == null)
            {
                return;
            }
            f.screens.Remove(screens);
            if (--f.users <= 0)
            {
                Feeds.Remove(f);
                Now.Remove(f);
                Free(f.picture);
                Destroy(f.material);
            }
        }

        private static void Free(RenderTexture picture)
        {
            if (picture != null)
            {
                picture.Release();
                Destroy(picture);
            }
        }

        /// <summary>A television with this channel can be seen from here, and is one of the nearest that are drawn.</summary>
        public static bool Sees(long channel)
        {
            for (int i = 0; i < Feeds.Count; i++)
            {
                if (Feeds[i].channel == channel)
                {
                    return Feeds[i].seen;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- every frame

        private void LateUpdate()
        {
            if (Feeds.Count == 0)
            {
                return;
            }
            Limits limits = LimitsOf(QualityTier.Exact);
            Camera view = Camera.main;
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookEvery;
                Look(view, limits);
            }
            if (Now.Count == 0 || Time.unscaledTime < nextPicture || Now.Count > limits.cameras)
            {
                return;
            }
            nextPicture = Time.unscaledTime + 1f / limits.rate;
            Feed f = Now[++turn % Now.Count];
            HomeSpot spot = null;
            HomePiece p = f.channel != 0 ? null : HomeScene.CameraOf(f.camera, out spot);
            if (f.channel == 0 && (p == null || !p.live))
            {
                return;
            }
            if (f.picture == null || f.picture.width != limits.wide)
            {
                Free(f.picture);
                f.picture = Picture(limits.wide, 0);
                f.drawn = false;
            }
            if (f.channel != 0)
            {
                Tv.Scene.TvScreen screen = Tv.Scene.TvClient.Of(f.channel);
                f.drawn = screen != null && screen.Shoot(this, f.picture);
                Texture shown = f.drawn ? f.picture : screen?.Still;
                f.material.mainTexture = shown != null ? shown : Nothing();
                return;
            }
            CharacterModel own = PlayerCharacter.Local != null ? PlayerCharacter.Local.Model : null;
            bool hidden = own != null && own.IsShadowsOnly;
            if (hidden)
            {
                // Nobody sees their own body, but a camera does.
                own.SetShadowsOnly(false);
            }
            Shoot(p, spot, f.picture);
            if (hidden)
            {
                own.SetShadowsOnly(true);
            }
            if (!f.drawn)
            {
                f.drawn = true;
                f.material.mainTexture = f.picture;
            }
        }

        /// <summary>Which cameras are worth a picture: the ones on the nearest televisions that can be seen from here.</summary>
        private static void Look(Camera view, Limits limits)
        {
            Now.Clear();
            if (view == null)
            {
                return;
            }
            GeometryUtility.CalculateFrustumPlanes(view, Sides);
            Vector3 from = view.transform.position;
            for (int i = 0; i < Feeds.Count; i++)
            {
                Feed f = Feeds[i];
                f.seen = false;
                if (f.channel != 0)
                {
                    LookAt(f, from, limits);
                    continue;
                }
                HomePiece p = HomeScene.CameraOf(f.camera, out _);
                bool live = p != null && p.live;
                if (!live && f.drawn)
                {
                    f.drawn = false;
                    f.material.mainTexture = Nothing();
                }
                f.away = live ? Nearest(f, from) : float.MaxValue;
                if (f.away == float.MaxValue)
                {
                    continue;
                }
                Add(f, limits);
            }
        }

        private static void Add(Feed f, Limits limits)
        {
            int at = Now.Count;
            while (at > 0 && Now[at - 1].away > f.away)
            {
                at--;
            }
            Now.Insert(at, f);
            f.seen = true;
            if (Now.Count > limits.cameras)
            {
                Now[Now.Count - 1].seen = false;
                Now.RemoveAt(Now.Count - 1);
            }
        }

        /// <summary>A television with a channel: its card costs nothing, a show counts as a camera.</summary>
        private static void LookAt(Feed f, Vector3 from, Limits limits)
        {
            Tv.Scene.TvScreen screen = Tv.Scene.TvClient.Of(f.channel);
            f.away = Nearest(f, from);
            bool moves = screen != null && screen.Moves;
            if (!moves)
            {
                f.seen = f.away < float.MaxValue;
                f.drawn = false;
                Texture still = screen?.Still;
                f.material.mainTexture = still != null ? still : Nothing();
            }
            else if (f.away < float.MaxValue)
            {
                Add(f, limits);
            }
        }

        /// <summary>How far the nearest screen of it is that can be seen, or MaxValue.</summary>
        private static float Nearest(Feed f, Vector3 from)
        {
            float best = float.MaxValue;
            for (int s = 0; s < f.screens.Count; s++)
            {
                List<PicturePlace> places = f.screens[s];
                for (int i = 0; i < places.Count; i++)
                {
                    PicturePlace p = places[i];
                    Vector3 middle = (p.a + p.c) * 0.5f;
                    float away = (middle - from).magnitude;
                    Bounds box = new Bounds(middle, Vector3.zero);
                    box.Encapsulate(p.a);
                    box.Encapsulate(p.b);
                    box.Encapsulate(p.c);
                    box.Encapsulate(p.d);
                    // The corners go a, b, c, d; the front is where the screen looks.
                    Vector3 front = Vector3.Cross(p.d - p.a, p.b - p.a).normalized;
                    if (away < best && away < SeenFrom && Vector3.Dot(from - middle, front) > 0.05f && GeometryUtility.TestPlanesAABB(Sides, box)
                        && (Free(from, middle + front * 0.1f) || Free(from, (p.a + p.d) * 0.5f + front * 0.1f) || Free(from, (p.b + p.c) * 0.5f + front * 0.1f)))
                    {
                        best = away;
                    }
                }
            }
            return best;
        }

        /// <summary>No wall or large piece of furniture between two points. People do not count.</summary>
        private static bool Free(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float far = way.magnitude;
            int n = Physics.RaycastNonAlloc(from, way / Mathf.Max(0.001f, far), Hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool free = true;
            for (int i = 0; i < n; i++)
            {
                free &= Hits[i].collider.GetComponentInParent<Unity.Netcode.NetworkObject>() != null;
            }
            return free;
        }

        // ---------------------------------------------------------------- one picture

        private static RenderTexture Picture(int wide, int depth)
        {
            RenderTexture t = new RenderTexture(wide, wide * Shape.y / Shape.x, depth, RenderTextureFormat.ARGB32) { name = "Camera", antiAliasing = 1, useMipMap = false, hideFlags = HideFlags.DontSave };
            t.Create();
            return t;
        }

        /// <summary>Where the eye of a camera is and how it looks. One on a wall looks a little down, one on the ceiling a lot.</summary>
        public static void EyeOf(HomePiece p, HomeSpot spot, out Vector3 at, out Quaternion way, out float angle)
        {
            FurnitureDesign d = FurnitureBook.Of(p.item);
            IslandBuilding b = spot.building;
            Quaternion turned = Quaternion.Euler(0f, p.turn, 0f);
            Vector3 lens = d.OnCeiling ? new Vector3(0f, -0.01f, 0.07f) : new Vector3(0f, d.height * 0.67f, d.depth * 0.5f + 0.02f);
            at = b.World(new Vector3(p.x, p.y, p.z) + turned * lens);
            way = Quaternion.Euler(0f, b.yaw + p.turn, 0f) * Quaternion.Euler(d.OnCeiling ? 42f : 20f, 0f, 0f);
            angle = d.OnCeiling ? 78f : 62f;
        }

        /// <summary>Draws what a camera sees now in a picture.</summary>
        internal void Shoot(HomePiece p, HomeSpot spot, RenderTexture into)
        {
            EyeOf(p, spot, out Vector3 at, out Quaternion way, out float angle);
            Draw(at, way, angle, FarPlane, World, into);
        }

        /// <summary>For a show of a channel: from a room only what was built for television, from the street the world with the stand-ins in it.</summary>
        internal void Draw(Vector3 at, Quaternion way, float angle, float far, bool inside, RenderTexture into)
        {
            Draw(at, way, angle, far, inside ? CharacterStudio.LayerMask : World | CharacterStudio.LayerMask, into);
        }

        private void Draw(Vector3 at, Quaternion way, float angle, float far, int layers, RenderTexture into)
        {
            if (eye == null)
            {
                MakeEye();
            }
            if (work == null || work.width != into.width)
            {
                Free(work);
                work = Picture(into.width, 16);
            }
            eye.transform.SetPositionAndRotation(at, way);
            eye.fieldOfView = angle;
            eye.farClipPlane = far;
            eye.cullingMask = layers;
            // First in a picture of its own: a camera can look at the television that shows it.
            request = request ?? new RenderPipeline.StandardRequest();
            request.destination = work;
            if (RenderPipeline.SupportsRenderRequest(eye, request))
            {
                RenderPipeline.SubmitRenderRequest(eye, request);
            }
            Graphics.CopyTexture(work, 0, 0, into, 0, 0);
            Drawn++;
        }

        /// <summary>No windows of the game, names above people, trees and small things: as the mirrors of a car.</summary>
        private const int World = ~(1 << 5 | 1 << CityLayers.Props | 1 << CityLayers.Detail | 1 << CityLayers.Labels | 1 << CityLayers.DetailSmall | CharacterStudio.LayerMask);

        private void MakeEye()
        {
            GameObject go = new GameObject("CameraEye");
            go.transform.SetParent(transform, false);
            eye = go.AddComponent<Camera>();
            eye.enabled = false;
            eye.nearClipPlane = 0.04f;
            eye.farClipPlane = FarPlane;
            eye.aspect = (float)Shape.x / Shape.y;
            eye.allowHDR = false;
            eye.allowMSAA = false;
            eye.useOcclusionCulling = false;
            UniversalAdditionalCameraData data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            data.antialiasing = AntialiasingMode.None;
        }

        /// <summary>The screen of a television whose camera is off or gone: dark, with a few grey lines.</summary>
        private static Texture2D Nothing()
        {
            if (nothing == null)
            {
                nothing = new Texture2D(32, 18, TextureFormat.RGBA32, false) { name = "No picture", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < 18; y++)
                {
                    for (int x = 0; x < 32; x++)
                    {
                        float grey = (y == 8 || y == 9) && x > 9 && x < 22 ? 0.32f : 0.07f + (x * 7 + y * 13) % 5 * 0.008f;
                        nothing.SetPixel(x, y, new Color(grey, grey, grey * 1.15f, 1f));
                    }
                }
                nothing.Apply(false, true);
            }
            return nothing;
        }

        private void OnDestroy()
        {
            Free(work);
        }
    }
}
