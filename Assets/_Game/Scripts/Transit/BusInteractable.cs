using CityGame.Core;
using CityGame.Life;
using CityGame.Player;
using CityGame.Rides;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>Aiming at a bus: the enter key gets on, or takes the wheel for somebody at work as a driver. In its own file, so the component stays in the prefab.</summary>
    [RequireComponent(typeof(BusNet))]
    public sealed class BusInteractable : Interactable
    {
        private BusNet net;
        private int version = -1;
        private string enter;
        private string drive;

        private void Awake()
        {
            net = GetComponent<BusNet>();
        }

        public override bool UsesEnterKey => true;

        public override string Prompt
        {
            get
            {
                if (!net.IsSpawned)
                {
                    return null;
                }
                if (version != InputLabels.Version)
                {
                    version = InputLabels.Version;
                    string key = InputLabels.Key("Player/EnterExit");
                    enter = key + "  Get on (you check in with your bank card)";
                    drive = key + "  Drive this bus";
                }
                if (net.Off)
                {
                    return "Not in service";
                }
                if (LifeClient.Task.drives && net.Driver == RideNet.Nobody && Mathf.Abs(net.Shown.speed) < 0.3f)
                {
                    return drive;
                }
                return net.Doors ? enter : "The doors are closed";
            }
        }

        public override void Interact(bool repeat)
        {
            if (!repeat)
            {
                net.RequestEnter();
            }
        }
    }
}
