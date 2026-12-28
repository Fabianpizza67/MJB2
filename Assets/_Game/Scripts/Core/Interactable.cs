using UnityEngine;

namespace CityGame.Core
{
    /// <summary>
    /// Something the local player can look at and use with the Interact action (E or left mouse button).
    /// Lives on the GameObject that carries the collider the interaction ray hits.
    /// Interact only runs on the local client and must send a request to the server; the server decides.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        /// <summary>Prompt shown while the local player aims at this, or null for none. Must not allocate per call.</summary>
        public abstract string Prompt { get; }

        /// <summary>True when holding the Interact button should repeat the interaction.</summary>
        public virtual bool Repeats => false;

        /// <summary>True for something you get into: it listens to the enter key (F) instead of Interact.</summary>
        public virtual bool UsesEnterKey => false;

        /// <summary>True for desks and cars: looking near it is enough, from every side (see Player/AimAssist).</summary>
        public virtual bool Forgiving => false;

        /// <summary>0..1 for something that takes a while (a bar under the prompt), negative for no bar.</summary>
        public virtual float Progress => -1f;

        /// <summary>Called on the local client when the player presses Interact (repeat = true while held).</summary>
        public abstract void Interact(bool repeat);
    }
}
