using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>Turns the solid boxes of a cell or a room into box colliders: as few objects as possible, one per way they are turned.</summary>
    public static class SolidBoxes
    {
        public static GameObject Build(Transform parent, string name, List<SolidBox> boxes)
        {
            GameObject flat = new GameObject(name);
            flat.transform.SetParent(parent, false);
            for (int i = 0; i < boxes.Count; i++)
            {
                SolidBox b = boxes[i];
                int quarter = Mathf.RoundToInt(b.yaw / 90f);
                if (Mathf.Abs(b.pitch) < 0.01f && Mathf.Abs(b.yaw - quarter * 90f) < 0.01f)
                {
                    BoxCollider box = flat.AddComponent<BoxCollider>();
                    box.center = b.centre;
                    box.size = quarter % 2 == 0 ? b.size : new Vector3(b.size.z, b.size.y, b.size.x);
                    continue;
                }
                GameObject turned = new GameObject("Turned");
                turned.transform.SetParent(flat.transform, false);
                turned.transform.SetPositionAndRotation(b.centre, Quaternion.Euler(0f, b.yaw, 0f) * Quaternion.Euler(b.pitch, 0f, 0f));
                turned.AddComponent<BoxCollider>().size = b.size;
            }
            return flat;
        }
    }
}
