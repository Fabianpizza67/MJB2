using UnityEngine;

namespace CityGame.Farms.Scene
{
    /// <summary>The sails of the windmill go round, slowly.</summary>
    public sealed class MillSails : MonoBehaviour
    {
        private const float DegreesPerSecond = 24f;

        private void Update()
        {
            transform.Rotate(0f, 0f, DegreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
