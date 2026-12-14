using CityGame.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Shop
{
    /// <summary>
    /// Client-side drawing of the goods: at most 6 meshes per shelf slot (scaled by stock), the items on the
    /// checkout counter and the box the owner carries. Everything of one good is drawn with a single
    /// instanced call (Graphics.RenderMeshInstanced), so 24 slots cost about 8 draw calls instead of ~150.
    /// Matrices are rebuilt only when the shop state changes; nothing allocates per frame.
    /// </summary>
    public class ShopVisuals : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private const float ItemSpacing = 0.33f;
        private const int MaxCounterItems = 40;

        [SerializeField] private ShopController shop;
        [SerializeField] private Mesh boxMesh;
        [SerializeField] private Material boxMaterial;
        [SerializeField] private Vector3 carriedBoxSize = new Vector3(0.45f, 0.3f, 0.35f);
        [SerializeField, Tooltip("Price label text per shelf slot.")]
        private TMP_Text[] labels = new TMP_Text[0];

        private SlotState[] labelStates;

        private Matrix4x4[][] matrices;
        private int[] counts;
        private RenderParams[] renderParams;
        private RenderParams boxParams;
        private readonly Matrix4x4[] boxMatrix = new Matrix4x4[1];
        private int builtVersion = -1;
        private bool ready;

        private void Start()
        {
            ItemCatalog catalog = shop.Catalog;
            int perItem = shop.SlotCount * ShopRules.MaxVisiblePerSlot + MaxCounterItems;
            matrices = new Matrix4x4[catalog.Count][];
            counts = new int[catalog.Count];
            renderParams = new RenderParams[catalog.Count];
            Bounds bounds = new Bounds(shop.transform.TransformPoint(new Vector3(0f, 2f, 7f)), new Vector3(20f, 6f, 20f));
            for (int i = 0; i < catalog.Count; i++)
            {
                matrices[i] = new Matrix4x4[perItem];
                renderParams[i] = new RenderParams(catalog.Get(i).Material)
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = bounds
                };
            }
            boxParams = new RenderParams(boxMaterial)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, new Vector3(10000f, 1000f, 10000f))
            };
            labelStates = new SlotState[labels.Length];
            for (int i = 0; i < labelStates.Length; i++)
            {
                labelStates[i].price = -1;
            }
            ready = true;
        }

        private void LateUpdate()
        {
            if (!ready || !shop.IsSpawned || !NetworkManager.Singleton.IsClient)
            {
                return;
            }
            if (builtVersion != shop.Version)
            {
                builtVersion = shop.Version;
                Rebuild();
            }

            ItemCatalog catalog = shop.Catalog;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0)
                {
                    Graphics.RenderMeshInstanced(renderParams[i], catalog.Get(i).Mesh, 0, matrices[i], counts[i]);
                }
            }
            DrawCarriedBox();
        }

        private void Rebuild()
        {
            for (int i = 0; i < counts.Length; i++)
            {
                counts[i] = 0;
            }
            for (int slot = 0; slot < shop.SlotCount; slot++)
            {
                SlotState state = shop.GetSlot(slot);
                if (state.item == ItemCatalog.None || state.item >= counts.Length)
                {
                    continue;
                }
                int visible = ShopRules.VisibleCount(state.count);
                ItemDefinition definition = shop.Catalog.Get(state.item);
                Matrix4x4 anchor = shop.SlotAnchor(slot).localToWorldMatrix;
                for (int k = 0; k < visible; k++)
                {
                    float x = (k - (ShopRules.MaxVisiblePerSlot - 1) * 0.5f) * ItemSpacing;
                    Vector3 local = new Vector3(x, definition.Size.y * 0.5f + 0.002f, 0f);
                    Add(state.item, anchor * Matrix4x4.TRS(local, Quaternion.identity, definition.MeshScale));
                }
            }
            shop.AddCounterVisuals(this);
            UpdateLabels();
        }

        /// <summary>Only labels whose good or price changed get new text.</summary>
        private void UpdateLabels()
        {
            for (int slot = 0; slot < labels.Length && slot < shop.SlotCount; slot++)
            {
                SlotState state = shop.GetSlot(slot);
                if (state.item == labelStates[slot].item && state.price == labelStates[slot].price)
                {
                    continue;
                }
                labelStates[slot] = state;
                labels[slot].text = shop.LabelText(state);
            }
        }

        /// <summary>Adds one item mesh at a world matrix (used by the checkout to show items on the counter).</summary>
        public void Add(byte item, Matrix4x4 matrix)
        {
            if (item >= counts.Length || counts[item] >= matrices[item].Length)
            {
                return;
            }
            matrices[item][counts[item]] = matrix;
            counts[item]++;
        }

        private void DrawCarriedBox()
        {
            if (shop.BoxItem == ItemCatalog.None)
            {
                return;
            }
            NetworkObject carrier = PlayerRegistry.Get(shop.OwnerId);
            if (carrier == null)
            {
                return;
            }
            Transform t = carrier.transform;
            Vector3 position = t.position + t.forward * 0.45f + Vector3.up * 1.05f;
            boxMatrix[0] = Matrix4x4.TRS(position, t.rotation, carriedBoxSize);
            Graphics.RenderMeshInstanced(boxParams, boxMesh, 0, boxMatrix, 1);
        }
    }
}
