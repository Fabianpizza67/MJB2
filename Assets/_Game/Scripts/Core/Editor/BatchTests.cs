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

        public static void RunAll()
        {
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            SelfTests.RunAll();
        }

        public static void RunVoice()
        {
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            SelfTests.RunVoice();
        }

        public static void RunVehicles()
        {
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            SelfTests.RunVehicles();
        }
    }
}
