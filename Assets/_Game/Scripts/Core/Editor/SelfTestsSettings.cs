using CityGame.Settings;
using CityGame.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GraphicsSettings = CityGame.Settings.GraphicsSettings;

namespace CityGame.Core.EditorTools
{
    /// <summary>Checks the quality presets, auto-detection and settings wiring. Restores the editor state afterwards.</summary>
    public static class SelfTestsSettings
    {
        // Shadow distances from the map part 4 lighting presets (docs/DECISIONS.md).
        private static readonly float[] ExpectedShadowDistance = { 20f, 40f, 80f, 140f };
        private static readonly int[] ExpectedMsaa = { 1, 2, 4, 4 };
        private static readonly bool[] ExpectedSoftShadows = { false, false, true, true };
        private static readonly bool[] ExpectedHdr = { false, false, true, true };

        /// <summary>Pictures of so many milliseconds until the judge says something, or null after two minutes.</summary>
        private static UltraJudge.Answer After(UltraJudge judge, float milliseconds, float frameSeconds, float most = 120f)
        {
            for (float t = 0f; t < most; t += frameSeconds)
            {
                UltraJudge.Answer answer = judge.Add(milliseconds, frameSeconds);
                if (answer != UltraJudge.Answer.Wait)
                {
                    return answer;
                }
            }
            return UltraJudge.Answer.Wait;
        }

        private static void Ultra()
        {
            UltraJudge strong = new UltraJudge();
            strong.Restart(false);
            SelfTests.Check(After(strong, 2.6f, 0.005f) == UltraJudge.Answer.TryUltra, "a very strong computer gets Ultra");
            strong.Restart(true);
            SelfTests.Check(After(strong, 5f, 0.005f) == UltraJudge.Answer.Wait, "and keeps it at 200 FPS");
            SelfTests.Check(After(strong, 9f, 0.009f) == UltraJudge.Answer.BackToHigh && strong.Refused, "below 120 FPS it goes back to High");
            strong.Restart(false);
            SelfTests.Check(After(strong, 2.6f, 0.005f) == UltraJudge.Answer.Wait, "and it does not go up and down all the time");
            UltraJudge fair = new UltraJudge();
            fair.Restart(false);
            SelfTests.Check(After(fair, 6f, 1f / 60f) == UltraJudge.Answer.Wait, "a good computer stays on High");
            UltraJudge silent = new UltraJudge();
            silent.Restart(false);
            SelfTests.Check(After(silent, 0f, 0.005f) == UltraJudge.Answer.Wait, "a graphics card that does not tell its time stays on High");
            FrameRateLimit.For(0, out int wait, out int most);
            SelfTests.Check(wait == 1 && most == -1, "as many pictures as the screen shows, also 200");
            FrameRateLimit.For(3, out wait, out most);
            SelfTests.Check(wait == 0 && most == 200, "a limit of 200 is possible on every screen");
            SelfTests.Check(QualityTier.ForLevel(3) == GraphicsPreset.Ultra && QualityTier.Current <= GraphicsPreset.High, "Ultra counts as High for everything that knows three levels");
        }

        public static void Run()
        {
            string[] names = QualitySettings.names;
            SelfTests.Check(names.Length == 4 && names[0] == "Low" && names[1] == "Medium" && names[2] == "High" && names[3] == "Ultra",
                "quality levels are exactly Low, Medium, High, Ultra (found: " + string.Join(", ", names) + ")");

            int originalLevel = QualitySettings.GetQualityLevel();
            float[] originalScales = new float[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                originalScales[i] = Urp(i) != null ? Urp(i).renderScale : 1f;
            }

            try
            {
                for (int p = 0; p < names.Length; p++)
                {
                    GraphicsPreset preset = (GraphicsPreset)p;
                    string label = GraphicsSettings.PresetNames[p];
                    bool applied = GraphicsSettings.ApplyQuality(preset, 0.75f);
                    SelfTests.Check(applied, label + " applies without errors");
                    UniversalRenderPipelineAsset urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
                    SelfTests.Check(urp != null, label + " uses a URP asset");
                    if (urp == null)
                    {
                        continue;
                    }
                    SelfTests.Check(QualitySettings.GetQualityLevel() == GraphicsSettings.QualityLevelIndex(preset), label + " becomes the active level");
                    SelfTests.Check(Mathf.Approximately(urp.shadowDistance, ExpectedShadowDistance[p]), label + " shadow distance " + ExpectedShadowDistance[p]);
                    SelfTests.Check(urp.msaaSampleCount == ExpectedMsaa[p], label + " MSAA x" + ExpectedMsaa[p]);
                    SelfTests.Check(urp.supportsSoftShadows == ExpectedSoftShadows[p], label + " soft shadows " + ExpectedSoftShadows[p]);
                    SelfTests.Check(urp.supportsHDR == ExpectedHdr[p], label + " HDR " + ExpectedHdr[p]);
                    SelfTests.Check(Mathf.Approximately(urp.renderScale, 0.75f), label + " takes the resolution scale");
                    // Only High and Ultra pay for the depth texture (its water reads scene depth, map part 6); no level copies colour.
                    SelfTests.Check(urp.supportsCameraDepthTexture == (preset >= GraphicsPreset.High) && !urp.supportsCameraOpaqueTexture,
                        label + " depth texture only on High and Ultra, no opaque texture");
                }
            }
            finally
            {
                for (int i = 0; i < names.Length; i++)
                {
                    if (Urp(i) != null)
                    {
                        Urp(i).renderScale = originalScales[i];
                    }
                }
                QualitySettings.SetQualityLevel(originalLevel, true);
            }

            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/_Game/Settings/URP/URP_Renderer.asset");
            SelfTests.Check(renderer != null && renderer.rendererFeatures.Count == 0, "preset renderer has no renderer features (no SSAO)");

            SelfTests.Check(GraphicsSettings.DetectPreset("Intel(R) UHD Graphics 620", 1024) == GraphicsPreset.Low, "Intel iGPU detects Low");
            SelfTests.Check(GraphicsSettings.DetectPreset("Intel(R) Arc(TM) A770", 16384) == GraphicsPreset.Low, "any Intel GPU detects Low");
            SelfTests.Check(GraphicsSettings.DetectPreset("AMD Radeon R5", 1024) == GraphicsPreset.Low, "under 2 GB detects Low");
            SelfTests.Check(GraphicsSettings.DetectPreset("NVIDIA GeForce RTX 3060", 12288) == GraphicsPreset.High, "discrete GPU detects High");
            SelfTests.Check(GraphicsSettings.DetectPreset("AMD Radeon(TM) Graphics", 15924) == GraphicsPreset.Low, "AMD built into the processor detects Low");
            SelfTests.Check(GraphicsSettings.DetectPreset("AMD Radeon RX 6700 XT", 12272) == GraphicsPreset.High, "a card of AMD detects High");
            SelfTests.Check(Mathf.Approximately(AutoResolution.Next(1f, 1f, 18f), 0.9f) && Mathf.Approximately(AutoResolution.Next(1f, 1f, 40f), 0.8f), "a slow graphics card gets a smaller picture");
            SelfTests.Check(Mathf.Approximately(AutoResolution.Next(0.6f, 1f, 40f), AutoResolution.Least), "the picture never gets smaller than the least");
            SelfTests.Check(Mathf.Approximately(AutoResolution.Next(0.7f, 1f, 5f), 0.8f) && Mathf.Approximately(AutoResolution.Next(0.7f, 1f, 11f), 0.7f), "it only grows when the bigger picture fits");
            SelfTests.Check(Mathf.Approximately(AutoResolution.Next(0.7f, 0.7f, 2f), 0.7f), "it never gets bigger than the player chose");
            SelfTests.Check(GraphicsSettings.DetectPreset("Apple M3", 5461) == GraphicsPreset.High, "Apple M3 detects High");
            SelfTests.Check(GraphicsSettings.ViewDistances[0] == 150f && GraphicsSettings.ViewDistances[1] == 300f &&
                            GraphicsSettings.ViewDistances[2] == 600f && GraphicsSettings.ViewDistances[3] == 900f, "view distances 150 / 300 / 600 / 900 m");
            Ultra();

            GameObject settings = GameObject.Find("Settings");
            SelfTests.Check(settings != null && settings.GetComponent<GraphicsSettings>() != null &&
                            settings.GetComponent<SettingsWindow>() != null && settings.GetComponent<FpsCounter>() != null,
                "Settings object has GraphicsSettings, SettingsWindow and FpsCounter");
            Volume volume = Object.FindFirstObjectByType<Volume>();
            SelfTests.Check(volume != null && volume.isGlobal && volume.sharedProfile != null &&
                            volume.sharedProfile.Has<Bloom>() && volume.sharedProfile.Has<Tonemapping>(),
                "global post-processing volume with tonemapping and bloom");

            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player.prefab");
            Camera playerCamera = player != null ? player.GetComponentInChildren<Camera>(true) : null;
            SelfTests.Check(playerCamera != null && playerCamera.CompareTag("MainCamera"), "player camera is tagged MainCamera");
        }

        private static UniversalRenderPipelineAsset Urp(int level)
        {
            return QualitySettings.GetRenderPipelineAssetAt(level) as UniversalRenderPipelineAsset;
        }
    }
}
