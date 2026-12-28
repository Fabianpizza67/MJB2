using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>
    /// City/Build/Frame rate test: a Windows build in Builds/Frame-Test that only measures the frame rate (see FrameTest). It gets a name of its own,
    /// because builds with the name of the game share the saved settings of the real game on this computer.
    /// </summary>
    public static class FrameTestBuild
    {
        private const string Folder = "Builds/Frame-Test";
        private const string Define = "CITY_FRAME_TEST";
        private const string Suffix = "-FrameTest";

        [MenuItem("City/Build/Frame rate test (Windows)", priority = 83)]
        public static void Build()
        {
            string name = PlayerSettings.productName;
            bool background = PlayerSettings.runInBackground;
            BuildReport report;
            try
            {
                PlayerSettings.productName = name + Suffix;
                PlayerSettings.runInBackground = true;
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/_Game/Scenes/Neighbourhood.unity" },
                    locationPathName = Folder + "/FrameTest.exe",
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    subtarget = (int)StandaloneBuildSubtarget.Player,
                    extraScriptingDefines = new[] { Define }
                });
            }
            finally
            {
                PlayerSettings.productName = name;
                PlayerSettings.runInBackground = background;
                AssetDatabase.SaveAssets();
            }
            bool good = report.summary.result == BuildResult.Succeeded;
            Debug.Log((good ? "OK      " : "FAILED  ") + "frame rate test -> " + Folder);
            if (Application.isBatchMode && !good)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
