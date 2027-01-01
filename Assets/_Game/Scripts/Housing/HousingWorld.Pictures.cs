using System;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.Pictures;

namespace CityGame.Housing
{
    /// <summary>Furniture that shows a picture of a player: an easel, and later frames, posters and rugs.</summary>
    public sealed partial class HousingWorld
    {
        private void ConnectPictures()
        {
            life.AddMenu("piecepicture", (p, a) => MayMove(p, PieceIn(p, a)), ChoosePage, ChooseAct);
            life.Pictures.Changed += OnPictureChanged;
            // A picture that is gone leaves an empty frame.
            foreach (HomePiece p in pieces.Values)
            {
                if (p.picture != 0 && IsGone(p.picture))
                {
                    p.picture = 0;
                }
            }
        }

        private bool IsGone(long picture)
        {
            Picture p = life.Pictures.Find(picture);
            return p == null || p.state == PictureState.Removed;
        }

        private void OnPictureChanged(long picture, bool visible)
        {
            if (visible || !IsGone(picture))
            {
                return;
            }
            LifeChange change = null;
            foreach (HomePiece p in pieces.Values)
            {
                if (p.picture == picture)
                {
                    p.picture = 0;
                    Write(change = change ?? new LifeChange(), p);
                    PiecesChanged?.Invoke(p.number);
                }
            }
            if (change != null)
            {
                life.Store(change);
            }
        }

        private static bool ShowsPicture(HomePiece p)
        {
            FurnitureDesign d = FurnitureBook.Of(p?.item);
            return d != null && d.kind == "picture";
        }

        /// <summary>The page of a picture in a room: everybody who is there can report it.</summary>
        private void PictureRows(LifePlayer player, HomePiece p, MenuPage page)
        {
            page.picture = p.picture;
            page.text = p.picture == 0 ? "There is no picture on it yet." : string.Empty;
            if (HomeAt(p.number).Lives(player.owner))
            {
                page.Button(p.picture == 0 ? "Choose a picture" : "Another picture", "go piecepicture:" + p.id);
            }
            if (p.picture != 0)
            {
                page.Button("About this picture", "go picture:" + p.picture + ":world");
            }
        }

        private MenuPage ChoosePage(LifePlayer player, string arg)
        {
            HomePiece p = PieceIn(player, arg);
            MenuPage page = new MenuPage { title = FurnitureBook.NameOf(p.item), text = "Which of your pictures goes on it?" };
            foreach (Picture own in life.Pictures.Of(player.owner, PictureKind.Picture))
            {
                if (own.Visible)
                {
                    page.rows.Add(new MenuRow { text = own.name, act = "show " + own.id, picture = own.id });
                }
            }
            page.Button("Add a picture from this computer", "client:upload");
            if (p.picture != 0)
            {
                page.Button("Take the picture off", "show 0");
            }
            return page.Button("Back", "go piece:" + p.id);
        }

        private string ChooseAct(LifePlayer player, string arg, string act, string typed)
        {
            HomePiece p = PieceIn(player, arg);
            long picture = NumberAfter(act, "show");
            if (picture < 0)
            {
                return Go(act);
            }
            if (!ShowsPicture(p) || picture != 0 && !life.Pictures.MayUse(player.owner, picture))
            {
                return "That is not possible.";
            }
            if (p.picture != picture)
            {
                p.picture = picture;
                LifeChange change = new LifeChange();
                Write(change, p);
                life.Store(change);
                PiecesChanged?.Invoke(p.number);
            }
            life.GoTo("piece:" + p.id);
            return null;
        }
    }
}
