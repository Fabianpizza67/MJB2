using CityGame.Core;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Freight.Scene
{
    /// <summary>One press picks a crate up. The server asks first when it is of somebody else. There are only a few of these, for the crates within reach.</summary>
    public sealed class CrateUse : Interactable
    {
        private long id;
        private bool flat;
        private BoxCollider box;

        public long Crate => id;

        public override string Prompt => CargoPrompts.Full ? "You already carry something" : CargoPrompts.Pushes ? "E: Put it on the cart" : flat ? "E: Pick up the box" : "E: Pick up the crate";

        public static CrateUse Make(Transform parent)
        {
            GameObject go = new GameObject("Crate in reach");
            go.transform.SetParent(parent, false);
            CrateUse use = go.AddComponent<CrateUse>();
            // A little bigger than what is seen, and never in the way: crates are only on this computer, the server knows them by number.
            use.box = go.AddComponent<BoxCollider>();
            use.box.isTrigger = true;
            go.SetActive(false);
            return use;
        }

        public void Set(long crate, Vector3 at, float yaw, bool carton)
        {
            id = crate;
            flat = carton;
            Vector3 size = CrateShapes.Size(carton);
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size + new Vector3(0.12f, carton ? 0.02f : 0.04f, 0.12f);
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        public void Off()
        {
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        public override void Interact(bool repeat)
        {
            if (!repeat && !CargoPrompts.Full)
            {
                LifeNet.Instance?.Ask(LifeAsk.Crate, id);
            }
        }
    }
}
