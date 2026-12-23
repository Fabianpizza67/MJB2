using System.Collections;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The map from above: drag to move, buttons to zoom, you as an arrow, named places and your own cars that have a tracker. The car
    /// places are asked from the server every few seconds, only while this page is on the screen.
    /// </summary>
    public sealed class MapsPage : PhonePage
    {
        private const float CarSeconds = 3f;
        private const float MapHeight = 330f;

        private static readonly float[] Zooms = { 1f, 2f, 3.5f, 6f };

        private int area;
        private int zoom = 1;
        private Vector2 centre;
        private bool follow = true;
        private Texture picture;
        private bool making;
        private float nextCars;
        private PhoneCarsView cars;
        private string[] carNames = new string[0];
        private string carNote = string.Empty;
        private float scroll;
        private const float RowHeight = 29f;

        public override string Title => "Maps";

        public override void Opened()
        {
            base.Opened();
            nextCars = 0f;
            follow = true;
            if (TryMe(out Vector3 me, out _))
            {
                area = PhoneMap.AreaOf(me.x, me.z);
            }
            picture = null;
        }

        private static bool TryMe(out Vector3 position, out float yaw)
        {
            Transform eye = Camera.main != null ? Camera.main.transform : null;
            position = eye != null ? eye.position : Vector3.zero;
            yaw = eye != null ? eye.eulerAngles.y : 0f;
            return eye != null && PlayerInteractor.Local != null;
        }

        /// <summary>Making the picture can render a camera, which is not allowed while drawing the GUI.</summary>
        private IEnumerator MakePicture(int wanted)
        {
            yield return null;
            Texture made = PhoneMap.Get(wanted, true);
            if (wanted == area)
            {
                picture = made;
            }
            making = false;
        }

        public override void Draw(Rect view)
        {
            if (picture == null && !making && Phone.isActiveAndEnabled)
            {
                making = true;
                Phone.StartCoroutine(MakePicture(area));
            }
            if (Time.unscaledTime >= nextCars)
            {
                nextCars = Time.unscaledTime + CarSeconds;
                PhoneClient.Ask(PhoneOp.Cars);
            }
            if (cars != PhoneClient.Cars)
            {
                BuildCars();
            }
            float width = view.width - 2f * Pad;
            for (int i = 0; i < PhoneMap.Count; i++)
            {
                // Rows of three.
                if (Ui.Button(new Rect(Pad + i % 3 * width / 3f + 2f, view.y + i / 3 * RowHeight, width / 3f - 4f, RowHeight - 3f), PhoneMap.Names[i], i == area) && i != area)
                {
                    Show(i);
                }
            }
            Rect map = new Rect(Pad, view.y + (PhoneMap.Count + 2) / 3 * RowHeight + 4f, width, MapHeight);
            DrawMap(map);
            DrawList(new Rect(view.x, map.yMax + 8f, view.width, view.yMax - map.yMax - 8f));
        }

        private void Show(int which)
        {
            area = which;
            picture = null;
            making = false;
            follow = false;
            centre = PhoneMap.Areas[which].center;
        }

        private void DrawMap(Rect map)
        {
            Rect covers = PhoneMap.Areas[area];
            bool here = TryMe(out Vector3 me, out float yaw) && covers.Contains(new Vector2(me.x, me.z));
            if (follow)
            {
                centre = here ? new Vector2(me.x, me.z) : covers.center;
            }
            float pixelsPerMetre = map.width / covers.width * Zooms[zoom];
            Vector2 drag = Ui.DragIn(map);
            if (drag != Vector2.zero)
            {
                follow = false;
                centre += new Vector2(-drag.x, drag.y) / pixelsPerMetre;
                centre = new Vector2(Mathf.Clamp(centre.x, covers.xMin, covers.xMax), Mathf.Clamp(centre.y, covers.yMin, covers.yMax));
            }
            Ui.Fill(map, Theme.card, 8f);
            GUI.BeginGroup(map);
            Vector2 middle = new Vector2(map.width, map.height) * 0.5f;
            if (picture != null)
            {
                Vector2 corner = middle + new Vector2(covers.xMin - centre.x, centre.y - covers.yMax) * pixelsPerMetre;
                Ui.Picture(new Rect(corner.x, corner.y, covers.width * pixelsPerMetre, covers.height * pixelsPerMetre), picture, Theme.picture);
            }
            else
            {
                Ui.Label(new Rect(0f, 0f, map.width, map.height), "Drawing the map...", Theme.centre);
            }
            if (zoom > 1)
            {
                StreetNames(map, middle, pixelsPerMetre);
            }
            PhoneMap.Place[] places = PhoneMap.Places[area];
            for (int i = 0; i < places.Length; i++)
            {
                Mark(middle + To(places[i].x, places[i].z) * pixelsPerMetre, places[i].name, Theme.accent, zoom > 0);
            }
            for (int i = 0; cars != null && i < cars.cars.Length; i++)
            {
                if (covers.Contains(new Vector2(cars.cars[i].x, cars.cars[i].z)))
                {
                    Mark(middle + To(cars.cars[i].x, cars.cars[i].z) * pixelsPerMetre, carNames[i], Theme.good, true);
                }
            }
            if (here && Event.current.type == EventType.Repaint)
            {
                Vector2 at = middle + To(me.x, me.z) * pixelsPerMetre;
                Matrix4x4 previous = GUI.matrix;
                // The matrix works on the whole phone, not on this group: turn around the arrow's place there.
                Vector2 pivot = at + map.position + new Vector2(PhoneWindow.Bezel, PhoneWindow.Bezel);
                GUI.matrix = previous * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, yaw), Vector3.one) * Matrix4x4.Translate(-pivot);
                Ui.Fill(new Rect(at.x - 13f, at.y - 13f, 26f, 26f), Theme.card, 13f);
                Ui.Picture(new Rect(at.x - 10f, at.y - 10f, 20f, 20f), PhoneIcons.Get("arrow"), Theme.accent);
                GUI.matrix = previous;
            }
            GUI.EndGroup();

            float x = map.xMax - 42f;
            if (Ui.Button(new Rect(x, map.y + 6f, 36f, 36f), "+") && zoom < Zooms.Length - 1)
            {
                zoom++;
            }
            if (Ui.Button(new Rect(x, map.y + 46f, 36f, 36f), "-") && zoom > 0)
            {
                zoom--;
            }
            if (Ui.IconButton(new Rect(x, map.yMax - 42f, 36f, 36f), "arrow", follow ? Theme.accent : Theme.card, follow ? Theme.onAccent : Theme.text, 10f))
            {
                FollowMe(me);
            }
        }

        private void FollowMe(Vector3 me)
        {
            int mine = PhoneMap.AreaOf(me.x, me.z);
            if (mine != area)
            {
                Show(mine);
            }
            follow = true;
        }

        /// <summary>The names of the streets in view, at the middle of each street (and once more on the way there for long ones).</summary>
        private void StreetNames(Rect map, Vector2 middle, float pixelsPerMetre)
        {
            World.Island.StreetLine[] streets = World.Island.IslandData.Current.streets;
            for (int i = 0; i < streets.Length; i++)
            {
                float[] p = streets[i].points;
                float x1 = p[p.Length - 2];
                float z1 = p[p.Length - 1];
                int times = Mathf.Abs(x1 - p[0]) + Mathf.Abs(z1 - p[1]) > 90f ? 3 : 1;
                for (int n = 1; n <= times; n++)
                {
                    float t = n / (times + 1f);
                    Vector2 at = middle + To(Mathf.Lerp(p[0], x1, t), Mathf.Lerp(p[1], z1, t)) * pixelsPerMetre;
                    if (at.x < -60f || at.y < -10f || at.x > map.width + 60f || at.y > map.height + 10f)
                    {
                        continue;
                    }
                    MapText(new Rect(at.x - 80f, at.y - 9f, 160f, 18f), streets[i].name, Theme.faint);
                }
            }
        }

        private Vector2 To(float x, float z)
        {
            return new Vector2(x - centre.x, centre.y - z);
        }

        private void Mark(Vector2 at, string name, Color colour, bool withName)
        {
            Ui.Fill(new Rect(at.x - 6f, at.y - 6f, 12f, 12f), Theme.card, 6f);
            Ui.Fill(new Rect(at.x - 4f, at.y - 4f, 8f, 8f), colour, 4f);
            if (withName)
            {
                MapText(new Rect(at.x - 80f, at.y + 4f, 160f, 18f), name, Theme.text);
            }
        }

        /// <summary>A name on the map with a soft edge in the colour of a card, so it can be read on roads, roofs and water.</summary>
        private void MapText(Rect at, string text, Color colour)
        {
            Color edge = Theme.card;
            Ui.Label(new Rect(at.x - 1f, at.y, at.width, at.height), text, Theme.smallCentre, edge);
            Ui.Label(new Rect(at.x + 1f, at.y, at.width, at.height), text, Theme.smallCentre, edge);
            Ui.Label(new Rect(at.x, at.y - 1f, at.width, at.height), text, Theme.smallCentre, edge);
            Ui.Label(new Rect(at.x, at.y + 1f, at.width, at.height), text, Theme.smallCentre, edge);
            Ui.Label(at, text, Theme.smallCentre, colour);
        }

        private void BuildCars()
        {
            cars = PhoneClient.Cars;
            if (cars == null)
            {
                carNames = new string[0];
                carNote = string.Empty;
                return;
            }
            carNames = new string[cars.cars.Length];
            for (int i = 0; i < carNames.Length; i++)
            {
                carNames[i] = cars.cars[i].name + " " + cars.cars[i].plate;
            }
            carNote = cars.untracked == 0 ? string.Empty
                : cars.untracked == 1 ? "1 of your cars has no tracker (the cheapest cars do not have one)."
                : cars.untracked + " of your cars have no tracker (the cheapest cars do not have one).";
        }

        /// <summary>Your cars and the places: tap one to see it on the map.</summary>
        private void DrawList(Rect list)
        {
            PhoneMap.Place[] places = PhoneMap.Places[area];
            int carCount = cars != null ? cars.cars.Length : 0;
            float noteHeight = carNote.Length > 0 ? 40f : 0f;
            float width = list.width - 2f * Pad;
            scroll = Ui.BeginList(list, scroll, (carCount + places.Length) * 42f + noteHeight);
            float y = 0f;
            for (int i = 0; i < carCount; i++, y += 42f)
            {
                if (ListRow(new Rect(Pad, y, width, 36f), carNames[i], string.Empty, "your car", Theme.text))
                {
                    LookAt(cars.cars[i].x, cars.cars[i].z);
                }
            }
            if (noteHeight > 0f)
            {
                Ui.Label(new Rect(Pad, y, width, noteHeight - 4f), carNote, Theme.smallCentre);
                y += noteHeight;
            }
            for (int i = 0; i < places.Length; i++, y += 42f)
            {
                if (ListRow(new Rect(Pad, y, width, 36f), places[i].name, string.Empty, string.Empty, Theme.text))
                {
                    LookAt(places[i].x, places[i].z);
                }
            }
            Ui.EndList();
        }

        private void LookAt(float x, float z)
        {
            int where = PhoneMap.AreaOf(x, z);
            if (where != area)
            {
                Show(where);
            }
            follow = false;
            centre = new Vector2(x, z);
            zoom = Mathf.Max(zoom, 2);
        }
    }
}
