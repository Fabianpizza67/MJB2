using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Looking at a car and pressing E (or the left mouse button) asks the server for the nearest free seat.</summary>
    [RequireComponent(typeof(VehicleNet))]
    public sealed class VehicleInteractable : Interactable
    {
        private const string EnterPrompt = "E  Get in";
        private const string LockedPrompt = "Locked  (E with the key)";
        private const string FullPrompt = "No free seat";

        private VehicleNet net;

        private void Awake()
        {
            net = GetComponent<VehicleNet>();
        }

        public override string Prompt
        {
            get
            {
                if (net == null || !net.IsSpawned)
                {
                    return null;
                }
                if (net.Seats.Count >= net.Layout.seats)
                {
                    return FullPrompt;
                }
                return net.Locked ? LockedPrompt : EnterPrompt;
            }
        }

        public override void Interact(bool repeat)
        {
            if (!repeat && net != null)
            {
                net.RequestEnter();
            }
        }
    }
}
