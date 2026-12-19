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
        private const int Slots = 256;
        /// <summary>Places a text may be in. With one, two labels that land on the same place would push each other out every frame.</summary>
        private const int Tries = 8;
        private static readonly string[] Texts = new string[Slots];
        private static readonly GUIContent[] Contents = new GUIContent[Slots];
        private static int next;

        public static GUIContent Of(string text)
        {
            int first = RuntimeHelpers.GetHashCode(text) & (Slots - 1);
            int free = -1;
            for (int i = 0; i < Tries; i++)
            {
                int slot = (first + i) & (Slots - 1);
                if (Contents[slot] == null)
                {
                    free = free < 0 ? slot : free;
                }
                else if (ReferenceEquals(Texts[slot], text))
                {
                    return Contents[slot];
                }
            }
            if (free < 0)
            {
                // All taken: push out one of them, another one each time.
                next = (next + 1) % Tries;
                free = (first + next) & (Slots - 1);
            }
            if (Contents[free] == null)
            {
                Contents[free] = new GUIContent();
            }
            Texts[free] = text;
            Contents[free].text = text;
            return Contents[free];
        }
    }
}
