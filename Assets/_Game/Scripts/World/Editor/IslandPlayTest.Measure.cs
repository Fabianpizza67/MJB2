using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using CityGame.Settings;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CityGame.World.EditorTools
{
    /// <summary>The measuring part: dry weather at one in the afternoon, per place the frame, the processor and the graphics card on their own.</summary>
    public static partial class IslandPlayTest
    {
        private const float SpotSeconds = 1f;

        private struct Spot
        {
            public string name;
            public Vector3 place;
            public float yaw;
            public bool low;
            public bool medium;
        }

        private static List<Spot> SpotList()
        {
            List<Spot> list = new List<Spot>
            {
                new Spot { name = "old city spawn", place = new Vector3(-7f, 0.3f, 7f), yaw = 90f, low = true, medium = true },
                new Spot { name = "park with trees", place = new Vector3(0f, 0.3f, -70f), yaw = 180f, low = true, medium = true },
                new Spot { name = "canal street", place = new Vector3(185f, 0.3f, 9f), yaw = 80f },
                new Spot { name = "in the cafe", place = new Vector3(236f, 0.3f, 23.2f), yaw = 330f },
                new Spot { name = "in an apartment", place = new Vector3(281f, 0.3f, -26f), yaw = 335f },
                new Spot { name = "in the town hall", place = new Vector3(-40f, 0.9f, 85.2f), yaw = 60f },
            };
            foreach (IslandBuilding b in IslandData.Current.buildings)
            {
                if (b.kind == "rowhome" && b.x > 420f && InteriorStreamer.Instance != null && HasRoom(b))
                {
                    list.Add(new Spot { name = "in a new home", place = b.World(new Vector3(0f, 0.2f, -2.2f)), yaw = b.yaw + 160f, low = true, medium = true });
                    list.Add(new Spot { name = "street of that home", place = b.World(new Vector3(0f, 0.2f, 4f)), yaw = b.yaw + 70f, low = true, medium = true });
                    break;
                }
            }
            if (MapLayout.InPlayArea(new Vector3(690f, 0.3f, -75f)))
            {
                list.Add(new Spot { name = "shopping street", place = new Vector3(410f, 0.3f, -118f), yaw = 90f, low = true });
                list.Add(new Spot { name = "new town junction", place = new Vector3(640f, 0.3f, 7f), yaw = 260f, low = true });
                list.Add(new Spot { name = "offices by harbour", place = new Vector3(690f, 0.3f, -75f), yaw = 80f, low = true });
                list.Add(new Spot { name = "ferry quay", place = new Vector3(780f, 0.3f, 90f), yaw = 120f, low = true });
                list.Add(new Spot { name = "harbour, big ship", place = new Vector3(965f, 0.3f, 60f), yaw = 90f, low = true, medium = true });
            }
            list.Add(new Spot { name = "old city, again", place = new Vector3(-7f, 0.3f, 7f), yaw = 90f, low = true });
            return list;
        }

        private static bool HasRoom(IslandBuilding b)
        {
            foreach (InteriorPart part in InteriorPlans.Parts)
            {
                if (part.building == b)
                {
                    return true;
                }
            }
            return false;
        }

        private static async Task Measure()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            DayNightCycle.Instance.ServerSetHours(13f);
            DayNightCycle.Instance.ServerFreeze(true);
            WeatherState.Instance.SetRaining(false);
            if (OnlyNewPlaces)
            {
                await MeasureNewPlaces();
                return;
            }
            if (OnlyBoats)
            {
                await TryBoats();
                return;
            }
            if (OnlyRides)
            {
                await MeasureRides();
                return;
            }
            if (OnlyCoast)
            {
                await MeasureCoast();
                return;
            }
            // A Saturday at four in the afternoon: the big cargo ship lies at the quay.
            HarbourShips.TestTime = new DateTime(2026, 12, 26, 15, 0, 0, DateTimeKind.Utc); // ship
            List<Spot> spots = SpotList();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-profilespot") >= 0)
            {
                GraphicsSettings.Instance.SetPreset(GraphicsPreset.High);
                QualitySettings.vSyncCount = 0;
                await Go(spots[0].place, spots[0].yaw);
                await Task.Delay(2500);
                await One("High " + spots[0].name);
                Numbers.AppendLine(await Profile());
                await Suspects();
                return;
            }
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.High, GraphicsPreset.Low, GraphicsPreset.Medium })
            {
                GraphicsSettings.Instance.SetPreset(preset);
                QualitySettings.vSyncCount = 0;
                await Task.Delay(1500);
                if (preset == GraphicsPreset.High)
                {
                    await Go(spots[0].place, spots[0].yaw);
                    await WarmUp();
                }
                foreach (Spot spot in spots)
                {
                    if (preset == GraphicsPreset.High || (preset == GraphicsPreset.Low ? spot.low : spot.medium))
                    {
                        await Go(spot.place, spot.yaw);
                        await Task.Delay(500);
                        await One(preset + " " + spot.name);
                        await Picture(preset + "-" + spot.name.Replace(' ', '-').Replace(",", string.Empty));
                        if (preset == GraphicsPreset.High && spot.name == "old city spawn")
                        {
                            Numbers.AppendLine(WhatIsDrawn());
                        }
                    }
                }
            }
            HarbourShips.TestTime = null; // ship
        }

        /// <summary>
        /// A graphics card that was idle runs slowly at first: the same view can cost twice as much in the first twenty seconds. Waits until the
        /// frames stay the same for a while.
        /// </summary>
        private static async Task WarmUp()
        {
            float before = float.MaxValue;
            int steady = 0;
            double start = EditorApplication.timeSinceStartup;
            float now = 0f;
            float first = 0f;
            while (steady < 4 && EditorApplication.timeSinceStartup - start < 45d)
            {
                int frames = Time.frameCount;
                double from = EditorApplication.timeSinceStartup;
                await Task.Delay(2000);
                now = (float)((EditorApplication.timeSinceStartup - from) * 1000d / Math.Max(1, Time.frameCount - frames));
                first = first > 0f ? first : now;
                steady = Mathf.Abs(now - before) < before * 0.06f ? steady + 1 : 0;
                before = now;
            }
            Numbers.AppendLine(string.Format(CultureInfo.InvariantCulture, "warmed up for {0:0} s: the first two seconds {1:0.0} ms a frame, the last {2:0.0} ms", EditorApplication.timeSinceStartup - start, first, now));
        }

        private static async Task One(string name)
        {
            int frames = 0;
            long draws = 0;
            long triangles = 0;
            double main = 0d;
            double render = 0d;
            double card = 0d;
            int timed = 0;
            List<float> times = new List<float>();
            FrameTiming[] timing = new FrameTiming[1];
            int last = Time.frameCount;
            double start = EditorApplication.timeSinceStartup;
            while (EditorApplication.timeSinceStartup - start < SpotSeconds)
            {
                await Task.Yield();
                if (Time.frameCount == last)
                {
                    continue;
                }
                last = Time.frameCount;
                frames++;
                times.Add(Time.unscaledDeltaTime * 1000f);
                draws += UnityStats.drawCalls;
                triangles += UnityStats.triangles;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
                {
                    timed++;
                    main += timing[0].cpuMainThreadFrameTime;
                    render += timing[0].cpuRenderThreadFrameTime;
                    card += timing[0].gpuFrameTime;
                }
            }
            times.Sort();
            frames = Math.Max(1, frames);
            timed = Math.Max(1, timed);
            int lights = 0;
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                lights += l.enabled ? 1 : 0;
            }
            Numbers.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-44} middle {1,5:0.0} ms (main {2,5:0.0}, render {3,5:0.0}, card {4,5:0.0}) draw calls {5,5} triangles {6,8} rooms {7} of {8} lights {9}", name,
                times.Count > 0 ? times[times.Count / 2] : 0f, main / timed, render / timed, card / timed, draws / frames, triangles / frames,
                InteriorStreamer.Instance.SeenParts, InteriorStreamer.Instance.SolidParts, lights));
        }

        /// <summary>Where the time of the main thread goes (-profilespot): everything above 0.3 ms, the middle of a few frames.</summary>
        private static async Task<string> Profile()
        {
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.enabled = true;
            await Task.Delay(1500);
            ProfilerDriver.enabled = false;
            await Task.Delay(200);
            StringBuilder text = new StringBuilder("  profile:\n");
            int frame = (ProfilerDriver.firstFrameIndex + ProfilerDriver.lastFrameIndex) / 2;
            using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                HierarchyFrameDataView.columnTotalTime, false))
            {
                if (view == null || !view.valid)
                {
                    return "  no profile";
                }
                Walk(view, view.GetRootItemID(), 0, text);
            }
            return text.ToString();
        }

        private static void Walk(HierarchyFrameDataView view, int item, int depth, StringBuilder text)
        {
            List<int> children = new List<int>();
            view.GetItemChildren(item, children);
            foreach (int child in children)
            {
                float total = view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnTotalTime);
                if (total > 0.3f && depth < 14)
                {
                    text.Append(' ', depth * 2 + 2).AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.0} (self {1:0.0}, {2}x) {3}", total,
                        view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnSelfTime), view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnCalls), view.GetItemName(child)));
                    Walk(view, child, depth + 1, text);
                }
            }
        }

        /// <summary>What the picture costs without one part of it (-profilespot): the difference is the price of that part.</summary>
        private static async Task Suspects()
        {
            UniversalRenderPipelineAsset asset = (UniversalRenderPipelineAsset)QualitySettings.renderPipeline;
            Light sun = RenderSettings.sun;
            UniversalAdditionalCameraData eye = Camera.main.GetUniversalAdditionalCameraData();
            await One("all");
            LightShadows shadows = sun.shadows;
            sun.shadows = LightShadows.None;
            await One("no sun shadows");
            sun.shadows = shadows;
            eye.renderPostProcessing = false;
            await One("no post processing");
            eye.renderPostProcessing = true;
            float scale = asset.renderScale;
            asset.renderScale = scale * 0.5f;
            await One("half the resolution");
            asset.renderScale = scale;
            int msaa = asset.msaaSampleCount;
            asset.msaaSampleCount = 1;
            await One("no msaa (was " + msaa + ")");
            asset.msaaSampleCount = msaa;
            Dictionary<string, List<Renderer>> groups = new Dictionary<string, List<Renderer>>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.enabled && r.isVisible && r.sharedMaterial != null)
                {
                    string key = r.sharedMaterial.shader.name;
                    if (key == "Universal Render Pipeline/Lit")
                    {
                        key = "Lit " + r.sharedMaterial.name;
                    }
                    if (!groups.TryGetValue(key, out List<Renderer> group))
                    {
                        groups[key] = group = new List<Renderer>();
                    }
                    group.Add(r);
                }
            }
            List<KeyValuePair<string, List<Renderer>>> sorted = new List<KeyValuePair<string, List<Renderer>>>(groups);
            sorted.Sort((x, y) => Size(y.Value).CompareTo(Size(x.Value)));
            for (int i = 0; i < sorted.Count && i < 16; i++)
            {
                sorted[i].Value.ForEach(r => r.enabled = false);
                await One("no " + sorted[i].Key + " (" + sorted[i].Value.Count + ")");
                sorted[i].Value.ForEach(r => r.enabled = r != null);
            }
            await One("all again");
        }

        private static float Size(List<Renderer> group)
        {
            float size = 0f;
            foreach (Renderer r in group)
            {
                size += r.bounds.size.x * r.bounds.size.z + r.bounds.size.y * 10f;
            }
            return size;
        }

        /// <summary>The kinds of things that are in the picture or throw a shadow into it, the most numerous first.</summary>
        private static string WhatIsDrawn()
        {
            Dictionary<string, int> kinds = new Dictionary<string, int>();
            int all = 0;
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.isVisible)
                {
                    all++;
                    Transform top = r.transform;
                    while (top.parent != null && top.parent.parent != null)
                    {
                        top = top.parent;
                    }
                    string kind = (top.parent != null ? top.parent.name + "/" : string.Empty) + top.name + " " + r.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', '_', ' ', '(', ')');
                    kinds[kind] = kinds.TryGetValue(kind, out int n) ? n + 1 : 1;
                }
            }
            List<KeyValuePair<string, int>> sorted = new List<KeyValuePair<string, int>>(kinds);
            sorted.Sort((x, y) => y.Value.CompareTo(x.Value));
            StringBuilder text = new StringBuilder("  drawn there: " + all + " renderers:");
            for (int i = 0; i < sorted.Count && i < 22; i++)
            {
                text.Append(' ').Append(sorted[i].Value).Append("x ").Append(sorted[i].Key).Append(';');
            }
            return text.ToString();
        }
    }
}
