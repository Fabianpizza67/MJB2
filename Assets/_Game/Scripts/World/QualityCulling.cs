using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Per-layer cull distances on the active camera: small props and trees (Props layer) disappear beyond
    /// 40 m on Low, 80 m on Medium and 150 m on High; Detail objects use the same distances;
    /// labels and small text (Labels layer) 12, 20 and 30 m. Applied only when
    /// the camera or the quality level changes (no per-frame work beyond two compares).
    /// </summary>
    public class QualityCulling : MonoBehaviour
    {
        public static readonly float[] PropDistances = { 40f, 80f, 150f };
        public static readonly float[] DetailDistances = { 40f, 80f, 150f };
        public static readonly float[] LabelDistances = { 12f, 20f, 30f };

        private readonly float[] distances = new float[32];
        private Camera appliedCamera;
        private GraphicsPreset appliedPreset;

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            GraphicsPreset preset = QualityTier.Current;
            if (camera == null || (camera == appliedCamera && preset == appliedPreset))
            {
                return;
            }
            Apply(camera, preset);
        }

        /// <summary>Writes the preset's distances into the camera (0 = use the far plane for all other layers).</summary>
        public void Apply(Camera camera, GraphicsPreset preset)
        {
            appliedCamera = camera;
            appliedPreset = preset;
            distances[CityLayers.Props] = PropDistances[(int)preset];
            distances[CityLayers.Detail] = DetailDistances[(int)preset];
            distances[CityLayers.Labels] = LabelDistances[(int)preset];
            camera.layerCullDistances = distances;
        }
    }
}
