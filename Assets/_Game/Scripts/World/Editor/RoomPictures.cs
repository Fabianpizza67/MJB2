using System.Collections.Generic;
using System.IO;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Takes a picture of every kind of room, without starting the game, so a change to the furniture can be looked at in half a minute. The
    /// pictures and the size of every mesh go to Logs/rooms.
    /// </summary>
    public static class RoomPictures
    {
        private struct Shot
        {
            public string name;
            public string kind;
            public int which;
            public int part;
            public Vector3 eye;
            public float yaw;
            public float pitch;

            public Shot(string name, string kind, int which, int part, Vector3 eye, float yaw, float pitch)
            {
                this.name = name;
                this.kind = kind;
                this.which = which;
                this.part = part;
                this.eye = eye;
                this.yaw = yaw;
                this.pitch = pitch;
            }
        }

        private static readonly Shot[] Shots =
        {
            new Shot("hall", "hall", 0, 0, new Vector3(1.8f, 1.7f, -1.0f), 235f, 8f),
            new Shot("council", "hall", 0, 0, new Vector3(4.2f, 1.8f, -4.5f), 95f, 8f),
            new Shot("councilbalcony", "hall", 0, 0, new Vector3(13.6f, 4.55f, -2.2f), 232f, 24f),
            new Shot("councilspeaker", "hall", 0, 0, new Vector3(13.4f, 2.1f, -5.05f), 270f, 8f),
            new Shot("councilstairs", "hall", 0, 0, new Vector3(5.6f, 1.8f, -8.2f), 30f, 0f),
            new Shot("bank", "bank", 0, 0, new Vector3(3.9f, 1.7f, -0.9f), 215f, 6f),
            new Shot("cafe", "cafe", 0, 0, new Vector3(-6.6f, 1.75f, -0.9f), 128f, 8f),
            new Shot("cafekitchen", "cafe", 0, 0, new Vector3(0.0f, 1.75f, -7.9f), 118f, 10f),
            new Shot("keys", "keys", 0, 0, new Vector3(-3.6f, 1.7f, -1.2f), 140f, 6f),
            new Shot("flat", "flats", 0, 2, new Vector3(5.2f, 1.65f, -5.1f), -30f, 12f),
            new Shot("flat2", "flats", 0, 2, new Vector3(4.6f, 1.7f, -0.7f), 150f, 10f),
            new Shot("stairs", "flats", 0, 0, new Vector3(1.7f, 1.7f, -1.0f), 205f, 4f),
            new Shot("row0", "rowhome", 0, 0, new Vector3(0.6f, 1.75f, -0.7f), 200f, 12f),
            new Shot("row1", "rowhome", 1, 0, new Vector3(0.6f, 1.75f, -0.7f), 200f, 12f),
            new Shot("row2", "rowhome", 2, 0, new Vector3(0.6f, 1.75f, -0.7f), 200f, 12f),
            new Shot("row3back", "rowhome", 3, 0, new Vector3(2.2f, 1.8f, -5.0f), 230f, 12f),
            new Shot("canal0", "canalhome", 0, 0, new Vector3(0.4f, 1.75f, -0.7f), 200f, 12f),
            new Shot("canal1", "canalhome", 1, 0, new Vector3(0.4f, 1.75f, -0.7f), 200f, 12f),
            new Shot("canal2", "canalhome", 2, 0, new Vector3(0.4f, 1.75f, -0.7f), 200f, 12f),
            new Shot("unithall", "units", 0, 0, new Vector3(-1.2f, 1.75f, -0.7f), 172f, 5f),
            new Shot("unit", "units", 0, 0, new Vector3(2.7f, 1.75f, -0.7f), 125f, 10f),
            new Shot("unitbed", "units", 0, 0, new Vector3(7.6f, 1.75f, -8.0f), 125f, 14f),
            new Shot("bakery", "shop", 0, 0, new Vector3(1.4f, 1.75f, -0.8f), 200f, 8f),
            new Shot("flowers", "shop", 1, 0, new Vector3(1.4f, 1.75f, -0.8f), 200f, 8f),
            new Shot("books", "shop", 2, 0, new Vector3(1.4f, 1.75f, -0.8f), 200f, 8f),
            new Shot("bikes", "shop", 3, 0, new Vector3(1.4f, 1.75f, -0.8f), 200f, 8f),
            new Shot("clothes", "shop", 5, 0, new Vector3(1.4f, 1.75f, -0.8f), 200f, 8f),
            new Shot("office", "office", 0, 0, new Vector3(-1.4f, 1.75f, -0.8f), 170f, 8f),
            new Shot("market", "market", 0, 0, new Vector3(3.2f, 2.2f, -0.9f), 205f, 10f),
            new Shot("marketback", "market", 0, 0, new Vector3(10.6f, 1.8f, -12.6f), 250f, 5f),
            new Shot("warehouse", "warehouse", 0, 0, new Vector3(-4f, 2.2f, -1.0f), 165f, 6f),
            new Shot("store", "Meubelhal", 0, 0, new Vector3(0.4f, 1.9f, -0.8f), 150f, 8f),
            new Shot("store2", "Meubelhal", 0, 0, new Vector3(-0.4f, 1.9f, -0.8f), 210f, 8f),
            new Shot("store3", "Meubelhal", 0, 0, new Vector3(-1.4f, 1.9f, -11.0f), 300f, 8f),
            new Shot("store4", "Meubelhal", 0, 0, new Vector3(1.4f, 1.9f, -6.0f), 130f, 8f),
            new Shot("barn", "barn", 0, 0, new Vector3(0.3f, 1.9f, -0.9f), 175f, 6f),
            new Shot("post", "post", 0, 0, new Vector3(3f, 1.8f, -0.9f), 205f, 7f),
            new Shot("foodbank", "foodbank", 0, 0, new Vector3(3f, 1.8f, -0.9f), 215f, 7f),
            new Shot("harbour", "harbour", 0, 0, new Vector3(3f, 1.8f, -0.9f), 205f, 7f),
            new Shot("ferry", "ferry", 0, 0, new Vector3(6f, 2.0f, -0.9f), 215f, 7f),
            new Shot("lobby", "police", 0, 0, new Vector3(1.4f, 1.75f, -0.9f), 190f, 6f),
            new Shot("policeoffice", "police", 0, 0, new Vector3(4.2f, 1.9f, -7.4f), 205f, 10f),
            new Shot("lockers", "police", 0, 0, new Vector3(-5.6f, 1.8f, -10.4f), 230f, 8f),
            new Shot("cell", "police", 0, 0, new Vector3(8.7f, 1.75f, -12.8f), 60f, 12f),
            new Shot("jail", "prison", 0, 0, new Vector3(4f, 2.0f, -1f), 200f, 6f),
            new Shot("dayroom", "prison", 0, 0, new Vector3(9f, 2.2f, -20.5f), 310f, 8f),
            new Shot("hoshall", "hospital", 0, 0, new Vector3(3.6f, 1.8f, -0.8f), 205f, 6f),
            new Shot("hoshall2", "hospital", 0, 0, new Vector3(-6.6f, 1.8f, -5.6f), 55f, 6f),
            new Shot("hospharmacy", "hospital", 0, 0, new Vector3(-8.3f, 1.8f, -0.9f), 215f, 8f),
            new Shot("hosER", "hospital", 0, 0, new Vector3(8.4f, 2.0f, -7.4f), 62f, 10f),
            new Shot("hosER2", "hospital", 0, 0, new Vector3(21.0f, 2.0f, -8.3f), 300f, 10f),
            new Shot("hosplaster", "hospital", 0, 0, new Vector3(-15.6f, 1.9f, -8.2f), 320f, 10f),
            new Shot("hosxray", "hospital", 0, 0, new Vector3(-13.8f, 2.0f, -13.0f), 212f, 10f),
            new Shot("hosscan", "hospital", 0, 0, new Vector3(-4.4f, 2.0f, -17.0f), 235f, 10f),
            new Shot("hoscore", "hospital", 0, 0, new Vector3(-0.9f, 1.8f, -9.9f), 180f, 2f),
            new Shot("hoslift", "hospital", 0, 0, new Vector3(2.5f, 1.8f, -12.4f), 205f, 8f),
            new Shot("hoscorner", "hospital", 0, 0, new Vector3(-0.8f, 1.9f, -15.6f), 145f, 8f),
            new Shot("hosIC", "hospital", 0, 1, new Vector3(-8.4f, 6.1f, -8.2f), 300f, 10f),
            new Shot("hosfamily", "hospital", 0, 1, new Vector3(6.6f, 5.9f, -8.4f), 325f, 8f),
            new Shot("hosrecovery", "hospital", 0, 1, new Vector3(20.8f, 6.0f, -8.3f), 310f, 10f),
            new Shot("hosOR", "hospital", 0, 1, new Vector3(12.9f, 6.0f, -16.2f), 212f, 10f),
            new Shot("hosORscrub", "hospital", 0, 1, new Vector3(9.9f, 5.8f, -12.6f), 180f, 6f),
            new Shot("hoslab", "hospital", 0, 1, new Vector3(-13.0f, 6.0f, -12.9f), 215f, 10f),
            new Shot("hossterile", "hospital", 0, 1, new Vector3(-4.4f, 6.0f, -12.9f), 215f, 10f),
            new Shot("hoshole", "hospital", 0, 1, new Vector3(-0.4f, 5.9f, -13.6f), 215f, 14f),
            new Shot("hosroom", "hospital", 0, 2, new Vector3(-15.6f, 9.9f, -8.2f), 325f, 10f),
            new Shot("hosnurse", "hospital", 0, 2, new Vector3(0.7f, 9.8f, -10.8f), 40f, 6f),
            new Shot("hosstaff", "hospital", 0, 2, new Vector3(14.0f, 9.9f, -8.2f), 325f, 10f),
            new Shot("hosoffice", "hospital", 0, 2, new Vector3(15.6f, 9.8f, -8.2f), 40f, 8f),
            new Shot("hosphysio", "hospital", 0, 2, new Vector3(-13.0f, 10.0f, -12.9f), 215f, 10f),
            new Shot("hosday", "hospital", 0, 2, new Vector3(-4.2f, 10.0f, -13.0f), 215f, 10f),
            new Shot("hosmeeting", "hospital", 0, 2, new Vector3(6.6f, 10.0f, -13.0f), 150f, 10f),
            new Shot("hossleep", "hospital", 0, 2, new Vector3(14.8f, 10.0f, -12.9f), 150f, 10f),
            new Shot("hoscorridor", "hospital", 0, 0, new Vector3(-20.8f, 1.8f, -10.5f), 92f, 4f),
            new Shot("hoslockers", "hospital", 0, 0, new Vector3(9.4f, 1.8f, -12.6f), 180f, 6f),
            new Shot("hosstore", "hospital", 0, 0, new Vector3(21.0f, 2.0f, -12.6f), 215f, 10f)
        };

        [MenuItem("City/Take Room Pictures")]
        public static void Take()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "rooms");
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientLight = new Color(0.6f, 0.65f, 0.7f);
            Shader.SetGlobalFloat("_CityLines", 1f);
            Shader.SetGlobalFloat("_CityNight", 0f);
            Shader.SetGlobalFloat("_CityFlicker", 1f);
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.fieldOfView = 68f;
            camera.nearClipPlane = 0.05f;
            camera.backgroundColor = new Color(0.6f, 0.75f, 0.9f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            RenderTexture target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            Texture2D picture = new Texture2D(960, 540, TextureFormat.RGB24, false);
            List<string> sizes = new List<string>();
            // With "-rooms hos" behind the command only the pictures whose name starts like that.
            string[] args = System.Environment.GetCommandLineArgs();
            int asked = System.Array.IndexOf(args, "-rooms");
            string only = asked >= 0 && asked + 1 < args.Length ? args[asked + 1] : string.Empty;
            for (int i = 0; i < Shots.Length; i++)
            {
                if (only != "furnished" && only != "business" && Shots[i].name.StartsWith(only, System.StringComparison.Ordinal))
                {
                    One(Shots[i], camera, target, picture, folder, sizes);
                }
            }
            if (only.Length == 0 || only == "furnished")
            {
                HomeSpot villa = null;
                for (int i = 0; i < HomeBook.All.Count && villa == null; i++)
                {
                    villa = HomeBook.All[i].type == HomeType.Detached ? HomeBook.All[i] : null;
                }
                HomeLooks.Set(villa.number, new HomeLook(true, 0, 0, 0));
                Furnished(villa, "furnished", camera, target, picture, folder, sizes);
                HomeLooks.Clear();
            }
            if (only.Length == 0 || only == "business")
            {
                HomeSpot shop = HomeBook.Of(HomeBook.Work + new List<int>(CityGame.Companies.ShopFloor.Rentable).Find(b => CityGame.Companies.ShopFloor.TypeOf(b) == "Shop"));
                RentedRooms.Set(shop.building, true);
                Furnished(shop, "business", camera, target, picture, folder, sizes);
                RentedRooms.Set(shop.building, false);
            }
            File.WriteAllLines(Path.Combine(folder, "sizes.txt"), sizes);
            Debug.Log("[Rooms] Pictures are in " + folder);
        }

        /// <summary>A room as full as it may be, twice: plain, and with three stars. In a business every piece in another colour or material. Also what that costs to draw.</summary>
        private static void Furnished(HomeSpot villa, string name, Camera camera, RenderTexture target, Texture2D picture, string folder, List<string> sizes)
        {
            InteriorPart part = new List<InteriorPart>(InteriorPlans.Parts).Find(p => p.building == villa.building);
            CityMesh bare = InteriorPlans.Build(part, new List<DeskSpec>(), false);
            for (int star = 1; star <= 3; star += 2)
            {
                List<HomePiece> pieces = CityGame.Housing.EditorTools.HomeFill.Full(villa, 60, star);
                for (int i = 0; i < pieces.Count && villa.type == HomeType.Work; i++)
                {
                    pieces[i].colour = i % 2 == 0 ? i * 7 % FurnitureLooks.Colours.Length + 1 : 0;
                    pieces[i].cloth = i % 3 == 0 ? i % FurnitureLooks.Materials.Length + 1 : 0;
                }
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                CityMesh mesh = new CityMesh();
                FurnitureLooks.Home(mesh, pieces.ToArray(), villa.building, new List<Vector3>(HomeFloor.LampsOf(villa)).ToArray());
                long made = watch.ElapsedMilliseconds;
                watch.Restart();
                Mesh shown = mesh.ToMesh("Furniture");
                sizes.Add(name + star + ": " + pieces.Count + " pieces, " + mesh.vertices.Count + " corners, " + mesh.triangles.Count / 3 + " triangles, made in " + made + " ms beside the game and " + watch.ElapsedMilliseconds
                    + " ms in it; the bare house has " + bare.triangles.Count / 3 + " triangles");
                GameObject root = new GameObject("Home");
                IslandWorld.MeshObject(root.transform, "Room", bare.ToMesh("Room"), IslandWorld.Material, false);
                IslandWorld.MeshObject(root.transform, "Furniture", shown, IslandWorld.Material, false);
                for (int view = 0; view < 4; view++)
                {
                    Bounds inside = villa.inside;
                    Vector3 corner = new Vector3(view % 2 == 0 ? inside.min.x + 0.4f : inside.max.x - 0.4f, 2.1f, view < 2 ? inside.max.z - 0.4f : inside.min.z + 0.4f);
                    Vector3 way = new Vector3(inside.center.x, 0.5f, inside.center.z) - corner;
                    camera.transform.SetPositionAndRotation(villa.building.World(corner), Quaternion.Euler(0f, villa.building.yaw, 0f) * Quaternion.LookRotation(way));
                    camera.Render();
                    RenderTexture.active = target;
                    picture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                    picture.Apply();
                    File.WriteAllBytes(Path.Combine(folder, name + star + "_" + view + ".png"), picture.EncodeToPNG());
                    RenderTexture.active = null;
                }
                Object.DestroyImmediate(root);
            }
        }

        private static void One(Shot shot, Camera camera, RenderTexture target, Texture2D picture, string folder, List<string> sizes)
        {
            int seen = 0;
            for (int i = 0; i < InteriorPlans.Parts.Count; i++)
            {
                InteriorPart part = InteriorPlans.Parts[i];
                if (part.building.kind != shot.kind && part.building.name != shot.kind || part.number != shot.part || seen++ != shot.which)
                {
                    continue;
                }
                System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
                CityMesh mesh = InteriorPlans.Build(part, new List<DeskSpec>(), false);
                long made = watch.ElapsedMilliseconds;
                sizes.Add(shot.name + ": " + mesh.vertices.Count + " corners, " + mesh.triangles.Count / 3 + " triangles, " + mesh.solids.Count + " solid boxes, made in " + made + " ms");
                GameObject root = new GameObject("Room");
                IslandWorld.MeshObject(root.transform, "Seen", mesh.ToMesh("Room"), IslandWorld.Material, false);
                SignTexts texts = new SignTexts(mesh.texts);
                texts.Step(mesh.texts.Count);
                texts.ToObject(root.transform);
                Vector3 eye = part.building.World(shot.eye);
                mesh.lamps.Sort((a, b) => (a - eye).sqrMagnitude.CompareTo((b - eye).sqrMagnitude));
                for (int l = 0; l < Mathf.Min(3, mesh.lamps.Count); l++)
                {
                    Light light = new GameObject("Lamp").AddComponent<Light>();
                    light.transform.SetParent(root.transform);
                    light.transform.position = mesh.lamps[l];
                    light.range = 7f;
                    light.intensity = 5f;
                    light.color = new Color(1f, 0.88f, 0.72f);
                }
                camera.transform.SetPositionAndRotation(eye, Quaternion.Euler(shot.pitch, part.building.yaw + shot.yaw, 0f));
                camera.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                picture.Apply();
                File.WriteAllBytes(Path.Combine(folder, shot.name + ".png"), picture.EncodeToPNG());
                RenderTexture.active = null;
                Object.DestroyImmediate(root);
                return;
            }
            sizes.Add(shot.name + ": not found");
        }
    }
}
