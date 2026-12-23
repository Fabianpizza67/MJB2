using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The bus line and the buses on the map.</summary>
    public sealed partial class CityMapView
    {
        /// <summary>A closed line over the map (the bus line). Along the axes one rectangle per piece, slanted pieces as dots.</summary>
        public void Ring(Vector2[] line, Color colour, float width)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            float half = width * 0.5f;
            Vector2 from = Place(line[line.Length - 1]);
            for (int i = 0; i < line.Length; i++)
            {
                Vector2 to = Place(line[i]);
                Rect box = Rect.MinMaxRect(Mathf.Min(from.x, to.x) - half, Mathf.Min(from.y, to.y) - half, Mathf.Max(from.x, to.x) + half, Mathf.Max(from.y, to.y) + half);
                if (box.xMax > 0f && box.yMax > 0f && box.x < size.x && box.y < size.y)
                {
                    if (box.width < width + 1.5f || box.height < width + 1.5f)
                    {
                        ui.Fill(box, colour, half);
                    }
                    else
                    {
                        Dots(from, to, colour, width, width);
                    }
                }
                from = to;
            }
        }

        public void Bus(Vector2 world, Color colour)
        {
            Vector2 at = Place(world);
            if (Event.current.type == EventType.Repaint && at.x > -12f && at.y > -12f && at.x < size.x + 12f && at.y < size.y + 12f)
            {
                ui.Fill(new Rect(at.x - 9f, at.y - 9f, 18f, 18f), colour, 5f);
                ui.Picture(new Rect(at.x - 7f, at.y - 7f, 14f, 14f), PhoneIcons.Get("bus"), Color.black);
            }
        }
    }
}
