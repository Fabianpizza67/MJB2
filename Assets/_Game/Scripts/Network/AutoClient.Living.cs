#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Housing.Scene;
using CityGame.Housing.UI;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for homes and furniture: putpiece [x z turn] (puts the piece that is being placed on a free place, or exactly there),
    /// putfitting (the fitting of a company that is being placed, on the first place that the server takes), pieces number (what this player sees in a home), rush text times (sends the same choice many times without waiting, like a changed game),
    /// inside number (whether this player stands in that home), follow path (does the lines of a file while a test script adds them).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator LivingStep(string[] words)
        {
            switch (words[0])
            {
                case "putpiece":
                {
                    yield return WaitFor(() => BuildMode.Placing(out _, out _, out FurnitureDesign d, out _) && d != null);
                    if (!BuildMode.Placing(out HomeSpot spot, out long piece, out FurnitureDesign design, out _) || design == null)
                    {
                        Say("putpiece: nothing is being placed");
                        break;
                    }
                    float x = Number(words, 1);
                    float z = Number(words, 2);
                    int turn = (int)Number(words, 3);
                    bool room = words.Length > 2 || HomeFloor.Find(spot, new System.Collections.Generic.List<HomePiece>(HomeScene.PiecesOf(spot.number) ?? new HomePiece[0]), design, 0, out x, out z);
                    yield return Free();
                    lifeAnswer = null;
                    int before = Standing(spot.number);
                    HomeFloor.Pack(x, 0f, z, turn, out int packedB, out int packedC);
                    LifeNet.Instance.Ask(LifeAsk.PlacePiece, piece, packedB, packedC);
                    yield return WaitFor(() => lifeAnswer != null);
                    yield return new WaitForSecondsRealtime(1f);
                    Say("putpiece " + design.name + (room ? string.Empty : " (no room)") + ": " + (string.IsNullOrEmpty(lifeAnswer) ? "ok" : lifeAnswer) + ", " + before + " to " + Standing(spot.number) + " pieces");
                    break;
                }
                case "putfitting":
                {
                    yield return WaitFor(() => BuildMode.Placing(out _, out _, out FurnitureDesign d, out _) && d == null);
                    if (!BuildMode.Placing(out HomeSpot shop, out long fitting, out FurnitureDesign none, out FittingKind kind) || none != null)
                    {
                        Say("putfitting: nothing is being placed");
                        break;
                    }
                    IslandBuilding hall = shop.building;
                    // Tries places until the server says yes: it is the one that knows what stands where.
                    Rect floor = ShopFloor.Room(hall);
                    string answer = "no place";
                    for (int i = 0; i < 24 && !string.IsNullOrEmpty(answer); i++)
                    {
                        yield return Free();
                        lifeAnswer = null;
                        float x = floor.xMin + 1.3f + i % 4 * (floor.width - 2.6f) / 3f;
                        float z = floor.yMin + 1.3f + i / 4 * (floor.height - 2.6f) / 5f;
                        HomeFloor.Pack(x, 0f, z, 0, out int packedX, out int packedZ);
                        LifeNet.Instance.Ask(LifeAsk.PlaceFitting, fitting, packedX, packedZ);
                        yield return WaitFor(() => lifeAnswer != null);
                        answer = lifeAnswer;
                    }
                    Say("putfitting " + kind + ": " + (string.IsNullOrEmpty(answer) ? "ok" : answer));
                    break;
                }
                case "build":
                    // build 1 starts, build 0 stops, build says how it is.
                    if (words.Length > 1)
                    {
                        yield return Free();
                        LifeNet.Instance.Ask(LifeAsk.Build, (long)Number(words, 1));
                        yield return new WaitForSecondsRealtime(0.8f);
                    }
                    Say("build " + BuildMode.TestState());
                    break;
                case "aim":
                {
                    // aim x y z looks at a place in the space of the building around; aim alone says where the player stands in it.
                    Player.PlayerView view = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<Player.PlayerView>();
                    IslandBuilding around = HomeBook.Of(HomeBook.PlaceAt(view.transform.position))?.building;
                    if (around != null && words.Length > 3)
                    {
                        view.TestLookAt(around.World(new Vector3(Number(words, 1), Number(words, 2), Number(words, 3))));
                        yield return new WaitForSecondsRealtime(0.3f);
                    }
                    Say("aim: " + (around != null ? around.Local(view.transform.position).ToString("F2") : "outside") + ", " + BuildMode.TestState());
                    break;
                }
                case "arrival":
                {
                    HomeBook.ArrivalSpot((int)Number(words, 1), out Vector3 into, out _);
                    Say("arrival " + into.x.ToString("F2") + " " + into.z.ToString("F2"));
                    break;
                }
                case "pieces":
                {
                    int number = (int)Number(words, 1);
                    string list = string.Empty;
                    for (int i = 0; i < Standing(number); i++)
                    {
                        HomePiece p = HomeScene.PiecesOf(number)[i];
                        list += (i > 0 ? ", " : string.Empty) + p.item + " " + p.state;
                    }
                    Say("pieces " + number + ": " + Standing(number) + " [" + list + "]");
                    break;
                }
                case "rush":
                    if (shownPage != null)
                    {
                        string text = words[1].Replace('_', ' ');
                        MenuRow row = shownPage.rows.Find(r => !string.IsNullOrEmpty(r.act) && r.text.Contains(text));
                        if (row != null)
                        {
                            LifeNet.Instance.TestRush(shownOnPhone, shownPage, row.act, string.Empty, (int)Number(words, 2));
                        }
                        yield return new WaitForSecondsRealtime(1.5f);
                        Say("rush " + text + ": " + (row != null ? "sent" : "no such row") + ", " + PageText());
                    }
                    break;
                case "inside":
                {
                    int number = (int)Number(words, 1);
                    Say("inside " + number + ": " + HomeBook.Inside(HomeBook.Of(number), NetworkManager.Singleton.LocalClient.PlayerObject.transform.position));
                    break;
                }
                default:
                    yield return CabinStep(words);
                    break;
            }
        }

        /// <summary>Does every line that a test script adds to this file, until the line "end". A path without spaces.</summary>
        private IEnumerator Follow(string path)
        {
            int done = 0;
            while (true)
            {
                string[] lines = System.IO.File.Exists(path) ? ReadAll(path) : new string[0];
                for (; done < lines.Length - 1; done++)
                {
                    string line = lines[done].Trim();
                    if (line == "end")
                    {
                        yield break;
                    }
                    if (line.Length > 0)
                    {
                        yield return Step(line.Split(' '));
                        Say("did " + (done + 1));
                    }
                }
                yield return new WaitForSecondsRealtime(0.05f);
            }
        }

        /// <summary>All lines; the last one may still be half written.</summary>
        private static string[] ReadAll(string path)
        {
            using (System.IO.FileStream file = new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite))
            using (System.IO.StreamReader reader = new System.IO.StreamReader(file))
            {
                return reader.ReadToEnd().Split('\n');
            }
        }

        private static int Standing(int number)
        {
            return HomeScene.PiecesOf(number)?.Count ?? 0;
        }
    }
}
#endif
