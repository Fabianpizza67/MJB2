using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.Scene;
using CityGame.Core;
using CityGame.Freight.Scene;
using CityGame.Furniture;
using CityGame.Health;
using CityGame.Housing.Scene;
using CityGame.Life;
using CityGame.Player;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Housing.UI
{
    public enum BuildTool : byte
    {
        Move,
        Pack,
        Look,
        Copy
    }

    /// <summary>
    /// Build mode in the own home or business, in first person: put down what is in the crate in the arms, move things, pack them, and give them other colours.
    /// The server says when it starts and ends and checks everything again. BuildMode.Preview.cs: the thing that is being placed; BuildBar: the toolbar.
    /// </summary>
    public sealed partial class BuildMode : MonoBehaviour, IVisualOnly
    {
        private const float LookMetres = 5.5f;
        private static readonly List<HomePiece> Nothing = new List<HomePiece>();
        private static readonly RaycastHit[] Hits = new RaycastHit[24];

        private static BuildMode instance;

        private readonly InputAction[] tools = new InputAction[4];
        private readonly InputAction[] nudges = new InputAction[4];
        private readonly List<StandingCrate> crates = new List<StandingCrate>();
        private InputAction build;
        private InputAction throws;
        private InputAction nextTool;
        private InputAction undo;
        private InputAction rotate;
        private InputAction wheel;
        private InputAction cancel;
        private InputAction snapping;
        private InputAction confirm;
        private InputAction drop;
        private HomeSpot spot;
        private BuildTool tool;
        private float cratesAt;

        /// <summary>What the crate in the arms would become: a piece or a fitting, with the number of the crate below zero. 0 for neither.</summary>
        private HomePiece heldPiece;
        private long held;
        private FittingKind heldKind;

        private Collider seen;
        private HomePieceUse seenPiece;
        private ShopFittingUse seenFitting;
        private long copyFrom;
        private string copyName;
        private bool hidden;

        public static bool Active => instance != null && instance.spot != null;

        /// <summary>The key was pressed just now in a place where it may start build mode, so it does not throw anything by itself.</summary>
        public static bool Asked => instance != null && !Active && instance.build.WasPressedThisFrame() && instance.Room() != 0;

        internal static BuildMode Now => Active ? instance : null;
        internal HomeSpot Spot => spot;
        internal BuildTool Tool => tool;
        internal long CopyFrom => copyFrom;

        /// <summary>The last press came from a controller: the toolbar shows its buttons.</summary>
        internal bool Pad { get; private set; }

        public static void Ensure()
        {
            if (instance != null)
            {
                return;
            }
            GameObject go = new GameObject("BuildMode");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BuildMode>();
            go.AddComponent<BuildBar>();
            InputActionAsset controls = VehicleControlsWindow.Controls;
            for (int i = 0; i < instance.tools.Length; i++)
            {
                instance.tools[i] = Find(controls, "Player/Pocket" + (i + 1));
            }
            instance.nudges[0] = Find(controls, "Placing/NudgeLeft");
            instance.nudges[1] = Find(controls, "Placing/NudgeRight");
            instance.nudges[2] = Find(controls, "Placing/NudgeAhead");
            instance.nudges[3] = Find(controls, "Placing/NudgeBack");
            instance.build = Find(controls, "Placing/Build");
            instance.throws = Find(controls, "Player/Throw");
            instance.nextTool = Find(controls, "Placing/NextTool");
            instance.undo = Find(controls, "Placing/Undo");
            instance.rotate = Find(controls, "Placing/Rotate");
            instance.wheel = Find(controls, "Placing/Turn");
            instance.cancel = Find(controls, "Placing/Cancel");
            instance.snapping = Find(controls, "Placing/Snap");
            instance.confirm = Find(controls, "Player/Interact");
            instance.drop = Find(controls, "Player/DropItem");
            LifeClient.Answered += instance.OnAnswer;
        }

        private static InputAction Find(InputActionAsset asset, string name)
        {
            InputAction action = asset.FindAction(name, true);
            action.Enable();
            return action;
        }

        private void OnDestroy()
        {
            LifeClient.Answered -= OnAnswer;
            End();
        }

        /// <summary>From the server: build mode in this home or room from now on, or not any more (0).</summary>
        public static void Set(int number)
        {
            Ensure();
            instance.End();
            instance.spot = number != 0 ? HomeBook.Of(number) : null;
            instance.tool = BuildTool.Move;
            instance.copyFrom = 0;
            instance.cratesAt = 0f;
            if (number == 0)
            {
                instance.held = 0;
                instance.heldPiece = null;
            }
        }

        /// <summary>From the server: what the crate in the arms would become.</summary>
        public static void Hold(HomePiece piece, long crate, FittingKind kind)
        {
            Ensure();
            instance.heldPiece = piece;
            instance.held = crate;
            instance.heldKind = kind;
        }

        /// <summary>Doors can still be used while nothing can be put down there, and a crate can be picked up by who has free arms. All other things wait.</summary>
        public static bool LetsUse(Interactable target)
        {
            return target is DoorLeaf ? !instance.CanPlace : target is CrateUse && !instance.Showing;
        }

        /// <summary>The number of the home or room of a company around the own player, 0 for none.</summary>
        private int Room()
        {
            PlayerInteractor player = PlayerInteractor.Local;
            int number = player != null ? HomeBook.PlaceAt(player.transform.position) : 0;
            return number >= HomeBook.First ? number : 0;
        }

        private void LateUpdate()
        {
            if (spot != null || hidden)
            {
                hidden = Showing;
                PlayerLife.Local?.HideLoad(hidden);
            }
        }

        private void Update()
        {
            PlayerInteractor player = PlayerInteractor.Local;
            if (spot == null)
            {
                Listen(player);
                return;
            }
            if (player == null || PlayerHealth.LocalCollapsed || !HomeBook.Inside(spot, player.transform.position))
            {
                Leave();
                return;
            }
            Camera eye = Camera.main;
            if (Time.unscaledTime >= cratesAt)
            {
                cratesAt = Time.unscaledTime + 0.3f;
                CrateScene.Inside(spot, crates);
            }
            if (Landing() || eye == null || !player.GetComponent<PlayerView>().HasControl)
            {
                return;
            }
            NotePad();
            if (Keys())
            {
                return;
            }
            if (tool != BuildTool.Move || Showing && shownId < 0 && shownId != held)
            {
                End();
            }
            if (tool == BuildTool.Move && held != 0 && !Showing)
            {
                Begin(heldPiece, held, heldKind, null);
            }
            if (Showing)
            {
                Mark(null, null);
                Follow(eye.transform);
                return;
            }
            LookAt(eye.transform, player.transform);
            if (confirm.WasPressedThisFrame() && !LifeClient.Waiting)
            {
                Use();
            }
        }

        private void Listen(PlayerInteractor player)
        {
            if (player == null || !build.WasPressedThisFrame() || LifeClient.Waiting || UiFocus.IsOpen || !player.GetComponent<PlayerView>().HasControl || PlayerHealth.LocalCollapsed
                || player.GetComponent<PlayerController>().Mount != null || Characters.PlayerPose.Local != null && Characters.PlayerPose.Local.IsSeated || Room() == 0)
            {
                return;
            }
            LifeNet.Instance?.Ask(LifeAsk.Build, 1, throws.WasPressedThisFrame() ? 1 : 0);
        }

        private void Leave()
        {
            End();
            spot = null;
            held = 0;
            heldPiece = null;
            LifeNet.Instance?.Ask(LifeAsk.Build, 0);
        }

        /// <summary>The keys that do not need a place. True when one of them was pressed.</summary>
        private bool Keys()
        {
            if (cancel.WasPressedThisFrame())
            {
                if (Showing && shownId > 0)
                {
                    End();
                    return true;
                }
                if (copyFrom != 0)
                {
                    copyFrom = 0;
                    return true;
                }
            }
            if (build.WasPressedThisFrame())
            {
                Leave();
                return true;
            }
            for (int i = 0; i < tools.Length; i++)
            {
                if (tools[i].WasPressedThisFrame())
                {
                    Pick((BuildTool)i);
                    return true;
                }
            }
            if (nextTool.WasPressedThisFrame())
            {
                Pick((BuildTool)(((int)tool + 1) % tools.Length));
                return true;
            }
            if (snapping.WasPressedThisFrame())
            {
                snap = !snap;
            }
            if (undo.WasPressedThisFrame() && !LifeClient.Waiting)
            {
                if (Showing && shownId > 0)
                {
                    End();
                }
                else
                {
                    End();
                    LifeNet.Instance?.Ask(LifeAsk.Undo);
                }
                return true;
            }
            if (drop.WasPressedThisFrame() && held != 0 && !Nudged && !LifeClient.Waiting)
            {
                LifeNet.Instance?.Ask(LifeAsk.CratesDown);
                return true;
            }
            return false;
        }

        internal void Pick(BuildTool now)
        {
            tool = now;
            copyFrom = 0;
            End();
        }

        private bool Nudged => nudges[0].IsPressed() || nudges[1].IsPressed() || nudges[2].IsPressed() || nudges[3].IsPressed();

        private void NotePad()
        {
            InputControl last = confirm.WasPressedThisFrame() ? confirm.activeControl : rotate.WasPressedThisFrame() ? rotate.activeControl : nextTool.WasPressedThisFrame() ? nextTool.activeControl
                : build.WasPressedThisFrame() ? build.activeControl : cancel.WasPressedThisFrame() ? cancel.activeControl : null;
            Pad = last != null ? last.device is Gamepad : Pad;
        }

        // ---------------------------------------------------------------- what somebody looks at

        private void LookAt(Transform eye, Transform self)
        {
            int count = Physics.RaycastNonAlloc(eye.position, eye.forward, Hits, LookMetres, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider nearest = null;
            float distance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance < distance && !Hits[i].collider.transform.IsChildOf(self))
                {
                    distance = Hits[i].distance;
                    nearest = Hits[i].collider;
                }
            }
            if (nearest != seen)
            {
                seen = nearest;
                seenPiece = nearest != null ? nearest.GetComponent<HomePieceUse>() : null;
                seenFitting = nearest != null ? nearest.GetComponent<ShopFittingUse>() : null;
            }
            Mark(seen != null ? seenPiece : null, seen != null ? seenFitting : null);
        }

        /// <summary>What the tool does with what somebody looks at.</summary>
        private void Use()
        {
            LifeNet net = LifeNet.Instance;
            HomePiece piece = MarkedPiece;
            Fitting fitting = MarkedFitting;
            if (net == null || piece == null && fitting == null)
            {
                return;
            }
            switch (tool)
            {
                case BuildTool.Move:
                    Begin(piece, piece?.id ?? fitting.id, fitting?.kind ?? default, fitting);
                    break;
                case BuildTool.Pack:
                    net.Ask(LifeAsk.PackPiece, piece?.id ?? fitting.id, piece != null ? 0 : 1);
                    tool = BuildTool.Move;
                    break;
                case BuildTool.Look:
                    if (piece == null)
                    {
                        GameMessages.Show("The things of a shop only come as they are.");
                        break;
                    }
                    net.OpenPage("look:" + piece.id);
                    break;
                default:
                    if (piece == null)
                    {
                        GameMessages.Show("The things of a shop only come as they are.");
                    }
                    else if (copyFrom == 0)
                    {
                        copyFrom = piece.id;
                        copyName = FurnitureBook.Of(piece.item).name.ToLowerInvariant();
                    }
                    else if (copyFrom != piece.id)
                    {
                        net.Ask(LifeAsk.PaintLike, piece.id, (int)copyFrom);
                    }
                    break;
            }
        }

        private static Fitting FittingOf(int building, long id)
        {
            IReadOnlyList<Fitting> all = ShopScene.FittingsOf(building);
            for (int i = 0; all != null && i < all.Count; i++)
            {
                if (all[i].id == id)
                {
                    return all[i];
                }
            }
            return null;
        }
    }
}
