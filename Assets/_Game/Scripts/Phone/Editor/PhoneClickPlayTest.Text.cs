using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Phones.EditorTools
{
    /// <summary>The text part of the phone click play test.</summary>
    public static partial class PhoneClickPlayTest
    {
        private static async Task Type(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                await Send(new Event { type = EventType.KeyDown, character = text[i] });
            }
            await Frames(3);
        }

        private static string FocusedText()
        {
            return Ui.FocusedText;
        }

        private static Task PhoneTexts(Keyboard keyboard)
        {
            return Task.CompletedTask;
        }

        private static Task CarScreenTexts(Keyboard keyboard)
        {
            return Task.CompletedTask;
        }
    }
}
