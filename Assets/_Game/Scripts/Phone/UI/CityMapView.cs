using System.Collections.Generic;
using CityGame.Core;
using CityGame.Settings;
using CityGame.World.Island;
using CityGame.World.Roads;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// A window on the one map of the island: dragging, zooming towards the pointer (wheel, pinch, controller stick or buttons), following the player, the
    /// names that fit at this size, a route and marks. North is up. The phone, the car screens and the driver display each have their own.
    /// </summary>
    public sealed partial class CityMapView
    {
        public const float ClosestScale = 7f;
        private const float WheelZoom = 0.005f;
        private const float ButtonZoom = 1.6f;
        private const float GlideSpeed = 11f;
        private const float NumbersFrom = 3.6f;
        private const float DistrictsUntil = 0.9f;
        private const float DotStep = 2.6f;
        private const int MostNames = 96;

        private static readonly Color Line = new Color(0.16f, 0.55f, 1f);
        private static readonly Color LineEdge = new Color(1f, 1f, 1f, 0.95f);
        private static readonly float[] Parts = { 0.5f, 0.25f, 0.75f, 0.12f, 0.88f, 0.37f, 0.63f };

        private sealed class StreetName
        {
            public string name;
            public float length;
            public Vector2[] at;
        }

        private static List<StreetName> streets;
        private static readonly Dictionary<string, Vector2> Sizes = new Dictionary<string, Vector2>();
        private static GUIStyle sizesOf;

        private readonly Rect[] taken = new Rect[MostNames];
        private int takenCount;
        private float target;
        private float lastDraw;
        private Vector2 anchor;
        private Vector2 anchorWorld;
        private bool anchored;
        private float pinch;

        // The view that is being drawn.
        private PhoneUi ui;
        private Vector2 size;
        private Vector2 middle;

        public CityMapView(float unitsPerMetre)
        {
            Scale = target = unitsPerMetre;
        }

        public Vector2 Centre { get; private set; }

        /// <summary>Units per metre now; it glides to what was asked.</summary>
        public float Scale { get; private set; }

        /// <summary>The map stays on the player until it is dragged away.</summary>
        public bool Follow { get; set; } = true;

        /// <summary>The player with the map around it, for the "recentre" button.</summary>
        public void Recentre()
        {
            Follow = true;
            target = Mathf.Max(target, 1.4f);
        }

        public void LookAt(Vector2 at, float leastScale)
        {
            Follow = false;
            anchored = false;
            Centre = at;
            target = Mathf.Max(target, leastScale);
        }

        public void ZoomIn()
        {
            Zoom(ButtonZoom, null, default);
        }

        public void ZoomOut()
        {
            Zoom(1f / ButtonZoom, null, default);
        }

        private void Zoom(float by, Vector2? pointer, Rect view)
        {
            target *= by;
            anchored = pointer.HasValue && !Follow;
            if (anchored)
            {
                anchor = pointer.Value - view.center;
                anchorWorld = Centre + new Vector2(anchor.x, -anchor.y) / Scale;
            }
        }

        /// <summary>The world point under a point of the view.</summary>
        public Vector2 WorldAt(Rect view, Vector2 pointer)
        {
            Vector2 from = (pointer - view.center) / Scale;
            return new Vector2(Centre.x + from.x, Centre.y - from.y);
        }

        /// <summary>Call in every event, before <see cref="Draw"/>: moves and zooms. <paramref name="me"/> is what the map follows.
        /// Without <paramref name="use"/> it is only a picture.</summary>
        public void Handle(PhoneUi ui, Rect view, Vector2 me, bool use = true)
        {
            if (!use)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    Glide(view, me);
                }
                return;
            }
            Vector2 drag = ui.DragIn(view);
            if (drag != Vector2.zero)
            {
                Follow = false;
                anchored = false;
                Centre += new Vector2(-drag.x, drag.y) / Scale;
            }
            float wheel = ui.WheelIn(view);
            if (wheel != 0f)
            {
                Zoom(Mathf.Exp(-wheel * WheelZoom), ui.Pointer, view);
            }
            if (Event.current.type == EventType.Repaint)
            {
                Pinch(ui, view);
                Glide(view, me);
            }
        }

        /// <summary>Two fingers on a touch screen.</summary>
        private void Pinch(PhoneUi ui, Rect view)
        {
            Touchscreen touch = Touchscreen.current;
            if (touch == null || ui.Pointing || !ui.Interactive || !touch.touches[0].press.isPressed || !touch.touches[1].press.isPressed)
            {
                pinch = 0f;
                return;
            }
            float apart = Vector2.Distance(touch.touches[0].position.ReadValue(), touch.touches[1].position.ReadValue());
            if (pinch > 1f && apart > 1f)
            {
                Zoom(apart / pinch, view.center, view);
            }
            pinch = apart;
        }

        private void Glide(Rect view, Vector2 me)
        {
            float seconds = Mathf.Clamp(Time.unscaledTime - lastDraw, 0f, 0.25f);
            lastDraw = Time.unscaledTime;
            target = Mathf.Clamp(target, Mathf.Min(0.35f, view.width / PhoneMap.Bounds.width), ClosestScale);
            Scale = Mathf.Abs(Scale / target - 1f) < 0.004f ? target : Mathf.Lerp(Scale, target, 1f - Mathf.Exp(-GlideSpeed * seconds));
            if (Follow)
            {
                Centre = me;
                return;
            }
            if (anchored)
            {
                // What was under the pointer stays under it.
                Centre = anchorWorld - new Vector2(anchor.x, -anchor.y) / Scale;
                anchored = Scale != target;
            }
            Rect b = PhoneMap.Bounds;
            Centre = new Vector2(Mathf.Clamp(Centre.x, b.xMin, b.xMax), Mathf.Clamp(Centre.y, b.yMin, b.yMax));
        }

        // ---------------------------------------------------------------- drawing

        /// <summary>The map itself with the route. Marks and names go between this and <see cref="End"/>.</summary>
        public void Begin(PhoneUi ui, Rect view, bool warm, RouteNavigator route, Vector2 me)
        {
            this.ui = ui;
            size = view.size;
            middle = size * 0.5f;
            takenCount = 0;
            Color tint = ui.Theme.picture;
            Color sea = (warm ? MapColours.Warm : MapColours.Classic).water;
            GUI.BeginGroup(view);
            ui.Fill(new Rect(Vector2.zero, size), sea * tint, 4f);
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            PhoneMap.Draw(ui, size, middle, Centre, Scale, warm, tint);
            if (route != null && route.Active && !PhoneMap.InTestArea(me.y))
            {
                DrawRoute(route, me, LineEdge, 7f);
                DrawRoute(route, me, Line, 4.5f);
                Vector2 goal = Place(route.Route.points[route.Route.points.Count - 1]);
                Vector2 real = Place(route.Goal);
                if ((real - goal).sqrMagnitude > 100f)
                {
                    Dots(goal, real, Line, 3f, 8f);
                }
                Flag(real);
            }
        }

        public void End()
        {
            GUI.EndGroup();
        }

        /// <summary>No names here (in the coordinates of this view): something else is drawn over it.</summary>
        public void Reserve(Rect box)
        {
            if (Event.current.type == EventType.Repaint)
            {
                Take(box);
            }
        }

        /// <summary>No names over the arrow of the player.</summary>
        public void Reserve(Vector2 world)
        {
            Vector2 at = Place(world);
            Reserve(new Rect(at.x - 12f, at.y - 12f, 24f, 24f));
        }

        /// <summary>From the world to the group of this view.</summary>
        public Vector2 Place(Vector2 world)
        {
            return middle + new Vector2(world.x - Centre.x, Centre.y - world.y) * Scale;
        }

        public void Flag(Vector2 at)
        {
            ui.Fill(new Rect(at.x - 9f, at.y - 9f, 18f, 18f), Color.white, 9f);
            ui.Picture(new Rect(at.x - 7f, at.y - 7f, 14f, 14f), PhoneIcons.Get("flag"), ui.Theme.bad);
            Take(new Rect(at.x - 10f, at.y - 10f, 20f, 20f));
        }

        /// <summary>The arrow of the player. <paramref name="corner"/> is where this view's group starts in the picture that is drawn.</summary>
        public void Arrow(Vector2 world, float yaw, Vector2 corner, Color back, Color colour)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            Vector2 at = Place(world);
            if (at.x < -20f || at.y < -20f || at.x > size.x + 20f || at.y > size.y + 20f)
            {
                return;
            }
            Matrix4x4 previous = GUI.matrix;
            // The matrix works on the whole picture, not on this group: turn around the arrow's place there.
            Vector2 pivot = at + corner;
            GUI.matrix = previous * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, yaw), Vector3.one) * Matrix4x4.Translate(-pivot);
            ui.Fill(new Rect(at.x - 12f, at.y - 12f, 24f, 24f), back, 12f);
            ui.Picture(new Rect(at.x - 9.5f, at.y - 9.5f, 19f, 19f), PhoneIcons.Get("arrow"), colour);
            GUI.matrix = previous;
        }

        public void Mark(Vector2 world, string name, Color colour)
        {
            Vector2 at = Place(world);
            Dot(at, 4f, colour);
            Name(new Vector2(at.x, at.y + 13f), name, ui.Theme.text, true);
        }

        private void Dot(Vector2 at, float radius, Color colour)
        {
            ui.Fill(new Rect(at.x - radius - 2f, at.y - radius - 2f, 2f * radius + 4f, 2f * radius + 4f), ui.Theme.card, radius + 2f);
            ui.Fill(new Rect(at.x - radius, at.y - radius, 2f * radius, 2f * radius), colour, radius);
        }

        /// <summary>
        /// The names of what is in view, always in the same readable size: far away the best known places and the districts, closer the streets and all places,
        /// and close by the house numbers. A name that would cover another one is left out.
        /// </summary>
        public void Names()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            List<MapPlace> places = MapPlaces.Places;
            for (int i = 0; i < places.Count; i++)
            {
                Vector2 at = Place(places[i].at);
                if (!Near(at))
                {
                    continue;
                }
                if (Name(new Vector2(at.x, at.y + 13f), places[i].name, ui.Theme.text, false))
                {
                    Dot(at, 4f, ui.Theme.accent);
                }
                else if (Scale > 1.2f)
                {
                    Dot(at, 3f, ui.Theme.accent);
                }
            }
            if (Scale < DistrictsUntil)
            {
                DistrictArea[] districts = IslandData.Current.districts;
                for (int i = 0; i < districts.Length; i++)
                {
                    DistrictArea d = districts[i];
                    if ((d.maxX - d.minX) * Scale > 46f)
                    {
                        Name(Place(new Vector2((d.minX + d.maxX) * 0.5f, (d.minZ + d.maxZ) * 0.5f)), d.name, ui.Theme.text, false);
                    }
                }
            }
            streets = streets ?? FindStreets();
            for (int i = 0; i < streets.Count; i++)
            {
                StreetName s = streets[i];
                if (s.length * Scale < SizeOf(s.name).x * 0.8f)
                {
                    continue;
                }
                // Long streets get their name again further on, but never twice close together.
                int shown = 0;
                Vector2 last = default;
                for (int n = 0; n < s.at.Length && shown < 3; n++)
                {
                    Vector2 at = Place(s.at[n]);
                    if (Near(at) && (shown == 0 || (at - last).sqrMagnitude > 170f * 170f) && Name(at, s.name, ui.Theme.text, false))
                    {
                        shown++;
                        last = at;
                    }
                }
            }
            if (Scale > NumbersFrom)
            {
                IslandBuilding[] buildings = IslandData.Current.buildings;
                for (int i = 0; i < buildings.Length; i++)
                {
                    Vector2 at = Place(new Vector2(buildings[i].x, buildings[i].z));
                    if (Near(at))
                    {
                        Name(at, buildings[i].number, ui.Theme.text, false);
                    }
                }
            }
        }

        private bool Near(Vector2 at)
        {
            return at.x > 0f && at.y > 0f && at.x < size.x && at.y < size.y;
        }

        private static List<StreetName> FindStreets()
        {
            List<StreetName> found = new List<StreetName>();
            foreach (StreetLine s in IslandData.Current.streets)
            {
                StreetName name = new StreetName { name = s.name, at = new Vector2[Parts.Length] };
                for (int i = 0; i + 3 < s.points.Length; i += 2)
                {
                    name.length += Vector2.Distance(new Vector2(s.points[i], s.points[i + 1]), new Vector2(s.points[i + 2], s.points[i + 3]));
                }
                for (int i = 0; i < Parts.Length; i++)
                {
                    name.at[i] = MapPlaces.AlongLine(s.points, Parts[i]);
                }
                // Streets go before paths of the same length.
                name.length *= s.kind == "path" ? 0.6f : 1f;
                found.Add(name);
            }
            found.Sort((a, b) => b.length.CompareTo(a.length));
            return found;
        }

        private Vector2 SizeOf(string text)
        {
            if (sizesOf != ui.Theme.smallCentre)
            {
                sizesOf = ui.Theme.smallCentre;
                Sizes.Clear();
            }
            if (!Sizes.TryGetValue(text, out Vector2 found))
            {
                found = sizesOf.CalcSize(GuiText.Of(text));
                Sizes.Add(text, found);
            }
            return found;
        }

        /// <summary>A name with a soft edge in the colour of a card, so it can be read on roads, roofs and water. False when there is no room.</summary>
        private bool Name(Vector2 at, string text, Color colour, bool always)
        {
            if (string.IsNullOrEmpty(text) || Event.current.type != EventType.Repaint)
            {
                return false;
            }
            Vector2 room = SizeOf(text);
            Rect box = new Rect(at.x - room.x * 0.5f - 3f, at.y - 8f, room.x + 6f, 16f);
            if (!always)
            {
                // Something at the edge keeps its whole name.
                box.x = Mathf.Clamp(box.x, 2f, Mathf.Max(2f, size.x - box.width - 2f));
                if (takenCount >= MostNames || box.xMax < 0f || box.yMax < 0f || box.x > size.x || box.y > size.y)
                {
                    return false;
                }
                for (int i = 0; i < takenCount; i++)
                {
                    if (taken[i].Overlaps(box))
                    {
                        return false;
                    }
                }
            }
            Take(box);
            Color edge = ui.Theme.card;
            GUIStyle style = ui.Theme.smallCentre;
            Rect text1 = new Rect(box.x, box.y - 1f, box.width, 18f);
            // On the lowest quality two edges instead of four: every edge is a text more to draw.
            bool cheap = QualityTier.Current == GraphicsPreset.Low;
            ui.Label(new Rect(text1.x - 1f, text1.y - (cheap ? 1f : 0f), text1.width, text1.height), text, style, edge);
            ui.Label(new Rect(text1.x + 1f, text1.y + (cheap ? 1f : 0f), text1.width, text1.height), text, style, edge);
            if (!cheap)
            {
                ui.Label(new Rect(text1.x, text1.y - 1f, text1.width, text1.height), text, style, edge);
                ui.Label(new Rect(text1.x, text1.y + 1f, text1.width, text1.height), text, style, edge);
            }
            ui.Label(text1, text, style, colour);
            return true;
        }

        private void Take(Rect box)
        {
            if (takenCount < MostNames)
            {
                taken[takenCount++] = box;
            }
        }

        /// <summary>The rest of the route from the player on. Streets along the axes are one rectangle each, slanted ones a row of dots.</summary>
        private void DrawRoute(RouteNavigator route, Vector2 me, Color colour, float width)
        {
            Vector2 from = Place(route.OnRoute);
            Vector2 player = Place(me);
            if ((player - from).sqrMagnitude > 144f)
            {
                Dots(player, from, colour, width * 0.6f, 8f);
            }
            float half = width * 0.5f;
            for (int i = route.Leg + 1; i < route.Route.points.Count; i++)
            {
                Vector2 to = Place(route.Route.points[i]);
                Vector2 d = to - from;
                if (Mathf.Abs(d.x) < 1f || Mathf.Abs(d.y) < 1f)
                {
                    ui.Fill(Rect.MinMaxRect(Mathf.Min(from.x, to.x) - half, Mathf.Min(from.y, to.y) - half, Mathf.Max(from.x, to.x) + half, Mathf.Max(from.y, to.y) + half), colour, half);
                }
                else
                {
                    Dots(from, to, colour, width, DotStep);
                }
                from = to;
            }
        }

        /// <summary>A row of dots between two points; only the part inside the view is drawn.</summary>
        private void Dots(Vector2 from, Vector2 to, Color colour, float width, float step)
        {
            Vector2 d = to - from;
            float first = 0f;
            float last = 1f;
            if (!Clip(-d.x, from.x + 5f, ref first, ref last) || !Clip(d.x, size.x + 5f - from.x, ref first, ref last)
                || !Clip(-d.y, from.y + 5f, ref first, ref last) || !Clip(d.y, size.y + 5f - from.y, ref first, ref last))
            {
                return;
            }
            float length = d.magnitude;
            float half = width * 0.5f;
            // Counted from the start of the line, so that the dots stand still on the map while it moves.
            for (float at = Mathf.Ceil(first * length / step) * step; at <= last * length; at += step)
            {
                Vector2 p = from + d * (at / length);
                ui.Fill(new Rect(p.x - half, p.y - half, width, width), colour, half);
            }
        }

        private static bool Clip(float p, float q, ref float first, ref float last)
        {
            if (Mathf.Abs(p) < 0.0001f)
            {
                return q >= 0f;
            }
            float t = q / p;
            if (p < 0f)
            {
                first = Mathf.Max(first, t);
            }
            else
            {
                last = Mathf.Min(last, t);
            }
            return first <= last;
        }
    }
}
