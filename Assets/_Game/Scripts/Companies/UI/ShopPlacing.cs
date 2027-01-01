using System.Collections.Generic;
using CityGame.Companies.Scene;
using CityGame.Core;
using CityGame.Housing;
using CityGame.Housing.Scene;
using CityGame.Life;
using CityGame.Player;
using CityGame.UI;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Companies.UI
{
    /// <summary>
    /// Placement mode: a see-where-it-goes box on the floor that follows the aim in steps, green where it may stand and red where not. The server checks
    /// it again.
    /// </summary>
    public sealed class ShopPlacing : MonoBehaviour, IVisualOnly, IHudSource
    {
        private const float Farthest = 5f;

        private static ShopPlacing instance;

        private InputAction rotate;
        private InputAction cancel;
        private InputAction confirm;
        private IslandBuilding building;
        private int number;
        private long fitting;
        private FittingKind kind;
        private int turn;
        private float x;
        private float z;
        private GameObject good;
        private GameObject bad;
        private string text;
        private string shownNo = "?";
        private int startedFrame;

        public static bool Active => instance != null && instance.building != null;

        public string HudText => building != null ? text : null;

        /// <summary>Starts for a fitting; <paramref name="turn"/> is how it stood before.</summary>
        /// <summary>What is being placed now, for the test client.</summary>
        internal static bool Now(out IslandBuilding where, out long id, out FittingKind what)
        {
            where = Active ? instance.building : null;
            id = Active ? instance.fitting : 0;
            what = Active ? instance.kind : default;
            return where != null;
        }

        public static void Begin(int building, long fitting, FittingKind kind, int turn)
        {
            if (instance == null)
            {
                GameObject go = new GameObject("ShopPlacing");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ShopPlacing>();
                InputActionAsset controls = VehicleControlsWindow.Controls;
                instance.rotate = Find(controls, "Placing/Rotate");
                instance.cancel = Find(controls, "Placing/Cancel");
                instance.confirm = Find(controls, "Player/Interact");
                HudSources.Register(instance);
            }
            instance.Set(building, fitting, kind, turn);
        }

        private static InputAction Find(InputActionAsset asset, string name)
        {
            InputAction action = asset.FindAction(name, true);
            action.Enable();
            return action;
        }

        private void Set(int at, long id, FittingKind what, int turned)
        {
            End();
            building = ShopFloor.Of(at);
            number = at;
            fitting = id;
            kind = what;
            turn = turned;
            startedFrame = Time.frameCount;
            shownNo = "?";
            good = Ghost(new Color32(80, 200, 110, 0));
            bad = Ghost(new Color32(214, 74, 62, 0));
        }

        /// <summary>The outline of the fitting, with a bar at the side that will be the front.</summary>
        private GameObject Ghost(Color32 colour)
        {
            Vector2 size = ShopFloor.Size(kind) * 0.5f;
            float h = WorkRooms.HeightOf(kind);
            CityMesh m = new CityMesh { Kind = SurfaceKind.Lit };
            const float t = 0.025f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    m.Box(new Vector3(sx * size.x - t, 0f, sz * size.y - t), new Vector3(sx * size.x + t, h, sz * size.y + t), colour);
                }
                m.Box(new Vector3(-size.x, 0.01f, sx * size.y - t), new Vector3(size.x, 0.01f + 2f * t, sx * size.y + t), colour);
                m.Box(new Vector3(-size.x, h - 2f * t, sx * size.y - t), new Vector3(size.x, h, sx * size.y + t), colour);
                m.Box(new Vector3(sx * size.x - t, h - 2f * t, -size.y), new Vector3(sx * size.x + t, h, size.y), colour);
            }
            m.Box(new Vector3(-size.x, 0.005f, -size.y), new Vector3(size.x, 0.012f, size.y), colour);
            m.Box(new Vector3(-0.12f, 0.02f, size.y), new Vector3(0.12f, 0.05f, size.y + 0.3f), colour);
            GameObject go = IslandWorld.MeshObject(transform, "Ghost", m.ToMesh("Ghost"), IslandWorld.Material, false);
            go.SetActive(false);
            return go;
        }

        private void End()
        {
            building = null;
            if (good != null)
            {
                IslandWorld.Free(good);
                IslandWorld.Free(bad);
            }
            good = null;
            bad = null;
        }

        private void Update()
        {
            if (building == null)
            {
                return;
            }
            PlayerInteractor player = PlayerInteractor.Local;
            IReadOnlyList<Fitting> others = ShopScene.FittingsOf(number);
            if (player == null || others == null || !ShopFloor.Inside(building, player.transform.position, 1f) || Health.PlayerHealth.LocalCollapsed || cancel.WasPressedThisFrame())
            {
                End();
                return;
            }
            PlayerView view = player.GetComponent<PlayerView>();
            Camera eye = Camera.main;
            if (!view.HasControl || eye == null)
            {
                return;
            }
            if (rotate.WasPressedThisFrame())
            {
                turn = (turn + 90) % 360;
            }
            Vector3 from = building.Local(eye.transform.position);
            Vector3 along = building.Local(eye.transform.position + eye.transform.forward) - from;
            float reach = along.y < -0.05f ? Mathf.Min(Farthest, -from.y / along.y) : Farthest;
            x = ShopFloor.Snap(from.x + along.x * reach);
            z = ShopFloor.Snap(from.z + along.z * reach);
            string no = ShopFloor.WhyNot(building, others, kind, x, z, turn, fitting) ?? HomeFloor.WhyNoFitting(HomeScene.PiecesOf(HomeBook.Work + number), kind, x, z, turn);
            if (no != shownNo)
            {
                shownNo = no;
                text = "Place: " + ShopFloor.NameOf(kind).ToLowerInvariant() + "\n" + InputLabels.Key("Player/Interact") + ": put it down   " + InputLabels.Key("Placing/Rotate") + ": turn   "
                    + InputLabels.Key("Placing/Cancel") + ": stop" + (no != null ? "\n" + no : string.Empty);
            }
            good.SetActive(no == null);
            bad.SetActive(no != null);
            (no == null ? good : bad).transform.SetPositionAndRotation(building.World(new Vector3(x, 0f, z)), Quaternion.Euler(0f, building.yaw + turn, 0f));
            if (no == null && Time.frameCount > startedFrame + 1 && confirm.WasPressedThisFrame() && !LifeClient.Waiting)
            {
                LifeNet.Instance?.Ask(LifeAsk.PlaceFitting, fitting, FloorView.Steps(x), FloorView.Steps(z) * 4 + turn / 90);
                End();
            }
        }

        private void OnDestroy()
        {
            HudSources.Unregister(this);
        }
    }
}
