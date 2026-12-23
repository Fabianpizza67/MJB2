using CityGame.Core;
using CityGame.Life;
using CityGame.World;
using CityGame.World.Expansion;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>The two huts of the marina, the pump at the end of pier 2, and what can be aimed at there.</summary>
    public static class BoatPlaces
    {
        public const float DeskReach = 5f;
        public const float PumpHose = 16f;
        public static readonly Vector3 Marina = new Vector3(715f, 0f, 168f);

        /// <summary>In front of the desks and beside the pump.</summary>
        public static readonly Vector3 Rental = new Vector3(677.6f, 0f, 163f);
        public static readonly Vector3 Dealer = new Vector3(677.6f, 0f, 173f);
        public static readonly Vector3 Pump = new Vector3(734.6f, 0f, 155.2f);

        private static GameObject uses;

        /// <summary>The solid things, on the server and every client.</summary>
        public static void Build(Transform parent, CityPalette p)
        {
            Hut(parent, p, Rental.z, "Boat rental");
            Hut(parent, p, Dealer.z, "Boat dealer");
            PropKit.Block(parent, "BoatPump_Metal", Pump.x - 0.25f, Pump.x + 0.25f, 0.1f, 1.5f, Pump.z - 0.2f, Pump.z + 0.2f, p.Get("Awning_Red"));
            PropKit.Block(parent, "BoatPumpTop_Metal", Pump.x - 0.3f, Pump.x + 0.3f, 1.5f, 1.62f, Pump.z - 0.25f, Pump.z + 0.25f, p.Get("Trim_White"));
        }

        /// <summary>A wooden hut of 3 by 5 metres with a counter at the front, which looks east to the boats.</summary>
        private static void Hut(Transform parent, CityPalette p, float z, string name)
        {
            const float x0 = 673.2f;
            const float x1 = 676.4f;
            Material wood = p.Get("Wood_Bench");
            Material dark = p.Get("Boat_Wood");
            PropKit.Block(parent, "HutBack_Wood", x0, x0 + 0.12f, 0f, 2.7f, z - 2.4f, z + 2.4f, wood);
            PropKit.Block(parent, "HutSide_Wood", x0, x1, 0f, 2.7f, z - 2.4f, z - 2.28f, wood);
            PropKit.Block(parent, "HutSide_Wood", x0, x1, 0f, 2.7f, z + 2.28f, z + 2.4f, wood);
            PropKit.Block(parent, "HutCounter_Wood", x1 - 0.45f, x1, 0f, 1.05f, z - 2.28f, z + 2.28f, dark);
            PropKit.Block(parent, "HutRoof_Wood", x0 - 0.3f, x1 + 0.9f, 2.7f, 2.85f, z - 2.7f, z + 2.7f, dark);
            PropKit.Block(parent, "HutBoard_Wood", x1 + 0.86f, x1 + 0.92f, 2.2f, 2.7f, z - 1.7f, z + 1.7f, dark, false);
        }

        /// <summary>Boxes to aim at, on the computer of a player.</summary>
        public static void MakeUses()
        {
            if (uses != null)
            {
                return;
            }
            uses = new GameObject("BoatPlaces");
            Use("boatrent", "E: Rent a boat", new Vector3(676.2f, 1.2f, Rental.z), new Vector3(0.9f, 1.6f, 4.4f), "Boat rental");
            Use("boatdealer", "E: Buy or sell a boat", new Vector3(676.2f, 1.2f, Dealer.z), new Vector3(0.9f, 1.6f, 4.4f), "Boat dealer");
            Use("boatpump", "E: Petrol for a boat", new Vector3(Pump.x, 0.9f, Pump.z), new Vector3(0.7f, 1.6f, 0.6f), null);
        }

        private static void Use(string key, string prompt, Vector3 at, Vector3 size, string sign)
        {
            GameObject go = new GameObject(key);
            go.transform.SetParent(uses.transform, false);
            go.transform.position = at;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            go.AddComponent<PageUse>().Set(key, prompt);
            if (sign != null)
            {
                WorldSign.Make(uses.transform, sign, new Vector3(677.34f, 2.45f, at.z), 90f, 0.3f);
            }
        }

        public static void ClearUses()
        {
            if (uses != null)
            {
                Object.Destroy(uses);
                uses = null;
            }
        }
    }

    /// <summary>Something in the world that opens a page of the server.</summary>
    public sealed class PageUse : Interactable
    {
        private string key;
        private string prompt;

        public override string Prompt => prompt;

        public void Set(string page, string text)
        {
            key = page;
            prompt = text;
        }

        public override void Interact(bool repeat)
        {
            if (!repeat)
            {
                LifeNet.Instance?.OpenPage(key);
            }
        }
    }

    /// <summary>A line of text in the world, hidden by what stands in front of it.</summary>
    public static class WorldSign
    {
        /// <summary>The text looks towards this direction (0 = north).</summary>
        public static TextMeshPro Make(Transform parent, string text, Vector3 at, float facing, float height)
        {
            GameObject go = new GameObject("Sign");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, facing + 180f, 0f));
            go.layer = CityLayers.Labels;
            TextMeshPro mesh = go.AddComponent<TextMeshPro>();
            mesh.alignment = TextAlignmentOptions.Center;
            mesh.textWrappingMode = TextWrappingModes.NoWrap;
            mesh.overflowMode = TextOverflowModes.Overflow;
            mesh.rectTransform.sizeDelta = new Vector2(8f, 2f);
            mesh.fontSize = height * 9.5f;
            mesh.text = text;
            mesh.color = new Color(0.96f, 0.94f, 0.88f);
            return mesh;
        }
    }

    /// <summary>Server: puts a boat into the world.</summary>
    public static class BoatSpawning
    {
        public static BoatNet Spawn(BoatEntry entry)
        {
            NetworkManager manager = NetworkManager.Singleton;
            GameObject prefab = manager != null && manager.IsServer && manager.IsListening ? Resources.Load<GameObject>(BoatNet.PrefabResource) : null;
            if (prefab == null)
            {
                return null;
            }
            BoatNet net = Object.Instantiate(prefab).GetComponent<BoatNet>();
            net.Prepare(entry);
            net.NetworkObject.Spawn(true);
            return net;
        }
    }
}
