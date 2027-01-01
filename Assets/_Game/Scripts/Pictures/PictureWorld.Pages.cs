using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;

namespace CityGame.Pictures
{
    /// <summary>The Pictures app of the phone, and the page of one picture ("picture:12").</summary>
    public sealed partial class PictureWorld
    {
        private void AddMenus()
        {
            life.AddMenu("pictures", null, (p, a) => AllPage(p), (p, a, act, t) => Go(act));
            life.AddMenu("picture", (p, a) => Find(IdIn(a)) == null ? "That picture is not there any more." : null, (p, a) => OnePage(p, Find(IdIn(a)), a), OneAct);
        }

        private static long IdIn(string arg)
        {
            int colon = arg.IndexOf(':');
            return long.TryParse(colon < 0 ? arg : arg.Substring(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? id : 0;
        }

        private string Go(string act)
        {
            if (act.StartsWith("go ", StringComparison.Ordinal))
            {
                life.GoTo(act.Substring(3));
            }
            return null;
        }

        private MenuPage AllPage(LifePlayer player)
        {
            List<Picture> own = Of(player.owner, PictureKind.Picture);
            MenuPage page = new MenuPage { title = "Pictures" };
            page.text = own.Count + " of at most " + Rules.most_per_player + " pictures. You can hang them on a wall, lay them on the floor as a rug and put them on clothes that you design.";
            page.Button("Add a picture from this computer", "client:upload");
            for (int i = 0; i < own.Count; i++)
            {
                page.rows.Add(new MenuRow { text = own[i].name + (own[i].state == PictureState.Reported ? " (reported, nobody sees it now)" : string.Empty), act = "go picture:" + own[i].id, picture = own[i].id });
            }
            return page;
        }

        /// <summary>"picture:12" from the phone; "picture:12:world" when somebody looks at it in the world.</summary>
        private MenuPage OnePage(LifePlayer player, Picture p, string arg)
        {
            bool own = p.owner == player.owner;
            MenuPage page = new MenuPage { title = p.name, picture = p.id };
            if (!p.Visible)
            {
                page.text = own ? "Somebody reported this picture. Nobody sees it until an admin has looked at it." : "This picture is hidden until an admin has looked at it.";
            }
            else if (!own)
            {
                page.text = "From " + life.NameOf(p.owner) + ".";
            }
            if (own && p.kind == PictureKind.Design)
            {
                page.Button("Go to this design of yours", "go design:" + p.id);
            }
            else if (own)
            {
                page.input = "Another name";
                page.Button("Use this name", "typed");
                page.Button("Throw it away. It also goes from everything that it is on.", "delete", true);
            }
            else if (WhyNotReport(player.owner, p) == null)
            {
                page.Button("Report it. It is hidden until an admin has looked at it.", "report", true);
            }
            return arg.IndexOf(':') < 0 && p.kind == PictureKind.Picture ? page.Button("Back", "go pictures") : page;
        }

        private string OneAct(LifePlayer player, string arg, string act, string typed)
        {
            long id = IdIn(arg);
            if (Find(id)?.kind == PictureKind.Design && act != "report")
            {
                return Go(act);
            }
            switch (act)
            {
                case "typed":
                    Rename(player.owner, id, typed);
                    return null;
                case "delete":
                    string no = Delete(player.owner, id);
                    if (no == null)
                    {
                        life.GoTo(arg.IndexOf(':') < 0 ? "pictures" : string.Empty);
                    }
                    return no ?? "It is gone.";
                case "report": return Report(player.owner, id);
                default: return Go(act);
            }
        }
    }
}
