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
        /// <summary>Front doors of the new town are drawn from this near; further away the wall has a painted one (the same number is in the shader).</summary>
        private const float SeenFrom = 58f;
        private const float OpenAngle = 96f;
        private const float DegreesPerSecond = 260f;

        private static readonly List<DoorView> All = new List<DoorView>();
        private static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();

        private readonly Transform[] leaves = new Transform[2];
        private readonly BoxCollider[] colliders = new BoxCollider[2];
        private readonly MeshRenderer[] renderers = new MeshRenderer[2];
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
                    view.renderers[i] = renderer;
                }
                view.leaves[i] = leaf.transform;
                view.colliders[i] = box;
            }
            view.Refresh(true);
            All.Add(view);
            return view;
        }

        /// <summary>Only the leaves as they are now, for a television: nothing to bump into or to open.</summary>
        public static GameObject Copy(Transform parent, DoorSpec door)
        {
            GameObject go = new GameObject("Door");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(door.World, Quaternion.Euler(0f, door.Yaw, 0f));
            int leaves = door.twoLeaves ? 2 : 1;
            float turned = CityDoors.IsOpen(door) ? OpenAngle : 0f;
            for (int i = 0; i < leaves; i++)
            {
                float side = i == 0 ? -1f : 1f;
                GameObject leaf = IslandWorld.MeshObject(go.transform, LeafName, LeafMesh(door, door.width / leaves - 0.02f, side), IslandWorld.Material, false);
                float slid = door.kind == DoorKind.Lift ? turned / OpenAngle * (door.width * 0.5f - 0.03f) : 0f;
                leaf.transform.localPosition = new Vector3(side * (door.width * 0.5f - 0.01f + slid), 0.02f, 0f);
                leaf.transform.localRotation = door.kind == DoorKind.Lift ? Quaternion.identity : Quaternion.Euler(0f, i == 0 ? turned : -turned, 0f);
            }
            return go;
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

        /// <summary>Only the doors near the eye are drawn. Called a few times per second.</summary>
        public static void ShowNear(Vector3 eye)
        {
            for (int i = 0; i < All.Count; i++)
            {
                DoorView v = All[i];
                if (v.Door.kind != DoorKind.Entrance || !v.Door.building.InTown || v.renderers[0] == null)
                {
                    continue;
                }
                bool show = (v.transform.position - eye).sqrMagnitude < SeenFrom * SeenFrom;
                if (v.renderers[0].enabled != show)
                {
                    v.renderers[0].enabled = show;
                    if (v.count > 1)
                    {
                        v.renderers[1].enabled = show;
                    }
                }
            }
        }

        private static readonly Color32[] HouseDoors =
        {
            new Color32(34, 84, 66, 0), new Color32(42, 66, 110, 0), new Color32(134, 40, 38, 0), new Color32(52, 52, 58, 0), new Color32(206, 160, 58, 0), new Color32(88, 128, 138, 0)
        };

        /// <summary>The garage of a detached house.</summary>
        public static readonly Color32 GarageColour = new Color32(214, 212, 204, 0);

        /// <summary>The colour of a front door.</summary>
        public static Color32 Colour(IslandBuilding b)
        {
            switch (b.kind)
            {
                case "bank": return new Color32(30, 60, 104, 0);
                case "flats": return new Color32(92, 104, 98, 0);
                case "rowhome":
                case "canalhome":
                case "villa":
                case "shop": return HouseDoors[b.seed % HouseDoors.Length];
                case "police": return new Color32(28, 58, 118, 0);
                case HospitalPlaces.Kind: return HospitalFront.Teal;
                case "prison": return new Color32(88, 94, 100, 0);
                case "warehouse": return new Color32(76, 96, 112, 0);
                case "barn": return new Color32(84, 60, 44, 0);
                default: return new Color32(74, 48, 34, 0);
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
            // Front doors and apartment doors swing inwards (towards -z of the door); those of a lift slide into the wall.
            for (int i = 0; i < count; i++)
            {
                if (Door.kind == DoorKind.Lift)
                {
                    float side = i == 0 ? -1f : 1f;
                    leaves[i].localPosition = new Vector3(side * (Door.width * 0.5f - 0.01f + angle / OpenAngle * (Door.width * 0.5f - 0.03f)), 0.02f, 0f);
                    continue;
                }
                leaves[i].localRotation = Quaternion.Euler(0f, i == 0 ? angle : -angle, 0f);
            }
        }

        private static Mesh LeafMesh(DoorSpec door, float width, float side)
        {
            bool inside = door.kind != DoorKind.Entrance;
            bool steel = door.kind == DoorKind.Cell;
            bool lift = door.kind == DoorKind.Lift;
            bool wide = door.building.kind == "warehouse" || door.building.kind == "barn" || door.IsGarage;
            Color32 colour = lift ? new Color32(178, 188, 192, 0) : steel ? new Color32(104, 114, 122, 0) : door.kind == DoorKind.Staff ? new Color32(70, 96, 130, 0) : door.kind == DoorKind.Flat ? new Color32(120, 96, 70, 0)
                : inside ? new Color32(236, 230, 214, 0) : door.IsGarage ? GarageColour : Colour(door.building);
            int key = (((int)door.kind * 2 + (side > 0f ? 1 : 0)) * 400 + Mathf.RoundToInt(width * 100f)) * 2003 + colour.r * 7 + colour.g * 3 + colour.b + Mathf.RoundToInt(door.height * 10f) * 5;
            if (Meshes.TryGetValue(key, out Mesh mesh) && mesh != null)
            {
                return mesh;
            }
            CityMesh m = new CityMesh();
            float x0 = side < 0f ? 0f : -width;
            float x1 = x0 + width;
            float h = door.height - 0.04f;
            m.Kind = inside ? SurfaceKind.Room : SurfaceKind.Plain;
            m.Value = 0.85f;
            m.Box(new Vector3(x0, 0f, -0.03f), new Vector3(x1, h, 0.03f), colour);
            Color32 shade = new Color32((byte)(colour.r * 0.8f), (byte)(colour.g * 0.8f), (byte)(colour.b * 0.8f), 0);
            float edge = 0.13f;
            if (lift)
            {
                // Two plain leaves of steel with a dark line where they meet.
                float meet = side < 0f ? x1 : x0;
                m.Box(new Vector3(Mathf.Min(meet, meet + side * 0.012f), 0f, -0.032f), new Vector3(Mathf.Max(meet, meet + side * 0.012f), h, 0.032f), shade);
                mesh = m.ToMesh(LeafName);
                Meshes[key] = mesh;
                return mesh;
            }
            if (steel)
            {
                // A small window with bars and a hatch.
                m.Box(new Vector3(x0 + width * 0.35f, h * 0.68f, -0.034f), new Vector3(x0 + width * 0.65f, h * 0.8f, 0.034f), new Color32(30, 36, 42, 0));
                m.Box(new Vector3(x0 + width * 0.49f, h * 0.68f, -0.04f), new Vector3(x0 + width * 0.51f, h * 0.8f, 0.04f), shade);
            }
            else if (wide)
            {
                m.Kind = SurfaceKind.Wood;
            }
            else if (!inside)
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
                if (door.kind == DoorKind.Lift)
                {
                    return CityDoors.IsOpen(door) ? null : "E: Call the lift";
                }
                if (CityDoors.IsOpen(door))
                {
                    return "E: Close the door";
                }
                if (door.flat == 0)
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
            return eye == null || HomeBook.At(eye.transform.position + Vector3.down) != door.flat;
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
