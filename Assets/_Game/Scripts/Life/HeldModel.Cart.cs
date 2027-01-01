using CityGame.Characters.Body;
using CityGame.Freight;
using CityGame.Freight.Scene;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The hand truck and the pallet cart: on the ground in front of whoever pushes one, with the crates that are on it.</summary>
    public sealed partial class HeldModel
    {
        private MeshRenderer cart;
        private MeshFilter cartShape;
        private MeshRenderer[] cartLoad;

        private void ShowCart(LifeStatus status)
        {
            bool on = status.Pushes;
            if (cart == null)
            {
                if (!on)
                {
                    return;
                }
                cart = Make("Cart", owner.transform, out cartShape);
                cartLoad = new MeshRenderer[FreightRules.PalletCart];
            }
            cart.enabled = on;
            bool big = on && Items.At(status.item - 1).id == Items.PalletCart;
            if (on)
            {
                cartShape.sharedMesh = MeshOf(Items.At(status.item - 1));
                cart.transform.localPosition = new Vector3(0f, 0f, big ? 1.25f : 0.62f);
            }
            for (int i = 0; i < cartLoad.Length; i++)
            {
                bool shown = on && i < status.load;
                if (shown && cartLoad[i] == null)
                {
                    cartLoad[i] = Make("Crate", cart.transform, out MeshFilter filter);
                    filter.sharedMesh = CrateShapes.Of(false, false);
                }
                if (cartLoad[i] != null)
                {
                    cartLoad[i].enabled = shown;
                    cartLoad[i].transform.localPosition = PlaceOnCart(big, i);
                }
            }
        }

        /// <summary>One pile on a hand truck; two beside each other and two deep on a pallet cart.</summary>
        private static Vector3 PlaceOnCart(bool big, int i)
        {
            return big ? new Vector3((i % 2 - 0.5f) * 0.64f, 0.2f + i / 4 * CrateSpots.Tall, (i / 2 % 2 - 0.5f) * 0.52f) : new Vector3(0f, 0.06f + i * CrateSpots.Tall, 0.27f);
        }

        /// <summary>Real size, standing on the origin.</summary>
        private static void CartShape(BodyMeshKit kit, bool big, Color32 colour)
        {
            Color32 dark = new Color32(46, 48, 52, 255);
            Color32 steel = new Color32(150, 154, 160, 255);
            if (!big)
            {
                kit.Box(new Vector3(0f, 0.04f, 0.27f), new Vector3(0.5f, 0.02f, 0.44f), steel);
                for (int s = -1; s <= 1; s += 2)
                {
                    kit.Box(new Vector3(0.17f * s, 0.62f, 0.02f), new Vector3(0.035f, 1.16f, 0.035f), colour);
                    kit.Box(new Vector3(0.24f * s, 0.13f, -0.06f), new Vector3(0.06f, 0.26f, 0.26f), dark);
                }
                for (int i = 0; i < 4; i++)
                {
                    kit.Box(new Vector3(0f, 0.24f + i * 0.28f, 0.02f), new Vector3(0.34f, 0.03f, 0.03f), colour);
                }
                kit.Box(new Vector3(0f, 1.19f, -0.05f), new Vector3(0.42f, 0.04f, 0.04f), dark);
                return;
            }
            kit.Box(new Vector3(0f, 0.17f, 0f), new Vector3(1.3f, 0.05f, 1.12f), colour);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int t = -1; t <= 1; t += 2)
                {
                    kit.Box(new Vector3(0.52f * s, 0.075f, 0.42f * t), new Vector3(0.05f, 0.15f, 0.15f), dark);
                }
                kit.Box(new Vector3(0.5f * s, 0.6f, -0.6f), new Vector3(0.04f, 0.86f, 0.04f), steel);
            }
            kit.Box(new Vector3(0f, 1.02f, -0.6f), new Vector3(1.04f, 0.045f, 0.045f), dark);
        }
    }
}
