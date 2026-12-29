using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The condition of every window: whole cars share one cheap material, a car with damaged glass gets cracks and holes of its own.</summary>
    public sealed partial class VehicleVisual
    {
        private static readonly int PaneAId = Shader.PropertyToID("_PaneA");
        private static readonly int PaneBId = Shader.PropertyToID("_PaneB");

        /// <summary>Which part of the car every pane of the glass mesh is, in the order they are built.</summary>
        public static readonly int[] PartOfPane =
        {
            VehicleParts.WindowFront, VehicleParts.WindowRear, VehicleParts.WindowFrontLeft, VehicleParts.WindowRearLeft, VehicleParts.WindowFrontRight, VehicleParts.WindowRearRight
        };

        private readonly bool[] paneGone = new bool[6];
        private bool panesKnown;
        private MaterialPropertyBlock paneBlock;
        /// <summary>How whole every window is, 0..1, for the rain on it: nothing hangs on glass that fell out.</summary>
        private Vector4 wholeA = Vector4.one;
        private Vector4 wholeB = Vector4.one;

        private void ShowPanes(VehicleStatus status, ushort missing, in VehicleSnapshot shown)
        {
            bool broken = false;
            Vector4 a = Vector4.one;
            Vector4 b = new Vector4(1f, 1f, 0f, 0f);
            for (int i = 0; i < PartOfPane.Length; i++)
            {
                int health = status.Part(PartOfPane[i]);
                broken |= health < 100;
                if (i < 4)
                {
                    a[i] = health * 0.01f;
                }
                else
                {
                    b[i - 4] = health * 0.01f;
                }
                bool gone = health == 0;
                if (gone && !paneGone[i] && panesKnown && bodyDetail != CarDetail.Far && meshes != null && materials != null && !meshes.style.Open && !VehicleLooseParts.Has(missing, meshes.glassParts[i * 4] - 1))
                {
                    VehicleShards.Burst(transform, meshes.glassVertices, i * 4, transform.forward * shown.speed, materials.body);
                }
                paneGone[i] = gone;
            }
            panesKnown = true;
            wholeA = a;
            wholeB = b;
            if (materials == null)
            {
                return;
            }
            glassRenderer.sharedMaterial = materials.GlassOf(broken, net.Tuning[TuningPart.Windows], net.HasLocalPlayer);
            if (broken)
            {
                // The same car always has the same cracks.
                b.z = net.NetworkObjectId % 97;
                paneBlock = paneBlock ?? new MaterialPropertyBlock();
                paneBlock.SetVector(PaneAId, a);
                paneBlock.SetVector(PaneBId, b);
            }
            MaterialPropertyBlock block = broken ? paneBlock : null;
            glassRenderer.SetPropertyBlock(block);
            for (int i = 0; i < swings.Length; i++)
            {
                if (swings[i] != null)
                {
                    swings[i].glass.sharedMaterial = glassRenderer.sharedMaterial;
                    swings[i].glass.SetPropertyBlock(block);
                }
            }
        }
    }
}
