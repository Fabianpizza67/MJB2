using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.UI;
using CityGame.Core;
using CityGame.Life;
using CityGame.Life.UI;
using CityGame.Phones.UI;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Papers.UI
{
    /// <summary>
    /// One contract on the screen: writing it, reading it, and signing it on the pad. What the buttons do is decided by the server; this only sends what
    /// was typed and drawn. Mouse and keyboard, or a controller (typing needs a keyboard).
    /// </summary>
    public sealed partial class PaperWindow : MonoBehaviour, IVisualOnly
    {
        private const float Width = 800f;
        private const float MostTall = 940f;
        private const float LeastHeight = 660f;
        private const string TitleField = "paper_title";
        private const string BodyField = "paper_body";

        private enum Press
        {
            Save, Offer, Discard, Sign, Refuse, Withdraw, Show, Close,

            // While the pad is open.
            Pad, Put, Clear, Last, For, Back
        }

        private static PaperWindow instance;

        private readonly List<Press> presses = new List<Press>();
        private readonly List<string> names = new List<string>();
        private readonly List<Texture2D> signatures = new List<Texture2D>();
        private readonly SignaturePad pad = new SignaturePad();

        private InputAction navigate;
        private InputAction submit;
        private InputAction back;
        private InputAction close;
        private PaperView view;
        private string title = string.Empty;
        private string text = string.Empty;
        private string letters = string.Empty;
        private int lettersOf = -1;
        private bool signing;
        private int signFor = -1;
        private int focus;
        private int sureOf = -1;
        private bool typing;
        private bool byStick;
        private float navReadyAt;
        private Vector2 scroll;

        public static bool IsOpen => instance != null && instance.view != null;

        /// <summary>For the tests: what is on the screen, or null.</summary>
        public static PaperView View => IsOpen ? instance.view : null;

        private bool Editing => view.Can(PaperCan.Edit);
        private bool OnlyDrawing => view.Can(PaperCan.Draw);
        private bool Changed => Editing && (title != view.title || text != view.text);

        public static void Ensure()
        {
            if (instance != null)
            {
                return;
            }
            GameObject go = new GameObject("PaperWindow");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PaperWindow>();
            instance.useGUILayout = false;
            InputActionAsset controls = VehicleControlsWindow.Controls;
            instance.navigate = controls.FindAction("Character/Navigate", true);
            instance.submit = controls.FindAction("Character/Submit", true);
            instance.back = controls.FindAction("Character/Back", true);
            instance.close = controls.FindAction("System/ReleaseCursor", true);
            PaperClient.Came += instance.OnCame;
            PaperClient.SignatureChanged += instance.OnSignature;
        }

        private void OnDestroy()
        {
            PaperClient.Came -= OnCame;
            PaperClient.SignatureChanged -= OnSignature;
            Shut();
            pad.Release();
        }

        // ---------------------------------------------------------------- what the server sends

        private void OnCame(PaperView next)
        {
            bool same = view != null && !OnlyDrawing && view.id == next.id;
            if (next.close)
            {
                if (same)
                {
                    Shut();
                }
                return;
            }
            if (!same)
            {
                if (next.open == PaperView.No || next.open == PaperView.FromSomebody && (UiFocus.IsOpen || PhoneFocus.Active))
                {
                    return;
                }
                Close();
                LifeWindow.Close();
                InventoryWindow.Close();
                PhoneController.Local?.SetOpen(false);
                if (UiFocus.IsOpen)
                {
                    return;
                }
                UiFocus.Open();
                navigate.Enable();
                submit.Enable();
                back.Enable();
                close.Enable();
                scroll = Vector2.zero;
                presses.Clear();
            }
            // What is being typed stays when only something else of the draft changed.
            bool keep = same && Changed && next.Can(PaperCan.Edit);
            view = next;
            if (!keep)
            {
                title = next.title;
                text = next.text;
            }
            signing = OnlyDrawing || signing && same && next.Can(PaperCan.Sign);
            if (!signing || !same)
            {
                pad.Clear();
                signFor = -1;
            }
            MakeSignatures();
            MakeButtons();
        }

        private void OnSignature()
        {
            if (view != null && OnlyDrawing)
            {
                Shut();
            }
            else if (view != null)
            {
                MakeButtons();
            }
        }

        /// <summary>Closes it. What was typed goes to the server first.</summary>
        public static void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            if (instance.Changed && LifeNet.Instance != null)
            {
                LifeNet.Instance.AskPaper(PaperAsk.Save, instance.Request());
            }
            instance.Shut();
        }

        private void Shut()
        {
            if (view == null)
            {
                return;
            }
            view = null;
            signing = false;
            pad.Clear();
            FreeSignatures();
            GUIUtility.keyboardControl = 0;
            UiFocus.Close();
        }

        private void FreeSignatures()
        {
            for (int i = 0; i < signatures.Count; i++)
            {
                if (signatures[i] != null)
                {
                    Destroy(signatures[i]);
                }
            }
            signatures.Clear();
        }

        private void MakeSignatures()
        {
            FreeSignatures();
            for (int i = 0; i < view.strokes.Length; i++)
            {
                signatures.Add(CardSignature.FromStrokes(view.strokes[i], 480, 120));
            }
            textTall = -1f;
        }

        // ---------------------------------------------------------------- the buttons

        private void MakeButtons()
        {
            int had = focus < presses.Count ? (int)presses[focus] : -1;
            presses.Clear();
            names.Clear();
            sureOf = -1;
            if (signing)
            {
                Add(Press.Pad, string.Empty);
                Add(Press.Put, OnlyDrawing ? "This is my signature" : "Sign the contract");
                Add(Press.Clear, "Start again");
                if (CharacterSignatures.Own.Length > 0)
                {
                    Add(Press.Last, "Use my last signature");
                }
                if (view.companies.Length > 0)
                {
                    Add(Press.For, "I sign for: " + (signFor < 0 ? "myself" : view.companyNames[signFor]));
                }
                Add(OnlyDrawing ? Press.Close : Press.Back, OnlyDrawing ? "Close" : "Back");
            }
            else
            {
                AddIf(PaperCan.Edit, Press.Save, "Save");
                AddIf(PaperCan.Sign, Press.Sign, "Sign...");
                AddIf(PaperCan.Refuse, Press.Refuse, "I do not sign this");
                AddIf(PaperCan.Offer, Press.Offer, Editing ? "Let somebody sign" : "One more signer");
                AddIf(PaperCan.Withdraw, Press.Withdraw, "Take it back");
                AddIf(PaperCan.Show, Press.Show, "Show it to somebody");
                AddIf(PaperCan.Discard, Press.Discard, "Throw it away");
                Add(Press.Close, "Close");
            }
            focus = Mathf.Max(0, presses.IndexOf((Press)had));
        }

        private void AddIf(PaperCan can, Press press, string name)
        {
            if (view.Can(can))
            {
                Add(press, name);
            }
        }

        private void Add(Press press, string name)
        {
            presses.Add(press);
            names.Add(name);
        }

        private PaperRequest Request()
        {
            return new PaperRequest { id = view.id, version = view.version, title = title, text = text, company = signFor < 0 ? 0 : view.companies[signFor] };
        }

        /// <summary>For the tests: draws these lines on the pad.</summary>
        public static void DrawForTest(string strokes)
        {
            instance.pad.Set(strokes);
        }

        /// <summary>For the tests: types over what is there.</summary>
        public static void TypeForTest(string title, string text)
        {
            instance.title = title;
            instance.text = text;
        }

        /// <summary>For the tests: presses the button with this in its name, also when it asks to be sure.</summary>
        public static bool PressText(string name)
        {
            int at = IsOpen ? instance.names.FindIndex(n => n.Contains(name)) : -1;
            if (at >= 0)
            {
                instance.sureOf = at;
                instance.Do(at);
            }
            return at >= 0;
        }

        private void Do(int at)
        {
            LifeNet net = LifeNet.Instance;
            Press press = presses[at];
            focus = at;
            bool sure = press == Press.Discard || press == Press.Withdraw || press == Press.Refuse;
            if (sure && sureOf != at)
            {
                sureOf = at;
                return;
            }
            sureOf = -1;
            switch (press)
            {
                case Press.Save:
                case Press.Offer:
                    net.AskPaper(press == Press.Save ? PaperAsk.Save : PaperAsk.Offer, Request());
                    if (Editing && !(press == Press.Offer && LifeClient.Waiting && !Changed))
                    {
                        view.title = title;
                        view.text = text;
                    }
                    break;
                case Press.Discard: net.AskPaper(PaperAsk.Discard, Request()); break;
                case Press.Refuse: net.AskPaper(PaperAsk.Refuse, Request()); break;
                case Press.Withdraw: net.AskPaper(PaperAsk.Withdraw, Request()); break;
                case Press.Show: net.AskPaper(PaperAsk.Show, Request()); break;
                case Press.Sign:
                    signing = true;
                    MakeButtons();
                    focus = 0;
                    break;
                case Press.Back:
                    signing = false;
                    pad.Clear();
                    MakeButtons();
                    break;
                case Press.Clear: pad.Clear(); break;
                case Press.Last: pad.Set(CharacterSignatures.Own); break;
                case Press.For:
                    signFor = signFor + 1 >= view.companies.Length ? -1 : signFor + 1;
                    MakeButtons();
                    break;
                case Press.Put: Put(net); break;
                case Press.Close: Close(); break;
            }
        }

        private void Put(LifeNet net)
        {
            PaperRequest request = Request();
            request.strokes = pad.Pack();
            string no = Strokes.Problem(request.strokes);
            if (no != null)
            {
                GameMessages.Show(no);
                return;
            }
            net.AskPaper(OnlyDrawing ? PaperAsk.Signature : PaperAsk.Sign, request);
        }

        // ---------------------------------------------------------------- keys and controller

        private void Update()
        {
            if (view == null)
            {
                return;
            }
            bool onPad = signing && presses[focus] == Press.Pad;
            bool shut = close.WasPressedThisFrame();
            if (LifeNet.Instance == null || Health.PlayerHealth.LocalCollapsed || shut || back.WasPressedThisFrame() && !(onPad && byStick))
            {
                Close();
                return;
            }
            if (typing)
            {
                return;
            }
            Vector2 move = navigate.ReadValue<Vector2>();
            if (onPad)
            {
                bool down = submit.IsPressed();
                byStick |= move.sqrMagnitude > 0.04f || down;
                if (byStick)
                {
                    pad.Move(move, down, Time.unscaledDeltaTime);
                }
                if (back.WasPressedThisFrame())
                {
                    byStick = false;
                    focus = 1;
                }
                return;
            }
            byStick = false;
            if (move.sqrMagnitude < 0.25f)
            {
                navReadyAt = 0f;
            }
            else if (Mathf.Abs(move.y) > Mathf.Abs(move.x) && !Editing && !signing)
            {
                scroll.y -= move.y * 700f * Time.unscaledDeltaTime;
            }
            else if (Time.unscaledTime >= navReadyAt)
            {
                navReadyAt = Time.unscaledTime + 0.2f;
                float along = Mathf.Abs(move.x) >= Mathf.Abs(move.y) ? move.x : -move.y;
                focus = (focus + (along > 0f ? 1 : -1) + presses.Count) % presses.Count;
                sureOf = -1;
            }
            if (submit.WasPressedThisFrame())
            {
                Do(focus);
            }
        }
    }
}
