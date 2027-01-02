using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Companies.Scene
{
    /// <summary>
    /// The mannequins of one shop: the same body as people have, in one pale colour and standing still, with the clothes that the owner chose. Two that
    /// wear the same share one mesh.
    /// </summary>
    public sealed class ShopMannequins
    {
        private sealed class Doll
        {
            public GameObject go;
            public CharacterLooks looks;
            public int step;
        }

        private readonly List<Doll> dolls = new List<Doll>();

        public int Count => dolls.Count;

        /// <summary>What a mannequin looks like in the clothes that are on it.</summary>
        public static CharacterLooks LooksOf(Fitting f)
        {
            CharacterLooks looks = CharacterLooks.Default;
            looks.gender = (byte)(f.kind == FittingKind.MannequinWoman ? 0 : 1);
            looks.bodyType = (byte)(f.kind == FittingKind.MannequinWoman ? 0 : 1);
            looks.skinTone = CharacterCatalog.Mannequin;
            looks.faceShape = 1;
            looks.hairStyle = looks.facialHair = 0;
            WornClothes worn = new WornClothes { Dressed = true };
            for (int i = 0; i < f.places.Length; i++)
            {
                if (f.places[i] != null && ClothesCatalog.Of(f.places[i].item) != null)
                {
                    worn.Set((ClothesSlot)i, f.places[i].item, 0);
                }
            }
            looks.clothes = worn;
            return looks;
        }

        /// <summary>Makes what changed; one that stands where it stood and wears the same stays.</summary>
        public void Show(Transform room, IslandBuilding b, List<Fitting> fittings)
        {
            int step = Mathf.Min(1, CharacterMeshCache.Finest);
            int n = 0;
            for (int i = 0; i < fittings.Count; i++)
            {
                Fitting f = fittings[i];
                if (!f.placed || !ShopFloor.IsMannequin(f.kind))
                {
                    continue;
                }
                if (n == dolls.Count)
                {
                    dolls.Add(new Doll());
                }
                Doll d = dolls[n++];
                CharacterLooks looks = LooksOf(f);
                if (d.go == null || d.step != step || CharacterMeshCache.Key(d.looks) != CharacterMeshCache.Key(looks))
                {
                    Mesh mesh = CharacterMeshCache.Acquire(looks, step);
                    Free(d);
                    d.looks = looks;
                    d.step = step;
                    d.go = new GameObject("Mannequin");
                    d.go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer seen = d.go.AddComponent<MeshRenderer>();
                    seen.sharedMaterial = CharacterMeshCache.WorldMaterial;
                    seen.shadowCastingMode = ShadowCastingMode.Off;
                }
                d.go.transform.SetParent(room, false);
                d.go.transform.SetPositionAndRotation(b.World(new Vector3(f.x, WorkRooms.MannequinFoot, f.z)), Quaternion.Euler(0f, b.yaw + f.turn, 0f));
                d.go.transform.localScale = Vector3.one * (f.kind == FittingKind.MannequinWoman ? 0.95f : 1f);
            }
            while (dolls.Count > n)
            {
                Free(dolls[dolls.Count - 1]);
                dolls.RemoveAt(dolls.Count - 1);
            }
        }

        /// <summary>The body of one that is not in a shop yet: it stands on its foot in the space of the parent.</summary>
        public void Preview(Transform parent, Fitting f)
        {
            Show(parent, new IslandBuilding(), new List<Fitting> { f });
            for (int i = 0; i < dolls.Count; i++)
            {
                dolls[i].go.transform.localPosition = new Vector3(0f, WorkRooms.MannequinFoot, 0f);
                dolls[i].go.transform.localRotation = Quaternion.identity;
            }
        }

        private static void Free(Doll d)
        {
            if (d.go != null)
            {
                // The mesh is shared with others, so nobody who clears away the room may find it here.
                d.go.GetComponent<MeshFilter>().sharedMesh = null;
                CharacterMeshCache.Release(d.looks, d.step);
                if (Application.isPlaying)
                {
                    Object.Destroy(d.go);
                }
                else
                {
                    Object.DestroyImmediate(d.go);
                }
                d.go = null;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < dolls.Count; i++)
            {
                Free(dolls[i]);
            }
            dolls.Clear();
        }
    }
}
