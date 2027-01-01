using System;
using CityGame.Core;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Pictures
{
    /// <summary>Sends a picture from this computer to the server: made smaller first, then in small parts so that nothing of the game has to wait for it.</summary>
    public static class PictureUpload
    {
        private const float PartsPerSecond = 24f;
        private const int Round = 16;

        private static byte[] data;
        private static int at;
        private static bool going;
        private static float nextAt;
        private static Action<long, string> done;

        /// <summary>The longest side that this server wants.</summary>
        public static int MostSide { get; set; } = 512;

        public static bool Busy => data != null;

        /// <summary>0 to 1, for a bar.</summary>
        public static float Part => data != null ? at / (float)data.Length : 0f;

        /// <summary>The file has to be a PNG. Calls back with the number of the picture, or 0 and the reason.</summary>
        public static void Send(PictureKind kind, string name, byte[] file, Action<long, string> whenDone)
        {
            if (Busy || LifeNet.Instance == null || !LifeNet.Instance.IsSpawned)
            {
                whenDone?.Invoke(0, Busy ? "Your last picture is still on its way." : "You are not connected.");
                return;
            }
            data = file;
            at = 0;
            going = false;
            done = whenDone;
            LifeNet.Instance.StartUpload(kind, name, file.Length);
        }

        public static void OnStart(string no)
        {
            if (!string.IsNullOrEmpty(no))
            {
                OnDone(0, no);
                return;
            }
            going = data != null;
        }

        public static void OnDone(long id, string no)
        {
            Action<long, string> then = done;
            Stop();
            then?.Invoke(id, no);
        }

        public static void Stop()
        {
            data = null;
            done = null;
            going = false;
        }

        internal static void Tick()
        {
            if (!going || data == null || at >= data.Length || Time.unscaledTime < nextAt || LifeNet.Instance == null)
            {
                return;
            }
            nextAt = Time.unscaledTime + 1f / PartsPerSecond;
            byte[] part = new byte[Mathf.Min(LifeNet.PicturePart, data.Length - at)];
            Buffer.BlockCopy(data, at, part, 0, part.Length);
            at += part.Length;
            LifeNet.Instance.SendPart(part);
        }

        /// <summary>The size that a picture gets: no side longer than wanted, and both a multiple of 16 so that it also fits in blocks when it is made smaller.</summary>
        public static Vector2Int SizeFor(int width, int height, int side)
        {
            float scale = Mathf.Min(1f, side / (float)Mathf.Max(width, height));
            int most = side / Round * Round;
            return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(width * scale / Round) * Round, Round, most), Mathf.Clamp(Mathf.RoundToInt(height * scale / Round) * Round, Round, most));
        }

        /// <summary>A picture as it will be sent: smaller, and turned to the right as often as asked. The caller destroys it.</summary>
        public static Texture2D Fit(Texture2D from, int side, int quarterTurns)
        {
            quarterTurns &= 3;
            Vector2Int size = SizeFor(from.width, from.height, side);
            RenderTexture small = RenderTexture.GetTemporary(size.x, size.y, 0, RenderTextureFormat.ARGB32);
            from.filterMode = FilterMode.Trilinear;
            Graphics.Blit(from, small);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = small;
            Texture2D flat = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            flat.ReadPixels(new Rect(0f, 0f, size.x, size.y), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            if (quarterTurns > 0)
            {
                Turn(flat, quarterTurns);
            }
            flat.Apply(false);
            return flat;
        }

        private static void Turn(Texture2D t, int quarterTurns)
        {
            Color32[] dots = t.GetPixels32();
            int w = t.width;
            int h = t.height;
            for (int k = 0; k < quarterTurns; k++)
            {
                Color32[] next = new Color32[dots.Length];
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        next[(w - 1 - x) * h + y] = dots[y * w + x];
                    }
                }
                dots = next;
                int keep = w;
                w = h;
                h = keep;
            }
            t.Reinitialize(w, h);
            t.SetPixels32(dots);
        }
    }
}
