using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Core;
using CityGame.Settings;
using CityGame.World.Interiors;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CityGame.World.Island
{
    /// <summary>
    /// Keeps the island's houses, street furniture, signs and house numbers loaded around the camera and throws them away when they are far. A
    /// cell of 40 m is worked out on another thread and handed over in small steps, so driving into the neighbourhood does not hitch. The
    /// colliders of all cells are made once at load, on the server and on every client. The far parts of the old city are switched off too.
    /// </summary>
    public sealed class IslandWorld : MonoBehaviour
    {
        /// <summary>A cell loads this far outside the view distance, and goes again <see cref="Slack"/> further away.</summary>
        public const float Margin = 10f;
        public const float Slack = 30f;
        public const float Farthest = 420f;
        private const float CheckSeconds = 0.25f;
        private const int WorkersAtOnce = 2;
        private const int TextsPerFrame = 3;

        private enum State
        {
            Gone,
            Working,
            Texts,
            Shown
        }

        private sealed class Slot
        {
            public IslandCell cell;
            public State state;
            public Task<CityMesh> work;
            public GameObject root;
            public SignTexts texts;
            public bool wanted;
        }

        private static Material material;

        private readonly List<Slot> slots = new List<Slot>();
        private readonly List<GameObject> oldCity = new List<GameObject>();
        private readonly List<Bounds> oldBounds = new List<Bounds>();
        private bool draws;
        private float nextCheck;
        private int working;

        public static IslandWorld Instance { get; private set; }

        public int ShownCells { get; private set; }
        public int HiddenOldParts { get; private set; }
        public int CellCount => slots.Count;
        public int OldPartCount => oldCity.Count;

        /// <summary>How far away a cell is loaded now (0 on a server without a screen).</summary>
        public float LoadDistance { get; private set; }

        public static Material Material
        {
            get
            {
                if (material == null)
                {
                    material = Resources.Load<Material>("World/Island");
                }
                return material;
            }
        }

        /// <summary>Buildings of the scene that Island.json has too, with a door and rooms.</summary>
        public static readonly string[] BuiltAgain = { "Bank", "Supermarket" };

        /// <summary>Called while the expansion is built, before the scenery is merged. In the editor's preview only the ground is shown.</summary>
        public static void Prepare(Transform root, Scene scene, bool playing)
        {
            if (!playing)
            {
                return;
            }
            // The town hall gets a door that works: the painted one goes. The bank and the first supermarket are built again with rooms.
            Transform hall = FindDeep(root, "TownHallBuilding");
            Transform door = hall != null ? FindDeep(hall, "Door") : null;
            if (door != null)
            {
                door.gameObject.SetActive(false);
                door.name = "Removed";
                Destroy(door.gameObject);
            }
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                for (int k = 0; roots[i].name == "City_Buildings" && k < BuiltAgain.Length; k++)
                {
                    Transform old = FindDeep(roots[i].transform, BuiltAgain[k]);
                    if (old != null)
                    {
                        old.gameObject.SetActive(false);
                    }
                }
            }
            GameObject go = new GameObject("IslandWorld");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<IslandWorld>();
        }

        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private void Awake()
        {
            Instance = this;
            draws = !HeadlessMode.Active;
            Transform solids = new GameObject("Solids").transform;
            solids.SetParent(transform, false);
            IReadOnlyList<IslandCell> cells = IslandCells.All;
            for (int i = 0; i < cells.Count; i++)
            {
                SolidBoxes.Build(solids, "Cell_" + cells[i].x + "_" + cells[i].z, cells[i].Build(true).solids);
                slots.Add(new Slot { cell = cells[i] });
            }
            float[] lamps = IslandData.Current.lamps;
            for (int i = 0; draws && i + 3 <= lamps.Length; i += 3)
            {
                LampRegistry.Add(StreetBuilder.LampLight(lamps[i], lamps[i + 1], lamps[i + 2]));
            }
            FillingStation[] stations = IslandData.Current.stations;
            for (int i = 0; draws && i < stations.Length; i++)
            {
                if (stations[i].HasRoof)
                {
                    LampRegistry.Add(StationKit.LampLight(stations[i], -1f));
                    LampRegistry.Add(StationKit.LampLight(stations[i], 1f));
                }
            }
            // The list of doors is made here once; the workers only read it.
            _ = DoorPlan.All;
            gameObject.AddComponent<InteriorStreamer>();
            if (draws)
            {
                gameObject.AddComponent<IslandLighting>();
                Nature.TreeField.PlantIsland(gameObject.scene);
            }
        }

        private void Start()
        {
            if (!draws)
            {
                enabled = false;
                return;
            }
            GameObject[] roots = gameObject.scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                MeshRenderer[] renderers = roots[i].GetComponentsInChildren<MeshRenderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Transform parent = renderers[r].transform.parent;
                    if (parent != null && parent.name == SceneryMerger.MergedName)
                    {
                        oldCity.Add(renderers[r].gameObject);
                        oldBounds.Add(renderers[r].bounds);
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            for (int i = 0; i < slots.Count; i++)
            {
                Unload(slots[i]);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + CheckSeconds;
                Camera eye = Camera.main;
                if (eye != null)
                {
                    LoadDistance = Mathf.Min(eye.farClipPlane + Margin, Farthest);
                    Decide(eye.transform.position);
                }
            }
            Advance();
        }

        /// <summary>Which cells must be there from this place.</summary>
        private void Decide(Vector3 eye)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                float d = s.cell.Distance(eye);
                s.wanted = d < LoadDistance + (s.state == State.Gone ? 0f : Slack) || FarViews.Beyond(s.cell) < (s.state == State.Gone ? 0f : Slack);
                if (!s.wanted && s.state != State.Gone && s.state != State.Working)
                {
                    Unload(s);
                }
            }
            // The nearest missing cells first.
            while (working < WorkersAtOnce)
            {
                Slot best = null;
                float near = float.MaxValue;
                for (int i = 0; i < slots.Count; i++)
                {
                    float d = Mathf.Min(slots[i].cell.Distance(eye), LoadDistance * 0.5f + FarViews.Beyond(slots[i].cell));
                    if (slots[i].wanted && slots[i].state == State.Gone && d < near)
                    {
                        near = d;
                        best = slots[i];
                    }
                }
                if (best == null)
                {
                    break;
                }
                IslandCell cell = best.cell;
                best.state = State.Working;
                best.work = Task.Run(() => cell.Build(false));
                working++;
            }
            int hidden = 0;
            for (int i = 0; i < oldCity.Count; i++)
            {
                if (oldCity[i] == null)
                {
                    continue;
                }
                bool shown = oldCity[i].activeSelf;
                float far = LoadDistance + (shown ? Slack : 0f);
                bool show = oldBounds[i].SqrDistance(eye) < far * far || FarViews.Beyond(oldBounds[i]) < (shown ? Slack : 0f);
                if (show != shown)
                {
                    oldCity[i].SetActive(show);
                }
                hidden += show ? 0 : 1;
            }
            HiddenOldParts = hidden;
        }

        /// <summary>Which cell a building belongs to, or -1 when it is not in one (the old city, which is always there).</summary>
        public int CellOf(IslandBuilding building)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].cell.buildings.Contains(building))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>The outside of the houses in this cell is there.</summary>
        public bool Stands(int cell)
        {
            return cell < 0 || cell >= slots.Count || slots[cell].root != null;
        }

        /// <summary>All of the old city at once, for the picture of the phone's map. What is far goes again at the next check.</summary>
        public void ShowOldCity()
        {
            for (int i = 0; i < oldCity.Count; i++)
            {
                if (oldCity[i] != null)
                {
                    oldCity[i].SetActive(true);
                }
            }
        }

        /// <summary>One small step per frame: a finished mesh, or a few texts.</summary>
        private void Advance()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                if (s.state == State.Working && s.work.IsCompleted)
                {
                    working--;
                    if (s.work.IsFaulted)
                    {
                        Debug.LogException(s.work.Exception);
                        s.state = State.Texts;
                        s.texts = new SignTexts(new List<SignText>());
                        s.work = null;
                        return;
                    }
                    CityMesh mesh = s.work.Result;
                    s.work = null;
                    if (!s.wanted)
                    {
                        s.state = State.Gone;
                        return;
                    }
                    s.root = new GameObject("Cell_" + s.cell.x + "_" + s.cell.z);
                    s.root.transform.SetParent(transform, false);
                    if (!mesh.Empty)
                    {
                        GameObject houses = MeshObject(s.root.transform, "Houses", mesh.ToMesh("Cell"), Material, true);
                        Mesh lawn = mesh.Lawn();
                        if (lawn != null)
                        {
                            Nature.GrassField.Add(houses.GetComponent<MeshRenderer>(), lawn);
                        }
                    }
                    s.texts = new SignTexts(mesh.texts);
                    s.state = State.Texts;
                    ShownCells++;
                    return;
                }
                if (s.state == State.Texts)
                {
                    s.texts.Step(TextsPerFrame);
                    if (s.texts.Done)
                    {
                        if (s.root != null)
                        {
                            s.texts.ToObject(s.root.transform);
                        }
                        s.texts = null;
                        s.state = State.Shown;
                    }
                    return;
                }
            }
        }

        private void Unload(Slot s)
        {
            ClearGlass.Tidy();
            if (s.root != null)
            {
                Free(s.root);
                s.root = null;
                ShownCells--;
            }
            s.texts = null;
            if (s.state != State.Working)
            {
                s.state = State.Gone;
            }
        }

        /// <summary>Destroys an object and the meshes that were made for it.</summary>
        public static void Free(GameObject root)
        {
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i].sharedMesh != null && filters[i].sharedMesh.name != DoorView.LeafName)
                {
                    Release(filters[i].sharedMesh);
                }
            }
            Release(root);
        }

        private static void Release(Object target)
        {
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }

        /// <summary>Everything at once, for the editor's checks and pictures: all cells with their colliders, and all rooms.</summary>
        public static GameObject BuildAll(Transform parent)
        {
            GameObject all = new GameObject("IslandAll");
            all.transform.SetParent(parent, false);
            for (int i = 0; i < IslandCells.All.Count; i++)
            {
                AddAll(all.transform, IslandCells.All[i].Build(false));
            }
            for (int i = 0; i < InteriorPlans.Parts.Count; i++)
            {
                AddAll(all.transform, InteriorPlans.Build(InteriorPlans.Parts[i], new List<DeskSpec>(), false));
            }
            return all;
        }

        private static void AddAll(Transform parent, CityMesh mesh)
        {
            Part(parent, mesh);
        }

        /// <summary>A finished piece of scenery: its solid boxes, what is seen of it, and its texts.</summary>
        public static void Part(Transform parent, CityMesh mesh)
        {
            GameObject solid = SolidBoxes.Build(parent, "Part", mesh.solids);
            if (!mesh.Empty)
            {
                MeshObject(solid.transform, "Seen", mesh.ToMesh("Part"), Material, true);
            }
            SignTexts texts = new SignTexts(mesh.texts);
            texts.Step(mesh.texts.Count);
            texts.ToObject(solid.transform);
        }

        public static GameObject MeshObject(Transform parent, string name, Mesh mesh, Material material, bool shadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = name == "Texts" ? CityLayers.Labels : 0;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = shadows ? ReflectionProbeUsage.BlendProbes : ReflectionProbeUsage.Off;
            if (mesh.subMeshCount > 1)
            {
                ClearGlass.Add(renderer);
            }
            return go;
        }
    }
}
