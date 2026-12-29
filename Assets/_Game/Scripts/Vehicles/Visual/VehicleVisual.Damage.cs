using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What crashes do to the look of a car: dents, broken glass, smoke, and parts that are gone. Only works when something changed.</summary>
    public sealed partial class VehicleVisual
    {
        private Mesh dentedMesh;
        private CarBodyMesh dentedOf;
        private Vector3[] dentedVertices;
        private ushort dentedMissing;
        private Mesh openGlass;
        private ulong appliedDamage = ulong.MaxValue;
        private ushort shownMissing;
        /// <summary>The missing parts this car had when it was last looked at; -1 before the first time, so old damage does not fall off again.</summary>
        private int knownGone = -1;
        private ParticleSystem smoke;

        private void ForgetDamage()
        {
            if (dentedMesh != null)
            {
                Destroy(dentedMesh);
                dentedMesh = null;
            }
            if (openGlass != null)
            {
                Destroy(openGlass);
                openGlass = null;
            }
            appliedDamage = ulong.MaxValue;
        }

        /// <summary>Takes the missing parts off the drawn car, and lets parts that just came off fall.</summary>
        private void ShowMissing(ushort missing, ushort gone, in VehicleSnapshot shown)
        {
            int fresh = knownGone >= 0 && missing != 0 ? gone & ~knownGone : 0;
            knownGone = gone;
            Vector3 velocity = transform.forward * shown.speed;
            for (int part = 0; fresh != 0 && part < VehicleLooseParts.Count; part++)
            {
                if ((fresh & (1 << part)) != 0)
                {
                    VehicleLoosePieces.Drop(net, meshes, bodyDetail, part, materials, velocity);
                }
            }
            bool changed = missing != shownMissing;
            shownMissing = missing;
            ShowGlass();
            if (changed)
            {
                interiorStale = true;
                RebuildPlate();
                if (mirrors != null)
                {
                    // Made again without the glass of a lost mirror.
                    mirrors.Release();
                    mirrors = null;
                }
            }
        }

        private void ShowDamage(VehicleStatus status, in VehicleSnapshot shown)
        {
            ushort gone = net.MissingParts;
            ushort missing = VehicleClientSettings.PartsDetail == LoosePartsDetail.Off ? (ushort)0 : gone;
            ulong key = missing;
            for (int i = 0; i < VehicleParts.Count; i++)
            {
                key = key * 31UL + status.Part(i);
            }
            byte windows = net.Tuning[TuningPart.Windows];
            if (windows != 0)
            {
                key = key * 31UL + windows * 2UL + (net.HasLocalPlayer ? 1UL : 0UL);
            }
            if (key == appliedDamage)
            {
                return;
            }
            appliedDamage = key;
            ShowMissing(missing, gone, shown);
            ShowPanes(status, gone, shown);
            ApplyDents(status);
            ForgetLamps();
            bool smoking = status.Part(VehicleParts.Engine) < VehicleConfigStore.Current.damage.smoke_below;
            if (smoking && smoke == null)
            {
                smoke = VehicleSmoke.Create(transform, meshes.smokePoint, materials != null ? materials.smoke : null);
            }
            if (smoke != null)
            {
                ParticleSystem.EmissionModule emission = smoke.emission;
                emission.rateOverTime = smoking ? Mathf.Lerp(10f, 3f, status.Part(VehicleParts.Engine) / 30f) : 0f;
            }
        }

        /// <summary>Pushes the body in where it was hit: the front, back or sides, deeper the more a part group lost.</summary>
        private void ApplyDents(VehicleStatus status)
        {
            float front = (100 - status.Part(VehicleParts.Front)) / 100f;
            float rear = (100 - status.Part(VehicleParts.Rear)) / 100f;
            float left = (100 - status.Part(VehicleParts.Left)) / 100f;
            float right = (100 - status.Part(VehicleParts.Right)) / 100f;
            CarBodyMesh body = meshes.Body(bodyDetail);
            if (front + rear + left + right <= 0.001f && HiddenParts == 0)
            {
                bodyFilter.sharedMesh = body.mesh;
                return;
            }
            if (dentedMesh == null || dentedOf != body)
            {
                if (dentedMesh != null)
                {
                    Destroy(dentedMesh);
                }
                dentedOf = body;
                dentedMesh = Instantiate(body.mesh);
                dentedMesh.name = body.mesh.name + " dented";
                dentedVertices = new Vector3[body.vertices.Length];
                dentedMissing = 0;
            }
            VehicleStyle s = meshes.style;
            for (int i = 0; i < dentedVertices.Length; i++)
            {
                dentedVertices[i] = body.regions[i] == 0 ? body.vertices[i] : Dented(body.vertices[i], s, front, rear, left, right);
            }
            dentedMesh.vertices = dentedVertices;
            if (dentedMissing != HiddenParts)
            {
                dentedMissing = HiddenParts;
                dentedMesh.SetTriangles(meshes.BodyWithout(HiddenParts, bodyDetail), 0, false);
            }
            dentedMesh.RecalculateBounds();
            bodyFilter.sharedMesh = dentedMesh;
        }

        /// <summary>
        /// Where a point of the body ends up. Only the place counts, so pieces that meet stay together; towards the windows, the sill and the
        /// wheels the dent runs out. Always inwards: a dent never reaches a wheel from outside.
        /// </summary>
        public static Vector3 Dented(Vector3 v, VehicleStyle s, float front, float rear, float left, float right)
        {
            float wobble = 0.6f + 0.4f * Mathf.Sin(v.x * 17f + v.y * 23f + v.z * 11f);
            float nose = Mathf.Clamp01((v.z - s.windshieldBottomZ) / (s.halfLength - s.windshieldBottomZ));
            float tail = Mathf.Clamp01((s.rearAxleZ - v.z) / (s.halfLength + s.rearAxleZ));
            float door = Mathf.Sin(Mathf.Clamp01((v.y - s.bottomY) / (s.beltY - s.bottomY)) * Mathf.PI) * Mathf.Clamp01((Mathf.Abs(v.x) - s.halfWidth * 0.7f) / (s.halfWidth * 0.25f));
            v.z += (rear * 0.2f * tail - front * 0.22f * nose) * wobble;
            v.y -= front * 0.04f * wobble * nose;
            v.x -= Mathf.Sign(v.x) * (v.x < 0f ? left : right) * 0.12f * wobble * door;
            return v;
        }
    }
}
