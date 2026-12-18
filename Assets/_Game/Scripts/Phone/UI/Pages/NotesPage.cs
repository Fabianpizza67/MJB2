using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Simple notes, kept on the server.</summary>
    public sealed class NotesPage : PhonePage
    {
        private bool editing;
        private long noteId;
        private string text = string.Empty;
        private string[] titles = new string[0];
        private string[] times = new string[0];
        private string count = string.Empty;
        private bool deleteArmed;
        private float scroll;

        public override string Title => editing ? noteId == 0 ? "New note" : "Note" : "Notes";

        public override bool Back()
        {
            if (!editing)
            {
                return false;
            }
            editing = false;
            return true;
        }

        public override bool Answered(PhoneResultView result)
        {
            if (result.ok && (result.op == (int)PhoneOp.SaveNote || result.op == (int)PhoneOp.DeleteNote))
            {
                editing = false;
            }
            return false;
        }

        public override void Draw(Rect area)
        {
            if (Changed())
            {
                PhoneNoteView[] notes = PhoneClient.Notes;
                titles = new string[notes.Length];
                times = new string[notes.Length];
                for (int i = 0; i < notes.Length; i++)
                {
                    titles[i] = PhoneFormat.Line(notes[i].text, 30);
                    times[i] = PhoneFormat.When(notes[i].at);
                }
                count = notes.Length + " of " + PhoneClient.Me.maxNotes + " notes";
            }
            if (editing)
            {
                DrawEdit(area);
            }
            else
            {
                DrawList(area);
            }
        }

        private void DrawList(Rect area)
        {
            float width = area.width - 2f * Pad;
            if (Ui.Button(new Rect(Pad, area.y, width * 0.5f, 40f), "New note", true))
            {
                Edit(0, string.Empty);
            }
            Ui.Label(new Rect(Pad, area.y, width, 40f), count, Theme.smallRight);
            scroll = Ui.BeginList(new Rect(area.x, area.y + 50f, area.width, area.height - 50f), scroll, titles.Length * (Row + Gap));
            for (int i = 0; i < titles.Length; i++)
            {
                float y = i * (Row + Gap);
                if (Ui.Near(y, Row) && ListRow(new Rect(Pad, y, width, Row), titles[i], times[i], string.Empty, Theme.text))
                {
                    Edit(PhoneClient.Notes[i].id, PhoneClient.Notes[i].text);
                }
            }
            Ui.EndList();
        }

        private void Edit(long id, string with)
        {
            editing = true;
            noteId = id;
            text = with;
            deleteArmed = false;
        }

        private void DrawEdit(Rect area)
        {
            float width = area.width - 2f * Pad;
            text = Ui.Field("note.text", new Rect(Pad, area.y, width, area.height - 58f), text, Mathf.Max(1, PhoneClient.Me.maxNoteLength), "Type your note here", true);
            float y = area.yMax - 50f;
            if (Ui.Button(new Rect(Pad, y, width * 0.5f - 4f, 44f), "Save", true))
            {
                PhoneClient.AskText(PhoneOp.SaveNote, text, noteId);
            }
            Rect delete = new Rect(Pad + width * 0.5f + 4f, y, width * 0.5f - 4f, 44f);
            if (noteId != 0 && Ui.Button(delete, deleteArmed ? "Really delete?" : "Delete", deleteArmed ? Theme.bad : Theme.card, Theme.text))
            {
                if (deleteArmed)
                {
                    PhoneClient.Ask(PhoneOp.DeleteNote, noteId);
                }
                deleteArmed = !deleteArmed;
            }
        }
    }
}
