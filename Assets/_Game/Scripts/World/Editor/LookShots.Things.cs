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
    /// <c>! drug number</c> (minus = the crash after it, 0 = off), <c>! health part</c> (0 to 1, 2 = off), <c>! reduce 0 or 1</c>,
    /// <c>! town kind model paint x y z yaw [seed [trailer degrees]]</c> a vehicle of the town traffic that stands there, only in the picture (look at it with <c>town back side up higher</c>),
    /// <c>! ride</c> the view of who lies in the last one, for the lines after it with <c>ride pitch yaw</c>; <c>bus back side up</c> looks at the nearest city bus,
    /// <c>! car model paint x y z yaw spoiler splitter skirts engine exhaust windows interior</c>, <c>! icon name name ...</c> phone icons as files.
    /// </summary>
    public static partial class LookShots
    {
        private static float red = -1f;
        private static long nextLab = 1000;
        private static ushort lastTown = 64000;
        private static RideMount ride;

        /// <summary>The icons are only on the graphics card, so by way of a picture there.</summary>
        private static void Icon(string name)
        {
            Texture2D icon = CityGame.Phones.UI.PhoneIcons.Get(name);
            RenderTexture there = RenderTexture.GetTemporary(icon.width, icon.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(icon, there);
            RenderTexture.active = there;
            Texture2D here = new Texture2D(icon.width, icon.height, TextureFormat.RGBA32, false);
            here.ReadPixels(new Rect(0, 0, icon.width, icon.height), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(there);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Argument("-shotfolder") ?? "Logs/look", "icon_" + name + ".png"), here.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(here);
        }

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
                case "car":
                    CityGame.Vehicles.VehicleService cars = CityGame.Vehicles.VehicleService.Current;
                    CityGame.Vehicles.VehicleEntry made = cars.Create(0, "100000001", CityGame.Vehicles.VehicleConfigStore.Current.ModelIndex(w[1]), (int)Number(w[2]), new Vector3(Number(w[3]), Number(w[4]), Number(w[5])), Number(w[6]), false);
                    for (int i = 7; i < w.Length; i++)
                    {
                        cars.SetTuning(made, (CityGame.Vehicles.TuningPart)(i - 7), (int)Number(w[i]));
                    }
                    break;
                case "ride":
                    ride?.End();
                    ride = new RideMount(lastTown, CityGame.Town.RideSeat.Stretcher, CityGame.Town.Scene.TownScene.Find(lastTown).transform, true);
                    break;
                case "town":
                    CityGame.Town.TownKind kind = (CityGame.Town.TownKind)Enum.Parse(typeof(CityGame.Town.TownKind), w[1]);
                    byte variant = byte.TryParse(w[2], out byte number) ? number : (byte)Mathf.Max(0, CityGame.Vehicles.VehicleConfigStore.Current.ModelIndex(w[2]));
                    int tows = w.Length > 9 ? CityGame.Vehicles.VehicleConfigStore.Current.ModelIndex(w[9]) + 1 : 0;
                    CityGame.Town.Scene.TownScene.Came(new CityGame.Town.TownLook { id = ++lastTown, kind = kind, variant = variant, paint = (byte)Number(w[3]), seed = (byte)(w.Length > 8 ? Number(w[8]) : 7f), trailer = (byte)tows },
                        new CityGame.Town.TownMove { at = new Vector3(Number(w[4]), Number(w[5]), Number(w[6])), yaw = Number(w[7]), bend = w.Length > 10 ? Number(w[10]) : 0f, pose = tows > 0 ? CityGame.Town.TownPose.Tows : CityGame.Town.TownPose.Free });
                    break;
                case "icon":
                    for (int i = 1; i < w.Length; i++)
                    {
                        Icon(w[i]);
                    }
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
