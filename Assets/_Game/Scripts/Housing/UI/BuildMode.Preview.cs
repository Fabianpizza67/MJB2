using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.Scene;
using CityGame.Furniture;
using CityGame.Housing.Scene;
using CityGame.Life;
using CityGame.Player;
using CityGame.Core;
using CityGame.World.Interiors;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Housing.UI
{
    /// <summary>
    /// The thing that is being placed: it looks as it will look, with a green outline where it may stand and a red one where not. It follows the aim; after a
    /// nudge with the keys it stays where it is until somebody clearly looks somewhere else.
    /// </summary>
    public sealed partial class BuildMode
    {
        private const float HoldDelay = 0.35f;
        private const float HoldStep = 0.05f;

        /// <summary>So many degrees somebody looks away before a thing lets go of its place: after it was picked up, and after a nudge.</summary>
        private const float FreeAfterGrab = 2.5f;
        private const float FreeAfterNudge = 9f;
        private const float StepAway = 0.7f;
        private const float LandSeconds = 1.6f;

        private static readonly Fitting[] NoFittings = new Fitting[0];

        private static bool snap = true;

        private enum Stage : byte
        {
            None,
            Asked,
            Taken,
            Drawing
        }

        private long shownId;
        private bool shownFitting;
        private HomePiece shownPiece;
        private FurnitureDesign design;
        private FittingKind kind;
        private Vector3 size;
        private int turn;
        private bool turnedByHand;

        /// <summary>The quarter turn in which its front looks at who places it.</summary>
        private int facing;
        private float turnAgain;
        private float nudgeAgain;
        private bool locked;
        private float lockAngle;
        private Vector3 lockWay;
        private Vector3 lockFrom;
        private Vector3 at;
        private string why;
        private float checkAgain;
        private GameObject shape;
        private readonly ShopMannequins body = new ShopMannequins();
        private GameObject good;
        private GameObject bad;
        private int startedFrame;
        private Stage stage;
        private float stageEnds;

        private GameObject mark;
        private HomePiece markedPiece;
        private Fitting markedFitting;

        internal static bool Snap => snap;
        internal bool Showing => shape != null;
        internal string Why => why;
        internal bool CanPlace => Showing && why == null;
        internal bool Moving => shownId > 0;
        internal string ShownName => shownFitting ? ShopFloor.NameOf(kind) : design?.name;
        internal bool OnWall => !shownFitting && design != null && design.OnWall;
        internal HomePiece MarkedPiece => markedPiece;
        internal Fitting MarkedFitting => markedFitting;
        internal string CopyName => copyName;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>What is being placed now, for the test client.</summary>
        internal static bool Placing(out HomeSpot where, out long id, out FurnitureDesign what, out FittingKind fitting)
        {
            BuildMode b = Now;
            where = b?.spot;
            id = b != null && b.Showing ? b.shownId : 0;
            what = b != null && b.Showing && !b.shownFitting ? b.design : null;
            fitting = b != null ? b.kind : default;
            return id != 0;
        }

        internal static string TestState()
        {
            BuildMode b = Now;
            return b == null ? "off" : b.tool + (b.Showing ? ", " + b.ShownName + " at " + b.at.ToString("F2") + " turn " + b.turn + (b.why != null ? ", no: " + b.why : ", fits") + (b.locked ? ", locked" : string.Empty) : string.Empty)
                + (b.markedPiece != null ? ", looks at " + b.markedPiece.item : b.markedFitting != null ? ", looks at " + b.markedFitting.kind : string.Empty) + (b.held != 0 ? ", carries" : string.Empty) + (snap ? string.Empty : ", free");
        }
#endif

        /// <summary>Something out of a crate (a number below zero), or something that stands in the room.</summary>
        private void Begin(HomePiece piece, long id, FittingKind what, Fitting fitting)
        {
            End();
            shownId = id;
            shownFitting = piece == null;
            shownPiece = piece;
            design = piece != null ? FurnitureBook.Of(piece.item) : null;
            kind = what;
            Vector2 floor = shownFitting ? ShopFloor.Size(what) : Vector2.zero;
            size = shownFitting ? new Vector3(floor.x, WorkRooms.HeightOf(what), floor.y) : new Vector3(design.width, design.height, design.depth);
            turnedByHand = id > 0;
            locked = false;
            why = null;
            checkAgain = 0f;
            stage = Stage.None;
            startedFrame = Time.frameCount;
            Transform eye = Camera.main.transform;
            if (id > 0)
            {
                at = piece != null ? new Vector3(piece.x, piece.y, piece.z) : new Vector3(fitting.x, 0f, fitting.z);
                turn = piece != null ? piece.turn : fitting.turn;
                Lock(eye, FreeAfterGrab);
                Lift(id);
            }
            else
            {
                facing = Facing(eye);
                turn = facing;
            }
            shape = Shape();
            good = Outline(new Color32(80, 200, 110, 0), true);
            bad = Outline(new Color32(214, 74, 62, 0), true);
        }

        /// <summary>Nothing is being placed any more.</summary>
        private void End()
        {
            if (shape != null)
            {
                body.Clear();
                IslandWorld.Free(shape);
                IslandWorld.Free(good);
                IslandWorld.Free(bad);
                Lift(0);
            }
            shape = good = bad = null;
            shownId = 0;
            stage = Stage.None;
            Mark(null, null);
        }

        private int Facing(Transform eye)
        {
            return (Mathf.RoundToInt((eye.eulerAngles.y + 180f - spot.building.yaw) / 90f) * 90 % 360 + 360) % 360;
        }

        private void Lift(long id)
        {
            if (spot == null)
            {
                return;
            }
            if (shownFitting)
            {
                ShopScene.Lift(spot.number - HomeBook.Work, id);
            }
            else
            {
                HomeScene.Lift(spot.number, id);
            }
        }

        private void Lock(Transform eye, float angle)
        {
            locked = true;
            lockAngle = angle;
            lockWay = eye.forward;
            lockFrom = eye.position;
        }

        /// <summary>Every frame while something is being placed.</summary>
        private void Follow(Transform eye)
        {
            IslandBuilding b = spot.building;
            bool changed = Turn();
            changed |= Nudge(eye);
            if (locked && (Vector3.Angle(lockWay, eye.forward) > lockAngle || (eye.position - lockFrom).sqrMagnitude > StepAway * StepAway))
            {
                locked = false;
            }
            IReadOnlyList<HomePiece> others = HomeScene.PiecesOf(spot.number) ?? Nothing;
            spot.crates = crates;
            if (!locked)
            {
                Vector3 from = b.Local(eye.position);
                Vector3 along = b.Local(eye.position + eye.forward) - from;
                int before = turn;
                if (!turnedByHand && !OnWall)
                {
                    // It only turns along when somebody clearly looks another way, so on a corner it does not go back and forth.
                    facing = Mathf.Abs(Mathf.DeltaAngle(facing, eye.eulerAngles.y + 180f - b.yaw)) > 60f ? Facing(eye) : facing;
                    turn = facing;
                }
                Vector3 now = shownFitting ? HomeFloor.Fit(spot, others, kind, from, along, snap, shownId, !turnedByHand, ref turn) : HomeFloor.Fit(spot, others, design, from, along, snap, shownId, !turnedByHand, ref turn);
                changed |= now != at || before != turn;
                at = now;
            }
            if (changed || Time.unscaledTime >= checkAgain)
            {
                checkAgain = Time.unscaledTime + 0.25f;
                why = WhyNot(others);
            }
            spot.crates = null;
            Show(b);
            if (why == null && Time.frameCount > startedFrame + 1 && confirm.WasPressedThisFrame() && !LifeClient.Waiting)
            {
                HomeFloor.Pack(at.x, at.y, at.z, turn, out int packed, out int rest);
                LifeNet.Instance?.Ask(shownFitting ? LifeAsk.PlaceFitting : LifeAsk.PlacePiece, shownId, packed, rest);
                stage = Stage.Asked;
                stageEnds = Time.unscaledTime + LandSeconds * 2f;
            }
        }

        private string WhyNot(IReadOnlyList<HomePiece> others)
        {
            if (!shownFitting)
            {
                return HomeFloor.WhyNot(spot, others, design, at.x, at.y, at.z, turn, shownId)
                    ?? (design.Flat || design.Small || at.y > 1.5f || design.OnWall && design.depth < 0.2f ? null : WhoStands(HomeFloor.Foot(design, at.x, at.z, turn)));
            }
            IReadOnlyList<Fitting> fittings = spot.fittings ?? NoFittings;
            return ShopFloor.WhyNot(spot.building, fittings, kind, at.x, at.z, turn, shownId) ?? HomeFloor.WhyNoFitting(others, kind, at.x, at.z, turn)
                ?? (HomeFloor.InCrate(spot, ShopFloor.Box(kind, at.x, at.z, turn), 0f, size.y) ? "A crate is in the way." : null) ?? WhoStands(ShopFloor.Box(kind, at.x, at.z, turn));
        }

        /// <summary>The server does not put things on top of people, so this says it before.</summary>
        private string WhoStands(FloorBox foot)
        {
            foreach (KeyValuePair<ulong, NetworkObject> pair in PlayerRegistry.Everybody)
            {
                if (pair.Value == null)
                {
                    continue;
                }
                Vector3 p = spot.building.Local(pair.Value.transform.position);
                if (p.y > -1f && p.y < 1.5f && foot.Cuts(new FloorBox(p.x, p.z, 0.6f, 0.6f, 0f)))
                {
                    return pair.Value.IsOwner ? "You stand there yourself: step back a little." : "Somebody stands there.";
                }
            }
            return null;
        }

        private void Show(IslandBuilding b)
        {
            Vector3 place = b.World(at);
            Quaternion facing = Quaternion.Euler(0f, b.yaw + turn, 0f);
            shape.SetActive(true);
            good.SetActive(why == null && stage == Stage.None);
            bad.SetActive(why != null && stage == Stage.None);
            shape.transform.SetPositionAndRotation(place, facing);
            (why == null ? good : bad).transform.SetPositionAndRotation(place, facing);
        }

        /// <summary>One press is one step; holding it turns on. The wheel turns both ways, in smaller steps.</summary>
        private bool Turn()
        {
            if (OnWall)
            {
                return false;
            }
            int before = turn;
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
                int small = snap ? WheelTurn : HomeFloor.TurnStep;
                turn = ((Mathf.RoundToInt(turn / (float)small) + (rolled > 0f ? 1 : -1)) * small % 360 + 360) % 360;
            }
            turnedByHand |= turn != before;
            return turn != before;
        }

        private const int WheelTurn = 15;

        /// <summary>A centimetre to a side, ahead or back as somebody looks at it. On a wall ahead and back are up and down.</summary>
        private bool Nudge(Transform eye)
        {
            int way = -1;
            for (int i = 0; i < nudges.Length; i++)
            {
                if (nudges[i].WasPressedThisFrame())
                {
                    way = i;
                    nudgeAgain = Time.unscaledTime + HoldDelay;
                }
                else if (nudges[i].IsPressed() && Time.unscaledTime >= nudgeAgain)
                {
                    way = i;
                    nudgeAgain = Time.unscaledTime + HoldStep;
                }
            }
            if (way < 0)
            {
                return false;
            }
            Vector3 right = spot.building.Local(spot.building.Origin + eye.right) - spot.building.Local(spot.building.Origin);
            right = Mathf.Abs(right.x) >= Mathf.Abs(right.z) ? new Vector3(Mathf.Sign(right.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(right.z));
            Vector3 ahead = OnWall ? Vector3.up : new Vector3(-right.z, 0f, right.x);
            at += (way < 2 ? right * (way == 0 ? -1f : 1f) : ahead * (way == 2 ? 1f : -1f)) * HomeFloor.Step;
            at = new Vector3(HomeFloor.Steps(at.x) * HomeFloor.Step, Mathf.Max(0f, HomeFloor.Steps(at.y) * HomeFloor.Step), HomeFloor.Steps(at.z) * HomeFloor.Step);
            Lock(eye, FreeAfterNudge);
            return true;
        }

        // ---------------------------------------------------------------- it was put down

        private void OnAnswer(string text)
        {
            if (stage == Stage.Asked)
            {
                stage = string.IsNullOrEmpty(text) ? Stage.Taken : Stage.None;
                stageEnds = Time.unscaledTime + LandSeconds;
            }
        }

        /// <summary>After it was put down the preview stays until the room itself shows it, so nothing blinks. True while that takes.</summary>
        private bool Landing()
        {
            if (stage == Stage.None)
            {
                return false;
            }
            if (!Showing || Time.unscaledTime > stageEnds)
            {
                End();
                return false;
            }
            good.SetActive(false);
            bad.SetActive(false);
            if (stage == Stage.Taken && Arrived())
            {
                Lift(0);
                stage = Stage.Drawing;
            }
            else if (stage == Stage.Drawing && (shownFitting ? ShopScene.Drawn(spot.number - HomeBook.Work) : HomeScene.Drawn(spot.number)))
            {
                End();
                return false;
            }
            return true;
        }

        private bool Arrived()
        {
            if (shownFitting)
            {
                IReadOnlyList<Fitting> all = ShopScene.FittingsOf(spot.number - HomeBook.Work);
                for (int i = 0; all != null && i < all.Count; i++)
                {
                    if (all[i].kind == kind && Mathf.Abs(all[i].x - at.x) < 0.006f && Mathf.Abs(all[i].z - at.z) < 0.006f && all[i].turn == turn)
                    {
                        return true;
                    }
                }
                return false;
            }
            IReadOnlyList<HomePiece> pieces = HomeScene.PiecesOf(spot.number) ?? Nothing;
            for (int i = 0; i < pieces.Count; i++)
            {
                HomePiece p = pieces[i];
                if (p.item == shownPiece.item && Mathf.Abs(p.x - at.x) < 0.006f && Mathf.Abs(p.y - at.y) < 0.006f && Mathf.Abs(p.z - at.z) < 0.006f && p.turn == turn)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- shapes

        /// <summary>It as it will look, with what stands on it.</summary>
        private GameObject Shape()
        {
            CityMesh m = new CityMesh { Cut = 100f, EdgeCut = 0f };
            RoomKit k = new RoomKit(m, new IslandBuilding { kind = "ghost" }, 0.8f);
            if (shownFitting)
            {
                WorkRooms.Fitting(k, new Fitting { kind = kind, places = new StockPlace[ShopFloor.PlacesOf(kind)] });
            }
            else
            {
                FurnitureLooks.Draw(k, design, FurnitureBook.StarOf(shownPiece.item), shownPiece);
                IReadOnlyList<HomePiece> others = HomeScene.PiecesOf(spot.number) ?? Nothing;
                FloorBox foot = HomeFloor.Foot(design, shownPiece.x, shownPiece.z, shownPiece.turn);
                for (int i = 0; shownId > 0 && i < others.Count; i++)
                {
                    HomePiece o = others[i];
                    if (o.id != shownId && HomeFloor.StandsOn(o, shownPiece))
                    {
                        Vector2 own = foot.To(new Vector2(o.x, o.z));
                        k.Begin(own.x, o.y - shownPiece.y, own.y, o.turn - shownPiece.turn);
                        FurnitureLooks.Draw(k, FurnitureBook.Of(o.item), FurnitureBook.StarOf(o.item), o);
                        k.End();
                    }
                }
            }
            GameObject go = m.Empty ? new GameObject("Shape") : IslandWorld.MeshObject(transform, "Shape", m.ToMesh("Shape"), IslandWorld.Material, false);
            if (shownFitting && ShopFloor.IsMannequin(kind))
            {
                // With the clothes that it wears, when it is moved.
                body.Preview(go.transform, new Fitting { kind = kind, placed = true, places = FittingOf(spot.number - HomeBook.Work, shownId)?.places ?? new StockPlace[ShopFloor.PlacesOf(kind)] });
            }
            go.SetActive(false);
            return go;
        }

        /// <summary>The edges of it, with a bar at the side that will be the front.</summary>
        private GameObject Outline(Color32 colour, bool front)
        {
            float x = size.x * 0.5f;
            float z = size.z * 0.5f;
            float h = size.y;
            CityMesh m = new CityMesh { Kind = SurfaceKind.Lit };
            float t = Mathf.Clamp(Mathf.Min(x, h) * 0.12f, 0.003f, 0.012f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    m.Box(new Vector3(sx * x - t, 0f, sz * z - t), new Vector3(sx * x + t, h, sz * z + t), colour);
                }
                m.Box(new Vector3(-x, 0.01f, sx * z - t), new Vector3(x, 0.01f + 2f * t, sx * z + t), colour);
                m.Box(new Vector3(-x, h - 2f * t, sx * z - t), new Vector3(x, h, sx * z + t), colour);
                m.Box(new Vector3(sx * x - t, h - 2f * t, -z), new Vector3(sx * x + t, h, z), colour);
                m.Box(new Vector3(sx * x - t, 0.01f, -z), new Vector3(sx * x + t, 0.01f + 2f * t, z), colour);
            }
            if (front && (shownFitting || design != null && !design.OnWall && !design.OnCeiling))
            {
                float bar = Mathf.Min(0.1f, x * 0.4f);
                m.Box(new Vector3(-bar, 0.005f, z), new Vector3(bar, 0.02f, z + bar * 2f), colour);
            }
            GameObject go = IslandWorld.MeshObject(transform, "Outline", m.ToMesh("Outline"), IslandWorld.Material, false);
            go.SetActive(false);
            return go;
        }

        /// <summary>A white outline around what somebody looks at.</summary>
        private void Mark(HomePieceUse piece, ShopFittingUse fitting)
        {
            HomePiece p = piece != null && spot != null ? HomeScene.Find(spot.number, piece.Id) : null;
            Fitting f = fitting != null && spot != null ? FittingOf(spot.number - HomeBook.Work, fitting.Id) : null;
            if (p == markedPiece && f == markedFitting)
            {
                return;
            }
            markedPiece = p;
            markedFitting = f;
            if (mark != null)
            {
                IslandWorld.Free(mark);
                mark = null;
            }
            if (p == null && f == null)
            {
                return;
            }
            FurnitureDesign d = p != null ? FurnitureBook.Of(p.item) : null;
            Vector2 floor = f != null ? ShopFloor.Size(f.kind) : Vector2.zero;
            size = f != null ? new Vector3(floor.x, WorkRooms.HeightOf(f.kind), floor.y) : new Vector3(d.width, d.height, d.depth);
            size += Vector3.one * 0.02f;
            IslandBuilding b = spot.building;
            mark = Outline(new Color32(240, 236, 220, 0), false);
            mark.transform.SetPositionAndRotation(b.World(p != null ? new Vector3(p.x, p.y, p.z) : new Vector3(f.x, 0f, f.z)), Quaternion.Euler(0f, b.yaw + (p != null ? p.turn : f.turn), 0f));
            mark.SetActive(true);
        }
    }
}
