using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What crashes do to the look of a car: dents, broken glass, smoke, and parts that are gone. Only works when something changed.</summary>
    public sealed partial class VehicleVisual
    {
        private Mesh dentedMesh;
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
                    VehicleLoosePieces.Drop(net, meshes, part, materials, velocity);
                }
            }
            bool changed = missing != shownMissing;
            shownMissing = missing;
            if (missing == 0)
            {
                glassFilter.sharedMesh = meshes.glass;
            }
            else if (changed || openGlass == null)
            {
                if (openGlass == null)
                {
                    openGlass = Instantiate(meshes.glass);
                }
                openGlass.SetTriangles(meshes.GlassWithout(missing), 0);
                glassFilter.sharedMesh = openGlass;
            }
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
            if (key == appliedDamage)
            {
                return;
            }
            appliedDamage = key;
            ShowMissing(missing, gone, shown);
            if (materials != null)
            {
                glassRenderer.sharedMaterial = status.Part(VehicleParts.Windows) < 40 ? materials.glassBroken : materials.glass;
            }
            ApplyDents(status);
            for (int g = 0; g < lampState.Length; g++)
            {
                lampState[g] = -1;
            }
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
            if (front + rear + left + right <= 0.001f && shownMissing == 0)
            {
                bodyFilter.sharedMesh = meshes.body;
                return;
            }
            if (dentedMesh == null)
            {
                dentedMesh = Instantiate(meshes.body);
                dentedMesh.name = meshes.body.name + " dented";
                dentedVertices = new Vector3[meshes.bodyVertices.Length];
                dentedMissing = 0;
            }
            VehicleStyle s = meshes.style;
            Vector3[] source = meshes.bodyVertices;
            byte[] regions = meshes.bodyRegions;
            for (int i = 0; i < source.Length; i++)
            {
                Vector3 v = source[i];
                float wobble = 0.6f + 0.4f * Mathf.Sin(v.x * 17f + v.y * 23f + v.z * 11f);
                switch (regions[i])
                {
                    case 1:
                        v.z -= front * 0.22f * wobble * Mathf.Clamp01((v.z - s.frontAxleZ * 0.5f) / (s.halfLength - s.frontAxleZ * 0.5f));
                        v.y -= front * 0.04f * wobble;
                        break;
                    case 2:
                        v.z += rear * 0.2f * wobble * Mathf.Clamp01((-v.z + s.rearAxleZ * 0.5f) / (s.halfLength + s.rearAxleZ * 0.5f));
                        break;
                    case 3:
                        v.x += left * 0.12f * wobble * Mathf.Clamp01((-v.x) / s.halfWidth);
                        break;
                    case 4:
                        v.x -= right * 0.12f * wobble * Mathf.Clamp01(v.x / s.halfWidth);
                        break;
                }
                dentedVertices[i] = v;
            }
            dentedMesh.vertices = dentedVertices;
            if (dentedMissing != shownMissing)
            {
                dentedMissing = shownMissing;
                dentedMesh.SetTriangles(meshes.BodyWithout(shownMissing), 0, false);
            }
            dentedMesh.RecalculateBounds();
            bodyFilter.sharedMesh = dentedMesh;
        }
    }
}
