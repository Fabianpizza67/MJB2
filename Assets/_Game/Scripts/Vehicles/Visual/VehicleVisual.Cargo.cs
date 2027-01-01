using CityGame.Freight.Scene;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The back of a van while somebody can look into it: the two doors on their hinges, and the crates that are loaded.</summary>
    public sealed partial class VehicleVisual
    {
        private const float RearSeconds = 0.7f;
        private const float RearDegrees = 112f;

        private readonly Transform[] rearHinges = new Transform[2];
        private readonly MeshFilter[] rearLeaves = new MeshFilter[2];
        private MeshRenderer[] load;
        private float rearSwing;
        private int loadShown = -1;

        /// <summary>0 shut, 1 open.</summary>
        public float RearSwing => rearSwing;

        private void ShowCargo()
        {
            if (!net.HasCargoSpace)
            {
                return;
            }
            bool gone = VehicleLooseParts.Has(shownMissing, VehicleLooseParts.Boot);
            float to = net.RearOpen && !gone ? 1f : 0f;
            bool before = rearSwing > 0f;
            rearSwing = gone ? 0f : Mathf.MoveTowards(rearSwing, to, Time.deltaTime / RearSeconds);
            bool open = rearSwing > 0f;
            if (open != before)
            {
                openDoors = (ushort)(open ? openDoors | 1 << VehicleLooseParts.Boot : openDoors & ~(1 << VehicleLooseParts.Boot));
                OpeningsChanged();
            }
            if (open || before)
            {
                ShowLeaves(open);
            }
            int crates = open || gone || VehicleNet.LocalCargo == net ? net.Crates : 0;
            if (crates != loadShown)
            {
                loadShown = crates;
                ShowLoad(crates);
            }
        }

        private void ShowLeaves(bool open)
        {
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                if (rearHinges[i] == null)
                {
                    rearHinges[i] = new GameObject("BackDoor").transform;
                    rearHinges[i].SetParent(transform, false);
                    rearHinges[i].localPosition = new Vector3(side * CargoRoom.Of(net.Model).doorHalf, 0f, VanCargo.Rear(net.Model));
                    Part("Leaf", out rearLeaves[i], rearHinges[i]);
                }
                if (rearHinges[i].gameObject.activeSelf != open)
                {
                    rearHinges[i].gameObject.SetActive(open);
                }
                if (open)
                {
                    rearLeaves[i].sharedMesh = meshes.BackDoor(i, bodyDetail);
                    MeshRenderer r = rearLeaves[i].GetComponent<MeshRenderer>();
                    r.sharedMaterial = bodyRenderer.sharedMaterial;
                    rearHinges[i].localRotation = Quaternion.Euler(0f, -side * RearDegrees * Mathf.SmoothStep(0f, 1f, rearSwing), 0f);
                }
            }
        }

        private void ShowLoad(int crates)
        {
            int most = Mathf.Max(net.Model.crates, 0);
            if (load == null)
            {
                if (crates == 0)
                {
                    return;
                }
                load = new MeshRenderer[most];
            }
            for (int i = 0; i < load.Length; i++)
            {
                bool on = i < crates;
                if (on && load[i] == null)
                {
                    load[i] = Part("Crate", out MeshFilter filter, transform);
                    filter.sharedMesh = CrateShapes.Of(false, false);
                    load[i].sharedMaterial = CityGame.Characters.Body.CharacterMeshCache.WorldMaterial;
                    load[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    load[i].transform.localPosition = VanCargo.CrateAt(net.Model, i);
                }
                if (load[i] != null && load[i].enabled != on)
                {
                    load[i].enabled = on;
                }
            }
        }
    }
}
