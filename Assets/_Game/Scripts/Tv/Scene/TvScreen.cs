using CityGame.Core;
using CityGame.Pictures;
using CityGame.Pictures.Scene;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>One channel on this computer: what came of it, and the picture for all televisions that show it. Only there while such a television is near.</summary>
    internal sealed class TvScreen
    {
        public readonly long channel;
        public readonly TvVoices voices = new TvVoices();
        private readonly byte[] packet = new byte[256];
        private TvStage stage;
        private bool drawn;
        private TvFilm film;
        private float headAt;

        public TvHead Head;
        public string Title = string.Empty;
        public string Text = string.Empty;
        public string Note = string.Empty;

        /// <summary>The words over the picture, or the whole card when there is none.</summary>
        public RenderTexture Words { get; private set; }

        /// <summary>A card and no moving picture.</summary>
        public bool Card { get; private set; } = true;

        /// <summary>What was painted last was a card.</summary>
        private bool paintedCard;
        private bool painted;
        private bool holdsLogo;
        public float needed;

        /// <summary>For tests: steps that came.</summary>
        public int Steps { get; private set; }

        public TvScreen(long channel)
        {
            this.channel = channel;
            Head.name = string.Empty;
            Note = "One moment please";
            PictureClient.Came += OnPicture;
            Repaint();
        }

        private void OnPicture(long picture)
        {
            if (picture == Head.picture)
            {
                Repaint();
            }
        }

        private void Repaint()
        {
            if (HeadlessMode.Active)
            {
                return;
            }
            Words = Words != null ? Words : TvPainter.NewTexture("Television " + channel);
            TvPainter.Ask(this);
        }

        public void Painted()
        {
            painted = true;
            paintedCard = Card;
        }

        // ---------------------------------------------------------------- what comes

        public void Part(TvPart part, byte[] data)
        {
            TvReader r = new TvReader(data, 0, data.Length);
            switch (part)
            {
                case TvPart.Head:
                    if (TvHead.Read(ref r, out TvHead head))
                    {
                        NewHead(head);
                    }
                    break;
                case TvPart.Scene:
                    TvScene scene = TvScene.Read(ref r);
                    if (scene != null && !HeadlessMode.Active)
                    {
                        stage = stage ?? new TvStage(channel);
                        stage.Begin(scene);
                    }
                    break;
                case TvPart.Actor:
                    if (TvActor.Read(ref r, out TvActor actor))
                    {
                        stage?.Actor(actor);
                    }
                    break;
                case TvPart.Gone:
                    stage?.Gone((ushort)r.U16());
                    break;
                case TvPart.Step:
                    Steps++;
                    stage?.Step(ref r);
                    break;
                case TvPart.Text:
                    Title = r.Text();
                    Text = r.Text();
                    Repaint();
                    break;
                case TvPart.Voice:
                    ushort id = (ushort)r.U16();
                    ushort sequence = (ushort)r.U16();
                    int length = r.Bytes(packet);
                    if (length > 0 && !r.broken)
                    {
                        voices.Receive(id, sequence, packet, length);
                    }
                    break;
            }
        }

        private void NewHead(in TvHead head)
        {
            if (holdsLogo && head.picture != Head.picture)
            {
                PictureClient.Release(Head.picture);
                holdsLogo = false;
            }
            if (film != null && head.video != Head.video)
            {
                film.Free();
                film = null;
            }
            Head = head;
            headAt = Time.unscaledTime;
            if (!holdsLogo && head.picture != 0 && !HeadlessMode.Active)
            {
                PictureClient.Keep(head.picture);
                holdsLogo = true;
            }
            Title = Text = string.Empty;
            stage?.Clear();
            drawn = false;
            SetCard(true);
            Note = head.kind == TvKind.Nothing ? "Nothing on now" : "Starting";
            Repaint();
        }

        private void SetCard(bool card)
        {
            if (Card != card)
            {
                Card = card;
                Repaint();
            }
        }

        // ---------------------------------------------------------------- the picture

        /// <summary>The televisions can show this without a new picture every time: a card.</summary>
        public Texture Still => film != null && film.Picture != null && Head.kind == TvKind.Video && !FilmOver ? film.Picture : Card && painted ? Words : null;

        /// <summary>There is a show to draw.</summary>
        public bool Moves => Head.kind == TvKind.Live || Head.kind == TvKind.Recording;

        /// <summary>Draws the show in a picture, with its words. False when there is nothing to draw: then it is the card.</summary>
        public bool Shoot(CameraFeeds feeds, RenderTexture into)
        {
            bool ok = Moves && stage != null && stage.Shoot(feeds, into);
            if (!ok && stage != null && stage.Runs)
            {
                // Still building; the last picture stays as long as there is one.
                return drawn;
            }
            SetCard(!ok);
            drawn = ok;
            if (ok && painted && !paintedCard)
            {
                Over(Words, into);
            }
            return ok;
        }

        // ---------------------------------------------------------------- a web video

        /// <summary>At which second a video is now.</summary>
        private double Second
        {
            get
            {
                double since = Head.since + (Time.unscaledTime - headAt);
                return Head.again && Head.seconds > 0f ? since % Head.seconds : since;
            }
        }

        private bool FilmOver => !Head.again && Second > Head.seconds;

        /// <summary>Every frame for a channel with a video: gets the copy of the server, and plays it where the nearest television is.</summary>
        public void Film(Vector3? at, Vector3 ears, bool may)
        {
            if (Head.kind != TvKind.Video || HeadlessMode.Active)
            {
                return;
            }
            TvCopy copy = at.HasValue && may && !FilmOver ? TvCopies.Get(Head.video, Head.hash, Head.ending, Head.bytes) : null;
            string note = FilmOver ? "Nothing on now" : !may ? "Another television plays now" : copy == null || copy.failed || film != null && film.Broken ? "This video does not play here" : copy.ready ? "Starting" : "Getting the video: " + copy.Percent / 5 * 5 + "%";
            if (note != Note)
            {
                Note = note;
                Repaint();
            }
            if (copy == null || !copy.ready)
            {
                film?.Rest();
                return;
            }
            film = film ?? new TvFilm(copy.file, true);
            film.Step(Second, at.Value, ears);
        }

        private static void Over(Texture words, RenderTexture into)
        {
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = into;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, into.width, into.height, 0f);
            Graphics.DrawTexture(new Rect(0f, 0f, into.width, into.height), words);
            GL.PopMatrix();
            RenderTexture.active = active;
        }

        public void Free()
        {
            PictureClient.Came -= OnPicture;
            TvPainter.Drop(this);
            if (holdsLogo)
            {
                PictureClient.Release(Head.picture);
            }
            stage?.Free();
            film?.Free();
            voices.Free();
            if (Words != null)
            {
                Words.Release();
                Object.Destroy(Words);
            }
        }
    }
}
