using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What comes and goes on trailers and forklifts: the legs of a loose trailer, the load, the forks. Nothing is made before it is needed.</summary>
    public sealed partial class VehicleVisual
    {
        private const float ForkSeconds = 1.2f;
        private const float ForksLow = 0.08f;
        private const float ForksHigh = 0.55f;

        private MeshRenderer legs;
        private MeshRenderer forks;
        private MeshRenderer[] freight;
        private LoadLook freightLook;
        private int freightCount = -1;
        private bool freightSeen;
        private float forkHeight = ForksLow;

        private void ShowHaul()
        {
            VehicleModelConfig model = net.Model;
            bool lifter = model.kind == "lifter";
            if (!model.IsTrailer && !lifter)
            {
                return;
            }
            if (model.IsTrailer)
            {
                bool stands = !net.IsCoupled;
                if (stands && legs == null)
                {
                    legs = Loaded("Legs", TrailerBodies.Legs(meshes.style));
                }
                if (legs != null && legs.enabled != stands)
                {
                    legs.enabled = stands;
                }
            }
            VehicleHaul haul = net.Haul;
            if (lifter)
            {
                if (forks == null)
                {
                    forks = Loaded("Forks", LifterBody.Forks(meshes.style));
                }
                forkHeight = Mathf.MoveTowards(forkHeight, haul.look != LoadLook.None ? ForksHigh : ForksLow, Time.deltaTime / ForkSeconds);
                forks.transform.localPosition = new Vector3(0f, forkHeight, 0f);
            }
            // Behind closed doors nobody sees it. On an open floor it is there from any distance.
            bool seen = haul.look != LoadLook.None && (!net.HasCargoSpace || rearSwing > 0f || VehicleNet.LocalCargo == net);
            if (freightLook != haul.look || freightCount != haul.count || freightSeen != seen)
            {
                freightLook = haul.look;
                freightCount = haul.count;
                freightSeen = seen;
                Freight(model, seen ? haul.look : LoadLook.None, haul.count);
            }
            if (lifter && freight != null && freight[0] != null)
            {
                freight[0].transform.localPosition = new Vector3(0f, forkHeight + 0.05f, OnForks(meshes.style, haul.look));
            }
        }

        /// <summary>How far before the forklift its load hangs.</summary>
        private static float OnForks(VehicleStyle s, LoadLook look)
        {
            return LifterBody.MastZ(s) + 0.14f + HaulMeshes.SizeOf(look).z * 0.5f;
        }

        private MeshRenderer Loaded(string name, Mesh mesh)
        {
            MeshRenderer r = Part(name, out MeshFilter filter, transform);
            filter.sharedMesh = mesh;
            r.sharedMaterial = materials != null ? materials.body : null;
            return r;
        }

        private void Freight(VehicleModelConfig model, LoadLook look, int count)
        {
            Mesh mesh = HaulMeshes.Of(look);
            bool pallets = look == LoadLook.Pallets || look == LoadLook.Food;
            int most = mesh == null ? 0 : pallets && model.IsTrailer ? Mathf.Min(count, VanCargo.MostPallets) : 1;
            if (freight == null)
            {
                if (most == 0)
                {
                    return;
                }
                freight = new MeshRenderer[VanCargo.MostPallets];
            }
            for (int i = 0; i < freight.Length; i++)
            {
                bool on = i < most;
                if (on)
                {
                    if (freight[i] == null)
                    {
                        freight[i] = Loaded("Load", mesh);
                    }
                    freight[i].GetComponent<MeshFilter>().sharedMesh = mesh;
                    freight[i].transform.localPosition = pallets && model.IsTrailer ? VanCargo.PalletAt(model, i) : new Vector3(0f, TrailerShape.FloorY, 0.2f);
                }
                if (freight[i] != null && freight[i].enabled != on)
                {
                    freight[i].enabled = on;
                }
            }
        }
    }
}
