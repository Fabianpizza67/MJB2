using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>How televisions, cameras, loudspeakers, a jukebox and an arcade machine look.</summary>
    public static partial class FurnitureLooks
    {
        private static bool Tech(PieceBrush s)
        {
            float w = s.w, z = s.z, h = s.h;
            switch (s.d.id)
            {
                case "f_tv":
                    s.Box(-0.22f, 0.22f, 0f, 0.015f, -z, z, s.main);
                    s.Box(-0.04f, 0.04f, 0.015f, 0.1f, -0.03f, 0f, s.main);
                    Television(s, 0.06f, 0f);
                    return true;
                case "f_tv_wall":
                case "f_tv_huge":
                    Television(s, 0f, -z);
                    return true;
                case "f_tv_stand":
                    s.Box(-0.4f, 0.4f, 0f, 0.025f, -z, z, s.main);
                    s.Box(-0.05f, 0.05f, 0.025f, h - 0.3f, -0.05f, -0.01f, s.metal);
                    s.Box(-0.3f, 0.3f, 0.45f, 0.47f, -0.15f, 0.18f, s.main);
                    Television(s, h - s.d.pictureHeight - 0.05f, 0f);
                    return true;
                case "f_camera":
                    s.Box(-0.04f, 0.04f, 0.02f, 0.12f, -z, -z + 0.015f, s.main, Faces.Back);
                    s.Bar(new Vector3(0f, 0.07f, -z + 0.01f), new Vector3(0f, 0.12f, -0.05f), 0.014f, s.main);
                    s.Soft(-0.05f, 0.05f, 0.08f, h, -0.09f, z - 0.03f, 0.02f, s.main);
                    s.Box(-0.06f, 0.06f, h - 0.012f, h, -0.09f, z, s.main.Shade(0.95f));
                    Lens(s, 0f, 0.135f, z - 0.03f, 0.032f);
                    return true;
                case "f_camera_dome":
                    s.Round(0f, h - 0.04f, 0f, 0.1f, 0.1f, 0.04f, s.main, 18, false);
                    s.Round(0f, 0.045f, 0f, 0.065f, 0.088f, h - 0.085f, new Look(40, 44, 50, RoomSkin.Metal), 16, false);
                    s.Round(0f, 0f, 0f, 0.02f, 0.065f, 0.045f, new Look(40, 44, 50, RoomSkin.Metal), 16, false);
                    s.Ball(0f, 0.008f, 0f, 0.022f, new Look(40, 44, 50, RoomSkin.Metal), 10);
                    Lens(s, 0f, 0.05f, 0.068f, 0.022f);
                    return true;
                case "f_speaker":
                    s.Box(-w, w, 0.02f, h, -z, z - 0.02f, s.main);
                    s.Box(-w + 0.015f, w - 0.015f, 0.04f, h - 0.02f, z - 0.02f, z - 0.01f, RoomKit.Black, Faces.Back);
                    for (int i = 0; i < 3; i++)
                    {
                        Cone(s, 0f, i == 0 ? 0.25f : i == 1 ? 0.57f : 0.85f, z - 0.01f, i == 2 ? 0.055f : 0.12f);
                    }
                    return true;
                case "f_mic_stand":
                    s.Round(0f, 0f, 0f, 0.17f, 0.16f, 0.025f, s.main, 18, false);
                    s.Bar(new Vector3(0f, 0.02f, 0f), new Vector3(0f, h - 0.12f, 0f), 0.012f, s.metal);
                    s.Bar(new Vector3(0f, h - 0.13f, 0f), new Vector3(0f, h - 0.05f, 0.07f), 0.016f, s.main);
                    s.Ball(0f, h - 0.035f, 0.085f, 0.034f, new Look(132, 136, 142, RoomSkin.Metal), 12);
                    if (s.p != null && s.p.live)
                    {
                        s.Glow(-0.014f, 0.014f, h - 0.16f, h - 0.132f, 0.013f, 0.026f, new Look(255, 40, 30));
                    }
                    return true;
                case "f_on_air":
                    s.Soft(-w, w, 0f, h, -z, z - 0.01f, 0.01f, s.main);
                    OnAir(s, z);
                    return true;
                case "f_jukebox": Jukebox(s); return true;
                case "f_arcade": Arcade(s); return true;
            }
            return false;
        }

        /// <summary>The screen of a television, with its foot at this height and its back at this depth. What is on it: another picture when it is linked to a camera.</summary>
        private static void Television(PieceBrush s, float low, float back)
        {
            float w = s.w;
            float a = s.d.pictureWidth * 0.5f;
            float edge = w - a;
            float high = s.d.pictureHeight + edge * 2f;
            float front = back + 0.05f;
            s.Soft(-w, w, low, low + high, back, front, 0.008f, s.main);
            float y0 = low + edge;
            float y1 = y0 + s.d.pictureHeight;
            if (!s.on)
            {
                s.Box(-a, a, y0, y1, front, front + 0.002f, new Look(22, 26, 34, RoomSkin.Metal), Faces.Back);
                return;
            }
            s.Glow(-w + 0.03f, -w + 0.045f, low + 0.006f, low + 0.012f, front, front + 0.002f, new Look(90, 220, 120));
            if (s.p != null && s.p.link > 0)
            {
                s.Box(-a, a, y0, y1, front, front + 0.001f, new Look(14, 16, 20), Faces.Back);
                s.k.Picture(-s.p.link, -a, a, y0, y1, front + 0.0025f, 1f);
                return;
            }
            if (s.p != null && s.p.channel > 0)
            {
                s.Box(-a, a, y0, y1, front, front + 0.001f, new Look(14, 16, 20), Faces.Back);
                s.k.Picture(-(s.p.channel | CityGame.Housing.HomePieces.ChannelBit), -a, a, y0, y1, front + 0.0025f, 1f);
                return;
            }
            // The channel of the town: hills, a windmill and the line with the news.
            float b = s.d.pictureHeight;
            s.Glow(-a, a, y0 + b * 0.45f, y1, front, front + 0.002f, new Look(150, 200, 236));
            s.Glow(-a, a, y0, y0 + b * 0.47f, front, front + 0.0025f, new Look(104, 166, 84));
            s.Glow(-a, a * 0.2f, y0 + b * 0.4f, y0 + b * 0.55f, front, front + 0.003f, new Look(84, 146, 76));
            s.Glow(a * 0.55f, a * 0.72f, y0 + b * 0.74f, y0 + b * 0.88f, front, front + 0.003f, new Look(255, 236, 150));
            s.Glow(-a * 0.48f, -a * 0.36f, y0 + b * 0.5f, y0 + b * 0.76f, front, front + 0.0035f, new Look(196, 120, 84));
            for (int i = 0; i < 4; i++)
            {
                float t = 0.5f + i * Mathf.PI * 0.5f;
                Vector3 middle = new Vector3(-a * 0.42f, y0 + b * 0.76f, front + 0.005f);
                Vector3 side = new Vector3(-Mathf.Sin(t), Mathf.Cos(t), 0f) * b * 0.022f;
                Vector3 tip = middle + new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f) * b * 0.2f;
                CityMesh m = s.k.mesh;
                SurfaceKind before = m.Kind;
                m.Kind = SurfaceKind.Lit;
                m.Face(middle - side, middle + side, tip + side, tip - side, Vector3.forward, new Color32(246, 244, 236, 0));
                m.Kind = before;
            }
            s.Glow(-a, a, y0, y0 + b * 0.13f, front, front + 0.0045f, new Look(176, 40, 44));
            for (int i = 0; i < 5; i++)
            {
                s.Glow(-a * 0.9f + i * a * 0.36f, -a * 0.9f + i * a * 0.36f + a * (0.2f + i % 2 * 0.1f), y0 + b * 0.05f, y0 + b * 0.08f, front, front + 0.005f, new Look(250, 244, 236));
            }
        }

        /// <summary>The eye of a camera, and the red light that shines while somebody can watch.</summary>
        private static void Lens(PieceBrush s, float x, float y, float at, float r)
        {
            s.Box(x - r, x + r, y - r, y + r, at - 0.004f, at + 0.008f, RoomKit.Black, Faces.Back);
            s.Box(x - r * 0.5f, x + r * 0.5f, y - r * 0.5f, y + r * 0.5f, at + 0.008f, at + 0.01f, new Look(70, 96, 140, RoomSkin.Metal), Faces.Back);
            if (s.p != null && s.p.live)
            {
                s.Glow(x + r + 0.004f, x + r + 0.016f, y + r * 0.3f, y + r * 0.3f + 0.012f, at - 0.004f, at + 0.008f, new Look(255, 40, 30));
            }
        }

        private static readonly string[] OnAirLetters = { "755557", "577755", "000000", "757555", "722227", "757655" };

        /// <summary>The words ON AIR in small blocks: red and bright during a show in this room, dark when there is none.</summary>
        private static void OnAir(PieceBrush s, float z)
        {
            bool lit = s.p != null && s.p.live;
            float a = s.w - 0.025f;
            if (lit)
            {
                s.Glow(-a, a, 0.025f, s.h - 0.025f, z - 0.01f, z - 0.006f, new Look(206, 26, 22));
            }
            else
            {
                s.Box(-a, a, 0.025f, s.h - 0.025f, z - 0.01f, z - 0.006f, new Look(64, 22, 22, RoomSkin.Metal), Faces.Back);
            }
            float dot = Mathf.Min((a * 2f - 0.04f) / 21f, (s.h - 0.08f) / 6f);
            float x = -dot * 10.5f;
            for (int l = 0; l < OnAirLetters.Length; l++)
            {
                for (int row = 0; row < 6; row++)
                {
                    int bits = OnAirLetters[l][row] - '0';
                    for (int c = 0; c < 3; c++)
                    {
                        if ((bits & 4 >> c) == 0)
                        {
                            continue;
                        }
                        float x0 = x + c * dot;
                        float y0 = s.h * 0.5f + (2 - row) * dot;
                        if (lit)
                        {
                            s.Glow(x0, x0 + dot * 0.94f, y0, y0 + dot * 0.94f, z - 0.006f, z - 0.003f, new Look(255, 246, 236));
                        }
                        else
                        {
                            s.Box(x0, x0 + dot * 0.94f, y0, y0 + dot * 0.94f, z - 0.006f, z - 0.003f, new Look(128, 92, 90, RoomSkin.Metal), Faces.Back);
                        }
                    }
                }
                x += dot * (l == 2 ? 2f : 4f);
            }
        }

        /// <summary>A loudspeaker seen from the front.</summary>
        private static void Cone(PieceBrush s, float x, float y, float at, float r)
        {
            CityMesh m = s.k.mesh;
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI / 7f;
                float b = a + Mathf.PI / 7f;
                Vector3 P(float t, float far, float deep) => new Vector3(x + Mathf.Cos(t) * far, y + Mathf.Sin(t) * far, at + deep);
                s.k.Use(RoomKit.Steel);
                m.Face(P(a, r, 0.004f), P(b, r, 0.004f), P(b, r * 0.88f, 0.008f), P(a, r * 0.88f, 0.008f), Vector3.forward, RoomKit.Steel.colour);
                s.k.Use(RoomKit.Black);
                m.Face(P(a, r * 0.88f, 0.007f), P(b, r * 0.88f, 0.007f), P(b, r * 0.3f, 0.001f), P(a, r * 0.3f, 0.001f), Vector3.forward, new Color32(70, 70, 76, 0));
                m.Triangle(P(0f, 0f, 0.008f), P(a, r * 0.3f, 0.002f), P(b, r * 0.3f, 0.002f), Vector3.forward, new Color32(120, 120, 128, 0));
            }
        }

        private static void Jukebox(PieceBrush s)
        {
            float w = s.w, z = s.z, h = s.h;
            bool plays = s.p != null && s.p.tune > 0;
            s.Box(-w, w, 0f, 0.1f, -z, z, RoomKit.Black);
            s.Box(-w + 0.02f, w - 0.02f, 0.1f, h - w, -z, z - 0.05f, s.main);
            Look[] ring = { new Look(255, 170, 60), new Look(255, 96, 90), new Look(120, 210, 160) };
            for (int i = 0; i < 14; i++)
            {
                // The round top, in strips.
                float a = i * Mathf.PI / 14f;
                float b = a + Mathf.PI / 14f;
                Vector3 P(float t, float r, float at) => new Vector3(Mathf.Cos(t) * r, h - w + Mathf.Sin(t) * r, at);
                s.k.Use(s.main);
                s.k.mesh.Face(P(a, w, -z), P(b, w, -z), P(b, w, z - 0.05f), P(a, w, z - 0.05f), P(a + 0.1f, 1f, 0f) - Vector3.up * (h - w), s.main.colour);
                s.k.mesh.Triangle(new Vector3(0f, h - w, z - 0.05f), P(a, w, z - 0.05f), P(b, w, z - 0.05f), Vector3.forward, s.main.colour);
                SurfaceKind before = s.k.mesh.Kind;
                s.k.mesh.Kind = SurfaceKind.Lit;
                s.k.mesh.Face(P(a, w - 0.02f, z - 0.045f), P(b, w - 0.02f, z - 0.045f), P(b, w - 0.08f, z - 0.045f), P(a, w - 0.08f, z - 0.045f), Vector3.forward, plays ? ring[i % 3].colour : ring[i % 3].Shade(0.55f).colour);
                s.k.mesh.Kind = before;
            }
            for (int i = -1; i <= 1; i += 2)
            {
                s.Glow(i * (w - 0.05f) - 0.03f, i * (w - 0.05f) + 0.03f, 0.14f, h - w, z - 0.05f, z - 0.045f, plays ? ring[0] : ring[0].Shade(0.55f));
            }
            s.Box(-w + 0.11f, w - 0.11f, h - w - 0.08f, h - 0.2f, z - 0.05f, z - 0.04f, new Look(60, 74, 84, RoomSkin.Metal), Faces.Back);
            for (int i = 0; i < 6; i++)
            {
                s.Box(-0.24f + i * 0.085f, -0.17f + i * 0.085f, h - w - 0.05f, h - w + 0.16f, z - 0.04f, z - 0.036f, new Look(240, 232, 210), Faces.Back);
            }
            s.Box(-w + 0.1f, w - 0.1f, h - w - 0.2f, h - w - 0.1f, z - 0.05f, z, RoomKit.Chrome, Faces.Back);
            for (int i = 0; i < 9; i++)
            {
                s.Box(-0.24f + i * 0.055f, -0.205f + i * 0.055f, h - w - 0.175f, h - w - 0.145f, z, z + 0.006f, i % 3 == 0 ? new Look(220, 70, 54) : RoomKit.White, Faces.Back);
            }
            for (int i = 0; i < 7; i++)
            {
                s.Box(-w + 0.12f, w - 0.12f, 0.16f + i * 0.075f, 0.2f + i * 0.075f, z - 0.05f, z - 0.035f, i % 2 == 0 ? RoomKit.Brass : new Look(120, 54, 40), Faces.Back);
            }
        }

        private static void Arcade(PieceBrush s)
        {
            float w = s.w, z = s.z, h = s.h;
            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * (w - 0.015f);
                s.Box(x - 0.015f, x + 0.015f, 0f, 0.95f, -z, z - 0.05f, s.main);
                s.Box(x - 0.015f, x + 0.015f, 0.95f, h, -z, 0.12f, s.main);
                s.Box(x - 0.015f, x + 0.015f, h - 0.2f, h, 0.12f, 0.26f, s.main);
                s.Glow(i * w - 0.001f, i * w + 0.001f, 0.15f, 0.8f, -0.25f, 0.15f, new Look(255, 120, 190));
            }
            s.Box(-w + 0.03f, w - 0.03f, 0f, 0.82f, -z, z - 0.12f, s.dark);
            s.Box(-w + 0.03f, w - 0.03f, 0.82f, 0.95f, -z, z - 0.02f, RoomKit.Black);
            s.Box(-w + 0.03f, w - 0.03f, 0.95f, h - 0.02f, -z, -0.08f, RoomKit.Black);
            s.Box(-0.06f, 0.06f, 0.3f, 0.5f, z - 0.12f, z - 0.11f, RoomKit.Steel, Faces.Back);
            // The stick and the buttons.
            s.Round(-0.17f, 0.95f, 0.22f, 0.007f, 0.007f, 0.07f, RoomKit.Chrome, 6, false);
            s.Ball(-0.17f, 1.03f, 0.22f, 0.02f, new Look(220, 50, 44), 8);
            for (int i = 0; i < 4; i++)
            {
                s.Round(0.05f + i % 2 * 0.08f, 0.95f, 0.19f + i / 2 * 0.07f, 0.02f, 0.018f, 0.012f, i % 2 == 0 ? new Look(250, 210, 60) : new Look(70, 170, 220), 9);
            }
            float front = -0.078f;
            if (s.on)
            {
                s.Glow(-w + 0.07f, w - 0.07f, 1.0f, h - 0.24f, front, front + 0.002f, new Look(22, 22, 54));
                Look[] colours = { new Look(120, 236, 120), new Look(250, 110, 170), new Look(110, 200, 250) };
                for (int i = 0; i < 15; i++)
                {
                    float x = -0.2f + i % 5 * 0.09f;
                    float y = h - 0.33f - i / 5 * 0.07f;
                    s.Glow(x, x + 0.045f, y, y + 0.03f, front, front + 0.004f, colours[i / 5]);
                }
                s.Glow(-0.03f, 0.03f, 1.04f, 1.06f, front, front + 0.004f, new Look(250, 240, 120));
                s.Glow(-0.003f, 0.003f, 1.1f, 1.15f, front, front + 0.004f, new Look(255, 255, 255));
                s.Glow(-w + 0.03f, w - 0.03f, h - 0.18f, h - 0.03f, 0.24f, 0.25f, new Look(255, 196, 70));
            }
            else
            {
                s.Box(-w + 0.07f, w - 0.07f, 1.0f, h - 0.24f, front, front + 0.002f, new Look(26, 30, 38, RoomSkin.Metal), Faces.Back);
                s.Box(-w + 0.03f, w - 0.03f, h - 0.18f, h - 0.03f, 0.24f, 0.25f, new Look(120, 92, 40));
            }
            for (int i = 0; i < 5; i++)
            {
                s.Box(-0.26f + i * 0.11f, -0.18f + i * 0.11f, h - 0.13f, h - 0.08f, 0.25f, 0.254f, i % 2 == 0 ? new Look(190, 40, 60) : new Look(50, 60, 150), Faces.Back);
            }
            s.Box(-w + 0.03f, w - 0.03f, h - 0.02f, h, -z, 0.25f, s.main);
            s.Box(-w + 0.03f, w - 0.03f, h - 0.2f, h - 0.18f, -0.08f, 0.25f, RoomKit.Black);
        }

        // ---------------------------------------------------------------- shops and clubs
    }
}
