using System.Collections;
using System.Globalization;
using CityGame.Settings;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

namespace CityGame.Vehicles.Editor
{
    /// <summary>
    /// What the inside of a car costs, at each quality level: the player stands next to a running car, then sits in it (screens, gauges, mirrors and
    /// rain on the glass). Writes "CABIN PERF" lines. Numbers of the editor on this computer: only good for comparing.
    /// </summary>
    public static partial class CabinPlayTest
    {
        private const string CostOnlyKey = "City.CabinPlayTest.CostOnly";
        private const int CostFrames = 400;
        private static double costMs;
        private static long costBytes;
        private static int costBatches;

        [MenuItem("City/Measure Cabin Cost", priority = 108)]
        public static void RunCost()
        {
            SessionState.SetBool(CostOnlyKey, true);
            Run();
        }

        private static IEnumerator Cost()
        {
            GraphicsPreset[] levels = { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High };
            int model = VehicleConfigStore.Current.ModelIndex("corvane_eq");
            for (int i = 0; i < levels.Length; i++)
            {
                QualitySettings.SetQualityLevel(LevelOf(levels[i]), true);
                yield return Beside(model);
                Service.TryCabin(car.net, Me, CabinAction.Engine, 1);
                yield return 2f;
                yield return Count();
                double outsideMs = costMs;
                long outsideBytes = costBytes;
                int outsideBatches = costBatches;
                SitDown(0);
                yield return 0.5f;
                Service.TryCabin(car.net, Me, CabinAction.Engine, 1);
                Service.TryCabin(car.net, Me, CabinAction.Wipers, 2);
                yield return 2f;
                yield return Count();
                Check(outsideBytes > 0 && costBytes - outsideBytes < 2048, "cost, " + levels[i] + ": sitting in the car allocates hardly more than standing next to it (" + (costBytes - outsideBytes) + " bytes per frame)");
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "CABIN PERF {0}: next to the car {1:0.00} ms, {2} bytes, {3} batches; driver's seat {4:0.00} ms, {5} bytes, {6} batches per frame (editor, this computer)",
                    levels[i], outsideMs, outsideBytes, outsideBatches, costMs, costBytes, costBatches));
                yield return LeaveAndRemove();
            }
        }

        /// <summary>The average frame of the next <see cref="CostFrames"/>, without a frame rate limit.</summary>
        private static IEnumerator Count()
        {
            int vsync = QualitySettings.vSyncCount;
            int target = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return 0.3f;
            int from = Time.frameCount;
            double start = Time.realtimeSinceStartupAsDouble;
            long bytes = 0;
            long batches = 0;
            using ProfilerRecorder garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            int looks = 0;
            while (Time.frameCount - from < CostFrames)
            {
                batches += UnityStats.batches;
                bytes += garbage.LastValue;
                looks++;
                yield return null;
            }
            int frames = Time.frameCount - from;
            costBytes = bytes / looks;
            costMs = (Time.realtimeSinceStartupAsDouble - start) * 1000d / frames;
            costBatches = (int)(batches / looks);
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = target;
        }
    }
}
