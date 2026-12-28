using CityGame.Core;
using UnityEngine;

namespace CityGame.Characters.World
{
    /// <summary>
    /// A desk or chair that belongs to a civic service. Registers its collider so the server can check that a player
    /// really stands at it (CivicStations.CanReach); the client part only opens a window.
    /// </summary>
    public abstract class CivicInteractable : Interactable
    {
        private Collider stationCollider;

        protected abstract CivicStation Station { get; }

        public override bool Forgiving => true;

        protected virtual void OnEnable()
        {
            stationCollider = GetComponent<Collider>();
            if (stationCollider != null)
            {
                CivicStations.Register(Station, stationCollider);
            }
        }

        protected virtual void OnDisable()
        {
            if (stationCollider != null)
            {
                CivicStations.Unregister(Station, stationCollider);
            }
        }
    }
}
