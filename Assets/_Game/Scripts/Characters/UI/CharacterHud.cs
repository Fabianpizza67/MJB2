using CityGame.Core;
using CityGame.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Characters.UI
{
    /// <summary>
    /// The card view: when someone shows you their ID card, and your own when nobody stands in front of you. The card itself is a thing in the pockets,
    /// see LifeControls. Also the HUD line for the free redo.
    /// </summary>
    public sealed class CharacterHud : MonoBehaviour, IVisualOnly, IHudSource
    {
        private const float ReferenceHeight = 1080f;
        private const float CardSeconds = 25f;

        [SerializeField] private InputActionAsset controls;

        private InputAction closeAction;
        private InputAction backAction;
        private PlayerCharacter character;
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
        }

        private void OnAnswered(CharacterRequest kind, bool ok, string text)
        {
            if (kind == CharacterRequest.Show && !ok && text.StartsWith("Nobody"))
            {
                // Nobody in front: look at your own card instead.
                PlayerCharacter.ShowOwnCard();
                return;
            }
            if (kind >= CharacterRequest.Drop && !string.IsNullOrEmpty(text) && (!ok || kind == CharacterRequest.Show))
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
                int key = (state.freeRedo ? 2 : 0) | (state.inWorld ? 8 : 0);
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
            return state.inWorld && state.freeRedo ? "Arrival area: free changes at the welcome desk until you leave the arrival area (south side of the square)." : null;
        }
    }
}
