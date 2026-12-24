using System;
using CityGame.Characters;
using UnityEngine;

namespace CityGame.Papers
{
    /// <summary>What this player's computer hears about contracts.</summary>
    public static class PaperClient
    {
        public static event Action<PaperView> Came;

        /// <summary>The own signature was stored.</summary>
        public static event Action SignatureChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Came = null;
            SignatureChanged = null;
            CharacterSignatures.Own = string.Empty;
        }

        public static void Show(PaperView view)
        {
            Came?.Invoke(view);
        }

        public static void SetSignature(string strokes)
        {
            CharacterSignatures.Own = strokes ?? string.Empty;
            SignatureChanged?.Invoke();
        }
    }
}
