namespace CityGame.Phones.UI
{
    /// <summary>The pictures of the things people carry, in the same simple style.</summary>
    public static partial class PhoneIcons
    {
        private static bool DrawItem(string icon)
        {
            switch (icon)
            {
                case "bread":
                    Line(20, 32, 44, 32, 13);
                    CutLine(24, 36, 28, 28, 1.6f);
                    CutLine(32, 37, 36, 27, 1.6f);
                    CutLine(40, 36, 44, 28, 1.6f);
                    break;
                case "sandwich":
                    Triangle(8, 18, 56, 18, 32, 50);
                    CutLine(16, 26, 48, 26, 1.8f);
                    CutLine(20, 32, 44, 32, 1.4f);
                    break;
                case "apple":
                    Disc(25, 29, 14);
                    Disc(39, 29, 14);
                    Line(32, 42, 35, 54, 2);
                    Line(37, 49, 46, 52, 3);
                    break;
                case "sack":
                    Box(16, 8, 48, 42, 9);
                    Triangle(20, 40, 44, 40, 32, 54);
                    Box(25, 42, 39, 46, 1);
                    CutLine(24, 24, 40, 24, 1.8f);
                    break;
                case "root":
                    Triangle(18, 42, 44, 42, 34, 8);
                    Disc(31, 40, 11);
                    Line(31, 48, 24, 58, 2.6f);
                    Line(31, 48, 38, 58, 2.6f);
                    CutLine(24, 34, 33, 34, 1.5f);
                    break;
                case "egg":
                    Disc(32, 26, 15);
                    Disc(32, 36, 11);
                    break;
                case "cheese":
                    Triangle(8, 22, 56, 22, 56, 46);
                    Box(8, 14, 56, 23, 1);
                    Cut(44, 31, 4);
                    Cut(28, 22, 3);
                    break;
                case "pie":
                    Triangle(10, 20, 54, 20, 50, 40);
                    Line(12, 24, 50, 42, 3.5f);
                    CutLine(20, 25, 46, 25, 1.3f);
                    break;
                case "box":
                    Box(10, 14, 54, 44, 3);
                    CutLine(10, 36, 54, 36, 1.4f);
                    Box(22, 44, 42, 50, 2);
                    break;
                case "bottle":
                    Box(22, 8, 42, 40, 5);
                    Box(27, 40, 37, 50, 2);
                    Box(26, 52, 38, 57, 1);
                    CutBox(22, 20, 42, 23);
                    break;
                case "can":
                    Box(20, 9, 44, 53, 5);
                    CutBox(20, 44, 44, 46);
                    CutLine(26, 18, 38, 36, 2);
                    break;
                case "cup":
                    Box(14, 12, 42, 42, 6);
                    Ring(44, 28, 8, 2.4f);
                    Line(22, 48, 25, 56, 1.6f);
                    Line(32, 48, 35, 56, 1.6f);
                    break;
                case "carton":
                    Box(18, 8, 46, 42, 1);
                    Triangle(18, 42, 46, 42, 32, 57);
                    CutBox(23, 18, 41, 30);
                    break;
                case "backpack":
                    Box(15, 9, 49, 48, 10);
                    Ring(32, 49, 7, 2.2f);
                    CutLine(20, 32, 44, 32, 1.5f);
                    CutLine(24, 14, 40, 14, 1.5f);
                    break;
                case "toolbox":
                    Box(8, 13, 56, 38, 3);
                    Ring(32, 40, 9, 2.6f);
                    CutBox(8, 26, 56, 28);
                    CutBox(28, 23, 36, 31);
                    break;
                case "card":
                    Box(6, 14, 58, 50, 4);
                    CutBox(6, 40, 58, 43);
                    CutBox(12, 20, 26, 36);
                    CutLine(32, 33, 52, 33, 1.6f);
                    CutLine(32, 26, 46, 26, 1.6f);
                    break;
                case "cuffs":
                    Ring(19, 28, 11, 3);
                    Ring(45, 36, 11, 3);
                    Line(28, 31, 36, 33, 2);
                    break;
                case "taser":
                case "pistol":
                    Box(8, 34, 50, 46, 2);
                    Line(43, 34, 48, 14, 5);
                    Ring(35, 30, 6, 1.8f);
                    if (icon == "taser")
                    {
                        CutBox(8, 38, 16, 42);
                    }
                    break;
                case "knife":
                    Line(12, 12, 26, 26, 4.5f);
                    Triangle(24, 30, 30, 24, 56, 56);
                    break;
                case "bat":
                    Line(12, 10, 30, 30, 2.6f);
                    Line(30, 30, 50, 52, 6);
                    break;
                case "crowbar":
                    Line(14, 10, 44, 50, 3);
                    Line(44, 50, 54, 46, 3);
                    Line(14, 10, 8, 14, 2.4f);
                    break;
                case "hammer":
                    Line(16, 8, 38, 44, 3.4f);
                    Line(26, 52, 50, 38, 6.5f);
                    break;
                case "rope":
                    Ring(32, 34, 20, 4);
                    Ring(32, 34, 12, 3);
                    Line(44, 18, 56, 8, 3);
                    break;
                case "gloves":
                    Box(18, 8, 44, 36, 5);
                    Line(23, 34, 23, 54, 4);
                    Line(31, 34, 31, 57, 4);
                    Line(39, 34, 39, 53, 4);
                    Line(46, 20, 53, 36, 4);
                    CutLine(18, 15, 44, 15, 1.6f);
                    break;
                case "drill":
                    Box(10, 30, 42, 50, 4);
                    Line(42, 40, 60, 40, 2.4f);
                    Line(20, 30, 17, 14, 5);
                    Box(8, 6, 30, 14, 2);
                    break;
                case "shotgun":
                    Line(20, 40, 60, 40, 2.6f);
                    Line(20, 34, 54, 34, 2);
                    Line(36, 34, 46, 34, 4.4f);
                    Line(4, 24, 20, 37, 5);
                    break;
                case "rifle":
                    Line(22, 34, 62, 34, 1.8f);
                    Line(4, 24, 24, 34, 4.4f);
                    Line(24, 33, 42, 33, 3);
                    Line(20, 43, 36, 43, 2.6f);
                    break;
                case "carbine":
                    Box(20, 32, 42, 43, 2);
                    Line(42, 38, 60, 38, 2.2f);
                    Line(32, 32, 28, 14, 4);
                    Line(21, 32, 17, 20, 3);
                    Line(4, 42, 20, 40, 2);
                    Line(4, 42, 5, 26, 2.4f);
                    Line(5, 27, 20, 35, 2);
                    break;
                case "shells":
                    for (int i = 0; i < 3; i++)
                    {
                        Box(11 + i * 15, 22, 23 + i * 15, 52, 1);
                        Box(10 + i * 15, 10, 24 + i * 15, 19, 1);
                    }
                    break;
                case "baton":
                    Line(14, 12, 50, 52, 3.6f);
                    CutLine(20, 26, 28, 19, 1.4f);
                    break;
                case "ammo":
                    for (int i = 0; i < 3; i++)
                    {
                        Box(12 + i * 15, 10, 22 + i * 15, 36, 1);
                        Triangle(12 + i * 15, 37, 22 + i * 15, 37, 17 + i * 15, 52);
                    }
                    break;
                case "radio":
                    Box(20, 8, 44, 42, 4);
                    Line(26, 42, 26, 58, 2);
                    CutBox(25, 28, 39, 37);
                    Cut(32, 18, 3.5f);
                    break;
                case "paper":
                    Box(14, 6, 50, 58, 2);
                    CutLine(21, 48, 43, 48, 1.8f);
                    CutLine(21, 40, 43, 40, 1.4f);
                    CutLine(21, 33, 43, 33, 1.4f);
                    CutLine(21, 26, 34, 26, 1.4f);
                    CutLine(26, 13, 31, 18, 1.4f);
                    CutLine(31, 18, 35, 12, 1.4f);
                    CutLine(35, 12, 44, 16, 1.4f);
                    break;
                case "videocamera":
                    Box(8, 18, 42, 44, 5);
                    Triangle(40, 31, 57, 20, 57, 42);
                    Box(14, 46, 34, 50, 2);
                    Cut(18, 37, 3);
                    break;
                case "handtruck":
                    Line(14, 56, 30, 14, 4);
                    Line(10, 58, 20, 58, 4);
                    Line(30, 14, 50, 20, 4);
                    Box(30, 22, 52, 40, 2);
                    Disc(30, 12, 6);
                    break;
                case "palletcart":
                    Box(6, 16, 50, 22, 1);
                    Line(50, 18, 58, 52, 4);
                    Disc(14, 12, 5);
                    Disc(42, 12, 5);
                    Box(10, 24, 27, 40, 2);
                    Box(29, 24, 46, 40, 2);
                    break;
                case "microphone":
                    Disc(40, 42, 12);
                    Line(34, 36, 14, 14, 9);
                    CutLine(29, 41, 41, 29, 2f);
                    break;
                case "tv":
                    Box(7, 16, 57, 50, 5);
                    CutBox(12, 21, 52, 45);
                    Triangle(26, 25, 26, 41, 40, 33);
                    Line(32, 50, 22, 59, 2.4f);
                    Line(32, 50, 42, 59, 2.4f);
                    Box(20, 10, 44, 13, 1);
                    break;
                case "picture":
                    Box(7, 10, 57, 54, 3);
                    CutBox(12, 15, 52, 49);
                    for (int row = 0; row < 16; row++)
                    {
                        Box(13 + row * 0.8f, 16 + row, 41 - row * 0.8f, 17 + row, 0);
                    }
                    for (int row = 0; row < 10; row++)
                    {
                        Box(33 + row, 16 + row, 51 - row, 17 + row, 0);
                    }
                    Disc(43, 40, 5);
                    break;
                case "aidkit":
                    Box(8, 12, 56, 46, 5);
                    Line(24, 50, 40, 50, 3);
                    CutBox(28, 18, 36, 40);
                    CutBox(21, 25, 43, 33);
                    break;
                case "bandage":
                    Line(16, 16, 48, 48, 11);
                    CutLine(24, 32, 32, 24, 1.6f);
                    CutLine(32, 40, 40, 32, 1.6f);
                    Cut(32, 32, 2.2f);
                    break;
                case "pills":
                    Line(20, 22, 44, 42, 9);
                    CutLine(27, 40, 37, 24, 1.8f);
                    break;
                case "seeds":
                    Box(16, 8, 48, 56, 3);
                    CutLine(16, 46, 48, 46, 1.6f);
                    Cut(32, 28, 7);
                    Disc(32, 28, 3.5f);
                    break;
                case "leaves":
                    Triangle(32, 8, 14, 34, 32, 58);
                    Triangle(32, 8, 50, 34, 32, 58);
                    CutLine(32, 14, 32, 50, 1.6f);
                    CutLine(32, 28, 41, 36, 1.3f);
                    CutLine(32, 28, 23, 36, 1.3f);
                    break;
                case "drops":
                    Box(20, 8, 44, 38, 6);
                    Box(27, 36, 37, 48, 1);
                    Box(25, 49, 39, 56, 2);
                    CutLine(20, 26, 44, 26, 1.8f);
                    break;
                case "radar":
                    Triangle(8, 24, 8, 52, 30, 38);
                    Box(26, 32, 52, 44, 3);
                    Line(43, 32, 46, 14, 4.5f);
                    break;
                case "food":
                    Line(20, 10, 20, 54, 2.4f);
                    Line(13, 40, 13, 54, 1.8f);
                    Line(27, 40, 27, 54, 1.8f);
                    Line(13, 38, 27, 38, 2.4f);
                    Line(44, 10, 44, 52, 3);
                    Triangle(44, 28, 44, 56, 53, 34);
                    break;
                case "drop":
                    Disc(32, 25, 15);
                    Triangle(18.5f, 31, 45.5f, 31, 32, 58);
                    break;
                case "badge":
                    Triangle(12, 40, 52, 40, 32, 6);
                    Box(12, 34, 52, 54, 4);
                    Cut(32, 38, 6);
                    break;
                case "work":
                    Box(9, 13, 55, 42, 4);
                    Ring(32, 43, 8, 2.4f);
                    CutBox(9, 27, 55, 29);
                    break;
                case "fine":
                    Box(15, 7, 49, 57, 2);
                    CutLine(22, 46, 42, 46, 1.8f);
                    CutLine(22, 38, 42, 38, 1.8f);
                    CutLine(22, 30, 34, 30, 1.8f);
                    Cut(40, 17, 5);
                    break;
                case "house":
                    for (int row = 0; row < 24; row++)
                    {
                        Box(32 - 26 + row, 34 + row, 32 + 26 - row, 35 + row, 0);
                    }
                    Box(13, 8, 51, 35, 1);
                    CutBox(28, 8, 37, 25);
                    CutBox(18, 21, 25, 29);
                    CutBox(40, 21, 47, 29);
                    break;
                case "furniture":
                    Box(14, 30, 50, 52, 5);
                    Box(8, 18, 56, 32, 4);
                    CutLine(12, 32, 52, 32, 1.4f);
                    Box(12, 8, 18, 18, 1);
                    Box(46, 8, 52, 18, 1);
                    break;
                case "shop":
                    Box(12, 8, 52, 36, 2);
                    Box(8, 38, 56, 52, 4);
                    CutLine(20, 38, 20, 52, 1.6f);
                    CutLine(32, 38, 32, 52, 1.6f);
                    CutLine(44, 38, 44, 52, 1.6f);
                    CutBox(17, 14, 31, 29);
                    CutBox(37, 8, 47, 29);
                    break;
                case "welcome":
                    Box(12, 8, 52, 56, 4);
                    CutLine(20, 44, 25, 38, 2);
                    CutLine(25, 38, 34, 48, 2);
                    CutLine(20, 24, 25, 18, 2);
                    CutLine(25, 18, 34, 28, 2);
                    CutLine(39, 42, 46, 42, 1.8f);
                    CutLine(39, 22, 46, 22, 1.8f);
                    break;
                default:
                    return false;
            }
            return true;
        }
    }
}
