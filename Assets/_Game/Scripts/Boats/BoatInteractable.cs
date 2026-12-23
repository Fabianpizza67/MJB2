using CityGame.Core;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>Aiming at a boat: F gets on board. In its own file: Unity only keeps a component in a prefab when the file has the name of the class.</summary>
    [RequireComponent(typeof(BoatNet))]
    public sealed class BoatInteractable : Interactable
    {
        private BoatNet net;
        private int promptFor = -1;
        private string enter;
        private string closed;

        private void Awake()
        {
            net = GetComponent<BoatNet>();
        }

        public override bool UsesEnterKey => true;

        public override string Prompt
        {
            get
            {
                if (!net.IsSpawned || net.Capsized)
                {
                    return null;
                }
                if (promptFor != InputLabels.Version)
                {
                    promptFor = InputLabels.Version;
                    string key = InputLabels.Key("Player/EnterExit");
                    enter = key + "  Get on board";
                    closed = "Locked  (" + key + " with the key)";
                }
                return net.Seats.Count >= net.Spec.seats.Length ? "No free place" : net.Locked ? closed : enter;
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
