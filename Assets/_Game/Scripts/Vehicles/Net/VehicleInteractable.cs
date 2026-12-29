using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Looking at a car: the enter key (F) asks the server for the nearest free seat. A car that rolled over is pushed back by holding the
    /// interact key (E) instead.
    /// </summary>
    [RequireComponent(typeof(VehicleNet))]
    public sealed class VehicleInteractable : Interactable
    {
        private static int promptsFor = -1;
        private static string enterPrompt;
        private static string lockedPrompt;
        private static string pushPrompt;

        private const string FullPrompt = "No free seat";
        private const string TowedPrompt = "Hangs on a tow truck";
        private const string PushingPrompt = "Pushing the car back";
        private const string TogetherPrompt = "Pushing the car back together";

        private const string CoupledPrompt = "E: Look at the trailer (coupled)";
        private const string LoosePrompt = "E: Look at the trailer. Back a truck up to its front to couple it";
        private const string LockedTrailerPrompt = "E: Look at the trailer. There is a lock on its pin";

        private VehicleNet net;

        private void Awake()
        {
            net = GetComponent<VehicleNet>();
        }

        private bool OffWheels => net != null && net.IsSpawned && net.OffWheels;

        private bool Trailer => net != null && net.IsSpawned && net.Model.IsTrailer;

        public override bool UsesEnterKey => !OffWheels && !Trailer;

        public override bool Repeats => OffWheels;

        public override bool Forgiving => true;

        public override float Progress => OffWheels && net.PushProgress > 0f ? net.PushProgress : -1f;

        public override string Prompt
        {
            get
            {
                if (net == null || !net.IsSpawned)
                {
                    return null;
                }
                if (promptsFor != InputLabels.Version)
                {
                    promptsFor = InputLabels.Version;
                    string key = InputLabels.Key("Player/EnterExit");
                    enterPrompt = key + "  Get in";
                    lockedPrompt = "Locked  (" + key + " with the key)";
                    pushPrompt = "Hold " + InputLabels.Key("Player/Interact") + "  Push the car back onto its wheels";
                }
                if (net.OffWheels)
                {
                    int people = net.PushPeople;
                    return people == 0 ? pushPrompt : people == 1 ? PushingPrompt : TogetherPrompt;
                }
                if (net.IsTowed)
                {
                    return TowedPrompt;
                }
                if (Trailer)
                {
                    return net.IsCoupled ? CoupledPrompt : net.Locked ? LockedTrailerPrompt : LoosePrompt;
                }
                if (net.Seats.Count >= net.Layout.seats)
                {
                    return FullPrompt;
                }
                return net.Locked ? lockedPrompt : enterPrompt;
            }
        }

        public override void Interact(bool repeat)
        {
            if (OffWheels)
            {
                net.RequestPush();
            }
            else if (!repeat && Trailer)
            {
                CityGame.Life.LifeNet.Instance?.OpenPage("trailer:n" + net.NetworkObjectId);
            }
            else if (!repeat && net != null)
            {
                net.RequestEnter();
            }
        }
    }
}
