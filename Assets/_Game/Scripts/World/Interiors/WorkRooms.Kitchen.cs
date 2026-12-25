using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The fittings of a kitchen and a restaurant. The front looks to +Z, like all fittings.</summary>
    public static partial class WorkRooms
    {
        private const float FridgeTop = 1.75f;
        private const float TableTop = 0.74f;

        /// <summary>The chair of a table that guests take, from the middle of the table.</summary>
        public static readonly Vector3 GuestChair = new Vector3(-0.35f, 0f, 0.36f);

        private static void KitchenFitting(RoomKit k, Fitting f)
        {
            Look steel = RoomKit.Steel;
            Look dark = new Look(52, 54, 58);
            switch (f.kind)
            {
                case FittingKind.Worktop:
                    k.Box(-0.72f, 0.72f, 0f, CounterTop - 0.04f, -0.22f, 0.2f, new Look(214, 210, 200), false, Faces.Bottom | Faces.Top);
                    k.Box(-0.75f, 0.75f, CounterTop - 0.04f, CounterTop, -0.25f, 0.25f, RoomKit.Oak);
                    k.Box(-0.5f, -0.1f, CounterTop, CounterTop + 0.02f, -0.12f, 0.14f, RoomKit.Pine, false, Faces.Bottom);
                    k.Round(0.35f, CounterTop, 0f, 0.09f, 0.13f, 0.09f, RoomKit.White, 10, false, false, true);
                    k.Box(-0.24f, -0.22f, CounterTop + 0.02f, CounterTop + 0.035f, -0.1f, 0.08f, RoomKit.Chrome, false, Faces.Bottom);
                    break;
                case FittingKind.Oven:
                    k.Box(-0.36f, 0.36f, 0f, 1.5f, -0.36f, 0.34f, steel, false, Faces.Bottom);
                    k.Box(-0.29f, 0.29f, 0.75f, 1.18f, 0.34f, 0.355f, dark, false, Faces.Back);
                    k.Box(-0.29f, 0.29f, 0.2f, 0.63f, 0.34f, 0.355f, dark, false, Faces.Back);
                    k.Glow(-0.24f, 0.24f, 0.8f, 0.84f, 0.355f, 0.357f, new Look(255, 150, 60));
                    k.Box(-0.28f, 0.28f, 1.21f, 1.235f, 0.35f, 0.39f, RoomKit.Chrome);
                    k.Box(-0.28f, 0.28f, 0.66f, 0.685f, 0.35f, 0.39f, RoomKit.Chrome);
                    break;
                case FittingKind.Stove:
                    k.Box(-0.36f, 0.36f, 0f, CounterTop, -0.36f, 0.34f, steel, false, Faces.Bottom);
                    k.Box(-0.29f, 0.29f, 0.2f, 0.66f, 0.34f, 0.355f, dark, false, Faces.Back);
                    for (int i = 0; i < 4; i++)
                    {
                        k.Round((i & 1) == 0 ? -0.17f : 0.17f, CounterTop, i < 2 ? -0.17f : 0.15f, 0.12f, 0.11f, 0.02f, dark, 10);
                    }
                    k.Round(-0.17f, CounterTop + 0.02f, -0.17f, 0.11f, 0.11f, 0.13f, RoomKit.Chrome, 12, false, false, true);
                    break;
                case FittingKind.Fridge:
                    k.Box(-0.36f, 0.36f, 0f, FridgeTop, -0.36f, 0.33f, RoomKit.White, false, Faces.Bottom);
                    k.Box(-0.35f, 0.35f, 0.05f, 0.68f, 0.33f, 0.36f, new Look(224, 228, 230), false, Faces.Back);
                    k.Box(-0.35f, 0.35f, 0.71f, FridgeTop - 0.02f, 0.33f, 0.36f, new Look(224, 228, 230), false, Faces.Back);
                    k.Box(0.27f, 0.3f, 0.8f, 1.3f, 0.36f, 0.39f, RoomKit.Chrome);
                    k.Box(0.27f, 0.3f, 0.35f, 0.62f, 0.36f, 0.39f, RoomKit.Chrome);
                    break;
                case FittingKind.Mixer:
                    k.Box(-0.2f, 0.2f, 0f, 0.62f, -0.2f, 0.2f, steel, false, Faces.Bottom);
                    k.Box(-0.09f, 0.09f, 0.62f, 1.12f, -0.2f, -0.06f, new Look(178, 60, 52));
                    k.Box(-0.09f, 0.09f, 1.02f, 1.16f, -0.2f, 0.17f, new Look(178, 60, 52));
                    k.Round(0f, 0.62f, 0.05f, 0.11f, 0.15f, 0.18f, RoomKit.Chrome, 12, false, false, true);
                    k.Round(0f, 0.72f, 0.05f, 0.015f, 0.015f, 0.3f, RoomKit.Chrome, 6);
                    break;
                default:
                    k.Box(-0.7f, 0.7f, 0.7f, TableTop, -0.22f, 0.22f, RoomKit.Oak);
                    k.Box(-0.05f, 0.05f, 0f, 0.7f, -0.05f, 0.05f, dark, false, Faces.Bottom | Faces.Top);
                    k.Box(-0.3f, 0.3f, 0f, 0.03f, -0.18f, 0.18f, dark, false, Faces.Bottom);
                    k.ChairAt(GuestChair.x, 0f, GuestChair.z, 180f, RoomKit.Pine, false);
                    k.ChairAt(-GuestChair.x, 0f, -GuestChair.z, 0f, RoomKit.Pine, false);
                    if (f.served && Items.Find(f.dish) != null)
                    {
                        k.Round(GuestChair.x, TableTop, 0.09f, 0.06f, 0.105f, 0.014f, RoomKit.White, 14);
                        Good(k, Items.Find(f.dish), GuestChair.x, TableTop + 0.014f, 0.09f);
                    }
                    break;
            }
        }

        private static float KitchenHeight(FittingKind kind)
        {
            return kind == FittingKind.Fridge ? FridgeTop : kind == FittingKind.Oven ? 1.5f : kind == FittingKind.Mixer ? 1.16f : kind == FittingKind.Table ? 0.76f : CounterTop + 0.04f;
        }
    }
}
