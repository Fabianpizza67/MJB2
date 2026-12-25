using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The fittings of a furniture company: a workbench with tools, and platforms with a design on them.</summary>
    public static partial class WorkRooms
    {
        private const float ShowHeight = 0.8f;
        private const float Platform = 0.06f;

        private static void Workbench(RoomKit k)
        {
            Look dark = new Look(58, 62, 68);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * 0.9f - 0.05f, s * 0.9f + 0.05f, 0f, 0.84f, -0.3f, -0.2f, RoomKit.Pine, false, Faces.Bottom | Faces.Top);
                k.Box(s * 0.9f - 0.05f, s * 0.9f + 0.05f, 0f, 0.84f, 0.2f, 0.3f, RoomKit.Pine, false, Faces.Bottom | Faces.Top);
            }
            k.Box(-0.92f, 0.92f, 0.2f, 0.24f, -0.28f, 0.28f, RoomKit.Pine);
            k.Box(-1f, 1f, 0.84f, 0.92f, -0.36f, 0.36f, RoomKit.Oak);
            // Planks and tubes under it, a vice, a saw and a welding machine on it.
            k.Box(-0.7f, 0.2f, 0.24f, 0.34f, -0.2f, 0.15f, new Look(204, 164, 112), false, Faces.Bottom);
            k.Box(0.35f, 0.85f, 0.24f, 0.3f, -0.15f, 0.1f, RoomKit.Steel, false, Faces.Bottom);
            k.Box(-0.88f, -0.66f, 0.92f, 1.0f, 0.12f, 0.34f, dark, false, Faces.Bottom);
            k.Box(-0.86f, -0.68f, 1.0f, 1.06f, 0.24f, 0.32f, dark, false, Faces.Bottom);
            k.Box(-0.4f, 0.1f, 0.92f, 0.925f, -0.02f, 0.1f, RoomKit.Chrome, false, Faces.Bottom);
            k.Box(0.1f, 0.22f, 0.92f, 0.95f, -0.03f, 0.11f, new Look(178, 84, 48), false, Faces.Bottom);
            k.Box(0.55f, 0.9f, 0.92f, 1.18f, -0.28f, -0.02f, new Look(186, 62, 50), false, Faces.Bottom);
            k.Box(0.6f, 0.85f, 1.02f, 1.1f, -0.02f, -0.012f, dark, false, Faces.Back);
        }

        private static void Showroom(RoomKit k, Fitting f)
        {
            k.Box(-1.1f, 1.1f, 0f, Platform, -1.1f, 1.1f, new Look(226, 222, 212), false, Faces.Bottom);
            StockPlace s = f.places.Length > 0 ? f.places[0] : null;
            FurnitureDesign d = s != null ? FurnitureBook.Of(s.item) : null;
            if (d == null)
            {
                return;
            }
            k.Box(0.8f, 0.83f, Platform, 0.62f, 1.0f, 1.03f, RoomKit.Steel, false, Faces.Bottom);
            k.Box(0.55f, 1.08f, 0.5f, 0.78f, 1.03f, 1.045f, RoomKit.White);
            Tag(k, FurnitureBook.NameOf(s.item), new Vector3(0.815f, 0.71f, 1.048f), new Vector2(0.48f, 0.06f), SignTexts.Ink(TagInk));
            Tag(k, CityGame.Economy.Money.Format(s.price), new Vector3(0.815f, 0.63f, 1.048f), new Vector2(0.48f, 0.075f), SignTexts.Ink(new Color32(150, 40, 34, 255)));
            Tag(k, s.Free > 0 ? "Take it home today" : "To order", new Vector3(0.815f, 0.55f, 1.048f), new Vector2(0.48f, 0.045f), SignTexts.Ink(TagInk));
            // The piece stands on the platform; whoever called this ends that last step.
            k.End();
            k.Begin(f.x, Platform, f.z, f.turn);
            FurnitureLooks.Draw(k, d, FurnitureBook.StarOf(s.item), null);
        }
    }
}
