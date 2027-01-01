using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core;
using CityGame.Life;
using CityGame.Life.UI;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Pictures.UI
{
    /// <summary>
    /// Choosing a picture on this computer: folders on the left, files in the middle, and on the right how it will look. Our own window, because the one of Windows
    /// does not work on a Mac and pushes a full screen game aside. Only the picture itself goes to the server, never the name of a folder.
    /// </summary>
    public sealed class PicturePicker : MonoBehaviour, IVisualOnly
    {
        private const float Width = 1060f;
        private const float Height = 720f;
        private const long MostFileBytes = 40L * 1048576L;
        private const long MostDots = 60000000L;
        private const int MostFiles = 400;
        private const string Field = "picture_name";
        private static readonly string[] Kinds = { ".png", ".jpg", ".jpeg" };

        private static PicturePicker instance;

        private InputAction close;
        private bool open;
        private string then;
        private Action<long, string> got;
        private string folder;
        private string problem;
        private readonly List<string> folders = new List<string>();
        private readonly List<string> files = new List<string>();
        private readonly List<KeyValuePair<string, string>> places = new List<KeyValuePair<string, string>>();
        private Vector2 scroll;
        private string chosen;
        private Texture2D full;
        private Texture2D shown;
        private int turns;
        private string title = string.Empty;
        private bool sending;

        public static bool IsOpen => instance != null && instance.open;

        /// <summary><paramref name="page"/>: opened again when the picture is on the server; null for the phone, which stays open.</summary>
        /// <param name="whenThere">Called with the number and the name when the picture is on the server, instead of opening a page.</param>
        public static void Show(string page, Action<long, string> whenThere = null)
        {
            if (instance == null)
            {
                GameObject go = new GameObject("PicturePicker");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<PicturePicker>();
                instance.close = VehicleControlsWindow.Controls.FindAction("System/ReleaseCursor", true);
            }
            instance.got = whenThere;
            instance.Open(page);
        }

        private void Open(string page)
        {
            if (!open)
            {
                open = true;
                UiFocus.Open();
                close.Enable();
            }
            then = page;
            problem = string.Empty;
            sending = false;
            places.Clear();
            Place("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Place("Downloads", Path.Combine(home, "Downloads"));
            Place("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            Place("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            Place("My own folder", home);
            string[] drives = Drives();
            for (int i = 0; i < drives.Length && places.Count < 14; i++)
            {
                Place("Disk " + drives[i].TrimEnd('\\', '/'), drives[i]);
            }
            if (folder == null && places.Count > 0)
            {
                folder = places[0].Value;
            }
            Look(folder);
        }

        private static string[] Drives()
        {
            try
            {
                return Directory.GetLogicalDrives();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new string[0];
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>For the test client: this folder and this file instead of what somebody clicks.</summary>
        internal static string TestChoose(string folder, string file)
        {
            instance.places.Clear();
            instance.Place("Test", folder);
            instance.Look(folder);
            instance.Choose(System.IO.Path.Combine(folder, file));
            return instance.files.Count + " pictures, " + (instance.shown != null ? instance.shown.width + " x " + instance.shown.height : "nothing") + " '" + instance.problem + "'";
        }

        internal static string TestSend()
        {
            instance.Send();
            return instance.problem;
        }
#endif

        private void Place(string name, string path)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path) && !places.Exists(p => p.Value == path))
            {
                places.Add(new KeyValuePair<string, string>(name, path));
            }
        }

        private void Look(string path)
        {
            folders.Clear();
            files.Clear();
            scroll = Vector2.zero;
            problem = string.Empty;
            if (path == null)
            {
                return;
            }
            folder = path;
            try
            {
                foreach (string d in Directory.EnumerateDirectories(path))
                {
                    if ((new DirectoryInfo(d).Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                    {
                        folders.Add(d);
                    }
                }
                foreach (string f in Directory.EnumerateFiles(path))
                {
                    if (Array.IndexOf(Kinds, Path.GetExtension(f).ToLowerInvariant()) >= 0)
                    {
                        files.Add(f);
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                problem = "This folder cannot be opened.";
            }
            folders.Sort(StringComparer.OrdinalIgnoreCase);
            files.Sort(StringComparer.OrdinalIgnoreCase);
            if (files.Count > MostFiles)
            {
                problem = "Only the first " + MostFiles + " pictures of this folder are shown.";
                files.RemoveRange(MostFiles, files.Count - MostFiles);
            }
        }

        private void Choose(string file)
        {
            Forget();
            problem = string.Empty;
            try
            {
                FileInfo info = new FileInfo(file);
                if (info.Length > MostFileBytes)
                {
                    problem = "That file is too large. At most 40 MB.";
                    return;
                }
                byte[] bytes = File.ReadAllBytes(file);
                if (!PictureSize.Of(bytes, out int w, out int h))
                {
                    problem = "This is not a PNG or JPG picture.";
                    return;
                }
                if ((long)w * h > MostDots)
                {
                    problem = "That picture is too large (" + w + " x " + h + ").";
                    return;
                }
                full = new Texture2D(2, 2, TextureFormat.RGBA32, true) { hideFlags = HideFlags.DontSave };
                if (!full.LoadImage(bytes) || full.width < 8 || full.height < 8)
                {
                    Forget();
                    problem = "This picture cannot be read.";
                    return;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                problem = "This file cannot be read.";
                return;
            }
            chosen = file;
            turns = 0;
            title = Path.GetFileNameWithoutExtension(file);
            title = title.Length > PictureWorld.LongestName ? title.Substring(0, PictureWorld.LongestName) : title;
            Fit();
        }

        private void Fit()
        {
            if (shown != null)
            {
                Destroy(shown);
            }
            shown = PictureUpload.Fit(full, PictureUpload.MostSide, turns);
        }

        private void Forget()
        {
            if (full != null)
            {
                Destroy(full);
            }
            if (shown != null)
            {
                Destroy(shown);
            }
            full = null;
            shown = null;
            chosen = null;
        }

        private void Close()
        {
            if (!open)
            {
                return;
            }
            open = false;
            Forget();
            UiFocus.Close();
        }

        private void OnDestroy()
        {
            Close();
        }

        private void Update()
        {
            if (open && !sending && (close.WasPressedThisFrame() || LifeNet.Instance == null))
            {
                Close();
            }
        }

        private void Send()
        {
            if (shown == null || sending)
            {
                return;
            }
            sending = true;
            problem = string.Empty;
            string page = then;
            PictureUpload.Send(PictureKind.Picture, title, shown.EncodeToPNG(), (id, no) =>
            {
                sending = false;
                if (id == 0)
                {
                    problem = no;
                    return;
                }
                if (got == null)
                {
                    GameMessages.Show("Your picture is there. Everybody can see it where you put it.");
                }
                Close();
                got?.Invoke(id, title);
                if (page != null)
                {
                    LifeNet.Instance?.OpenPage(page);
                }
            });
        }

        private void OnGUI()
        {
            if (!open)
            {
                return;
            }
            LifeUi.Prepare();
            GUI.depth = -20;
            float scale = UiTheme.Scale(Width, Height);
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Rect place = new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - Height) * 0.5f, Width, Height);
            UiTheme.Panel(place, 14f);
            GUILayout.BeginArea(new Rect(place.x + 20f, place.y + 14f, place.width - 40f, place.height - 28f));
            GUILayout.Label("Add a picture from this computer", LifeUi.Title);
            GUILayout.Label(string.IsNullOrEmpty(problem) ? "PNG or JPG. Everybody in the city can see it, so do not use private photos. Rude pictures are taken away." : problem,
                string.IsNullOrEmpty(problem) ? LifeUi.Small : LifeUi.ButtonFocusText, GUILayout.Height(24f));
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            GUI.enabled = !sending;
            DrawPlaces();
            DrawFiles();
            GUI.enabled = true;
            DrawChosen();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.matrix = before;
        }

        private void DrawPlaces()
        {
            GUILayout.BeginVertical(GUILayout.Width(190f));
            for (int i = 0; i < places.Count; i++)
            {
                if (GUILayout.Button(places[i].Key, folder == places[i].Value ? LifeUi.ButtonFocus : LifeUi.Button, GUILayout.Height(32f)))
                {
                    Look(places[i].Value);
                }
            }
            GUILayout.EndVertical();
        }

        private void DrawFiles()
        {
            GUILayout.BeginVertical(GUILayout.Width(400f));
            string up = folder != null ? Path.GetDirectoryName(folder.TrimEnd('\\', '/')) : null;
            GUILayout.Label(folder ?? string.Empty, LifeUi.Small, GUILayout.Height(34f));
            scroll = GUILayout.BeginScrollView(scroll);
            string go = null;
            if (!string.IsNullOrEmpty(up) && GUILayout.Button("Back to the folder above", LifeUi.Button, GUILayout.Height(30f)))
            {
                go = up;
            }
            for (int i = 0; i < folders.Count; i++)
            {
                if (GUILayout.Button("Folder:  " + Path.GetFileName(folders[i]), LifeUi.Button, GUILayout.Height(30f)))
                {
                    go = folders[i];
                }
            }
            if (files.Count == 0)
            {
                GUILayout.Label("There are no pictures in this folder.", LifeUi.Text);
            }
            string pick = null;
            for (int i = 0; i < files.Count; i++)
            {
                if (GUILayout.Button(Path.GetFileName(files[i]), files[i] == chosen ? LifeUi.ButtonFocus : LifeUi.Button, GUILayout.Height(30f)))
                {
                    pick = files[i];
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            if (go != null)
            {
                Look(go);
            }
            else if (pick != null)
            {
                Choose(pick);
            }
        }

        private void DrawChosen()
        {
            GUILayout.BeginVertical(GUILayout.Width(400f));
            Rect frame = GUILayoutUtility.GetRect(390f, 390f, GUILayout.Width(390f), GUILayout.Height(390f));
            UiTheme.Fill(frame, UiTheme.Colours.track, 8f);
            if (shown != null)
            {
                GUI.DrawTexture(new Rect(frame.x + 8f, frame.y + 8f, frame.width - 16f, frame.height - 16f), shown, ScaleMode.ScaleToFit, true);
            }
            else
            {
                GUI.Label(new Rect(frame.x + 20f, frame.y + 170f, frame.width - 40f, 60f), "Choose a picture on the left.", LifeUi.Text);
            }
            GUILayout.Space(8f);
            GUI.enabled = shown != null && !sending;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", LifeUi.Text, GUILayout.Width(60f));
            GUI.SetNextControlName(Field);
            title = GUILayout.TextField(TextPaste.Field(Field, title, PictureWorld.LongestName), PictureWorld.LongestName, GUILayout.Height(28f));
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Turn it", LifeUi.Button, GUILayout.Height(34f)))
            {
                turns = turns + 1 & 3;
                Fit();
            }
            if (GUILayout.Button(sending ? "On its way: " + Mathf.RoundToInt(PictureUpload.Part * 100f) + "%" : "Add this picture", LifeUi.ButtonFocus, GUILayout.Height(40f)))
            {
                Send();
            }
            GUI.enabled = !sending;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", GUILayout.Height(34f)))
            {
                Close();
            }
            GUI.enabled = true;
            GUILayout.EndVertical();
        }
    }
}
