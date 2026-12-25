using System.Collections.Generic;
using CityGame.Core;
using CityGame.Furniture;
using CityGame.Housing.Scene;
using CityGame.Life;
using CityGame.Player;
using CityGame.UI;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Housing.UI
{
    /// <summary>
    /// Putting furniture down: a see-through outline follows the aim, green where it may stand and red where not. Snapping can be switched off for small
    /// steps and turns. The server checks it again.
    /// </summary>
    public sealed class HomePlacing : MonoBehaviour, IVisualOnly, IHudSource
    {
        private const float Farthest = 5f;
        private static readonly List<HomePiece> Nothing = new List<HomePiece>();

        private static HomePlacing instance;
        private static bool snap = true;

        private InputAction rotate;
        private InputAction cancel;
        private InputAction snapping;
        private InputAction confirm;
        private HomeSpot spot;
        private FurnitureDesign design;
        private long piece;
        private int turn;
        private GameObject good;
        private GameObject bad;
        private string text;
        private string shownNo = "?";
        private bool shownSnap;
        private int startedFrame;

        public static bool Active => instance != null && instance.spot != null;
        public string HudText => spot != null ? text : null;

        /// <summary>What is being placed now, for the test client.</summary>
        internal static bool Now(out HomeSpot home, out long id, out FurnitureDesign what)
        {
            home = Active ? instance.spot : null;
            id = Active ? instance.piece : 0;
            what = Active ? instance.design : null;
            return home != null;
        }

        public static void Begin(int number, long piece, int design, int turn)
        {
            if (HomeBook.Of(number) == null || design < 0 || design >= FurnitureBook.All.Length)
            {
                return;
            }
            if (instance == null)
            {
                GameObject go = new GameObject("HomePlacing");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<HomePlacing>();
                InputActionAsset controls = VehicleControlsWindow.Controls;
                instance.rotate = Find(controls, "Placing/Rotate");
                instance.cancel = Find(controls, "Placing/Cancel");
                instance.snapping = Find(controls, "Placing/Snap");
                instance.confirm = Find(controls, "Player/Interact");
                HudSources.Register(instance);
            }
            instance.Set(number, piece, FurnitureBook.All[design], turn);
        }

        private static InputAction Find(InputActionAsset asset, string name)
        {
            InputAction action = asset.FindAction(name, true);
            action.Enable();
            return action;
        }

        private void Set(int number, long id, FurnitureDesign what, int turned)
        {
            End();
            spot = HomeBook.Of(number);
            piece = id;
            design = what;
            turn = turned;
            startedFrame = Time.frameCount;
            shownNo = "?";
            good = Ghost(new Color32(80, 200, 110, 0));
            bad = Ghost(new Color32(214, 74, 62, 0));
        }

        /// <summary>The outline of the piece, with a bar at the side that will be the front.</summary>
        private GameObject Ghost(Color32 colour)
        {
            float w = design.width * 0.5f;
            float l = design.depth * 0.5f;
            float h = design.height;
            CityMesh m = new CityMesh { Kind = SurfaceKind.Lit };
            const float t = 0.018f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    m.Box(new Vector3(sx * w - t, 0f, sz * l - t), new Vector3(sx * w + t, h, sz * l + t), colour);
                }
                m.Box(new Vector3(-w, 0.01f, sx * l - t), new Vector3(w, 0.01f + 2f * t, sx * l + t), colour);
                m.Box(new Vector3(-w, h - 2f * t, sx * l - t), new Vector3(w, h, sx * l + t), colour);
                m.Box(new Vector3(sx * w - t, h - 2f * t, -l), new Vector3(sx * w + t, h, l), colour);
            }
            m.Box(new Vector3(-w, 0.005f, -l), new Vector3(w, 0.012f, l), colour);
            m.Box(new Vector3(-0.1f, 0.02f, l), new Vector3(0.1f, 0.05f, l + 0.22f), colour);
            GameObject go = IslandWorld.MeshObject(transform, "Ghost", m.ToMesh("Ghost"), IslandWorld.Material, false);
            go.SetActive(false);
            return go;
        }

        private void End()
        {
            spot = null;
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
            if (spot == null)
            {
                return;
            }
            PlayerInteractor player = PlayerInteractor.Local;
            if (player == null || !HomeBook.Inside(spot, player.transform.position) || Health.PlayerHealth.LocalCollapsed || cancel.WasPressedThisFrame())
            {
                End();
                return;
            }
            Camera eye = Camera.main;
            if (eye == null || !player.GetComponent<PlayerView>().HasControl)
            {
                return;
            }
            if (snapping.WasPressedThisFrame())
            {
                snap = !snap;
            }
            int step = snap ? HomeFloor.SnapTurn : HomeFloor.TurnStep;
            if (rotate.WasPressedThisFrame())
            {
                turn = (turn / step + 1) * step % 360;
            }
            IslandBuilding b = spot.building;
            Vector3 from = b.Local(eye.transform.position);
            Vector3 along = b.Local(eye.transform.position + eye.transform.forward) - from;
            float reach = along.y < -0.05f ? Mathf.Min(Farthest, -from.y / along.y) : Farthest;
            float x = HomeFloor.Round(from.x + along.x * reach, snap);
            float z = HomeFloor.Round(from.z + along.z * reach, snap);
            string no = HomeFloor.WhyNot(spot, HomeScene.PiecesOf(spot.number) ?? Nothing, design, x, z, turn, piece);
            if (no != shownNo || snap != shownSnap)
            {
                shownNo = no;
                shownSnap = snap;
                text = "Place: " + design.name.ToLowerInvariant() + "\n" + InputLabels.Key("Player/Interact") + ": put it down   " + InputLabels.Key("Placing/Rotate") + ": turn   "
                    + InputLabels.Key("Placing/Snap") + ": snapping is " + (snap ? "on" : "off") + "   " + InputLabels.Key("Placing/Cancel") + ": stop" + (no != null ? "\n" + no : string.Empty);
            }
            good.SetActive(no == null);
            bad.SetActive(no != null);
            (no == null ? good : bad).transform.SetPositionAndRotation(b.World(new Vector3(x, 0f, z)), Quaternion.Euler(0f, b.yaw + turn, 0f));
            if (no == null && Time.frameCount > startedFrame + 1 && confirm.WasPressedThisFrame() && !LifeClient.Waiting)
            {
                LifeNet.Instance?.Ask(LifeAsk.PlacePiece, piece, HomeFloor.Steps(x), HomeFloor.Steps(z) * 32 + turn / HomeFloor.TurnStep);
                End();
            }
        }

        private void OnDestroy()
        {
            HudSources.Unregister(this);
        }
    }
}
