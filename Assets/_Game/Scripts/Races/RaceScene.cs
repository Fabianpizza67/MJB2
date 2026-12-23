using CityGame.Boats;
using CityGame.World.Coast;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Races
{
    /// <summary>On the computer of a player: the start lights, the lights of the drag strip, the board with the records and the desk to aim at.</summary>
    public static class RaceScene
    {
        private const int Lamps = 5;
        private static readonly Color32[] Colours =
        {
            new Color32(38, 40, 42, 0), new Color32(235, 38, 26, 0), new Color32(245, 160, 28, 0), new Color32(48, 220, 84, 0)
        };

        private static GameObject root;
        private static readonly Mesh[] Shapes = new Mesh[4];
        private static readonly MeshFilter[] Start = new MeshFilter[Lamps];
        private static readonly MeshFilter[] Tree = new MeshFilter[Lamps];
        private static TMPro.TextMeshPro board;
        private static int shown = -1;

        public static void Show(byte circuit, byte strip, string text)
        {
            if (root == null)
            {
                Make();
            }
            int now = circuit << 8 | strip;
            if (now != shown)
            {
                shown = now;
                for (int i = 0; i < Lamps; i++)
                {
                    Start[i].sharedMesh = Shapes[circuit == 6 ? 3 : i < circuit ? 1 : 0];
                    // Three amber, one green, one red.
                    Tree[i].sharedMesh = Shapes[i < 3 ? strip >= 1 && strip <= 3 && i < strip ? 2 : 0 : i == 3 ? strip == DragStrip.Green ? 3 : 0 : strip == DragStrip.Red ? 1 : 0];
                }
            }
            if (!ReferenceEquals(board.text, text) && board.text != text)
            {
                board.text = text;
            }
        }

        private static void Make()
        {
            CoastData d = CoastData.Current;
            for (int i = 0; i < Shapes.Length; i++)
            {
                CityMesh m = new CityMesh { Kind = i == 0 ? SurfaceKind.Plain : SurfaceKind.Lit };
                m.Place(Vector3.zero, 0f);
                m.Box(new Vector3(-0.1f, -0.3f, -0.3f), new Vector3(0.1f, 0.3f, 0.3f), Colours[i]);
                Shapes[i] = Shapes[i] != null ? Shapes[i] : m.ToMesh("RaceLamp");
            }
            root = new GameObject("RaceScene");
            shown = -1;
            for (int i = 0; i < Lamps; i++)
            {
                Start[i] = Lamp(new Vector3(d.startX + 5.66f, 5.95f, d.startZ + (i - 2) * 1.1f), 1f);
                Tree[i] = Lamp(new Vector3(d.stripStart + 14f, 3f - i * 0.5f, d.stripZ), 0.7f);
            }
            CityMesh post = new CityMesh { Kind = SurfaceKind.Plain };
            post.Place(Vector3.zero, 0f);
            post.Box(new Vector3(d.stripStart + 14.1f, 0f, d.stripZ - 0.12f), new Vector3(d.stripStart + 14.3f, 3.4f, d.stripZ + 0.12f), Colours[0]);
            IslandWorld.MeshObject(root.transform, "Post", post.ToMesh("TreePost"), IslandWorld.Material, true);
            board = WorldSign.Make(root.transform, string.Empty, new Vector3(959.5f, 2.8f, -419.12f), 0f, 0.19f);

            GameObject desk = new GameObject("RaceDesk");
            desk.transform.SetParent(root.transform, false);
            desk.transform.position = new Vector3(RacePlaces.Desk.x, 1.2f, -419.5f);
            BoxCollider box = desk.AddComponent<BoxCollider>();
            box.size = new Vector3(9f, 1.6f, 0.9f);
            box.isTrigger = true;
            desk.AddComponent<PageUse>().Set("raceoffice", "E: Race office");
        }

        private static MeshFilter Lamp(Vector3 at, float scale)
        {
            GameObject go = IslandWorld.MeshObject(root.transform, "Lamp", Shapes[0], IslandWorld.Material, false);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * scale;
            return go.GetComponent<MeshFilter>();
        }

        public static void Clear()
        {
            if (root != null)
            {
                Object.Destroy(root);
                root = null;
            }
        }
    }
}
