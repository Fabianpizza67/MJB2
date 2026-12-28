using System;
using System.Collections.Generic;
using CityGame.Drugs.Scene;
using CityGame.Health;
using CityGame.Life;
using CityGame.Life.Scene;
using CityGame.Medical.Scene;
using CityGame.Medical.UI;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// What a line that starts with "!" puts into the pictures after it:
    /// <c>! hurt wounds x y z yaw</c> somebody with injuries, <c>! lab look x y z yaw</c> a tent or table, <c>! patient</c> somebody in a hospital bed,
    /// <c>! drug number</c> (minus = the crash after it, 0 = off), <c>! health part</c> (0 to 1, 2 = off), <c>! reduce 0 or 1</c>.
    /// </summary>
    public static partial class LookShots
    {
        private static float red = -1f;
        private static long nextLab = 1000;

        private static void Command(string line)
        {
            string[] w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            switch (w[0])
            {
                case "hurt":
                    TownPerson person = TownPerson.Create(null, new Vector3(Number(w[2]), Number(w[3]), Number(w[4])), Number(w[5]), 77 + (int)Number(w[1]) % 91, 0);
                    WoundModel.Dress(person.Model, (ushort)Number(w[1]));
                    break;
                case "lab":
                    LabScene.Set(nextLab++, (byte)Number(w[1]), new Vector3(Number(w[2]), Number(w[3]), Number(w[4])), Number(w[5]));
                    break;
                case "patient":
                    Debug.Log("LOOKSHOTS " + LifeWorld.Current.Medical.Admin("pictures", "townpatient", new List<string>()));
                    break;
                case "drug":
                    Senses.Preview = (int)Number(w[1]);
                    break;
                case "reduce":
                    Senses.Reduce = w[1] == "1";
                    break;
                case "health":
                    red = Number(w[1]) <= 1f ? HealthHud.GlowOf(Number(w[1])) : -1f;
                    break;
                default: throw new ArgumentException("Unknown: " + line);
            }
        }

        /// <summary>The camera of a player who used something, or whose head hurts.</summary>
        private static void Feel(Camera eye, float fov)
        {
            if (Senses.Preview != 0)
            {
                eye.transform.rotation *= Senses.Turn;
                eye.fieldOfView = Mathf.Clamp(fov + Senses.Fov, 30f, 110f);
            }
        }

        /// <summary>Draws over the finished picture what the player has on the screen.</summary>
        private static void Overlay(RenderTexture target)
        {
            if (Senses.Preview == 0 && red < 0f)
            {
                return;
            }
            RenderTexture before = RenderTexture.active;
            if (Senses.Blur > 0f)
            {
                // The game draws a smaller picture and stretches it (AutoResolution).
                float k = Mathf.Lerp(1f, 0.3f, Senses.Blur);
                RenderTexture small = RenderTexture.GetTemporary((int)(Width * k), (int)(Height * k), 0, target.format, RenderTextureReadWrite.sRGB);
                Graphics.Blit(target, small);
                Graphics.Blit(small, target);
                RenderTexture.ReleaseTemporary(small);
            }
            RenderTexture.active = target;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Width, Height, 0f);
            SoftShapes.ByHand = new Vector2(Width, Height);
            if (Senses.Preview != 0)
            {
                UnityEngine.Object.FindAnyObjectByType<Senses>()?.Paint();
            }
            if (red >= 0f)
            {
                HealthHud.PaintGlow(red);
            }
            SoftShapes.ByHand = Vector2.zero;
            GL.PopMatrix();
            RenderTexture.active = before;
        }
    }
}
