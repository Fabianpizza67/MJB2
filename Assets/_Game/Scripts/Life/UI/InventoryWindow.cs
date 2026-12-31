using CityGame.Characters;
using CityGame.Core;
using CityGame.Homes;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Life.UI
{
    /// <summary>
    /// Everything the player carries. Drag with the mouse (half a stack with the right button), or choose a place with the arrows or the d-pad and then
    /// a button. The ID card and the keys have their own line: they take no place.
    /// </summary>
    public sealed class InventoryWindow : MonoBehaviour, IVisualOnly
    {
        private const float Size = 74f;
        private const float Gap = 8f;
        private const int Columns = 6;
        private const float Side = 24f;
        private const float Width = Columns * Size + (Columns - 1) * Gap + 2f * Side;
        private const float ButtonTall = 34f;

        private static readonly string[] Names = { "Use", "Move", "Drop one", "Drop all", "Give", "Destroy", "Take off backpack", "Hands up / down", "People near me", "Close" };

        private static InventoryWindow instance;

        private InputAction navigate;
        private InputAction submit;
        private InputAction back;
        private InputAction close;
        private InputAction toggle;
        private int openedOn;
        private int focus;
        private int chosen = -1;
        private int moving = -1;
        private int dragging = -1;
        private bool half;
        private bool sure;
        private float navReadyAt;
        private string papers;
        private int papersFor = -1;

        public static bool IsOpen => instance != null && instance.enabled;

        public static void Open()
        {
            if (IsOpen || UiFocus.IsOpen || LifeNet.Instance == null)
            {
                return;
            }
            if (instance == null)
            {
                GameObject go = new GameObject("InventoryWindow");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<InventoryWindow>();
                instance.useGUILayout = false;
                InputActionAsset controls = VehicleControlsWindow.Controls;
                instance.navigate = controls.FindAction("Character/Navigate", true);
                instance.submit = controls.FindAction("Character/Submit", true);
                instance.back = controls.FindAction("Character/Back", true);
                instance.close = controls.FindAction("System/ReleaseCursor", true);
                instance.toggle = controls.FindAction("Player/Inventory", true);
            }
            instance.navigate.Enable();
            instance.submit.Enable();
            instance.back.Enable();
            instance.close.Enable();
            instance.enabled = true;
            instance.openedOn = Time.frameCount;
            instance.moving = -1;
            instance.dragging = -1;
            instance.sure = false;
            instance.papersFor = -1;
            UiFocus.Open();
        }

        public static void Close()
        {
            if (IsOpen)
            {
                instance.enabled = false;
                UiFocus.Close();
            }
        }

        private void OnDestroy()
        {
            Close();
        }

        private void Update()
        {
            if (LifeNet.Instance == null || Health.PlayerHealth.LocalCollapsed || close.WasPressedThisFrame() || back.WasPressedThisFrame()
                || toggle.WasPressedThisFrame() && Time.frameCount != openedOn)
            {
                Close();
                return;
            }
            Vector2 move = navigate.ReadValue<Vector2>();
            if (move.sqrMagnitude < 0.25f)
            {
                navReadyAt = 0f;
            }
            else if (Time.unscaledTime >= navReadyAt)
            {
                navReadyAt = Time.unscaledTime + 0.18f;
                Navigate(Mathf.Abs(move.x) > Mathf.Abs(move.y) ? new Vector2Int(move.x > 0f ? 1 : -1, 0) : new Vector2Int(0, move.y > 0f ? -1 : 1));
            }
            if (submit.WasPressedThisFrame())
            {
                Choose(focus);
            }
        }

        /// <summary>Places first, in rows of six, then the buttons, two next to each other.</summary>
        private void Navigate(Vector2Int step)
        {
            int slots = LifeClient.Size;
            if (focus < slots)
            {
                int row = focus / Columns + step.y;
                int column = Mathf.Clamp(focus % Columns + step.x, 0, Columns - 1);
                focus = row < 0 ? focus : row >= slots / Columns ? slots + (column < Columns / 2 ? 0 : 1) : row * Columns + column;
                return;
            }
            int button = focus - slots;
            button = step.x != 0 ? button ^ 1 : button + step.y * 2;
            focus = button < 0 ? slots - Columns + (focus - slots) * 3 : slots + Mathf.Min(button, Names.Length - 1);
        }

        private void Choose(int what)
        {
            int slots = LifeClient.Size;
            focus = what;
            if (what >= slots)
            {
                Press(what - slots);
                return;
            }
            sure = false;
            if (moving >= 0)
            {
                Move(moving, what, LifeClient.CountAt(moving));
                moving = -1;
            }
            chosen = what;
        }

        private static void Move(int from, int to, int number)
        {
            if (from != to && LifeClient.ItemAt(from) != null)
            {
                LifeNet.Instance.Ask(LifeAsk.Move, from, to, number);
            }
        }

        private void Press(int button)
        {
            LifeNet net = LifeNet.Instance;
            ItemDef def = LifeClient.ItemAt(chosen);
            int count = LifeClient.CountAt(chosen);
            bool destroy = button == 5 && def != null && !sure;
            switch (button)
            {
                case 0:
                    if (def != null && def.Holdable && !def.Eatable)
                    {
                        net.Ask(LifeAsk.Hold, chosen);
                    }
                    else if (def != null)
                    {
                        if (def.Eatable)
                        {
                            LifeSounds.Play(def.use == "drink" ? "sip" : "bite", 0.5f);
                        }
                        net.Ask(LifeAsk.Use, chosen);
                    }
                    break;
                case 1: moving = def != null ? chosen : -1; break;
                case 2:
                case 3:
                    if (def != null)
                    {
                        net.Ask(LifeAsk.Drop, chosen, button == 2 ? 1 : count);
                    }
                    break;
                case 4:
                    if (def != null)
                    {
                        net.Ask(LifeAsk.Give, chosen, 1);
                    }
                    break;
                case 5:
                    if (def != null && sure)
                    {
                        net.Ask(LifeAsk.Destroy, chosen, count);
                    }
                    break;
                case 6: net.Ask(LifeAsk.TakeOff); break;
                case 7: net.Ask(LifeAsk.HandsUp); break;
                case 8:
                    Close();
                    net.OpenPage("person");
                    break;
                default: Close(); break;
            }
            sure = destroy;
        }

        private void OnGUI()
        {
            LifeUi.Prepare();
            Matrix4x4 before = GUI.matrix;
            bool bag = LifeClient.Pack.backpack;
            float tall = 330f + (bag ? 2f * (Size + Gap) + 30f : 0f) + (Names.Length + 1) / 2 * (ButtonTall + 6f) - 60f;
            float scale = UiTheme.Scale(Width, tall);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Rect place = new Rect((Screen.width / scale - Width) * 0.5f, (Screen.height / scale - tall) * 0.5f, Width, tall);
            UiTheme.Panel(place, 14f);
            float x = place.x + Side;
            float y = place.y + 14f;
            GUI.Label(new Rect(x, y, Width, 30f), "Your things", LifeUi.Title);
            y += 38f;
            GUI.Label(new Rect(x, y, Width, 20f), "Pockets", LifeUi.Small);
            y += 22f;
            for (int i = 0; i < LifeClient.Size; i++)
            {
                if (i == Pack.Pockets)
                {
                    y += Size + Gap;
                    GUI.Label(new Rect(x, y, Width, 20f), "Backpack", LifeUi.Small);
                    y += 22f;
                }
                int row = i < Pack.Pockets ? 0 : (i - Pack.Pockets) / Columns;
                DrawSlot(i, new Rect(x + i % Columns * (Size + Gap), y + row * (Size + Gap), Size, Size));
            }
            y += (bag ? 2f : 1f) * (Size + Gap) + 4f;
            ItemDef def = LifeClient.ItemAt(chosen);
            string about = moving >= 0 ? "Choose the place to move it to." : sure ? "This cannot be undone. Press Destroy again." : def != null ? NameOf(def) : "Choose something, or drag it to another place.";
            GUI.Label(new Rect(x, y, Width - 2f * Side, 24f), about, LifeUi.ButtonFocusText);
            y += 28f;
            GUI.Label(new Rect(x, y, Width - 2f * Side, 42f), Papers(), LifeUi.Small);
            y += 44f;
            float half2 = (Width - 2f * Side - 8f) * 0.5f;
            int pressed = -1;
            for (int i = 0; i < Names.Length; i++)
            {
                Rect r = new Rect(x + (i & 1) * (half2 + 8f), y + i / 2 * (ButtonTall + 6f), half2, ButtonTall);
                if (GUI.Button(r, Names[i], focus == LifeClient.Size + i ? UiTheme.Focus : GUI.skin.button))
                {
                    pressed = i;
                }
            }
            DrawDragged();
            if (Event.current.type == EventType.MouseUp && dragging >= 0)
            {
                // Let go outside the window: on the ground with it.
                if (!place.Contains(Event.current.mousePosition))
                {
                    LifeNet.Instance.Ask(LifeAsk.Drop, dragging, Part(dragging));
                }
                dragging = -1;
            }
            GUI.matrix = before;
            if (pressed >= 0)
            {
                Choose(LifeClient.Size + pressed);
            }
        }

        private int Part(int slot)
        {
            int n = LifeClient.CountAt(slot);
            return half ? Mathf.Max(1, n / 2) : n;
        }

        private void DrawSlot(int i, Rect rect)
        {
            Event e = Event.current;
            bool over = rect.Contains(e.mousePosition);
            if (e.type == EventType.Repaint)
            {
                LifeUi.ItemSlot(rect, dragging == i && !half ? null : LifeClient.ItemAt(i), LifeClient.CountAt(i), i < Pack.Pockets ? LifeUi.Number(i + 1) : null, i == chosen || i == moving,
                    over || focus == i);
            }
            else if (e.type == EventType.MouseDown && over)
            {
                half = e.button == 1;
                Choose(i);
                dragging = LifeClient.ItemAt(i) != null ? i : -1;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && over && dragging >= 0)
            {
                Move(dragging, i, Part(dragging));
                chosen = i;
                dragging = -1;
                e.Use();
            }
        }

        private void DrawDragged()
        {
            ItemDef def = LifeClient.ItemAt(dragging);
            if (def != null && Event.current.type == EventType.Repaint)
            {
                Vector2 at = Event.current.mousePosition;
                LifeUi.Icon(new Rect(at.x - 26f, at.y - 26f, 52f, 52f), def.icon, LifeUi.ColourOf(def));
            }
        }

        private string nameOf;
        private int nameOfMark;
        private string goodFor;
        private string goodForItem;
        private int goodForHours;

        /// <summary>Contracts have a number, and food says how long it is still good.</summary>
        private string NameOf(ItemDef def)
        {
            int mark = LifeClient.MarkAt(chosen);
            if (def.keeps > 0f && mark > 0)
            {
                int hours = (mark - Marks.Minute(System.DateTime.UtcNow)) / 60;
                if (goodFor == null || goodForHours != hours || goodForItem != def.id)
                {
                    goodForHours = hours;
                    goodForItem = def.id;
                    goodFor = def.name + ". " + (hours >= 48 ? "Good for " + hours / 24 + " days." : hours >= 1 ? "Good for " + hours + (hours == 1 ? " hour." : " hours.") : "Goes off within the hour.");
                }
                return goodFor;
            }
            if (def.clothes != null)
            {
                if (goodFor == null || goodForHours != mark || goodForItem != def.id)
                {
                    goodForHours = mark;
                    goodForItem = def.id;
                    goodFor = def.name + " (" + CityGame.Characters.ClothesMark.StateName(mark) + ").";
                }
                return goodFor;
            }
            if (CityGame.Crime.Weapons.IsGun(def.id))
            {
                if (goodFor == null || goodForHours != mark || goodForItem != def.id)
                {
                    goodForHours = mark;
                    goodForItem = def.id;
                    goodFor = def.name + ". Rounds in it: " + mark + ".";
                }
                return goodFor;
            }
            if (def.use != "read")
            {
                return def.name;
            }
            if (nameOf == null || nameOfMark != mark)
            {
                nameOfMark = mark;
                nameOf = def.name + " no. " + mark + ". Use: read it.";
            }
            return nameOf;
        }

        private static bool CardInPack()
        {
            for (int i = 0; i < LifeClient.Size; i++)
            {
                if (LifeClient.ItemAt(i)?.id == Items.IdCard)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The keys, which were there before the pockets and take no place, and an ID card that has none.</summary>
        private string Papers()
        {
            int version = HomeClient.Version * 4096 + LifeClient.Version % 4096;
            if (papersFor != version)
            {
                papersFor = version;
                PlayerCharacter person = PlayerCharacter.Local;
                bool card = person != null && person.Own.HasValidCard;
                papers = (card && !CardInPack() ? "ID card: in your wallet, because every place is full.\n" : card ? string.Empty : "You have no ID card. The town hall makes one.\n") + "House keys: " + HomeClient.Keys.Length
                    + " (" + InputLabels.Key("Player/HomeKeys") + " shows them). Car keys are on your key ring.";
            }
            return papers;
        }
    }
}
