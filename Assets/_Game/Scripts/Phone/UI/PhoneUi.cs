using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The phone's own small set of controls on top of IMGUI: every button is registered while drawing, so a controller can move from one
    /// to the next, and lists scroll by wheel, dragging or the controller. Nothing here allocates while drawing.
    /// All rectangles are in phone units. This file: the frame, the controller and the lists; the controls are in PhoneUi.Controls.cs.
    /// </summary>
    public sealed partial class PhoneUi
    {
        private const int MaxTargets = 256;
        private const float DragDistance = 7f;
        private const float WheelStep = 22f;
        private const float SamePlace = 0.5f;

        private struct Target
        {
            public Rect rect;
            public bool scrolls;
        }

        private readonly Target[] targets = new Target[MaxTargets];
        private int targetCount;
        private int shownCount;
        private Rect selected;
        private bool selectedScrolls;
        private bool controller;
        private bool confirm;
        private bool pointing;
        private bool pointerClick;

        private Vector2 origin;
        private Rect clip;
        private Rect screen;
        private Vector2 mouse;
        private Vector2 pressedAt;
        private bool pressed;
        private bool dragging;
        private bool clicked;
        private bool inScroll;
        private bool modalOpen;
        private bool drawingModal;
        private float scrollBy;
        private bool fieldFocused;
        private Rect scrollView;

        /// <summary>The phone has the mouse (or the controller); otherwise it is only shown.</summary>
        public bool Interactive { get; private set; }

        /// <summary>A text field has the keyboard.</summary>
        public bool Typing { get; private set; }

        public bool UsesController => controller;

        /// <summary>Used by looking at it (a screen in a car): one point and a click, no mouse events and no real keyboard.</summary>
        public bool Pointing => pointing;

        public PhoneTheme Theme { get; private set; }

        /// <summary>This one draws a screen in a car, which has its own look.</summary>
        public bool CarScreen { get; set; }

        /// <summary>This one draws the dials of a car, which are dark by day as well.</summary>
        public bool Dials { get; set; }

        /// <summary>The controls of the last picture and where they are, in screen units. For the tests.</summary>
        public int TargetCount => shownCount;

        public Rect TargetAt(int index)
        {
            return targets[index].rect;
        }

        /// <summary>Where the last click was, in screen units (for tapping a point on a map).</summary>
        public Vector2 Pointer => controller ? selected.center : mouse;

        // ---------------------------------------------------------------- frame

        public void Begin(Rect screenRect, bool interactive)
        {
            Theme = CarScreen || Dials ? PhoneTheme.OfCar(Vehicles.Screens.CarScreenPrefs.Warm, Dials) : PhoneTheme.Current;
            screen = screenRect;
            origin = Vector2.zero;
            clip = screenRect;
            inScroll = false;
            drawingModal = false;
            modalOpen = editKey != null;
            if (Interactive != interactive)
            {
                StopTyping();
                pressed = false;
            }
            Interactive = interactive;
            Event e = Event.current;
            mouse = e.mousePosition;
            pointing = false;
            clicked = false;
            fieldFocused = false;
            if (e.type == EventType.Repaint)
            {
                targetCount = 0;
            }
            if (!interactive)
            {
                return;
            }
            if (editKey != null && e.type == EventType.KeyDown)
            {
                EditKey(e);
            }
            switch (e.type)
            {
                case EventType.MouseDown:
                    controller = false;
                    pressed = screen.Contains(mouse);
                    dragging = false;
                    pressedAt = mouse;
                    GUIUtility.keyboardControl = 0;
                    break;
                case EventType.MouseDrag:
                    if (pressed && (dragging || (mouse - pressedAt).sqrMagnitude > DragDistance * DragDistance))
                    {
                        dragging = true;
                        scrollBy -= e.delta.y;
                        dragged = e.delta;
                    }
                    break;
                case EventType.MouseUp:
                    clicked = pressed && !dragging;
                    pressed = false;
                    break;
                case EventType.ScrollWheel:
                    if (screen.Contains(mouse))
                    {
                        scrollBy += e.delta.y * WheelStep;
                    }
                    break;
            }
        }

        /// <summary>
        /// A frame for a screen that is drawn into a texture and used by looking at it. Everything happens in the repaint: where the look
        /// hits, whether the button is held since <paramref name="downAt"/>, a finished click, and how far a hold or the wheel moved.
        /// </summary>
        public void BeginPointed(Rect screenRect, bool inside, Vector2 at, bool held, Vector2 downAt, bool click, Vector2 drag, float wheel)
        {
            Begin(screenRect, inside);
            pointing = true;
            controller = false;
            mouse = at;
            pressed = held;
            pressedAt = downAt;
            dragging = held && drag != Vector2.zero;
            dragged = drag;
            pointerClick = inside && click;
            scrollBy = inside ? wheel - drag.y : 0f;
        }

        private Vector2 dragged;

        /// <summary>Mouse movement of this drag event when it started inside the rectangle (for the map).</summary>
        public Vector2 DragIn(Rect rect)
        {
            Vector2 drag = rect.Contains(pressedAt) ? dragged : Vector2.zero;
            if (drag != Vector2.zero)
            {
                dragged = Vector2.zero;
                scrollBy = 0f;
            }
            return drag;
        }

        /// <summary>The wheel or the controller's stick over the rectangle, when nothing used it yet (for zooming a map). Down is more.</summary>
        public float WheelIn(Rect rect)
        {
            bool mine = Interactive && !(modalOpen && !drawingModal) && scrollBy != 0f && (controller ? rect.Contains(selected.center) : rect.Contains(mouse));
            float wheel = mine ? scrollBy : 0f;
            scrollBy = mine ? 0f : scrollBy;
            return wheel;
        }

        public void End()
        {
            Event e = Event.current;
            // Another window (or a page that was just left) can leave the keyboard on one of its own controls: only fields drawn now count.
            Typing = Interactive && !pointing && GUIUtility.keyboardControl != 0 && fieldFocused;
            dragged = Vector2.zero;
            if (e.type == EventType.Repaint)
            {
                confirm = false;
                pointerClick = false;
                scrollBy = 0f;
                shownCount = targetCount;
                if (editClosing)
                {
                    // The page with the field is gone.
                    EditDone();
                }
                if (controller && Interactive)
                {
                    KeepSelection();
                }
            }
            else if (Interactive && e.isMouse && screen.Contains(mouse))
            {
                e.Use();
            }
        }

        public void StopTyping()
        {
            GUIUtility.keyboardControl = 0;
            Typing = false;
        }

        // ---------------------------------------------------------------- controller

        /// <summary>Moves the selection to the closest control in a direction (y up).</summary>
        public void Navigate(Vector2 direction)
        {
            StopTyping();
            if (!controller)
            {
                controller = true;
                KeepSelection();
                return;
            }
            direction.y = -direction.y;
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < shownCount; i++)
            {
                Vector2 to = targets[i].rect.center - selected.center;
                float along = Vector2.Dot(to, direction);
                float cost = along + 2.5f * (to - direction * along).magnitude;
                if (along >= 2f && cost < bestCost)
                {
                    bestCost = cost;
                    best = i;
                }
            }
            if (best >= 0)
            {
                Select(best);
            }
        }

        public void Confirm()
        {
            if (!controller)
            {
                controller = true;
                KeepSelection();
                return;
            }
            confirm = true;
        }

        public void Scroll(float amount)
        {
            scrollBy += amount;
        }

        private void Select(int index)
        {
            selected = targets[index].rect;
            selectedScrolls = targets[index].scrolls;
            if (!selectedScrolls)
            {
                return;
            }
            if (selected.yMin < scrollView.yMin)
            {
                scrollBy += selected.yMin - scrollView.yMin - 8f;
            }
            else if (selected.yMax > scrollView.yMax)
            {
                scrollBy += selected.yMax - scrollView.yMax + 8f;
            }
        }

        /// <summary>When the page changed under the selection: take the control closest to where it was.</summary>
        private void KeepSelection()
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < shownCount; i++)
            {
                float distance = (targets[i].rect.center - selected.center).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            if (best >= 0 && bestDistance >= SamePlace)
            {
                Select(best);
            }
        }

        // ---------------------------------------------------------------- lists

        /// <summary>From here on only the controls drawn next can be used (the on-screen keyboard, a call).</summary>
        public void BeginModal()
        {
            modalOpen = true;
            drawingModal = true;
            if (Event.current.type == EventType.Repaint)
            {
                targetCount = 0;
            }
        }

        /// <summary>Starts a scrolling list: draw rows from y 0 in the list's own coordinates. Returns the new scroll position.</summary>
        public float BeginList(Rect view, float scroll, float contentHeight)
        {
            bool mine = Interactive && !(modalOpen && !drawingModal) && (controller || view.Contains(mouse));
            float most = Mathf.Max(0f, contentHeight - view.height);
            if (mine && scrollBy != 0f)
            {
                float wanted = Mathf.Clamp(scroll + scrollBy, 0f, most);
                if (selectedScrolls)
                {
                    selected.y -= wanted - scroll;
                }
                scroll = wanted;
                scrollBy = 0f;
            }
            scroll = Mathf.Clamp(scroll, 0f, most);
            GUI.BeginGroup(view);
            GUI.BeginGroup(new Rect(0f, -scroll, view.width, Mathf.Max(contentHeight, view.height)));
            origin = view.position - new Vector2(0f, scroll);
            clip = view;
            scrollView = view;
            inScroll = true;
            if (most > 0f)
            {
                float size = Mathf.Max(24f, view.height * view.height / contentHeight);
                Fill(new Rect(view.width - 4f, scroll + (view.height - size) * scroll / most, 3f, size), Theme.faint, 1.5f);
            }
            return scroll;
        }

        /// <summary>Whether a row is worth drawing: on the screen, or just outside so the controller can reach it.</summary>
        public bool Near(float y, float height)
        {
            float at = y + origin.y;
            return at + height > scrollView.yMin - 90f && at < scrollView.yMax + 90f;
        }

        public void EndList()
        {
            GUI.EndGroup();
            GUI.EndGroup();
            origin = Vector2.zero;
            clip = screen;
            inScroll = false;
        }
    }
}
