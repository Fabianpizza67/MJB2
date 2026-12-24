using System;
using UnityEngine;

namespace CityGame.Characters.UI
{
    /// <summary>
    /// Draws an ID card (IMGUI) from what is printed on it: portrait, names, gender, citizen number, card number, date
    /// and signature. Holds the portrait and signature textures of the card it shows and frees them when done.
    /// </summary>
    public sealed class IdCardView
    {
        public const float Width = 680f;
        public const float Height = 430f;

        private RenderTexture portrait;
        private Texture2D signature;
        private ShownCard card;
        private string[] lines;
        private string licence;
        private GUIStyle headStyle;
        private GUIStyle labelStyle;
        private GUIStyle valueStyle;
        private GUIStyle numberStyle;
        private Texture2D paper;
        private Texture2D band;
        private Texture2D frame;

        public bool HasCard { get; private set; }

        public void Set(ShownCard shown)
        {
            Clear();
            card = shown;
            HasCard = true;
            CharacterLooks looks = shown.Looks;
            portrait = CharacterStudio.Get().Portrait(looks, shown.pose, 240, 300);
            signature = CardSignature.FromStrokes(shown.signature, 360, 90);
            signature = signature != null ? signature : CardSignature.Make(shown.firstName.ToString(), shown.lastName.ToString(), 360, 90);
            string issued = shown.issuedTicks > 0 ? new DateTime(shown.issuedTicks, DateTimeKind.Utc).ToString("dd-MM-yyyy") : "-";
            lines = new[]
            {
                shown.lastName.ToString(), shown.firstName.ToString(), CharacterCatalog.Pick(CharacterCatalog.GenderLetters, shown.gender),
                CitizenNumbers.Format(shown.citizenNumber.ToString()), "C" + shown.version.ToString("D3"), issued
            };
            licence = shown.licenceTicks > 0 ? "Since " + new DateTime(shown.licenceTicks, DateTimeKind.Utc).ToString("dd-MM-yyyy") : "None";
        }

        public void Clear()
        {
            if (portrait != null)
            {
                portrait.Release();
                UnityEngine.Object.Destroy(portrait);
                portrait = null;
            }
            if (signature != null)
            {
                UnityEngine.Object.Destroy(signature);
                signature = null;
            }
            HasCard = false;
        }

        public void Draw(Rect rect)
        {
            if (!HasCard)
            {
                return;
            }
            MakeStyles();
            GUI.DrawTexture(new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f), frame);
            GUI.DrawTexture(rect, paper);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 58f), band);
            GUI.Label(new Rect(rect.x + 22f, rect.y + 8f, rect.width - 44f, 42f), "IDENTITY CARD", headStyle);

            Rect photo = new Rect(rect.x + 24f, rect.y + 78f, 200f, 250f);
            GUI.DrawTexture(new Rect(photo.x - 2f, photo.y - 2f, photo.width + 4f, photo.height + 4f), frame);
            if (portrait != null)
            {
                GUI.DrawTexture(photo, portrait, ScaleMode.ScaleAndCrop);
            }

            float x = photo.xMax + 26f;
            float w = rect.xMax - x - 20f;
            float y = rect.y + 72f;
            string[] labels = { "Surname", "Given names", "Gender", "Citizen number", "Card number", "Date of issue" };
            for (int i = 0; i < labels.Length; i++)
            {
                GUI.Label(new Rect(x, y, w, 20f), labels[i], labelStyle);
                GUI.Label(new Rect(x, y + 17f, w, 30f), lines[i], i == 3 ? numberStyle : valueStyle);
                y += 46f;
            }
            // Next to the signature.
            GUI.Label(new Rect(rect.x + 336f, rect.yMax - 76f, 320f, 20f), "Driving licence", labelStyle);
            GUI.Label(new Rect(rect.x + 336f, rect.yMax - 59f, 320f, 30f), licence, valueStyle);
            if (signature != null)
            {
                GUI.Label(new Rect(rect.x + 24f, rect.yMax - 92f, 200f, 20f), "Signature", labelStyle);
                GUI.DrawTexture(new Rect(rect.x + 24f, rect.yMax - 76f, 288f, 72f), signature, ScaleMode.ScaleToFit);
            }
        }

        private void MakeStyles()
        {
            if (headStyle != null)
            {
                return;
            }
            paper = Solid(new Color(0.9f, 0.93f, 0.95f));
            band = Solid(new Color(0.16f, 0.27f, 0.5f));
            frame = Solid(new Color(0.35f, 0.4f, 0.48f));
            headStyle = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            headStyle.normal.textColor = Color.white;
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            labelStyle.normal.textColor = new Color(0.36f, 0.42f, 0.5f);
            valueStyle = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip, wordWrap = false };
            valueStyle.normal.textColor = new Color(0.1f, 0.12f, 0.16f);
            numberStyle = new GUIStyle(valueStyle) { fontSize = 22 };
            numberStyle.normal.textColor = new Color(0.45f, 0.12f, 0.12f);
        }

        private static Texture2D Solid(Color color)
        {
            Texture2D texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
