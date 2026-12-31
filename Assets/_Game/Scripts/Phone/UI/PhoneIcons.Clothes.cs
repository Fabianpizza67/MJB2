namespace CityGame.Phones.UI
{
    /// <summary>The pictures of clothes, in the same simple style.</summary>
    public static partial class PhoneIcons
    {
        private static bool DrawClothes(string icon)
        {
            switch (icon)
            {
                case "cap":
                    Disc(28, 30, 19);
                    CutBox(0, 0, 64, 26);
                    Line(26, 27, 57, 27, 3);
                    break;
                case "beanie":
                    Disc(32, 32, 20);
                    CutBox(0, 0, 64, 28);
                    Box(9, 16, 55, 28, 4);
                    Disc(32, 55, 5);
                    break;
                case "headband":
                    Box(8, 26, 56, 40, 6);
                    CutLine(14, 33, 50, 33, 1.4f);
                    break;
                case "hat":
                    Box(18, 24, 46, 48, 6);
                    Box(6, 18, 58, 25, 3);
                    CutLine(18, 29, 46, 29, 1.5f);
                    break;
                case "glasses":
                case "sunglasses":
                    if (icon == "glasses")
                    {
                        Ring(18, 30, 11, 2.2f);
                        Ring(46, 30, 11, 2.2f);
                    }
                    else
                    {
                        Disc(18, 30, 13);
                        Disc(46, 30, 13);
                    }
                    Line(28, 33, 36, 33, 2);
                    Line(4, 36, 8, 34, 2);
                    Line(56, 34, 60, 36, 2);
                    break;
                case "tshirt":
                    Box(18, 8, 46, 52, 3);
                    Line(20, 47, 8, 36, 6);
                    Line(44, 47, 56, 36, 6);
                    Cut(32, 55, 7);
                    break;
                case "sweater":
                    Box(18, 8, 46, 52, 3);
                    Line(20, 47, 9, 16, 5);
                    Line(44, 47, 55, 16, 5);
                    Cut(32, 56, 6);
                    CutLine(18, 14, 46, 14, 1.2f);
                    break;
                case "tanktop":
                    Box(17, 8, 47, 38, 3);
                    Line(23, 36, 23, 56, 3.4f);
                    Line(41, 36, 41, 56, 3.4f);
                    break;
                case "jacket":
                    Box(16, 10, 48, 54, 4);
                    Line(18, 48, 8, 18, 5);
                    Line(46, 48, 56, 18, 5);
                    CutLine(32, 10, 32, 48, 1.4f);
                    CutTriangle(26, 56, 38, 56, 32, 44);
                    CutBox(20, 22, 28, 24);
                    CutBox(36, 22, 44, 24);
                    break;
                case "coat":
                    Triangle(10, 4, 54, 4, 32, 60);
                    Box(17, 6, 47, 56, 4);
                    Line(18, 50, 8, 22, 5);
                    Line(46, 50, 56, 22, 5);
                    CutLine(32, 4, 32, 48, 1.4f);
                    CutTriangle(26, 58, 38, 58, 32, 46);
                    break;
                case "trousers":
                    Box(17, 46, 47, 58, 2);
                    Line(24, 50, 21, 8, 6.5f);
                    Line(40, 50, 43, 8, 6.5f);
                    CutLine(17, 51, 47, 51, 1.2f);
                    break;
                case "shorts":
                    Box(14, 36, 50, 52, 2);
                    Line(23, 42, 20, 20, 8);
                    Line(41, 42, 44, 20, 8);
                    CutLine(14, 46, 50, 46, 1.2f);
                    break;
                case "skirt":
                    Triangle(6, 12, 58, 12, 32, 84);
                    CutBox(0, 52, 64, 64);
                    CutLine(20, 46, 44, 46, 1.2f);
                    CutLine(26, 14, 29, 40, 1);
                    CutLine(38, 14, 35, 40, 1);
                    break;
                case "shoe":
                    Box(8, 14, 58, 20, 3);
                    Box(8, 20, 26, 40, 4);
                    Line(20, 28, 48, 24, 7);
                    CutLine(30, 34, 34, 28, 1.2f);
                    CutLine(36, 33, 40, 27, 1.2f);
                    break;
                case "boot":
                    Box(12, 14, 32, 56, 3);
                    Line(24, 22, 48, 22, 7);
                    Box(10, 8, 57, 14, 2);
                    CutLine(12, 46, 32, 46, 1.2f);
                    break;
                case "watch":
                    Box(24, 4, 40, 60, 3);
                    Cut(32, 32, 16);
                    Ring(32, 32, 13, 2.4f);
                    Line(32, 32, 32, 40, 1.4f);
                    Line(32, 32, 38, 32, 1.4f);
                    break;
                case "earrings":
                    Ring(18, 26, 10, 2.2f);
                    Ring(46, 26, 10, 2.2f);
                    Disc(18, 40, 3.4f);
                    Disc(46, 40, 3.4f);
                    break;
                case "necklace":
                    Ring(32, 40, 19, 1.8f);
                    CutBox(0, 52, 64, 64);
                    Disc(32, 16, 6);
                    break;
                case "rucksack":
                    Box(14, 8, 50, 50, 9);
                    Ring(32, 50, 7, 2.2f);
                    CutBox(20, 14, 44, 28);
                    Box(22, 16, 42, 26, 2);
                    CutLine(18, 36, 46, 36, 1.4f);
                    break;
                case "handbag":
                    Box(9, 8, 55, 38, 4);
                    Ring(32, 38, 13, 2.4f);
                    CutLine(9, 28, 55, 28, 1.3f);
                    Cut(32, 28, 3.4f);
                    break;
                default:
                    return false;
            }
            return true;
        }
    }
}
