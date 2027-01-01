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
    /// Putting furniture down: the piece itself follows the aim, with a green outline where it may stand, hang or lie and a red one where not. Snapping can be
    /// switched off for steps of a centimetre and small turns. The server checks it again.
    /// </summary>
    public sealed class HomePlacing : MonoBehaviour, IVisualOnly, IHudSource
    {
        private const float HoldDelay = 0.35f;
        private const float HoldStep = 0.05f;
        private static readonly List<HomePiece> Nothing = new List<HomePiece>();

        private static HomePlacing instance;
        private static bool snap = true;

        private InputAction rotate;
        private InputAction wheel;
        private InputAction cancel;
        private InputAction snapping;
        private InputAction confirm;
        private HomeSpot spot;
        private FurnitureDesign design;
        private HomePiece piece;
        private int turn;
        private float turnAgain;
        private GameObject shape;
        private Vector3 shownAt;
        private int shownTurn;
        private GameObject good;
        private GameObject bad;
        private string text;
        private string shownNo = "?";
        private string why;
        private bool shownSnap;
        private int startedFrame;

        public static bool Active => instance != null && instance.spot != null;
        public string HudText => spot != null ? text : null;

        /// <summary>What is being placed now, for the test client.</summary>
        internal static bool Now(out HomeSpot home, out long id, out FurnitureDesign what)
        {
            home = Active ? instance.spot : null;
            id = Active ? instance.piece.id : 0;
            what = Active ? instance.design : null;
            return home != null;
        }

        public static void Begin(HomePiece piece)
        {
            if (HomeBook.Of(piece.number) == null)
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
                instance.wheel = Find(controls, "Placing/Turn");
                instance.cancel = Find(controls, "Placing/Cancel");
                instance.snapping = Find(controls, "Placing/Snap");
                instance.confirm = Find(controls, "Player/Interact");
                HudSources.Register(instance);
            }
            instance.Set(piece);
        }

        private static InputAction Find(InputActionAsset asset, string name)
        {
            InputAction action = asset.FindAction(name, true);
            action.Enable();
            return action;
        }

        private void Set(HomePiece what)
        {
            End();
            spot = HomeBook.Of(what.number);
            piece = what;
            design = FurnitureBook.Of(what.item);
            turn = what.turn;
            shape = Shape();
            startedFrame = Time.frameCount;
            shownNo = "?";
            good = Ghost(new Color32(80, 200, 110, 0));
            bad = Ghost(new Color32(214, 74, 62, 0));
        }

        /// <summary>The piece as it will look.</summary>
        private GameObject Shape()
        {
            CityMesh m = new CityMesh { Cut = 100f, EdgeCut = 0f };
            RoomKit k = new RoomKit(m, new IslandBuilding { kind = "ghost" }, 0.8f);
            FurnitureLooks.Draw(k, design, FurnitureBook.StarOf(piece.item), piece);
            GameObject go = IslandWorld.MeshObject(transform, "Shape", m.ToMesh("Shape"), IslandWorld.Material, false);
            go.SetActive(false);
            return go;
        }

        /// <summary>The outline of the piece, with a bar at the side that will be the front.</summary>
        private GameObject Ghost(Color32 colour)
        {
            float w = design.width * 0.5f;
            float l = design.depth * 0.5f;
            float h = design.height;
            CityMesh m = new CityMesh { Kind = SurfaceKind.Lit };
            float t = Mathf.Min(0.012f, Mathf.Min(w, h) * 0.12f);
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
            if (!design.OnWall && !design.OnCeiling)
            {
                float bar = Mathf.Min(0.1f, w * 0.4f);
                m.Box(new Vector3(-bar, 0.005f, l), new Vector3(bar, 0.02f, l + bar * 2f), colour);
            }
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
                IslandWorld.Free(shape);
            }
            good = null;
            bad = null;
            shape = null;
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
            Turn();
            IslandBuilding b = spot.building;
            Vector3 from = b.Local(eye.transform.position);
            Vector3 along = b.Local(eye.transform.position + eye.transform.forward) - from;
            IReadOnlyList<HomePiece> others = HomeScene.PiecesOf(spot.number) ?? Nothing;
            Vector3 at = HomeFloor.Aim(spot, others, design, from, along, snap, piece.id, ref turn);
            if (at != shownAt || turn != shownTurn || shownNo == "?" || Time.frameCount % 15 == 0)
            {
                shownAt = at;
                shownTurn = turn;
                why = HomeFloor.WhyNot(spot, others, design, at.x, at.y, at.z, turn, piece.id);
            }
            string no = why;
            if (no != shownNo || snap != shownSnap)
            {
                shownNo = no;
                shownSnap = snap;
                text = "Place: " + design.name.ToLowerInvariant() + "\n" + InputLabels.Key("Player/Interact") + ": put it down   " + (design.OnWall ? string.Empty : InputLabels.Key("Placing/Rotate") + " or the mouse wheel: turn   ")
                    + InputLabels.Key("Placing/Snap") + (snap ? ": place it freely" : ": place it in line") + "   " + InputLabels.Key("Placing/Cancel") + ": stop" + (no != null ? "\n" + no : string.Empty);
            }
            good.SetActive(no == null);
            bad.SetActive(no != null);
            shape.SetActive(true);
            Vector3 place = b.World(at);
            Quaternion facing = Quaternion.Euler(0f, b.yaw + turn, 0f);
            shape.transform.SetPositionAndRotation(place, facing);
            (no == null ? good : bad).transform.SetPositionAndRotation(place, facing);
            if (no == null && Time.frameCount > startedFrame + 1 && confirm.WasPressedThisFrame() && !LifeClient.Waiting)
            {
                HomeFloor.Pack(at.x, at.y, at.z, turn, out int packed, out int rest);
                LifeNet.Instance?.Ask(LifeAsk.PlacePiece, piece.id, packed, rest);
                End();
            }
        }

        /// <summary>One press is one step; holding it turns on. The wheel turns both ways.</summary>
        private void Turn()
        {
            int step = snap ? HomeFloor.SnapTurn : HomeFloor.TurnStep;
            if (rotate.WasPressedThisFrame())
            {
                turn = (turn / step + 1) * step % 360;
                turnAgain = Time.unscaledTime + HoldDelay;
            }
            else if (!snap && rotate.IsPressed() && Time.unscaledTime >= turnAgain)
            {
                turn = (turn + step) % 360;
                turnAgain = Time.unscaledTime + HoldStep;
            }
            float rolled = wheel.ReadValue<float>();
            if (rolled != 0f && wheel.WasPerformedThisFrame())
            {
                int way = rolled > 0f ? 1 : -1;
                int from = Mathf.RoundToInt(turn / (float)step);
                turn = ((from + way) * step % 360 + 360) % 360;
            }
        }

        private void OnDestroy()
        {
            HudSources.Unregister(this);
        }
    }
}
