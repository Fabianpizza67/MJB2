using System;
using CityGame.Core;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>
    /// The character of one player. Everyone receives the look (17 bytes, also late joiners) and whether the ID card is in
    /// the hand; only the owner receives names, card and creator state. The server decides everything through
    /// <see cref="CharacterService"/>; clients only send requests (PlayerCharacter.Requests).
    /// </summary>
    public sealed partial class PlayerCharacter : NetworkBehaviour
    {
        private const float AreaCheckSeconds = 0.5f;

        private readonly NetworkVariable<LooksState> looks = new NetworkVariable<LooksState>();
        private readonly NetworkVariable<bool> holding = new NetworkVariable<bool>();
        private readonly NetworkVariable<OwnCharacterState> own = new NetworkVariable<OwnCharacterState>(default, NetworkVariableReadPermission.Owner);

        private CharacterModel model;
        private Life.PlayerLife life;
        private CharacterService service;
        private float nextAreaCheck;

        /// <summary>The local player's own character (null until spawned).</summary>
        public static PlayerCharacter Local { get; private set; }

        /// <summary>Owner: the own state changed (mode, names, card, free redo).</summary>
        public static event Action OwnChanged;

        public OwnCharacterState Own => own.Value;
        public CharacterLooks Looks => looks.Value.Looks;
        public bool IsMade => looks.Value.made;
        public bool Holding => holding.Value;

        /// <summary>The drawn body (null on a headless server).</summary>
        public CharacterModel Model => model;

        /// <summary>Held item, handcuffs and so on of this player.</summary>
        public Life.PlayerLife Life => life != null ? life : life = GetComponent<Life.PlayerLife>();

        public override void OnNetworkSpawn()
        {
            if (!HeadlessMode.Active)
            {
                // A dedicated server draws nothing, so it builds no character meshes either.
                Transform visuals = FindVisuals();
                HidePlaceholder(visuals);
                model = CharacterModel.Create(visuals, gameObject.layer);
            }
            if (IsOwner)
            {
                Local = this;
                model?.SetShadowsOnly(true);
                own.OnValueChanged += OnOwnChanged;
                CharacterStudio.HideFromCameras(GetComponentsInChildren<Camera>(true));
            }
            looks.OnValueChanged += OnLooksChanged;
            holding.OnValueChanged += OnHoldingChanged;

            if (IsServer)
            {
                service = CharacterService.Current;
                service.Attach(OwnerClientId);
                service.Changed += OnServiceChanged;
                Publish();
            }
            ShowLooks();
            model?.SetHolding(holding.Value);
            if (IsOwner)
            {
                OwnChanged?.Invoke();
            }
        }

        public override void OnNetworkDespawn()
        {
            looks.OnValueChanged -= OnLooksChanged;
            holding.OnValueChanged -= OnHoldingChanged;
            if (IsOwner)
            {
                own.OnValueChanged -= OnOwnChanged;
                if (Local == this)
                {
                    Local = null;
                }
            }
            if (service != null)
            {
                service.Changed -= OnServiceChanged;
                service.Forget(OwnerClientId);
                service = null;
            }
            model?.Clear();
        }

        private Transform FindVisuals()
        {
            Transform visuals = transform.Find("Visuals");
            return visuals != null ? visuals : transform;
        }

        /// <summary>The prefab's capsule and visor stand in for a body until characters exist; they are not drawn any more.</summary>
        private static void HidePlaceholder(Transform visuals)
        {
            for (int i = 0; i < visuals.childCount; i++)
            {
                Transform child = visuals.GetChild(i);
                if (child.name == "Body" || child.name == "Visor")
                {
                    Renderer renderer = child.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        renderer.enabled = false;
                    }
                }
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || service == null)
            {
                return;
            }
            if (Time.unscaledTime >= nextAreaCheck)
            {
                nextAreaCheck = Time.unscaledTime + AreaCheckSeconds;
                CharacterEntry entry = service.Find(OwnerClientId);
                if (entry != null)
                {
                    service.RefreshArea(entry);
                }
                // The driving school does not tell this side that somebody passed or lost their licence.
                if (own.Value.licenceTicks != CharacterLicences.Of(OwnerClientId))
                {
                    Publish();
                }
            }
        }

        // ---------------------------------------------------------------- server: publish the state

        private void OnServiceChanged(ulong clientId)
        {
            if (clientId == OwnerClientId && IsSpawned)
            {
                Publish();
            }
        }

        private void Publish()
        {
            CharacterEntry entry = service != null ? service.Find(OwnerClientId) : null;
            if (entry == null)
            {
                return;
            }
            LooksState next = LooksState.From(entry.record.looks, entry.record.finished);
            if (!next.Equals(looks.Value))
            {
                looks.Value = next;
            }
            if (holding.Value != entry.holdingCard)
            {
                holding.Value = entry.holdingCard;
            }
            OwnCharacterState state = OwnCharacterState.From(entry);
            if (!state.Equals(own.Value))
            {
                own.Value = state;
            }
        }

        // ---------------------------------------------------------------- every peer: show the body

        private void OnLooksChanged(LooksState before, LooksState after)
        {
            ShowLooks();
        }

        private void OnHoldingChanged(bool before, bool after)
        {
            model?.SetHolding(after);
        }

        private void OnOwnChanged(OwnCharacterState before, OwnCharacterState after)
        {
            OwnChanged?.Invoke();
        }

        private byte uniform;

        /// <summary>Work clothes over the own outfit, on this computer (the server sends it with <see cref="Life"/>).</summary>
        public void ShowUniform(byte worn)
        {
            uniform = worn;
            ShowLooks();
        }

        private void ShowLooks()
        {
            CharacterLooks shown = looks.Value.Looks;
            shown.uniform = uniform;
            model?.Show(shown, looks.Value.made);
        }
    }
}
