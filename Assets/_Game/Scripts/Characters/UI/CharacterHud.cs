using CityGame.Core;
using CityGame.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Characters.UI
{
    /// <summary>
    /// The local player's held item and ID card: C / d-pad up takes the card out or puts it away, X / d-pad left shows it to the
    /// person in front (or lets you look at it yourself), G / d-pad down drops it (press twice, it is then lost). Also the
    /// HUD lines for the card and the free redo, and the card view when someone shows you their card.
    /// </summary>
    public sealed class CharacterHud : MonoBehaviour, IVisualOnly, IHudSource
    {
        private const float ReferenceHeight = 1080f;
        private const float DropConfirmSeconds = 3f;
        private const float CardSeconds = 25f;

        [SerializeField] private InputActionAsset controls;

        private InputAction holdAction;
        private InputAction showAction;
        private InputAction dropAction;
        private InputAction closeAction;
        private InputAction backAction;
        private PlayerCharacter character;
        private float dropArmedUntil;
        private readonly IdCardView view = new IdCardView();
        private bool cardOpen;
        private float cardUntil;
        private string cardTitle;
        private int themeVersion;
        private GUIStyle titleStyle;
        private string hudText;
        private int hudKey = -1;

        private void Awake()
        {
            useGUILayout = false;
            if (controls != null)
            {
                holdAction = controls.FindAction("Player/HoldItem", true);
                showAction = controls.FindAction("Player/ShowItem", true);
                dropAction = controls.FindAction("Player/DropItem", true);
                closeAction = controls.FindAction("System/ReleaseCursor", true);
                backAction = controls.FindAction("Character/Back", true);
            }
            character = GetComponent<PlayerCharacter>();
        }

        private void Start()
        {
            if (character == null || !character.IsOwner)
            {
                enabled = false;
                return;
            }
            holdAction?.Enable();
            showAction?.Enable();
            dropAction?.Enable();
            HudSources.Register(this);
            PlayerCharacter.CardShown += OnCardShown;
            PlayerCharacter.Answered += OnAnswered;
        }

        private void OnDestroy()
        {
            HudSources.Unregister(this);
            PlayerCharacter.CardShown -= OnCardShown;
            PlayerCharacter.Answered -= OnAnswered;
            CloseCard();
            view.Clear();
        }

        private void Update()
        {
            if (character == null || !character.IsSpawned)
            {
                return;
            }
            if (cardOpen)
            {
                bool close = Time.unscaledTime > cardUntil || (closeAction != null && closeAction.WasPressedThisFrame())
                    || (backAction != null && backAction.WasPressedThisFrame());
                if (close)
                {
                    CloseCard();
                }
                return;
            }
            if (UiFocus.IsOpen || !character.Own.inWorld)
            {
                return;
            }
            if (holdAction != null && holdAction.WasPressedThisFrame())
            {
                if (!character.Holding && !character.Own.HasValidCard)
                {
                    GameMessages.Show(NoCardText());
                }
                else
                {
                    character.SendHold(!character.Holding);
                }
            }
            if (showAction != null && showAction.WasPressedThisFrame() && character.Holding)
            {
                character.SendShow();
            }
            if (dropAction != null && dropAction.WasPressedThisFrame() && character.Holding)
            {
                if (Time.unscaledTime <= dropArmedUntil)
                {
                    dropArmedUntil = 0f;
                    character.SendDrop();
                }
                else
                {
                    dropArmedUntil = Time.unscaledTime + DropConfirmSeconds;
                    GameMessages.Show("Press G (d-pad down) again to drop your ID card. A dropped card is lost.");
                }
            }
        }

        private string NoCardText()
        {
            OwnCharacterState state = character.Own;
            if (state.cardStatus == (byte)IdCardStatus.Lost)
            {
                return "Your ID card is lost. A new one costs " + Money.Format(CharacterSettings.Current.fee_lost_id_cents) + " at the town hall.";
            }
            return "You have no ID card yet. Collect it at the town hall counter.";
        }

        private void OnAnswered(CharacterRequest kind, bool ok, string text)
        {
            if (kind == CharacterRequest.Show && !ok && text.StartsWith("Nobody"))
            {
                // Nobody in front: look at your own card instead.
                PlayerCharacter.ShowOwnCard();
                return;
            }
            if (kind >= CharacterRequest.Hold && !string.IsNullOrEmpty(text) && (!ok || kind == CharacterRequest.Show))
            {
                GameMessages.Show(text);
            }
        }

        private void OnCardShown(ShownCard card, bool own)
        {
            view.Set(card);
            cardTitle = own ? "Your ID card" : "Someone shows you their ID card";
            cardUntil = Time.unscaledTime + CardSeconds;
            if (!cardOpen)
            {
                cardOpen = true;
                UiFocus.Open();
                closeAction?.Enable();
                backAction?.Enable();
            }
        }

        private void CloseCard()
        {
            if (!cardOpen)
            {
                return;
            }
            cardOpen = false;
            view.Clear();
            UiFocus.Close();
        }

        private void OnGUI()
        {
            if (!cardOpen)
            {
                return;
            }
            UiTheme.Begin();
            if (titleStyle == null || themeVersion != UiTheme.Version)
            {
                themeVersion = UiTheme.Version;
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            float scale = Screen.height / ReferenceHeight;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float screenWidth = Screen.width / scale;
            Rect card = new Rect((screenWidth - IdCardView.Width) * 0.5f, (ReferenceHeight - IdCardView.Height) * 0.5f, IdCardView.Width, IdCardView.Height);
            UiTheme.Panel(new Rect(card.x - 20f, card.y - 70f, card.width + 40f, card.height + 150f), 14f);
            GUI.Label(new Rect(card.x, card.y - 60f, card.width, 44f), cardTitle, titleStyle);
            view.Draw(card);
            if (GUI.Button(new Rect(card.center.x - 110f, card.yMax + 22f, 220f, 44f), "Close (Esc / B)"))
            {
                CloseCard();
            }
            GUI.matrix = previous;
        }

        public string HudText
        {
            get
            {
                if (character == null || !character.IsSpawned)
                {
                    return null;
                }
                OwnCharacterState state = character.Own;
                int key = (character.Holding ? 1 : 0) | (state.freeRedo ? 2 : 0) | (state.HasValidCard ? 4 : 0) | (state.inWorld ? 8 : 0);
                if (key != hudKey)
                {
                    hudKey = key;
                    hudText = MakeHudText(state);
                }
                return hudText;
            }
        }

        private string MakeHudText(OwnCharacterState state)
        {
            if (!state.inWorld)
            {
                return null;
            }
            string text = null;
            if (character.Holding)
            {
                text = "ID card in hand:  F show   G drop   1 put away";
            }
            else if (state.HasValidCard)
            {
                text = "1: take out your ID card";
            }
            if (state.freeRedo)
            {
                text = (text != null ? text + "\n" : string.Empty) + "Arrival area: free changes at the welcome desk until you leave the arrival area (south side of the square).";
            }
            return text;
        }
    }
}
