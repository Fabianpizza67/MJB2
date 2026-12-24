using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Life.UI;
using CityGame.Papers;
using CityGame.Papers.UI;
using CityGame.Phones;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>Contracts: the archive, writing, the pad for the signature, and how a signed one looks.</summary>
    public static partial class LifePlayTest
    {
        private static string Scribble(float seed)
        {
            List<Vector2> name = new List<Vector2>();
            for (int i = 0; i <= 160; i++)
            {
                float t = i / 160f;
                name.Add(new Vector2(0.08f + 0.7f * t + 0.025f * Mathf.Sin(t * 70f), 0.48f + 0.3f * Mathf.Sin(t * (30f + seed)) * (1f - 0.6f * t)));
            }
            return Strokes.Pack(new List<List<Vector2>> { name, new List<Vector2> { new Vector2(0.1f, 0.2f), new Vector2(0.5f, 0.12f), new Vector2(0.9f, 0.2f) } });
        }

        private static async Task Contracts()
        {
            await GoTo("hall", new Vector3(-5.2f, 0f, -3.4f), 180f);
            await Picture("archive");
            await Open("archive");
            await Picture("archive-window");
            LifeWindow.Close();
            PhoneController phone = PhoneController.Local;
            phone.SetOpen(true);
            phone.SetFocus(true);
            phone.Window.Open(PhoneApps.Papers);
            await Task.Delay(800);
            await Picture("papers-phone");

            // The pad for the own signature, chosen from the phone: the phone goes away.
            await Until(() => !LifeClient.Waiting, "no request under way");
            LifeNet.Instance.OpenPage("papers");
            await Until(() => LifeWindow.Page != null || !LifeClient.Waiting, "the page of the contracts");
            phone.SetOpen(false);
            await Open("papers");
            await Choose("Draw my signature");
            await Until(() => PaperWindow.IsOpen, "the pad for the signature");
            Check(!LifeWindow.IsOpen && !phone.IsOpen, "papers: only the pad is open");
            PaperWindow.DrawForTest(Scribble(1f));
            await Picture("papers-signature");
            Check(PaperWindow.PressText("This is my signature"), "papers: the button for the signature");
            await Until(() => !PaperWindow.IsOpen && CharacterSignatures.Own == Scribble(1f), "the server keeps the signature");

            await Open("papers");
            await Choose("New: delivery contract");
            await Until(() => PaperWindow.IsOpen && PaperWindow.View.Can(PaperCan.Edit), "a new contract");
            await Picture("papers-edit");
            Contract c = Life.Papers.Find(PaperWindow.View.id);
            PaperWindow.TypeForTest("Thirty breads", "Changed text of the contract, long enough to be one.");
            Check(PaperWindow.PressText("Let somebody sign"), "papers: the button to put it before somebody");
            await Until(() => c.title == "Thirty breads" && !LifeClient.Waiting, "the text arrives, also when nobody is there");
            PaperWindow.TypeForTest("Thirty breads", "And changed once more just before closing the window.");
            PaperWindow.Close();
            await Until(() => c.text.StartsWith("And changed"), "closing keeps what was typed");
            await Until(() => !LifeClient.Waiting, "the answer");

            // What the others would see: views as the server makes them, with a second signer.
            PaperTemplate t = PaperTemplates.Find("delivery");
            PaperView view = new PaperView
            {
                id = 77, version = 1, open = PaperView.Asked, title = t.title, text = t.text.Replace("{me}", "Bakkerij De Molen").Replace("{date}", "24-12-2026"), status = "Waits for: Sam Visser, Noor de Wit.",
                can = (int)(PaperCan.Sign | PaperCan.Refuse), names = new[] { "Sam Visser", "Noor de Wit" }, dates = new[] { "not signed yet", "not signed yet" }, strokes = new[] { string.Empty, string.Empty },
                companies = new long[] { 5 }, companyNames = new[] { "Bakkerij De Molen" }
            };
            PaperClient.Show(view);
            await Until(() => PaperWindow.IsOpen, "a contract to sign");
            await Picture("papers-read");
            PaperWindow.PressText("Sign...");
            PaperWindow.PressText("I sign for");
            PaperWindow.DrawForTest(Scribble(4f));
            await Picture("papers-pad");
            view.can = (int)PaperCan.Show;
            view.status = "Contract no. 77, signed by everybody on 24-12-2026. A spare is in the archive of the town hall.";
            view.names[0] = "Sam Visser, for Bakkerij De Molen";
            view.dates = new[] { "24-12-2026 14:05", "24-12-2026 14:07" };
            view.strokes = new[] { Scribble(4f), Scribble(9f) };
            view.open = PaperView.No;
            PaperClient.Show(view);
            await Picture("papers-signed");
            PaperWindow.Close();
            if (PlayerCharacter.Local.Own.HasValidCard)
            {
                PlayerCharacter.ShowOwnCard();
                await Frames(10);
                await Picture("papers-idcard");
            }
        }
    }
}
