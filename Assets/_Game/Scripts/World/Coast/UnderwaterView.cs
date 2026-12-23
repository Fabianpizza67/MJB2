using CityGame.Core;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.World.Coast
{
    /// <summary>
    /// On a computer with a screen: keeps the clock of the waves going and, while the camera is under the water, a green dusk that swallows everything after a
    /// few metres. The fog of the day comes back by itself the moment the head is above the water.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class UnderwaterView : MonoBehaviour
    {
        private static readonly Color Water = new Color(0.07f, 0.24f, 0.26f);
        private Texture2D tint;
        private float savedStart;
        private float savedEnd;
        private Color savedColour;

        /// <summary>The local camera is under water.</summary>
        public static bool Under { get; private set; }

        public static void Create(Transform root)
        {
            if (!HeadlessMode.Active)
            {
                new GameObject("UnderwaterView").AddComponent<UnderwaterView>().transform.SetParent(root, false);
            }
        }

        private void Awake()
        {
            tint = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            tint.SetPixel(0, 0, Color.white);
            tint.Apply();
        }

        private void OnDestroy()
        {
            if (Under)
            {
                Leave();
            }
            Destroy(tint);
        }

        private void LateUpdate()
        {
            SeaWaves.Tick(Time.deltaTime);
            Camera eye = Camera.main;
            if (eye == null)
            {
                return;
            }
            Vector3 p = eye.transform.position;
            float wave = QualityTier.Current == GraphicsPreset.Low ? 0f : SeaWaves.At(p.x, p.z, SeaWaves.Clock);
            bool under = p.y < MapLayout.WaterLevel + wave - 0.02f && p.y > CoastData.Deep - 2f;
            if (under && !Under)
            {
                savedStart = RenderSettings.fogStartDistance;
                savedEnd = RenderSettings.fogEndDistance;
                savedColour = RenderSettings.fogColor;
            }
            else if (!under && Under)
            {
                Leave();
            }
            Under = under;
            if (under)
            {
                DayNightCycle day = DayNightCycle.Instance;
                float light = day != null ? Mathf.Clamp01((day.SunElevation + 6f) / 30f) : 1f;
                RenderSettings.fogColor = Water * Mathf.Lerp(0.15f, 1f, light);
                RenderSettings.fogStartDistance = 0f;
                RenderSettings.fogEndDistance = 16f;
            }
        }

        private void Leave()
        {
            RenderSettings.fogStartDistance = savedStart;
            RenderSettings.fogEndDistance = savedEnd;
            RenderSettings.fogColor = savedColour;
            Under = false;
        }

        private void OnGUI()
        {
            if (Under && Event.current.type == EventType.Repaint)
            {
                Color before = GUI.color;
                GUI.color = new Color(Water.r * 0.6f, Water.g * 0.8f, Water.b * 0.9f, 0.42f);
                GUI.depth = 100;
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), tint);
                GUI.color = before;
            }
        }
    }
}
