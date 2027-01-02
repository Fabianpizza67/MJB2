using System;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>A piece of furniture in another colour or material: "paint:12.c" and "paint:12.m".</summary>
    public sealed partial class HousingWorld
    {
        private void AddPaintMenu()
        {
            life.AddMenu("paint", (p, a) => WhyNoPaint(p, a, out _, out _), PaintPiecePage, PaintPieceAct);
            life.AddMenu("look", (p, a) => MayMove(p, PieceIn(p, a)), (p, a) => LookPage(p, PieceIn(p, a)), (p, a, act, t) => Go(act));
        }

        private string WhyNoPaint(LifePlayer player, string arg, out HomePiece p, out bool material)
        {
            string[] parts = arg.Split('.');
            p = long.TryParse(parts[0], out long id) ? Piece(id) : null;
            material = parts.Length == 2 && parts[1] == "m";
            string no = MayMove(player, p);
            return no ?? (p.state != PieceState.Placed ? "Put it down first." : !FurnitureLooks.Changes(FurnitureBook.Of(p.item), FurnitureBook.StarOf(p.item), material) ? "That cannot be changed on this one." : null);
        }

        private static string PaintName(FurnitureLooks.Paint[] list, int number)
        {
            return number > 0 && number <= list.Length ? list[number - 1].name.ToLowerInvariant() : "as it was made";
        }

        private static void PaintRows(HomePiece p, FurnitureDesign d, MenuPage page)
        {
            int star = FurnitureBook.StarOf(p.item);
            if (FurnitureLooks.Changes(d, star, false))
            {
                page.Button("Colour: " + PaintName(FurnitureLooks.Colours, p.colour), "go paint:" + p.id + ".c");
            }
            if (FurnitureLooks.Changes(d, star, true))
            {
                page.Button("Material: " + PaintName(FurnitureLooks.Materials, p.cloth), "go paint:" + p.id + ".m");
            }
        }

        private MenuPage PaintPiecePage(LifePlayer player, string arg)
        {
            WhyNoPaint(player, arg, out HomePiece p, out bool material);
            FurnitureLooks.Paint[] list = material ? FurnitureLooks.Materials : FurnitureLooks.Colours;
            int now = material ? p.cloth : p.colour;
            MenuPage page = new MenuPage
            {
                title = FurnitureBook.NameOf(p.item) + (material ? ": material" : ": colour"),
                text = "Now: " + PaintName(list, now) + ". Something else costs " + Money.Format(material ? Trade.material_cents : Trade.paint_cents) + ", back to how it was made is free."
            };
            page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
            if (now != 0)
            {
                page.Button("As it was made", "to 0");
            }
            for (int i = 1; i <= list.Length; i++)
            {
                if (i == now)
                {
                    continue;
                }
                MenuRow row = new MenuRow { text = list[i - 1].name, act = "to " + i };
                if (!material)
                {
                    row.icon = "swatch";
                    row.colour = "#" + ColorUtility.ToHtmlStringRGB(list[i - 1].colour);
                }
                page.rows.Add(row);
            }
            return page.Button("Back", "go look:" + p.id);
        }

        /// <summary>Everything that changes how a piece looks, for build mode.</summary>
        private MenuPage LookPage(LifePlayer player, HomePiece p)
        {
            MenuPage page = new MenuPage { title = FurnitureBook.NameOf(p.item), text = "How should it look?" };
            PaintRows(p, FurnitureBook.Of(p.item), page);
            if (ShowsPicture(p))
            {
                page.Button(p.picture == 0 ? "Put one of your pictures on it" : "Another picture on it", "go piecepicture:" + p.id);
            }
            if (page.rows.Count == 0)
            {
                page.text = "This one only comes as it is.";
            }
            return page;
        }

        private string PaintPieceAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            long to = NumberAfter(act, "to");
            if (to < 0)
            {
                return Go(act);
            }
            string no = WhyNoPaint(player, arg, out HomePiece p, out bool material);
            FurnitureLooks.Paint[] list = material ? FurnitureLooks.Materials : FurnitureLooks.Colours;
            if (no != null || to > list.Length || to == (material ? p.cloth : p.colour))
            {
                return no;
            }
            no = Paint(player, p, material ? p.colour : (int)to, material ? (int)to : p.cloth, true);
            if (no != null)
            {
                return no;
            }
            return "It is " + PaintName(list, (int)to) + " now.";
        }
    }
}
