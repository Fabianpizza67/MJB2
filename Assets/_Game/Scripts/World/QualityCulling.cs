using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Per-quality visibility on the active camera, applied only when the camera or the quality level changes:
    /// - Cull distances per layer: Props (trees, benches, small parts) 40 / 80 / 150 m on Low / Medium / High,
    ///   Detail 80 / 150 m on Medium / High, DetailSmall 60 m on High, Labels (price labels, small text)
    ///   12 / 20 / 30 m.
    /// - The culling mask hides whole detail tiers: Low shows no details, Medium only the larger ones (Detail),
    ///   High also the small ones (DetailSmall). A hidden layer costs nothing, shadows included.
    /// </summary>
    public class QualityCulling : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        public static readonly float[] PropDistances = { 40f, 80f, 150f };
        public static readonly float[] DetailDistances = { 40f, 80f, 150f };
        public static readonly float[] DetailSmallDistances = { 30f, 40f, 60f };
        public static readonly float[] LabelDistances = { 12f, 20f, 30f };

        private const int DetailBits = (1 << CityLayers.Detail) | (1 << CityLayers.DetailSmall);

        private readonly float[] distances = new float[32];
        private Camera appliedCamera;
        private GraphicsPreset appliedPreset;

        /// <summary>Layers shown for a preset, out of the two detail tiers.</summary>
        public static int DetailMask(GraphicsPreset preset)
        {
            switch (preset)
            {
                case GraphicsPreset.Low:
                    return 0;
                case GraphicsPreset.Medium:
                    return 1 << CityLayers.Detail;
                default:
                    return DetailBits;
            }
        }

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

        /// <summary>Writes the preset's distances and detail mask into the camera (other layers keep their mask bits).</summary>
        public void Apply(Camera camera, GraphicsPreset preset)
        {
            appliedCamera = camera;
            appliedPreset = preset;
            distances[CityLayers.Props] = PropDistances[(int)preset];
            distances[CityLayers.Detail] = DetailDistances[(int)preset];
            distances[CityLayers.DetailSmall] = DetailSmallDistances[(int)preset];
            distances[CityLayers.Labels] = LabelDistances[(int)preset];
            camera.layerCullDistances = distances;
            camera.cullingMask = (camera.cullingMask & ~DetailBits) | DetailMask(preset);
        }
    }
}
