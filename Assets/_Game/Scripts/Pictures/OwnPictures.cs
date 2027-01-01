using System;
using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Pictures
{
    /// <summary>On a client: which pictures this player has, for the clothes designer. Asked from the server when it is needed.</summary>
    public static class OwnPictures
    {
        public static readonly List<KeyValuePair<long, string>> All = new List<KeyValuePair<long, string>>();

        public static bool Here { get; private set; }

        public static void Ask()
        {
            Here = false;
            if (LifeNet.Instance != null && LifeNet.Instance.IsSpawned)
            {
                LifeNet.Instance.AskOwnPictures();
            }
        }

        /// <param name="names">One on every line.</param>
        public static void OnList(long[] ids, string names)
        {
            All.Clear();
            string[] lines = names.Split('\n');
            for (int i = 0; i < ids.Length && i < lines.Length; i++)
            {
                All.Add(new KeyValuePair<long, string>(ids[i], lines[i]));
            }
            Here = true;
        }

        /// <summary>The dots of a picture that is on this computer, or null while it still has to come.</summary>
        public static RawPicture Dots(long id)
        {
            Texture2D loaded = PictureClient.Loaded(id);
            if (loaded == null)
            {
                return null;
            }
            Texture2D copy = PictureUpload.Fit(loaded, 512, 0);
            Color32[] dots = copy.GetPixels32();
            RawPicture p = new RawPicture(copy.width, copy.height);
            for (int y = 0; y < p.height; y++)
            {
                for (int x = 0; x < p.width; x++)
                {
                    Color32 c = dots[(p.height - 1 - y) * p.width + x];
                    int i = (y * p.width + x) * 4;
                    p.rgba[i] = c.r;
                    p.rgba[i + 1] = c.g;
                    p.rgba[i + 2] = c.b;
                    p.rgba[i + 3] = c.a;
                }
            }
            UnityEngine.Object.Destroy(copy);
            return p;
        }
    }
}
