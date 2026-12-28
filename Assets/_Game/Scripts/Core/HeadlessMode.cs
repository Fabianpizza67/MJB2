using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CityGame.Core
{
    /// <summary>Put this on components that only draw or play sound; a headless server switches them off.</summary>
    public interface IVisualOnly
    {
    }

    /// <summary>
    /// A build started without a screen (the dedicated server). It keeps colliders and game logic and switches off
    /// everything visual: cameras, lights, sound, menus and the scenery mesh merging.
    /// </summary>
    public static class HeadlessMode
    {
        public static bool Active =>
#if UNITY_SERVER && !UNITY_EDITOR
            true;
#elif CITY_FRAME_TEST
            // The frame rate test takes its pictures without a window, but with everything drawn.
            false;
#else
            !Application.isEditor && (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null);
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            if (Active)
            {
                SceneManager.sceneLoaded -= StripScene;
                SceneManager.sceneLoaded += StripScene;
            }
        }

        private static void StripScene(Scene scene, LoadSceneMode mode)
        {
            MonoBehaviour[] behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IVisualOnly || behaviours[i] is Volume)
                {
                    behaviours[i].enabled = false;
                }
            }
            Disable(Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Disable(Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Disable(Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            if (!RealAudio)
            {
                Disable(Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None));
                AudioListener.pause = true;
            }
        }

        /// <summary>A test client started with -voiceaudio keeps its audio running, so the voice can be measured at the real audio output.</summary>
        public static readonly bool RealAudio = Find("-voiceaudio");

        private static void Disable<T>(T[] components) where T : Behaviour
        {
            for (int i = 0; i < components.Length; i++)
            {
                components[i].enabled = false;
            }
        }

        private static bool Find(string flag)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == flag)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
