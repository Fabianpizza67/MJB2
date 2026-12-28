using CityGame.Core;
using CityGame.Core.EditorTools;
using CityGame.Homes.UI;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Player.EditorTools
{
    /// <summary>Desks and cars can be used from every side, also when the dot is a bit beside them, and never through a wall.</summary>
    public static class SelfTestsAim
    {
        private static readonly Vector3 Middle = new Vector3(0f, 900f, 0f);

        public static void Run()
        {
            GameObject eye = new GameObject("AimTestEye");
            GameObject self = new GameObject("AimTestSelf");
            GameObject desk = Box(new Vector3(0f, 0.53f, 0f), new Vector3(3f, 1.06f, 0.7f));
            CityDeskUse use = desk.AddComponent<CityDeskUse>();
            use.Desk = new DeskSpec { kind = DeskKind.Garage };
            GameObject glass = Box(new Vector3(0f, 1.6f, 0f), new Vector3(3f, 1f, 0.04f));
            GameObject wall = Box(new Vector3(0f, 1.5f, 20f), new Vector3(8f, 3f, 0.2f));
            try
            {
                Physics.SyncTransforms();
                int found = 0;
                int asked = 0;
                for (int i = 0; i < 16; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                    float to = Mathf.Min(1.5f / Mathf.Max(0.01f, Mathf.Abs(way.x)), 0.35f / Mathf.Max(0.01f, Mathf.Abs(way.z)));
                    foreach (float far in new[] { 0.5f, 1.2f, 2f })
                    {
                        foreach (Vector2 look in new[] { new Vector2(0f, 0f), new Vector2(0f, 45f), new Vector2(25f, 10f), new Vector2(-25f, 10f) })
                        {
                            asked++;
                            Look(eye, -way * (to + far), way, look);
                            found += Found(eye, self) == use ? 1 : 0;
                        }
                    }
                }
                SelfTests.Check(found == asked, "aim: a desk with glass on it works from every side (" + found + " of " + asked + ")");
                Look(eye, new Vector3(0f, 0f, -1.5f), Vector3.back, Vector2.zero);
                SelfTests.Check(Found(eye, self) == null, "aim: with the back to the desk nothing happens");
                Look(eye, new Vector3(0f, 0f, -4.2f), Vector3.forward, Vector2.zero);
                SelfTests.Check(Found(eye, self) == null, "aim: from the other side of the room nothing happens");
                desk.transform.position = Middle + new Vector3(0f, 0.53f, 20.5f);
                glass.transform.position = Middle + new Vector3(0f, 1.6f, 20.5f);
                Physics.SyncTransforms();
                Look(eye, new Vector3(0f, 0f, 19.2f), Vector3.forward, new Vector2(0f, 20f));
                SelfTests.Check(Found(eye, self) == null, "aim: not through a wall");
            }
            finally
            {
                foreach (GameObject go in new[] { eye, self, desk, glass, wall })
                {
                    Object.DestroyImmediate(go);
                }
                Physics.SyncTransforms();
            }
            SelfTests.Check(VehicleService.Beside(new Vector3(0f, 0f, -4.6f), 1f, 3.6f) < 1.1f && VehicleService.Beside(new Vector3(1.8f, 0f, 2f), 1f, 3.6f) < 0.9f
                && VehicleService.Beside(new Vector3(0f, 6f, 0f), 1f, 3.6f) > 100f, "aim: the back of a truck is as near as its door");
        }

        private static GameObject Box(Vector3 at, Vector3 size)
        {
            GameObject go = new GameObject("AimTestBox");
            go.transform.position = Middle + at;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// <summary>Feet at a place, eyes 1.65 m higher, turned away from the direction by some degrees aside and down.</summary>
        private static void Look(GameObject eye, Vector3 feet, Vector3 way, Vector2 off)
        {
            eye.transform.position = Middle + feet + Vector3.up * 1.65f;
            eye.transform.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(off.y, off.x, 0f);
        }

        private static Interactable Found(GameObject eye, GameObject self)
        {
            Collider seen = PlayerInteractor.Seen(eye.transform, self.transform);
            Interactable direct = seen != null ? seen.GetComponent<Interactable>() : null;
            return direct != null ? direct : AimAssist.Find(eye.transform, self.transform);
        }
    }
}
