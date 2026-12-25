#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Town.Scene;
using CityGame.World;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering.Universal;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client to find out what a frame costs: profile seconds file (writes a profiler recording), resolution part (0.5 to 1),
    /// without name (people, cars, props, island, water, sky, plants, shadows, ui: leaves it out of the picture until the next one; "without nothing" brings it all back), drawn (what is drawn, by name).
    /// </summary>
    public partial class AutoClient
    {
        private static readonly List<Renderer> LeftOut = new List<Renderer>();
        private static readonly List<Canvas> LeftOutScreens = new List<Canvas>();

        private static IEnumerator PerfStep(string[] words)
        {
            switch (words[0])
            {
                case "profile":
                    Profiler.maxUsedMemory = 512 * 1024 * 1024;
                    Profiler.logFile = words[2];
                    Profiler.enableBinaryLog = true;
                    Profiler.enabled = true;
                    yield return new WaitForSecondsRealtime(Number(words, 1));
                    Profiler.enabled = false;
                    Profiler.enableBinaryLog = false;
                    Profiler.logFile = string.Empty;
                    Say("profile written");
                    break;
                case "resolution":
                    Settings.GraphicsSettings.Instance.SetRenderScale(Number(words, 1));
                    break;
                case "without":
                    Without(words[1]);
                    break;
                case "drawn":
                    Drawn();
                    break;
            }
        }

        private static string Family(Renderer r)
        {
            string shader = r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : string.Empty;
            return r.GetComponentInParent<TownFigure>() != null || r is SkinnedMeshRenderer ? "people" : r.GetComponentInParent<TownCar>() != null || shader.Contains("Vehicle") ? "cars" : shader.Contains("Water") ? "water"
                : shader.Contains("Tree") ? "plants" : r.gameObject.layer == CityLayers.Props ? "props" : "island";
        }

        private static void Without(string what)
        {
            foreach (Renderer r in LeftOut)
            {
                if (r != null)
                {
                    r.forceRenderingOff = false;
                }
            }
            foreach (Canvas c in LeftOutScreens)
            {
                if (c != null)
                {
                    c.enabled = true;
                }
            }
            LeftOut.Clear();
            LeftOutScreens.Clear();
            Camera view = Camera.main;
            view.clearFlags = what == "sky" ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            view.GetUniversalAdditionalCameraData().renderShadows = what != "shadows";
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (what == "ui" && c.isRootCanvas && c.enabled)
                {
                    c.enabled = false;
                    LeftOutScreens.Add(c);
                }
            }
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.forceRenderingOff && (what == "everything" || Family(r) == what))
                {
                    r.forceRenderingOff = true;
                    LeftOut.Add(r);
                }
            }
        }

        private static void Drawn()
        {
            SortedDictionary<string, int[]> found = new SortedDictionary<string, int[]>();
            Plane[] sides = GeometryUtility.CalculateFrustumPlanes(Camera.main);
            float[] metres = Camera.main.layerCullDistances;
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                int layer = r.gameObject.layer;
                float far = metres[layer] > 0f ? metres[layer] : Camera.main.farClipPlane;
                if (!r.enabled || r.forceRenderingOff || (Camera.main.cullingMask & 1 << layer) == 0 || !GeometryUtility.TestPlanesAABB(sides, r.bounds) || r.bounds.SqrDistance(Camera.main.transform.position) > far * far)
                {
                    continue;
                }
                Mesh mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                string key = Family(r) + " | " + (r.sharedMaterial != null ? r.sharedMaterial.name + " / " + r.sharedMaterial.shader.name : "none");
                if (!found.TryGetValue(key, out int[] n))
                {
                    found[key] = n = new int[2];
                }
                n[0] += r.sharedMaterials.Length;
                for (int i = 0; mesh != null && i < mesh.subMeshCount; i++)
                {
                    n[1] += (int)mesh.GetIndexCount(i) / 3;
                }
            }
            Transform eye = Camera.main.transform;
            Say("drawn from " + eye.position.ToString("F1") + " towards " + eye.forward.ToString("F2") + ", " + Camera.main.farClipPlane + " m, " + Camera.main.fieldOfView + " degrees, " + Screen.width + " x " + Screen.height + ", part " + Settings.AutoResolution.Scale + " at " + Settings.AutoResolution.Milliseconds + " ms" + ", settings " + (Settings.GraphicsSettings.Instance != null ? Settings.GraphicsSettings.Instance.Preset + " " + Settings.GraphicsSettings.Instance.ViewDistance + " " + Settings.GraphicsSettings.Instance.isActiveAndEnabled : "none") + ", " + Camera.main.name);
            foreach (KeyValuePair<string, int[]> pair in found)
            {
                Say(string.Format(CultureInfo.InvariantCulture, "drawn {0}: {1}, {2} triangles", pair.Key, pair.Value[0], pair.Value[1]));
            }
        }
    }
}
#endif
