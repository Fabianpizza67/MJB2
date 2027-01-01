using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Clothing.Drawing;
using CityGame.Core;
using CityGame.Life;
using CityGame.Life.UI;
using CityGame.Pictures;
using CityGame.Pictures.UI;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Clothing.UI
{
    /// <summary>
    /// The clothes designer: a body on the left to paint on, the flat pattern on the right, and the layers under it. Everything happens on this computer; only the
    /// finished cloth goes to the server. This file: opening, closing, saving and finishing. The tools: ClothEditor.Tools.cs, the mouse: ClothEditor.Mouse.cs.
    /// </summary>
    public sealed partial class ClothEditor : MonoBehaviour, IVisualOnly
    {
        private enum Page
        {
            Closed,
            Draw,
            Drafts,
            Look
        }

        private const float Width = 1700f;
        private const float Height = 960f;
        private const string NameField = "cloth_name";

        private static ClothEditor instance;

        private InputAction close;
        private Page page;
        private ClothStage stage;
        private ClothCanvas canvas;
        private Texture2D cloth;
        private Texture2D pattern;
        private string item;
        private string title = string.Empty;
        private string file;
        private string answer = string.Empty;
        private bool changed;
        private bool sending;
        private bool pickerWasOpen;
        private bool choosing;
        private Vector2 scroll;
        private List<ClothDraft.Head> drafts;
        private ClothDraft.Head throwing;

        public static bool IsOpen => instance != null && instance.page != Page.Closed;

        private static ClothEditor Get()
        {
            if (instance == null)
            {
                GameObject go = new GameObject("ClothEditor");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ClothEditor>();
                instance.close = VehicleControlsWindow.Controls.FindAction("System/ReleaseCursor", true);
            }
            return instance;
        }

        /// <summary>An empty design on this item.</summary>
        public static void New(string item)
        {
            if (ClothesCatalog.Of(item) == null)
            {
                return;
            }
            ClothEditor e = Get();
            e.Begin(item, new ClothCanvas(ClothesCatalog.Of(item).slot), "My " + Items.Find(item).name.ToLowerInvariant(), ClothDraft.NewFile());
            e.changed = false;
        }

        /// <summary>What was drawn on this computer before.</summary>
        public static void Drafts()
        {
            ClothEditor e = Get();
            e.To(Page.Drafts);
            e.drafts = ClothDraft.All();
            e.throwing = null;
            e.answer = string.Empty;
            e.scroll = Vector2.zero;
        }

        /// <summary>Only looking: the item of a shop, with the number of the design behind it.</summary>
        public static void Look(string item)
        {
            if (ClothesCatalog.Of(item) == null)
            {
                return;
            }
            ClothEditor e = Get();
            e.item = item;
            e.To(Page.Look);
            e.Stage().Show(DesignItem.Plain(item), DesignItem.Of(item));
        }

        private ClothStage Stage()
        {
            return stage != null ? stage : stage = ClothStage.Create();
        }

        private void To(Page next)
        {
            if (page == Page.Closed && next != Page.Closed)
            {
                UiFocus.Open();
                close.Enable();
            }
            else if (page != Page.Closed && next == Page.Closed)
            {
                UiFocus.Close();
            }
            page = next;
        }

        private void Begin(string what, ClothCanvas drawing, string name, string where)
        {
            item = what;
            canvas = drawing;
            title = name.Length > PictureWorld.LongestName ? name.Substring(0, PictureWorld.LongestName) : name;
            file = where;
            answer = string.Empty;
            sending = choosing = false;
            To(Page.Draw);
            if (cloth == null)
            {
                cloth = new Texture2D(ClothCanvas.Width, ClothCanvas.Height, TextureFormat.RGBA32, true) { name = "ClothDrawing", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            }
            DesignTextures.Draw(cloth);
            Stage().Show(item, DesignTextures.Drawing);
            MakePattern();
            canvas.Touch();
            OwnPictures.Ask();
            tool = Tool.Paint;
            brush = Mathf.Clamp(canvas.Size.x * ClothCanvas.Width * 0.02f, LeastBrush, MostBrush);
        }

        /// <summary>Under the drawing on the flat pattern: the colour of the clothing where there is cloth, and darker where nothing of it is seen.</summary>
        private void MakePattern()
        {
            if (pattern == null)
            {
                pattern = new Texture2D(ClothCanvas.Width, ClothCanvas.Height, TextureFormat.RGBA32, false) { name = "ClothPattern", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            }
            Color32 colour = ClothesCatalog.Colours[ClothesCatalog.ColourOf(item)];
            Color32 outside = new Color32(96, 90, 82, 255);
            Color32 dark = new Color32(84, 78, 71, 255);
            Color32[] dots = new Color32[ClothCanvas.Width * ClothCanvas.Height];
            byte[] covered = stage.Surface.covered;
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i] = covered[i] == 1 ? colour : (i % ClothCanvas.Width / 16 + i / ClothCanvas.Width / 16 & 1) == 0 ? outside : dark;
            }
            pattern.SetPixels32(dots);
            pattern.Apply(false);
        }

        private void Close()
        {
            if (page == Page.Draw && changed)
            {
                string no = ClothDraft.Save(file, item, title, canvas);
                GameMessages.Show(no ?? "Your design is kept on this computer. Go on with it in the Clothes designer app.");
            }
            To(Page.Closed);
            canvas = null;
            drafts = null;
            if (stage != null)
            {
                Destroy(stage.gameObject);
                stage = null;
            }
            if (cloth != null)
            {
                Destroy(cloth);
                cloth = null;
            }
            if (pattern != null)
            {
                Destroy(pattern);
                pattern = null;
            }
            DesignTextures.Draw(null);
        }

        private void OnDestroy()
        {
            if (page != Page.Closed)
            {
                Close();
            }
            if (instance == this)
            {
                instance = null;
            }
        }

        private void Update()
        {
            if (page == Page.Closed)
            {
                return;
            }
            bool picker = PicturePicker.IsOpen;
            if (LifeNet.Instance == null || !sending && !picker && !pickerWasOpen && close.WasPressedThisFrame())
            {
                Close();
                return;
            }
            pickerWasOpen = picker;
            if (page == Page.Look)
            {
                // The cloth may still be on its way from the server.
                stage.Again();
                return;
            }
            if (page != Page.Draw)
            {
                return;
            }
            FetchStickers();
            if (canvas.Dirty.width > 0)
            {
                canvas.Compose();
                cloth.SetPixels32(canvas.Result);
                cloth.Apply(true);
                stage.Again();
            }
        }

        private void FetchStickers()
        {
            for (int i = 0; i < canvas.layers.Count; i++)
            {
                ClothLayer l = canvas.layers[i];
                if (l.Sticker && l.sizes == null)
                {
                    RawPicture dots = OwnPictures.Dots(l.picture);
                    if (dots != null)
                    {
                        canvas.Came(l.picture, dots);
                    }
                }
            }
        }

        private void Save()
        {
            string no = ClothDraft.Save(file, item, title, canvas);
            changed = no != null;
            answer = no ?? "Saved on this computer.";
        }

        private void Finish()
        {
            for (int i = 0; i < canvas.layers.Count; i++)
            {
                if (canvas.layers[i].Sticker && canvas.layers[i].visible && canvas.layers[i].sizes == null)
                {
                    answer = "The picture \"" + canvas.layers[i].name + "\" is not here yet, or it is hidden. Wait, or take that layer away.";
                    return;
                }
            }
            if (canvas.Empty)
            {
                answer = "You have not drawn anything yet.";
                return;
            }
            string no = ClothDraft.Save(file, item, title, canvas);
            changed = no != null;
            sending = true;
            answer = "On its way to the server.";
            PictureUpload.Send(PictureKind.Design, DesignWorld.Title(item, title), PngWriter.Write(canvas.Cloth()), (id, why) =>
            {
                sending = false;
                if (id == 0)
                {
                    answer = why;
                    return;
                }
                GameMessages.Show("Your design is ready. Order a piece at a clothing shop, or have pieces made for your own.");
                Close();
                LifeNet.Instance?.OpenPage("design:" + id, true);
            });
        }

        private void AddPicture(long id, string name)
        {
            if (page != Page.Draw || canvas == null)
            {
                return;
            }
            choosing = false;
            answer = canvas.AddSticker(id, name, OwnPictures.Dots(id)) ?? "Drag it to its place, on the body or on the pattern.";
            tool = Tool.Move;
            changed = true;
        }

        // ---------------------------------------------------------------- the window

        private void OnGUI()
        {
            if (page == Page.Closed)
            {
                return;
            }
            LifeUi.Prepare();
            GUI.depth = -15;
            float width = page == Page.Draw ? Width : 620f;
            float scale = UiTheme.Scale(width, Height);
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.Translate(new Vector3((Screen.width - width * scale) * 0.5f, (Screen.height - Height * scale) * 0.5f, 0f)) * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            UiTheme.Panel(new Rect(0f, 0f, width, Height), 14f);
            GUI.enabled = !sending && !PicturePicker.IsOpen;
            if (page == Page.Draw)
            {
                DrawHead();
                if (page != Page.Draw)
                {
                    // Closed with its button: there is nothing to draw any more.
                    GUI.enabled = true;
                    GUI.matrix = before;
                    return;
                }
                DrawTools(new Rect(20f, 74f, 250f, 866f));
                DrawViews();
                DrawLayers(new Rect(870f, 474f, 810f, 466f));
                if (GUI.enabled)
                {
                    Mouse();
                }
            }
            else if (page == Page.Drafts)
            {
                DrawDrafts(width);
            }
            else
            {
                DrawLook();
            }
            GUI.enabled = true;
            GUI.matrix = before;
        }

        private void DrawHead()
        {
            GUI.Label(new Rect(20f, 16f, 480f, 30f), "Design: " + Items.Find(item).name, LifeUi.Title);
            GUI.Label(new Rect(20f, 44f, 840f, 24f), sending ? "On its way: " + Mathf.RoundToInt(PictureUpload.Part * 100f) + "%" : answer, LifeUi.ButtonFocusText);
            GUI.Label(new Rect(870f, 20f, 60f, 28f), "Name", LifeUi.Text);
            string typed = GUI.TextField(new Rect(925f, 18f, 260f, 30f), TextPaste.Field(NameField, title, PictureWorld.LongestName), PictureWorld.LongestName);
            changed |= typed != title;
            title = typed;
            bool on = GUI.enabled;
            GUI.enabled = on && canvas.CanUndo;
            if (GUI.Button(new Rect(1195f, 16f, 80f, 34f), "Undo", LifeUi.Button))
            {
                canvas.Undo();
            }
            GUI.enabled = on && canvas.CanRedo;
            if (GUI.Button(new Rect(1280f, 16f, 80f, 34f), "Redo", LifeUi.Button))
            {
                canvas.Redo();
            }
            GUI.enabled = on;
            if (GUI.Button(new Rect(1365f, 16f, 80f, 34f), "Save", LifeUi.Button))
            {
                Save();
            }
            if (GUI.Button(new Rect(1450f, 16f, 110f, 34f), "Finish it", LifeUi.ButtonFocus))
            {
                Finish();
            }
            if (GUI.Button(new Rect(1570f, 16f, 110f, 34f), "Close"))
            {
                Close();
            }
        }

        private void DrawLook()
        {
            GUI.Label(new Rect(20f, 16f, 500f, 30f), Items.Find(item).name, LifeUi.Title);
            Rect view = new Rect(30f, 70f, ClothStage.Wide, ClothStage.High);
            GUI.DrawTexture(view, stage.Picture, ScaleMode.StretchToFill, false);
            Turning(view);
            if (GUI.Button(new Rect(210f, 890f, 200f, 44f), "Close"))
            {
                Close();
            }
        }

        private void DrawDrafts(float width)
        {
            GUI.Label(new Rect(20f, 16f, 500f, 30f), "Designs that are not finished", LifeUi.Title);
            GUI.Label(new Rect(20f, 48f, width - 40f, 44f), "They are on this computer, with all their layers. Finished designs are here too: change one and finish it again to get a new design.", LifeUi.Small);
            Rect all = new Rect(20f, 100f, width - 40f, 780f);
            scroll = GUI.BeginScrollView(all, scroll, new Rect(0f, 0f, all.width - 24f, Mathf.Max(60f, drafts.Count * 52f)));
            ClothDraft.Head go = null;
            for (int i = 0; i < drafts.Count; i++)
            {
                ClothDraft.Head d = drafts[i];
                if (GUI.Button(new Rect(0f, i * 52f, 440f, 46f), d.name + "  (" + Items.Find(d.item).name.ToLowerInvariant() + ", " + d.at.ToString("d-M HH:mm") + ")", LifeUi.Button))
                {
                    go = d;
                }
                if (GUI.Button(new Rect(446f, i * 52f, 108f, 46f), throwing == d ? "Sure?" : "Throw away", throwing == d ? LifeUi.ButtonFocus : LifeUi.Button))
                {
                    if (throwing == d)
                    {
                        ClothDraft.Delete(d.file);
                        drafts.RemoveAt(i--);
                    }
                    throwing = throwing == d ? null : d;
                }
            }
            if (drafts.Count == 0)
            {
                GUI.Label(new Rect(0f, 0f, 500f, 50f), "There is nothing yet.", LifeUi.Text);
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(20f, 884f, 380f, 50f), answer, LifeUi.ButtonFocusText);
            if (GUI.Button(new Rect(410f, 890f, 190f, 44f), "Close"))
            {
                Close();
            }
            else if (go != null)
            {
                ClothCanvas drawing = ClothDraft.Load(go.file, out string what, out string name);
                if (drawing == null)
                {
                    answer = "This file is damaged.";
                    return;
                }
                Begin(what, drawing, name, go.file);
                changed = false;
            }
        }
    }
}
