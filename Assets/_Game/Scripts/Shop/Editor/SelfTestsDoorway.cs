using System.Reflection;
using CityGame.Core.EditorTools;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Shop.EditorTools
{
    /// <summary>
    /// Play mode, as Host: the supermarket's sliding door. Open, nothing physical (raycasts) or visual (merged
    /// glass vertices) may be in the doorway; closed, the glass leaves block it. Restores the synced state.
    /// </summary>
    public static class SelfTestsDoorway
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const float DoorHalfWidth = 0.8f;
        private const float DoorTop = 2.55f;
        private const float RayLength = 3f;

        public static void Run()
        {
            ShopDoors doors = Object.FindAnyObjectByType<ShopDoors>();
            SelfTests.Check(doors != null && doors.IsSpawned && doors.IsServer, "shop doors spawned on the host");
            if (doors == null || !doors.IsSpawned || !doors.IsServer)
            {
                return;
            }

            NetworkVariable<bool> front = (NetworkVariable<bool>)typeof(ShopDoors).GetField("frontOpen", Private).GetValue(doors);
            MethodInfo animate = typeof(ShopDoors).GetMethod("Animate", Private);
            bool original = front.Value;
            Vector3 sensor = doors.SensorPosition;

            front.Value = true;
            animate.Invoke(doors, new object[] { 10f });
            Physics.SyncTransforms();
            int blocked = Rays(sensor);
            SelfTests.Check(blocked == 0, "open doorway is clear for players (" + blocked + " of 15 rays blocked)");
            int inside = MergedGlassInDoorway(sensor);
            SelfTests.Check(inside == 0, "no glass drawn in the open doorway (" + inside + " glass vertices inside)");

            front.Value = false;
            animate.Invoke(doors, new object[] { 10f });
            Physics.SyncTransforms();
            int closedBlocked = Rays(sensor);
            SelfTests.Check(closedBlocked == 15, "closed door blocks the doorway (" + closedBlocked + " of 15 rays)");

            front.Value = original;
        }

        /// <summary>Rays from the street into the shop across the door opening; returns how many hit something.</summary>
        private static int Rays(Vector3 sensor)
        {
            int hits = 0;
            // Not at x = 0: the closed leaves meet there with a 2 cm seam (no player fits through).
            float[] xs = { -0.6f, -0.3f, 0.1f, 0.3f, 0.6f };
            float[] ys = { 0.5f, 1.2f, 1.9f };
            for (int i = 0; i < xs.Length; i++)
            {
                for (int j = 0; j < ys.Length; j++)
                {
                    Vector3 origin = new Vector3(sensor.x + xs[i], sensor.y + ys[j], sensor.z - 1.5f);
                    if (Physics.Raycast(origin, Vector3.forward, RayLength, ~0, QueryTriggerInteraction.Ignore))
                    {
                        hits++;
                    }
                }
            }
            return hits;
        }

        /// <summary>Vertices of merged shop-glass meshes inside the door opening (the old leftover pane had many).</summary>
        private static int MergedGlassInDoorway(Vector3 sensor)
        {
            Bounds opening = new Bounds(
                new Vector3(sensor.x, sensor.y + DoorTop * 0.5f, sensor.z),
                new Vector3(DoorHalfWidth * 2f - 0.1f, DoorTop - 0.4f, 0.6f));
            int count = 0;
            MeshFilter[] filters = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            for (int f = 0; f < filters.Length; f++)
            {
                MeshRenderer renderer = filters[f].GetComponent<MeshRenderer>();
                Mesh mesh = filters[f].sharedMesh;
                if (renderer == null || !renderer.enabled || mesh == null || !mesh.isReadable
                    || renderer.sharedMaterial == null || !renderer.sharedMaterial.name.StartsWith("Glass_Shop")
                    || !renderer.name.StartsWith("Merged_") || !renderer.bounds.Intersects(opening))
                {
                    continue;
                }
                Vector3[] vertices = mesh.vertices;
                Matrix4x4 toWorld = filters[f].transform.localToWorldMatrix;
                for (int v = 0; v < vertices.Length; v++)
                {
                    if (opening.Contains(toWorld.MultiplyPoint3x4(vertices[v])))
                    {
                        count++;
                    }
                }
            }
            return count;
        }
    }
}
