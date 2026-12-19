using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What the car tells its sounds about: doors, pressed buttons and the road under it. A server without a screen has no sounds.</summary>
    public sealed partial class VehicleNet
    {
        private VehicleAudio sound;

        /// <summary>The car's sounds, or null on a dedicated server.</summary>
        public VehicleAudio Sound => sound;

        private void BuildSound()
        {
            sound = visualRoot.gameObject.AddComponent<VehicleAudio>();
            sound.Build(this);
        }

        private void DoorSound()
        {
            if (sound != null)
            {
                sound.Door();
            }
        }

        public void ClickSound()
        {
            if (sound != null)
            {
                sound.Click();
            }
        }

        /// <summary>The name of the surface under the middle of the car ("asphalt", "grass", ...).</summary>
        public string SurfaceBelow()
        {
            return world.ProbeGround(transform.position + Vector3.up * 0.8f, 2.5f, out _, out _, out int surface) ? world.SurfaceName(surface) : string.Empty;
        }
    }
}
