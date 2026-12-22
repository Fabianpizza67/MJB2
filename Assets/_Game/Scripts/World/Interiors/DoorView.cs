using System.Collections.Generic;
using CityGame.Core;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>One or two door leaves in a doorway. Closed they are solid (so they also muffle voices); open they can only be aimed at.</summary>
    public sealed class DoorView : MonoBehaviour
    {
        public const string LeafName = "DoorLeaf";
        private const float OpenAngle = 96f;
        private const float DegreesPerSecond = 260f;

        private static readonly List<DoorView> All = new List<DoorView>();
        private static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();

        private readonly Transform[] leaves = new Transform[2];
        private readonly BoxCollider[] colliders = new BoxCollider[2];
        private int count;
        private float angle;
        private float target;

        public DoorSpec Door { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            All.Clear();
            Meshes.Clear();
        }

        public static DoorView Create(Transform parent, DoorSpec door, bool draws)
        {
            GameObject go = new GameObject("Door_" + door.index);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(door.World, Quaternion.Euler(0f, door.Yaw, 0f));
            DoorView view = go.AddComponent<DoorView>();
            view.Door = door;
            view.count = door.twoLeaves ? 2 : 1;
            float width = door.width / view.count - 0.02f;
            for (int i = 0; i < view.count; i++)
            {
                GameObject leaf = new GameObject(LeafName);
                leaf.transform.SetParent(go.transform, false);
                float side = i == 0 ? -1f : 1f;
                leaf.transform.localPosition = new Vector3(side * (door.width * 0.5f - 0.01f), 0.02f, 0f);
                BoxCollider box = leaf.AddComponent<BoxCollider>();
                box.center = new Vector3(-side * width * 0.5f, door.height * 0.5f, 0f);
                box.size = new Vector3(width, door.height - 0.04f, 0.09f);
                leaf.AddComponent<DoorLeaf>().View = view;
                if (draws)
                {
                    leaf.AddComponent<MeshFilter>().sharedMesh = LeafMesh(door, width, side);
                    MeshRenderer renderer = leaf.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = IslandWorld.Material;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                view.leaves[i] = leaf.transform;
                view.colliders[i] = box;
            }
            view.Refresh(true);
            All.Add(view);
            return view;
        }

        private void OnDestroy()
        {
            All.Remove(this);
        }

        public static void RefreshAll(bool atOnce)
        {
            for (int i = 0; i < All.Count; i++)
            {
                All[i].Refresh(atOnce);
            }
        }

        private void Refresh(bool atOnce)
        {
            bool open = CityDoors.IsOpen(Door);
            target = open ? OpenAngle : 0f;
            for (int i = 0; i < count; i++)
            {
                colliders[i].isTrigger = open;
            }
            if (atOnce || HeadlessMode.Active)
            {
                angle = target;
                Turn();
            }
            enabled = !Mathf.Approximately(angle, target);
        }

        private void Update()
        {
            angle = Mathf.MoveTowards(angle, target, DegreesPerSecond * Time.deltaTime);
            Turn();
            enabled = !Mathf.Approximately(angle, target);
        }

        private void Turn()
        {
            // Front doors and apartment doors swing inwards (towards -z of the door).
            for (int i = 0; i < count; i++)
            {
                leaves[i].localRotation = Quaternion.Euler(0f, i == 0 ? angle : -angle, 0f);
            }
        }

        private static Mesh LeafMesh(DoorSpec door, float width, float side)
        {
            int key = (int)door.kind * 4096 + Mathf.RoundToInt(width * 100f) * 8 + (side > 0f ? 4 : 0) + (door.building.kind == "keys" ? 1 : door.building.kind == "bank" ? 2 : door.building.kind == "hall" ? 3 : 0);
            if (Meshes.TryGetValue(key, out Mesh mesh) && mesh != null)
            {
                return mesh;
            }
            CityMesh m = new CityMesh();
            bool inside = door.kind != DoorKind.Entrance;
            float x0 = side < 0f ? 0f : -width;
            float x1 = x0 + width;
            float h = door.height - 0.04f;
            Color32 colour = door.kind == DoorKind.Flat ? new Color32(120, 96, 70, 0) : inside ? new Color32(236, 230, 214, 0)
                : door.building.kind == "bank" ? new Color32(30, 60, 104, 0) : door.building.kind == "flats" ? new Color32(92, 104, 98, 0) : new Color32(74, 48, 34, 0);
            m.Kind = inside ? SurfaceKind.Room : SurfaceKind.Plain;
            m.Value = 0.85f;
            m.Box(new Vector3(x0, 0f, -0.03f), new Vector3(x1, h, 0.03f), colour);
            Color32 shade = new Color32((byte)(colour.r * 0.8f), (byte)(colour.g * 0.8f), (byte)(colour.b * 0.8f), 0);
            float edge = 0.13f;
            if (!inside)
            {
                m.Kind = SurfaceKind.Window;
                m.Value = 0.1f;
                m.Box(new Vector3(x0 + edge, h * 0.45f, -0.035f), new Vector3(x1 - edge, h - edge, 0.035f), new Color32(60, 78, 90, 0));
                m.Kind = SurfaceKind.Plain;
            }
            else
            {
                m.Box(new Vector3(x0 + edge, h * 0.55f, -0.034f), new Vector3(x1 - edge, h - edge, 0.034f), shade);
            }
            m.Box(new Vector3(x0 + edge, 0.16f, -0.034f), new Vector3(x1 - edge, h * 0.42f, 0.034f), shade);
            float handle = side < 0f ? x1 - 0.09f : x0 + 0.09f;
            m.Box(new Vector3(handle - 0.055f, 0.98f, -0.075f), new Vector3(handle + 0.055f, 1.01f, 0.075f), new Color32(206, 190, 140, 0));
            mesh = m.ToMesh(LeafName);
            Meshes[key] = mesh;
            return mesh;
        }
    }

    /// <summary>The part of a door that is aimed at.</summary>
    public sealed class DoorLeaf : Interactable
    {
        public DoorView View { get; set; }

        private static string withKeys;
        private static string ringOrKnock;
        private static int textsFor = -1;

        public override string Prompt
        {
            get
            {
                DoorSpec door = View.Door;
                if (CityDoors.IsOpen(door))
                {
                    return "E: Close the door";
                }
                if (door.kind != DoorKind.Flat)
                {
                    return "E: Open the door";
                }
                if (textsFor != InputLabels.Version)
                {
                    textsFor = InputLabels.Version;
                    withKeys = "E: Open the door   " + InputLabels.Key("Player/HomeKeys") + ": Lock and bell";
                    ringOrKnock = "E: Ring or knock (locked)";
                }
                return MustRing(door) ? ringOrKnock : withKeys;
            }
        }

        /// <summary>Locked, no key, and standing outside.</summary>
        private static bool MustRing(DoorSpec door)
        {
            if (!Homes.HomeClient.IsLocked(door) || Homes.HomeClient.HasKey(door.flat))
            {
                return false;
            }
            Camera eye = Camera.main;
            return eye == null || FlatRooms.At(eye.transform.position + Vector3.down) != door.flat;
        }

        public override void Interact(bool repeat)
        {
            if (!CityDoors.IsOpen(View.Door) && MustRing(View.Door))
            {
                Homes.UI.CityWindow.Open(Homes.UI.CityPage.FlatDoor, View.Door.flat);
                return;
            }
            if (CityDoorsNet.Instance != null)
            {
                CityDoorsNet.Instance.Request(View.Door);
            }
        }
    }
}
