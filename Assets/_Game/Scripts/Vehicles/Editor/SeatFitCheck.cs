using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using UnityEngine;

namespace CityGame.Vehicles.Editor
{
    /// <summary>
    /// Puts the real body mesh of a look in a seat with the real animator and measures every vertex against the inside of the car: how far it
    /// goes through the roof or the glass, the sides or the floor.
    /// </summary>
    public sealed class SeatFitCheck : System.IDisposable
    {
        private readonly GameObject root = new GameObject("SeatFitCheck") { hideFlags = HideFlags.HideAndDontSave };
        private readonly CharacterRig rig;
        private readonly Dictionary<ulong, Mesh> meshes = new Dictionary<ulong, Mesh>();
        private readonly SeatPose fit = new SeatPose();
        private readonly List<Vector3> vertices = new List<Vector3>();

        public SeatFitCheck()
        {
            rig = new CharacterRig(root.transform);
        }

        public SeatPose Fit => fit;

        /// <summary>The worst distances in metres (positive: through it).</summary>
        public float Roof { get; private set; }
        public float Side { get; private set; }
        public float Floor { get; private set; }

        public void Measure(CabinLayout cabin, int seat, CharacterLooks looks)
        {
            ulong key = CharacterMeshCache.Key(looks);
            if (!meshes.TryGetValue(key, out Mesh mesh))
            {
                mesh = CharacterMeshBuilder.Create(looks);
                meshes.Add(key, mesh);
            }
            Vector3 size = CharacterMeshBuilder.Scale(looks);
            SeatFit.Solve(cabin, seat, looks.bodyType, size, fit);
            rig.Fit(looks.bodyType);
            rig.ScaleHead(CharacterMeshBuilder.HeadScale(looks));
            CharacterAnimator animator = new CharacterAnimator(size.y);
            animator.Inputs.seated = true;
            animator.Inputs.grounded = true;
            animator.Inputs.fit = fit;
            animator.Inputs.seatTurn = Quaternion.identity;
            animator.Snap();
            animator.Update(0.02f, false);
            rig.Apply(animator.Pose);
            root.transform.localScale = Vector3.Scale(size, fit.squeeze);
            root.transform.localPosition = cabin.seats.SeatFeet(seat);
            mesh.GetVertices(vertices);
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] rest = mesh.bindposes;
            Matrix4x4[] bones = new Matrix4x4[rest.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = rig.Bones[i].localToWorldMatrix * rest[i];
            }
            Roof = Side = Floor = -1f;
            for (int i = 0; i < weights.Length; i++)
            {
                Vector3 p = bones[weights[i].boneIndex0].MultiplyPoint3x4(vertices[i]);
                Roof = Mathf.Max(Roof, p.y - cabin.CeilingAt(p.z));
                Side = Mathf.Max(Side, Mathf.Abs(p.x) - cabin.HalfWidthAt(p.y));
                Floor = Mathf.Max(Floor, cabin.floorY - p.y);
            }
        }

        /// <summary>Every seat of a model with every body type, the smallest and biggest height and width, and the highest hair. Returns what sticks out.</summary>
        public string CheckModel(VehicleModelConfig model, float allowed, out int tried, out float narrowest)
        {
            CabinLayout cabin = new CabinLayout(model);
            string problems = string.Empty;
            tried = 0;
            narrowest = 1f;
            for (int seat = 0; seat < cabin.seats.seats; seat++)
            {
                for (byte type = 0; type < CharacterCatalog.BodyTypes.Length; type++)
                {
                    for (int h = 0; h < 3; h++)
                    {
                        for (int w = 0; w < 3; w++)
                        {
                            CharacterLooks looks = CharacterLooks.Default;
                            looks.bodyType = type;
                            looks.height = (byte)(h * (CharacterCatalog.HeightSteps - 1) / 2);
                            looks.width = w == 0 ? CharacterCatalog.NarrowestPercent : w == 1 ? CharacterCatalog.DefaultWidth : CharacterCatalog.WidestPercent;
                            looks.hairStyle = (byte)(w == 1 ? 8 : w == 2 ? 4 : 7);
                            Measure(cabin, seat, looks);
                            tried++;
                            narrowest = Mathf.Min(narrowest, fit.squeeze.x);
                            if (Roof > allowed || Side > allowed || Floor > allowed)
                            {
                                problems += "\n    " + model.id + " seat " + seat + " " + CharacterCatalog.BodyTypes[type] + " " + CharacterCatalog.HeightLabel(looks.height) + " "
                                    + looks.width + " %: roof " + (Roof * 100f).ToString("0.0") + " side " + (Side * 100f).ToString("0.0") + " floor " + (Floor * 100f).ToString("0.0")
                                    + " cm (lean " + fit.recline + ", squeeze " + fit.squeeze.ToString("F2") + ")";
                            }
                        }
                    }
                }
            }
            return problems;
        }

        public void Dispose()
        {
            foreach (Mesh mesh in meshes.Values)
            {
                Object.DestroyImmediate(mesh);
            }
            Object.DestroyImmediate(root);
        }
    }
}
