using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Looking at a car and pressing the enter key (F) asks the server for the nearest free seat.</summary>
    [RequireComponent(typeof(VehicleNet))]
    public sealed class VehicleInteractable : Interactable
    {
        private static int promptsFor = -1;
        private static string enterPrompt;
        private static string lockedPrompt;

        private const string FullPrompt = "No free seat";

        private VehicleNet net;

        private void Awake()
        {
            net = GetComponent<VehicleNet>();
        }

        public override bool UsesEnterKey => true;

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
                if (promptsFor != InputLabels.Version)
                {
                    promptsFor = InputLabels.Version;
                    string key = InputLabels.Key("Player/EnterExit");
                    enterPrompt = key + "  Get in";
                    lockedPrompt = "Locked  (" + key + " with the key)";
                }
                return net.Locked ? lockedPrompt : enterPrompt;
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
