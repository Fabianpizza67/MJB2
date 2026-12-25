using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The doors that swing open when somebody gets in or out, and the side windows that slide down. A swinging door is a few extra pieces for
    /// about a second; its triangles are left out of the body, the glass and the interior meanwhile, the same way as a door that fell off.
    /// </summary>
    public sealed partial class VehicleVisual
    {
        public const float SwingSeconds = 1.1f;
        private const float OpenPart = 0.38f;
        private const float ClosePart = 0.6f;
        private const float OpenDegrees = 62f;
        private const float WindowSeconds = 1.6f;
        /// <summary>An open window leaves a small edge of glass.</summary>
        private const float OpenLeft = 0.04f;

        private sealed class Swing
        {
            public Transform hinge;
            public MeshRenderer body;
            public MeshRenderer inside;
            public MeshRenderer glass;
            public MeshFilter bodyMesh;
            public MeshFilter insideMesh;
            public MeshFilter glassMesh;
            public MeshFilter mirrorMesh;
            public MeshRenderer mirror;
            public float time;
            public bool open;
        }

        private readonly Swing[] swings = new Swing[4];
        private readonly float[] windowDown = new float[4];
        private Vector3[] glassVertices;
        private ushort openDoors;
        private ushort glassHidden;

        /// <summary>Triangles that are not drawn with the car itself: parts that are gone and doors that are swinging.</summary>
        private ushort HiddenParts => (ushort)(shownMissing | openDoors);

        /// <summary>How far a window is down, 0..1.</summary>
        public float WindowDown(int window)
        {
            return window >= 0 && window < windowDown.Length ? windowDown[window] : 0f;
        }

        /// <summary>The doors that are swinging now, one bit per loose part.</summary>
        public ushort OpenDoors => openDoors;

        /// <summary>The door somebody in a seat uses (a loose part number): their own, or the front one in a car without rear doors.</summary>
        public static int DoorOfSeat(int seat, bool rearDoors, float seatX)
        {
            bool left = seatX < -0.01f;
            bool rear = seat >= 2 && rearDoors;
            return left ? rear ? VehicleLooseParts.DoorRearLeft : VehicleLooseParts.DoorFrontLeft : rear ? VehicleLooseParts.DoorRearRight : VehicleLooseParts.DoorFrontRight;
        }

        /// <summary>Somebody gets in or out through this door. Again while it moves: it simply opens once more. A door that fell off does nothing.</summary>
        public void SwingDoor(int seat)
        {
            if (meshes == null || net == null || net.Layout == null || bodyDetail == CarDetail.Far)
            {
                return;
            }
            int part = DoorOfSeat(seat, meshes.style.rearDoors, net.Layout.seatTop[Mathf.Clamp(seat, 0, net.Layout.seats - 1)].x);
            LoosePieceMesh shape = VehicleLooseParts.Has(shownMissing, part) ? null : meshes.Loose(part, bodyDetail);
            if (shape == null)
            {
                return;
            }
            int at = part - VehicleLooseParts.DoorFrontLeft;
            Swing swing = swings[at] ?? (swings[at] = NewSwing());
            if (swing.open)
            {
                // Already moving for somebody else: hold it open a little longer instead of starting from shut.
                swing.time = Mathf.Min(swing.time, SwingSeconds * OpenPart);
                return;
            }
            swing.open = true;
            swing.time = 0f;
            float side = shape.centre.x < 0f ? -1f : 1f;
            Vector3 hinge = new Vector3(shape.centre.x + side * shape.size.x * 0.5f, 0f, shape.centre.z + shape.size.z * 0.5f);
            swing.hinge.localPosition = hinge;
            swing.hinge.localRotation = Quaternion.identity;
            Set(swing.body, swing.bodyMesh, shape.mesh, shape.centre - hinge, bodyRenderer.sharedMaterial);
            Set(swing.glass, swing.glassMesh, WindowDown(at) < 0.05f ? meshes.DoorGlass(part) : null, -hinge, glassRenderer.sharedMaterial);
            swing.glass.SetPropertyBlock(glassRenderer.HasPropertyBlock() ? paneBlock : null);
            Set(swing.inside, swing.insideMesh, interior != null && interiorRenderer.enabled ? interior.body.Door(part) : null, -hinge, interiorRenderer.sharedMaterial);
            int mirrorPart = part == VehicleLooseParts.DoorFrontLeft ? VehicleLooseParts.MirrorLeft : part == VehicleLooseParts.DoorFrontRight ? VehicleLooseParts.MirrorRight : -1;
            LoosePieceMesh mirror = mirrorPart >= 0 && !VehicleLooseParts.Has(shownMissing, mirrorPart) ? meshes.Loose(mirrorPart, bodyDetail) : null;
            Set(swing.mirror, swing.mirrorMesh, mirror?.mesh, mirror != null ? mirror.centre - hinge : Vector3.zero, bodyRenderer.sharedMaterial);
            openDoors |= (ushort)(1 << part | (mirror != null ? 1 << mirrorPart : 0));
            swing.hinge.gameObject.SetActive(true);
            OpeningsChanged();
        }

        private static void Set(MeshRenderer renderer, MeshFilter filter, Mesh mesh, Vector3 at, Material material)
        {
            renderer.enabled = mesh != null;
            filter.sharedMesh = mesh;
            renderer.transform.localPosition = at;
            renderer.sharedMaterial = material;
        }

        private Swing NewSwing()
        {
            Swing swing = new Swing { hinge = new GameObject("Door").transform };
            swing.hinge.SetParent(transform, false);
            swing.body = Part("DoorBody", out swing.bodyMesh, swing.hinge);
            swing.inside = Part("DoorInside", out swing.insideMesh, swing.hinge);
            swing.glass = Part("DoorGlass", out swing.glassMesh, swing.hinge);
            swing.mirror = Part("DoorMirror", out swing.mirrorMesh, swing.hinge);
            swing.glass.shadowCastingMode = swing.inside.shadowCastingMode = ShadowCastingMode.Off;
            return swing;
        }

        /// <summary>0 shut, 1 open, at a part 0..1 of the whole movement.</summary>
        public static float SwingOpen(float part)
        {
            float open = part < OpenPart ? part / OpenPart : part < ClosePart ? 1f : 1f - (part - ClosePart) / (1f - ClosePart);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(open));
        }

        private void ShowOpenings()
        {
            float dt = Time.deltaTime;
            bool closed = false;
            for (int i = 0; openDoors != 0 && i < swings.Length; i++)
            {
                Swing swing = swings[i];
                if (swing == null || !swing.open)
                {
                    continue;
                }
                swing.time += dt;
                int part = VehicleLooseParts.DoorFrontLeft + i;
                if (swing.time >= SwingSeconds || VehicleLooseParts.Has(shownMissing, part))
                {
                    swing.open = false;
                    swing.hinge.gameObject.SetActive(false);
                    int mirrorPart = i < 2 ? VehicleLooseParts.MirrorLeft + i : part;
                    openDoors &= (ushort)~(1 << part | 1 << mirrorPart);
                    closed = true;
                    continue;
                }
                float side = (i & 1) == 0 ? 1f : -1f;
                swing.hinge.localRotation = Quaternion.Euler(0f, side * OpenDegrees * SwingOpen(swing.time / SwingSeconds), 0f);
            }
            bool moved = false;
            VehicleCabin state = net.Cabin;
            for (int i = 0; i < windowDown.Length; i++)
            {
                float target = state.WindowOpen(i) ? 1f : 0f;
                if (windowDown[i] != target)
                {
                    windowDown[i] = Mathf.MoveTowards(windowDown[i], target, dt / WindowSeconds);
                    moved = true;
                }
            }
            if (closed)
            {
                OpeningsChanged();
            }
            else if (moved)
            {
                ShowGlass();
            }
        }

        /// <summary>A door started or stopped swinging: the body, the interior and the glass are drawn without or with it again.</summary>
        private void OpeningsChanged()
        {
            appliedDamage = ulong.MaxValue;
            interiorStale = true;
            ShowGlass();
        }

        private bool AnyWindowDown()
        {
            return windowDown[0] > 0f || windowDown[1] > 0f || windowDown[2] > 0f || windowDown[3] > 0f;
        }

        /// <summary>The shared glass while everything is shut and whole, otherwise a copy of this car's own.</summary>
        private void ShowGlass()
        {
            ushort hidden = HiddenParts;
            if (hidden == 0 && !AnyWindowDown())
            {
                glassFilter.sharedMesh = meshes.glass;
                return;
            }
            if (openGlass == null)
            {
                openGlass = Instantiate(meshes.glass);
                glassVertices = (Vector3[])meshes.glassVertices.Clone();
                glassHidden = 0;
            }
            if (glassHidden != hidden)
            {
                glassHidden = hidden;
                openGlass.SetTriangles(meshes.GlassWithout(hidden), 0);
            }
            for (int i = 0; i < windowDown.Length; i++)
            {
                int first = VehicleModelMeshes.FirstVertexOfWindow(i);
                float down = windowDown[i] * (1f - OpenLeft);
                Vector3[] shut = meshes.glassVertices;
                // Vertices 0 and 3 are the bottom corners, 1 and 2 the top ones above them.
                glassVertices[first + 1] = Vector3.Lerp(shut[first + 1], shut[first], down);
                glassVertices[first + 2] = Vector3.Lerp(shut[first + 2], shut[first + 3], down);
            }
            openGlass.SetVertices(glassVertices);
            glassFilter.sharedMesh = openGlass;
        }
    }
}
