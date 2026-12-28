using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.Nature
{
    /// <summary>
    /// Blades on the lawns and meadows near the player, on High and Ultra only: the ground itself is drawn a few times on top of itself in one instanced
    /// call (see CityLawn.shader), so no blade has to be planted and nothing about the ground changes. No allocations per frame.
    /// </summary>
    [DefaultExecutionOrder(610)]
    public sealed class GrassField : MonoBehaviour
    {
        private const int HighLayers = 9;
        private const int UltraLayers = 16;
        private const float HighReach = 20f;
        private const float UltraReach = 36f;
        private const float Tall = 0.085f;
        private static readonly int LawnId = Shader.PropertyToID("_CityLawn");
        private static readonly int ShoreId = Shader.PropertyToID("_CityShore");

        private struct Patch
        {
            public Renderer on;
            public Transform at;
            public Mesh mesh;
            public int part;
            /// <summary>Made for the blades only, so it is thrown away with them.</summary>
            public bool own;
            public bool shore;
        }

        private static readonly List<Patch> Patches = new List<Patch>();
        private static readonly HashSet<long> Known = new HashSet<long>();
        private static GrassField instance;

        private readonly Matrix4x4[] matrices = new Matrix4x4[UltraLayers];
        private Material blades;
        private MaterialPropertyBlock inland;
        private MaterialPropertyBlock coast;

        /// <summary>For tests: patches drawn in the last frame.</summary>
        public static int LastPatches { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Patches.Clear();
            Known.Clear();
            instance = null;
        }

        private static bool Ready()
        {
            if (!Application.isPlaying || Core.HeadlessMode.Active)
            {
                return false;
            }
            if (instance == null)
            {
                instance = new GameObject("GrassField").AddComponent<GrassField>();
            }
            return true;
        }

        /// <summary>One part of a mesh of the scene that is a lawn.</summary>
        public static void Add(Renderer renderer, int part)
        {
            long key = ((long)renderer.GetInstanceID() << 8) + part;
            if (!Known.Add(key) || !Ready() || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
            {
                return;
            }
            MeshRenderer mesh = renderer as MeshRenderer;
            int from = mesh != null && mesh.isPartOfStaticBatch ? mesh.subMeshStartIndex : 0;
            if (from + part < filter.sharedMesh.subMeshCount)
            {
                Patches.Add(new Patch { on = renderer, at = mesh != null && mesh.isPartOfStaticBatch ? null : renderer.transform, mesh = filter.sharedMesh, part = from + part });
            }
        }

        /// <summary>Meadows that are part of a bigger mesh: <paramref name="lawn"/> has only them, and goes when <paramref name="on"/> goes.</summary>
        public static void Add(Renderer on, Mesh lawn)
        {
            if (Ready())
            {
                Patches.Add(new Patch { on = on, at = on.transform, mesh = lawn, own = true });
            }
        }

        /// <summary>A piece of the coast, where the mesh itself says how much of it is sand.</summary>
        public static void AddShore(Renderer on, Mesh coast)
        {
            if (Ready())
            {
                Patches.Add(new Patch { on = on, at = on.transform, mesh = coast, shore = true });
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < Patches.Count; i++)
            {
                Drop(Patches[i]);
            }
            Patches.Clear();
            Known.Clear();
        }

        private static void Drop(Patch p)
        {
            if (p.own && p.mesh != null)
            {
                Destroy(p.mesh);
            }
        }

        private void LateUpdate()
        {
            LastPatches = 0;
            Camera eye = Camera.main;
            if (eye == null || QualityTier.Current != GraphicsPreset.High)
            {
                return;
            }
            if (blades == null)
            {
                blades = Resources.Load<Material>("World/Lawn");
                if (blades == null)
                {
                    enabled = false;
                    return;
                }
            }
            if (coast == null)
            {
                inland = new MaterialPropertyBlock();
                inland.SetFloat(ShoreId, 0f);
                coast = new MaterialPropertyBlock();
                coast.SetFloat(ShoreId, 1f);
            }
            bool ultra = QualityTier.Ultra;
            int layers = ultra ? UltraLayers : HighLayers;
            float reach = ultra ? UltraReach : HighReach;
            Vector3 from = eye.transform.position;
            Shader.SetGlobalVector(LawnId, new Vector4(layers, reach, Tall, 0f));
            for (int i = Patches.Count - 1; i >= 0; i--)
            {
                Patch p = Patches[i];
                if (p.on == null || p.mesh == null)
                {
                    Drop(p);
                    Patches[i] = Patches[Patches.Count - 1];
                    Patches.RemoveAt(Patches.Count - 1);
                    continue;
                }
                Bounds round = p.on.bounds;
                if (!p.on.enabled || !p.on.gameObject.activeInHierarchy || round.SqrDistance(from) > reach * reach)
                {
                    continue;
                }
                Matrix4x4 place = p.at != null ? p.at.localToWorldMatrix : Matrix4x4.identity;
                for (int k = 0; k < layers; k++)
                {
                    matrices[k] = place;
                }
                RenderParams how = new RenderParams(blades) { worldBounds = round, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = p.on.gameObject.layer, matProps = p.shore ? coast : inland };
                Graphics.RenderMeshInstanced(how, p.mesh, p.part, matrices, layers);
                LastPatches++;
            }
        }
    }
}
