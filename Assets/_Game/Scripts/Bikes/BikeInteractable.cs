using CityGame.Core;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>Aiming at a bike: the enter key gets on, the lock key opens or locks it. In its own file, so the component stays in the prefab.</summary>
    [RequireComponent(typeof(BikeNet))]
    public sealed class BikeInteractable : Interactable
    {
        private BikeNet net;
        private int promptFor = -1;
        private int frameFor = -1;
        private string open;
        private string closed;
        private string back;

        private void Awake()
        {
            net = GetComponent<BikeNet>();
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
                if (promptFor != InputLabels.Version || frameFor != net.Frame)
                {
                    promptFor = InputLabels.Version;
                    frameFor = net.Frame;
                    string key = InputLabels.Key("Player/EnterExit");
                    string locks = InputLabels.Key("Vehicle/Lock");
                    string number = "\nFrame " + BikeWorld.FrameText(net.Frame);
                    open = net.Rental ? key + "  Rent this bike, " + net.RentText + " for a ride" : key + "  Ride   " + locks + "  Lock" + number;
                    closed = net.Rental ? "Rented by somebody else" : "Locked   " + locks + "  Unlock (owner)" + number;
                    back = key + "  Sit on the back";
                }
                return net.Driver != Rides.RideNet.Nobody ? net.Aboard < 2 ? back : "No free place" : net.Locked ? closed : open;
            }
        }

        public override void Interact(bool repeat)
        {
            if (!repeat)
            {
                net.RequestEnter();
            }
        }

        /// <summary>The local player looks at a bike now.</summary>
        public static BikeNet Aimed => PlayerInteractor.Local != null && PlayerInteractor.Local.Target is BikeInteractable bike ? bike.net : null;

        /// <summary>The lock key on foot. Nothing happens when no bike is in front.</summary>
        public static void LockAimed()
        {
            BikeNet bike = Aimed;
            if (bike != null)
            {
                bike.RequestLock();
            }
        }
    }
}
