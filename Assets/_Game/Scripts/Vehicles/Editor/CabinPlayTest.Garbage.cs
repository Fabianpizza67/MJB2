using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CityGame.Settings;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

namespace CityGame.Vehicles.Editor
{
    /// <summary>
    /// How much memory the game itself throws away per frame while somebody sits in a car, and where it comes from. Only what happens inside the
    /// game's own loop counts; the editor's own windows do not. Writes "SEATED GARBAGE" lines with the largest sources.
    /// </summary>
    public static partial class CabinPlayTest
    {
        private const string GarbageOnlyKey = "City.CabinPlayTest.GarbageOnly";
        private const int GarbageFrames = 120;
        /// <summary>Per frame, made by the game's own code: only texts that really changed.</summary>
        private const float MostOwnGarbage = 100f;
        /// <summary>Per frame, everything together. Unity itself takes about 43 bytes for every text on the screen, and more when a text changes.</summary>
        private const float MostGarbage = 700f;
        /// <summary>At speed Unity makes a new mesh for every text that changes: the speed in the display, on the screen and in the corner.</summary>
        private const float MostGarbageDriving = 2000f;
        private static readonly Dictionary<string, double> Sources = new Dictionary<string, double>();
        private static readonly Dictionary<string, double> Callers = new Dictionary<string, double>();
        private static double garbagePerFrame;
        private static double ownPerFrame;

        [MenuItem("City/Measure Seated Garbage", priority = 109)]
        public static void RunGarbage()
        {
            SessionState.SetBool(GarbageOnlyKey, true);
            Run();
        }

        private static IEnumerator Garbage()
        {
            bool readout = VehicleClientSettings.SpeedReadout;
            VehicleClientSettings.SpeedReadout = true;
            int model = VehicleConfigStore.Current.ModelIndex("corvane_eq");
            foreach (GraphicsPreset level in new[] { GraphicsPreset.Low, GraphicsPreset.High })
            {
                QualitySettings.SetQualityLevel(LevelOf(level), true);
                yield return Beside(model);
                yield return 2f;
                yield return CountGarbage(level + ", standing next to the car");
                SitDown(0);
                yield return 0.5f;
                Service.TryCabin(car.net, Me, CabinAction.Engine, 1);
                yield return 2.5f;
                yield return CountGarbage(level + ", sitting still");
                Check(garbagePerFrame < MostGarbage && ownPerFrame < MostOwnGarbage, "garbage, " + level + ": sitting still throws away next to nothing (" + garbagePerFrame.ToString("0") + " bytes per frame, of which the game itself " + ownPerFrame.ToString("0") + ")");
                // An earlier part of the test leaves the handbrake on: without this the car stood still here.
                VehicleNet.TestHandbrake = false;
                VehicleNet.TestBrake = 0f;
                VehicleNet.TestThrottle = 0.35f;
                VehicleNet.TestSteer = 0.5f;
                yield return 2f;
                yield return CountGarbage(level + ", driving");
                Check(car.net.Shown.speed * 3.6f > 15f, "garbage, " + level + ": the car really drives (" + (car.net.Shown.speed * 3.6f).ToString("0") + " km/h)");
                Check(garbagePerFrame < MostGarbageDriving && ownPerFrame < MostOwnGarbage, "garbage, " + level + ": driving throws away next to nothing (" + garbagePerFrame.ToString("0") + " bytes per frame, of which the game itself " + ownPerFrame.ToString("0") + ")");
                VehicleNet.TestThrottle = 0f;
                VehicleNet.TestSteer = 0f;
                yield return LeaveAndRemove();
            }
            VehicleClientSettings.SpeedReadout = readout;
        }

        private static IEnumerator CountGarbage(string what)
        {
            bool editorToo = ProfilerDriver.profileEditor;
            bool was = ProfilerDriver.enabled;
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.memoryRecordMode = ProfilerMemoryRecordMode.GCAlloc;
            ProfilerDriver.enabled = true;
            int from = Time.frameCount;
            float began = Time.unscaledTime;
            while (Time.frameCount - from < GarbageFrames)
            {
                yield return null;
            }
            float rate = (Time.frameCount - from) / Mathf.Max(0.001f, Time.unscaledTime - began);
            ProfilerDriver.enabled = was;
            ProfilerDriver.memoryRecordMode = ProfilerMemoryRecordMode.None;
            ProfilerDriver.profileEditor = editorToo;
            Sources.Clear();
            Callers.Clear();
            double total = 0d;
            int frames = 0;
            for (int f = ProfilerDriver.firstFrameIndex + 5; f <= ProfilerDriver.lastFrameIndex; f++)
            {
                using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnGcMemory, false);
                if (view == null || !view.valid)
                {
                    continue;
                }
                frames++;
                CollectCallers(f);
                List<int> tops = new List<int>();
                view.GetItemChildren(view.GetRootItemID(), tops);
                foreach (int top in tops)
                {
                    if (view.GetItemName(top) == "PlayerLoop")
                    {
                        total += view.GetItemColumnDataAsFloat(top, HierarchyFrameDataView.columnGcMemory);
                        Collect(view, top, string.Empty);
                    }
                }
            }
            garbagePerFrame = total / Mathf.Max(1, frames);
            ownPerFrame = Callers.Where(p => !p.Key.Contains("UnityEngine::GUIStyle.")).Sum(p => p.Value) / Mathf.Max(1, frames);
            StringBuilder text = new StringBuilder("SEATED GARBAGE " + what + ": " + garbagePerFrame.ToString("0", CultureInfo.InvariantCulture) + " bytes per frame, the game itself " + ownPerFrame.ToString("0", CultureInfo.InvariantCulture) + " (" + frames + " frames, " + rate.ToString("0", CultureInfo.InvariantCulture) + " per second, "
                + (car != null && car.net != null ? (car.net.Shown.speed * 3.6f).ToString("0", CultureInfo.InvariantCulture) : "-") + " km/h)");
            foreach (KeyValuePair<string, double> s in Callers.OrderByDescending(p => p.Value).Take(12))
            {
                text.Append("\nALLOCATED IN ").Append((s.Value / Mathf.Max(1, frames)).ToString("0", CultureInfo.InvariantCulture)).Append("  ").Append(s.Key);
            }
            foreach (KeyValuePair<string, double> s in Sources.OrderByDescending(p => p.Value).Take(14))
            {
                text.Append("\nGARBAGE FROM ").Append((s.Value / Mathf.Max(1, frames)).ToString("0", CultureInfo.InvariantCulture)).Append("  ").Append(s.Key);
            }
            Debug.Log(text.ToString());
        }

        /// <summary>The code lines that made the garbage.</summary>
        private static void CollectCallers(int frame)
        {
            using RawFrameDataView raw = ProfilerDriver.GetRawFrameDataView(frame, 0);
            if (raw == null || !raw.valid)
            {
                return;
            }
            int marker = raw.GetMarkerId("GC.Alloc");
            List<ulong> stack = new List<ulong>();
            for (int i = 0; i < raw.sampleCount; i++)
            {
                if (raw.GetSampleMarkerId(i) != marker)
                {
                    continue;
                }
                raw.GetSampleCallstack(i, stack);
                string who = string.Empty;
                for (int j = 0, named = 0; j < stack.Count && named < 5; j++)
                {
                    string name = raw.ResolveMethodInfo(stack[j]).methodName;
                    if (!string.IsNullOrEmpty(name))
                    {
                        named++;
                        who += " < " + name;
                    }
                }
                Callers.TryGetValue(who, out double before);
                Callers[who] = before + raw.GetSampleMetadataAsLong(i, 0);
            }
        }

        private static void Collect(HierarchyFrameDataView view, int item, string path)
        {
            List<int> children = new List<int>();
            view.GetItemChildren(item, children);
            float own = view.GetItemColumnDataAsFloat(item, HierarchyFrameDataView.columnGcMemory);
            foreach (int child in children)
            {
                float part = view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnGcMemory);
                if (part > 0f && view.GetItemName(child) != "GC.Alloc")
                {
                    own -= part;
                    Collect(view, child, path + " > " + view.GetItemName(child));
                }
            }
            if (own > 0.5f)
            {
                Sources.TryGetValue(path, out double before);
                Sources[path] = before + own;
            }
        }
    }
}
