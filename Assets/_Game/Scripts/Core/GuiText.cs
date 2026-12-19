using System.Runtime.CompilerServices;
using UnityEngine;

namespace CityGame.Core
{
    /// <summary>
    /// Texts for GUI.Label without garbage. Giving a label a plain string makes Unity copy that string every frame; this keeps the last copies
    /// and gives the same one back as long as it is the same string. For use on the main thread while drawing.
    /// </summary>
    public static class GuiText
    {
        private const int Slots = 64;
        private static readonly string[] Texts = new string[Slots];
        private static readonly GUIContent[] Contents = new GUIContent[Slots];

        public static GUIContent Of(string text)
        {
            int slot = (RuntimeHelpers.GetHashCode(text) & 0x7FFFFFFF) % Slots;
            if (Contents[slot] == null)
            {
                Contents[slot] = new GUIContent();
            }
            if (!ReferenceEquals(Texts[slot], text))
            {
                Texts[slot] = text;
                Contents[slot].text = text;
            }
            return Contents[slot];
        }
    }
}
