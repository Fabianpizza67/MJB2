using System.IO;
using CityGame.Farms.Scene;
using CityGame.Life;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.Farms.EditorTools
{
    /// <summary>Batch mode with graphics: pictures of the fields with everything that can be on them, in Logs/farm-*.png.</summary>
    public static class FarmPictures
    {
        public static void Take()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = new Vector3(-40f, -0.5f, -250f);
            ground.transform.localScale = new Vector3(240f, 1f, 200f);
            FarmRules rules = new FarmRules();
            for (int i = 0; i < PolderPlan.Count; i++)
            {
                int crop = i % 10;
                FieldLook look = new FieldLook { field = (byte)i, crop = (byte)(crop > rules.crops.Length ? 0 : crop), step = (byte)(i < 7 ? 10 : 6), animals = (byte)(crop == 8 ? 4 : crop == 9 ? 10 : 0) };
                for (int c = 0; c < PolderPlan.Cells; c++)
                {
                    ulong bits = crop == 0 ? 0UL : crop >= 6 ? c < 10 ? 2UL : 0UL : (ulong)(c < 8 ? 3 : c < 40 ? 2 : c < 46 ? 1 : 0);
                    look.low |= c < 32 ? bits << c * 2 : 0UL;
                    look.high |= c < 32 ? 0UL : bits << (c - 32) * 2;
                }
                look.renter = i % 3 == 0 ? "Anns Hoeve" : string.Empty;
                PolderScenery.Set(look);
            }
            for (int i = 0; i < 12; i++)
            {
                PolderScenery.Make();
            }
            Camera eye = new GameObject("Camera").AddComponent<Camera>();
            eye.backgroundColor = new Color(0.62f, 0.74f, 0.86f);
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.farClipPlane = 600f;
            Shot(eye, "far", new Vector3(-150f, 60f, -190f), new Vector3(-60f, 0f, -270f), 55f);
            Shot(eye, "gate", PolderPlan.Sign(1) + new Vector3(3f, 1.8f, 6f), PolderPlan.Sign(1) + new Vector3(0f, 0.6f, -6f), 60f);
            Shot(eye, "mill", new Vector3(-62f, 1.8f, -180f), new Vector3(-75f, 6f, -203f), 60f);
            Shot(eye, "trees", PolderPlan.Sign(6) + new Vector3(6f, 1.8f, 6f), PolderPlan.Sign(6) + new Vector3(8f, 1f, -14f), 60f);
            Shot(eye, "cows", PolderPlan.Sign(8) + new Vector3(6f, 1.8f, 4f), PolderPlan.Sign(8) + new Vector3(8f, 0.6f, -16f), 60f);
        }

        private static void Shot(Camera eye, string name, Vector3 from, Vector3 at, float angle)
        {
            RenderTexture target = new RenderTexture(960, 540, 24);
            eye.targetTexture = target;
            eye.fieldOfView = angle;
            eye.transform.position = from;
            eye.transform.LookAt(at);
            eye.Render();
            eye.Render();
            RenderTexture.active = target;
            Texture2D picture = new Texture2D(960, 540, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, 960f, 540f), 0, 0);
            File.WriteAllBytes("Logs/farm-" + name + ".png", picture.EncodeToPNG());
            RenderTexture.active = null;
            eye.targetTexture = null;
            Object.DestroyImmediate(target);
        }
    }
}
