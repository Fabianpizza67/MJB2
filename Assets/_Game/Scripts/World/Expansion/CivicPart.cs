using CityGame.Characters.World;
using TMPro;
using UnityEngine;
using static CityGame.World.MapLayout;

namespace CityGame.World.Expansion
{
    /// <summary>
    /// Civic services built by code: the welcome desk in the arrival area on the town hall square, the service counter
    /// under the town hall portico, and a barber's shop in the first shop shell of the shopping street (doors taken out,
    /// a chair, mirror and sign put in). Runs before the scenery is merged; the colliders (and so the services) stay.
    /// </summary>
    public static class CivicPart
    {
        public const string BarberShell = "ShopShell_1";
        public static readonly Vector3 WelcomeDeskPosition = new Vector3(TownHallX, SidewalkTop, NorthQuayStreetStart + 1.1f);
        public static readonly Vector3 TownHallCounterPosition = new Vector3(TownHallX + 4.5f, 0.9f, TownHallFrontZ - 0.3f);

        public static void Build(Transform root, CityPalette p)
        {
            Transform group = PropKit.Group(root, "Civic");
            WelcomeDesk(group, p);
            Counter(group, p);
            Transform shell = Find(root, BarberShell);
            if (shell != null)
            {
                Barber(shell, p);
            }
        }

        private static void WelcomeDesk(Transform parent, CityPalette p)
        {
            Transform desk = PropKit.Group(parent, "WelcomeDesk");
            desk.position = WelcomeDeskPosition;
            Material front = p.Get("Awning_Blue");
            Material top = p.Get("Trim_White");
            Material metal = p.Get("Railing_Metal");
            GameObject body = BuildingKit.Box(desk, "Desk", new Vector3(0f, 0.5f, 0f), new Vector3(2.4f, 1.0f, 0.7f), front, true);
            body.AddComponent<WelcomeDesk>();
            BuildingKit.Box(desk, "DeskTop", new Vector3(0f, 1.03f, 0.04f), new Vector3(2.5f, 0.06f, 0.82f), top, false);
            for (int side = -1; side <= 1; side += 2)
            {
                BuildingKit.Box(desk, "SignPost", new Vector3(side * 1.1f, 1.5f, -0.25f), new Vector3(0.08f, 3.0f, 0.08f), metal, true);
            }
            BuildingKit.Box(desk, "SignBoard", new Vector3(0f, 2.65f, -0.25f), new Vector3(2.4f, 0.55f, 0.06f), front, false);
            Label(desk, "Welkom  -  Welcome", new Vector3(0f, 2.65f, -0.215f), new Vector2(2.2f, 0.45f), Quaternion.identity);
            Label(desk, "New in town? Free changes here", new Vector3(0f, 0.6f, 0.36f), new Vector2(2.2f, 0.3f), Quaternion.identity);
        }

        private static void Counter(Transform parent, CityPalette p)
        {
            Transform counter = PropKit.Group(parent, "TownHallCounter");
            counter.position = TownHallCounterPosition;
            Material wood = p.Get("Boat_Wood");
            Material top = p.Get("Trim_White");
            Material glass = p.Get("Glass_Dark");
            GameObject body = BuildingKit.Box(counter, "Counter", new Vector3(0f, 0.55f, 0f), new Vector3(2.0f, 1.1f, 0.55f), wood, true);
            body.AddComponent<TownHallCounter>();
            BuildingKit.Box(counter, "CounterTop", new Vector3(0f, 1.13f, -0.03f), new Vector3(2.1f, 0.06f, 0.66f), top, false);
            BuildingKit.Box(counter, "Window", new Vector3(0f, 1.75f, 0.2f), new Vector3(1.8f, 1.1f, 0.04f), glass, false);
            BuildingKit.Box(counter, "SignBoard", new Vector3(0f, 2.55f, 0.18f), new Vector3(2.0f, 0.4f, 0.06f), p.Get("Awning_Blue"), false);
            Label(counter, "Balie  -  Services", new Vector3(0f, 2.55f, 0.14f), new Vector2(1.9f, 0.34f), Quaternion.Euler(0f, 180f, 0f));
        }

        private static void Barber(Transform shell, CityPalette p)
        {
            // The glass doors go, so the doorway is open.
            Remove(shell, "ShopDoorLeft");
            Remove(shell, "ShopDoorRight");
            TextMeshPro sign = shell.GetComponentInChildren<TextMeshPro>(true);
            if (sign != null)
            {
                sign.text = "Kapper  -  Barber";
            }

            Transform shop = PropKit.Group(shell, "Barber");
            Material leather = p.Get("Awning_Red");
            Material metal = p.Get("Railing_Metal");
            Material white = p.Get("Trim_White");
            Material glass = p.Get("Glass_Dark");
            Material wood = p.Get("Boat_Wood");
            const float floor = 0.15f;

            // The chair faces the mirror on the back wall.
            Transform chair = PropKit.Group(shop, "BarberChair");
            chair.localPosition = new Vector3(0f, floor, 7.6f);
            BuildingKit.Box(chair, "Base", new Vector3(0f, 0.2f, 0f), new Vector3(0.3f, 0.4f, 0.3f), metal, false);
            GameObject seat = BuildingKit.Box(chair, "Seat", new Vector3(0f, 0.5f, 0f), new Vector3(0.62f, 0.2f, 0.62f), leather, true);
            seat.AddComponent<BarberChair>();
            BuildingKit.Box(chair, "Back", new Vector3(0f, 0.95f, -0.3f), new Vector3(0.62f, 0.75f, 0.12f), leather, false);
            BuildingKit.Box(chair, "ArmLeft", new Vector3(-0.34f, 0.72f, 0.02f), new Vector3(0.08f, 0.08f, 0.5f), metal, false);
            BuildingKit.Box(chair, "ArmRight", new Vector3(0.34f, 0.72f, 0.02f), new Vector3(0.08f, 0.08f, 0.5f), metal, false);
            BuildingKit.Box(chair, "FootRest", new Vector3(0f, 0.12f, 0.42f), new Vector3(0.5f, 0.05f, 0.2f), metal, false);

            BuildingKit.Box(shop, "MirrorFrame", new Vector3(0f, floor + 1.55f, 9.55f), new Vector3(1.9f, 1.25f, 0.05f), white, false);
            BuildingKit.Box(shop, "Mirror", new Vector3(0f, floor + 1.55f, 9.52f), new Vector3(1.75f, 1.1f, 0.03f), glass, false);
            BuildingKit.Box(shop, "Shelf", new Vector3(0f, floor + 0.85f, 9.35f), new Vector3(2.2f, 0.06f, 0.35f), white, true);
            BuildingKit.Box(shop, "Cabinet", new Vector3(0f, floor + 0.41f, 9.35f), new Vector3(2.2f, 0.82f, 0.34f), wood, true);
            BuildingKit.Box(shop, "WaitingBench", new Vector3(-3.6f, floor + 0.23f, 4.5f), new Vector3(0.5f, 0.46f, 3f), wood, true);
            BuildingKit.Box(shop, "Till", new Vector3(3.3f, floor + 0.5f, 2.6f), new Vector3(1.4f, 1.0f, 0.6f), wood, true);
            BuildingKit.Box(shop, "TillTop", new Vector3(3.3f, floor + 1.03f, 2.6f), new Vector3(1.5f, 0.06f, 0.7f), white, false);
            Label(shop, "Kapper  -  Barber\nNew look: sit in the chair", new Vector3(3.3f, floor + 0.55f, 2.28f), new Vector2(1.3f, 0.5f), Quaternion.Euler(0f, 180f, 0f));

            // Striped barber pole next to the doorway.
            for (int i = 0; i < 6; i++)
            {
                BuildingKit.Box(shop, "Pole_" + i, new Vector3(3.95f, 1.05f + i * 0.14f, -0.12f), new Vector3(0.12f, 0.14f, 0.12f), i % 2 == 0 ? leather : white, false);
            }
        }

        private static void Label(Transform parent, string text, Vector3 localPosition, Vector2 size, Quaternion rotation)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            // Unturned, a TextMeshPro label reads from -Z. The rotation given is extra on top of a half turn, so
            // identity means "readable from +Z" (the north side of the welcome desk).
            go.transform.localRotation = rotation * Quaternion.Euler(0f, 180f, 0f);
            go.layer = 10;
            TextMeshPro label = go.AddComponent<TextMeshPro>();
            label.text = text;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.5f;
            label.fontSizeMax = 4f;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.rectTransform.sizeDelta = size;
            label.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = Find(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static void Remove(Transform root, string name)
        {
            Transform found = Find(root, name);
            while (found != null)
            {
                // Hidden at once: in play mode Destroy waits until the end of the frame, after the scenery merge.
                found.gameObject.SetActive(false);
                found.name = "Removed";
                BuildingKit.DestroyObject(found.gameObject);
                found = Find(root, name);
            }
        }
    }
}
