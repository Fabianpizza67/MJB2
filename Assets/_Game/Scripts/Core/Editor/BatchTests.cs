using UnityEditor;
using UnityEditor.SceneManagement;

namespace CityGame.Core.EditorTools
{
    /// <summary>
    /// Entry points for running the self-tests from the command line (Unity -batchmode -executeMethod): the main scene is opened first,
    /// because some checks look at objects in it. The results are in the log as one SELFTEST line.
    /// </summary>
    public static class BatchTests
    {
        private const string MainScene = "Assets/_Game/Scenes/Neighbourhood.unity";

        /// <summary>
        /// Every self-test group. With <c>-suites Radio,Voice</c> only those; with <c>-notsuites Radio,Voice</c> all the others. Two copies of the
        /// project can so share the work; together they are the full run.
        /// </summary>
        public static void RunAll()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-suites" || args[i] == "-notsuites")
                {
                    SelfTests.Only = args[i + 1].Split(',');
                    SelfTests.OnlyIsExcept = args[i] == "-notsuites";
                }
            }
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            SelfTests.RunAll();
        }

        public static void RunVoice()
        {
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            SelfTests.RunVoice();
        }

        /// <summary>Two real client programs against the server in Play mode. Start without -quit: the editor exits itself when it is done.</summary>
        public static void RunOnlineVoice()
        {
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            CityGame.Network.Server.EditorTools.OnlinePlayTest.RunVoice();
        }

        /// <summary>The whole online play test (without a database unless a test database is set up).</summary>
        public static void RunOnlineAll()
        {
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            CityGame.Network.Server.EditorTools.OnlinePlayTest.Run();
        }

        /// <summary>The voice chain through the real audio device (Play mode, measured at the output). Start without -quit.</summary>
        public static void RunVoiceAudio()
        {
            CityGame.Voice.EditorTools.VoiceAudioProbe.RunBatch();
        }

        public static void RunVehicles()
        {
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            SelfTests.RunVehicles();
        }
    }
}
