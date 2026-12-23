using CityGame.Core;
using CityGame.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Characters.UI
{
    /// <summary>
    /// The town hall service desk (temporary IMGUI): collect the ID card (free, pick a photo pose), replace a lost card,
    /// change the name or the gender on the card. Prices come from the settings file; the server charges and decides.
    /// Mouse, keyboard (arrows, Enter, Esc) and controller (d-pad, A, B).
    /// </summary>
    public sealed partial class TownHallWindow : MonoBehaviour, IVisualOnly
    {
        private enum Page { Menu, Pose, Name, Gender }

        private const float Tall = 780f;
        private const float Width = 760f;
        private const string FirstField = "hall_first";
        private const string LastField = "hall_last";

        [SerializeField] private InputActionAsset controls;

        private InputAction navigateAction;
        private InputAction submitAction;
        private InputAction backAction;
        private InputAction closeAction;
        private bool open;
        private Page page;
        private int focus;
        private byte pose;
        private byte gender;
        private TownHallService poseFor;
        private string firstName = string.Empty;
        private string lastName = string.Empty;
        private string nameProblem;
        private string message;
        private bool pending;
        private int typing;
        private readonly OnScreenKeyboard keyboard = new OnScreenKeyboard();
        private readonly RenderTexture[] portraits = new RenderTexture[3];
        private NameFilter filter;
        private int themeVersion;
        private GUIStyle titleStyle;
        private GUIStyle textStyle;
        private GUIStyle warnStyle;
        private GUIStyle buttonStyle;
        private GUIStyle focusStyle;
        private float navReadyAt;

        public static TownHallWindow Local { get; private set; }

        private void Awake()
        {
            if (controls != null)
            {
                navigateAction = controls.FindAction("Character/Navigate", true);
                submitAction = controls.FindAction("Character/Submit", true);
                backAction = controls.FindAction("Character/Back", true);
                closeAction = controls.FindAction("System/ReleaseCursor", true);
            }
        }

        private void Start()
        {
            PlayerCharacter character = GetComponent<PlayerCharacter>();
            if (character != null && character.IsOwner)
            {
                Local = this;
            }
        }

        private void OnEnable()
        {
            PlayerCharacter.Answered += OnAnswered;
        }

        private void OnDisable()
        {
            PlayerCharacter.Answered -= OnAnswered;
            Close();
            if (Local == this)
            {
                Local = null;
            }
        }

        public void Open()
        {
            if (PlayerCharacter.Local == null)
            {
                return;
            }
            filter = filter ?? NameFilter.FromResources();
            page = Page.Menu;
            focus = 0;
            message = null;
            pending = false;
            typing = 0;
            if (!open)
            {
                open = true;
                UiFocus.Open();
                navigateAction?.Enable();
                submitAction?.Enable();
                backAction?.Enable();
                closeAction?.Enable();
            }
        }

        public void Close()
        {
            if (!open)
            {
                return;
            }
            open = false;
            ReleasePortraits();
            UiFocus.Close();
        }

        private int ItemCount
        {
            get
            {
                switch (page)
                {
                    case Page.Menu: return 8;
                    case Page.Pose: return 5;
                    case Page.Name: return 4;
                    default: return 3;
                }
            }
        }

        // ---------------------------------------------------------------- input

        private void Update()
        {
            if (!open)
            {
                return;
            }
            if (PlayerCharacter.Local == null)
            {
                Close();
                return;
            }
            bool textFocused = GUI.GetNameOfFocusedControl() == FirstField || GUI.GetNameOfFocusedControl() == LastField;
            if (textFocused)
            {
                return;
            }
            if (typing != 0)
            {
                Vector2Int key = Step();
                if (key != Vector2Int.zero)
                {
                    keyboard.Move(key.x, -key.y);
                }
                if (submitAction.WasPressedThisFrame() && keyboard.Press())
                {
                    typing = 0;
                }
                else if (backAction.WasPressedThisFrame())
                {
                    keyboard.Backspace();
                }
                ApplyTyped();
                return;
            }
            if (closeAction.WasPressedThisFrame() || backAction.WasPressedThisFrame())
            {
                Back();
                return;
            }
            Vector2Int step = Step();
            if (step.y != 0)
            {
                focus = (focus - step.y + ItemCount) % ItemCount;
            }
            if (step.x != 0 && page == Page.Gender && focus == 0)
            {
                gender = (byte)((gender + step.x + CharacterCatalog.Genders.Length) % CharacterCatalog.Genders.Length);
            }
            if (step.x != 0 && page == Page.Pose && focus < 3)
            {
                focus = (focus + step.x + 3) % 3;
                pose = (byte)focus;
            }
            if (submitAction.WasPressedThisFrame())
            {
                Activate(focus);
            }
        }

        private Vector2Int Step()
        {
            Vector2 value = navigateAction.ReadValue<Vector2>();
            if (value.magnitude < 0.5f)
            {
                navReadyAt = 0f;
                return Vector2Int.zero;
            }
            if (Time.unscaledTime < navReadyAt)
            {
                return Vector2Int.zero;
            }
            navReadyAt = Time.unscaledTime + 0.22f;
            return Mathf.Abs(value.x) > Mathf.Abs(value.y) ? new Vector2Int((int)Mathf.Sign(value.x), 0) : new Vector2Int(0, (int)Mathf.Sign(value.y));
        }

        private void Back()
        {
            if (page == Page.Menu)
            {
                Close();
            }
            else
            {
                ReleasePortraits();
                page = Page.Menu;
                focus = 0;
                message = null;
            }
        }

        private void Activate(int item)
        {
            OwnCharacterState state = PlayerCharacter.Local.Own;
            switch (page)
            {
                case Page.Menu:
                    if (item == 0 && CanCollect(state))
                    {
                        OpenPose(TownHallService.CollectId);
                    }
                    else if (item == 1 && state.cardStatus == (byte)IdCardStatus.Lost)
                    {
                        OpenPose(TownHallService.ReplaceLostId);
                    }
                    else if (item == 2)
                    {
                        page = Page.Name;
                        focus = 0;
                        firstName = state.firstName.ToString();
                        lastName = state.lastName.ToString();
                        CheckName();
                    }
                    else if (item == 3)
                    {
                        page = Page.Gender;
                        focus = 0;
                        gender = (byte)((PlayerCharacter.Local.Looks.gender + 1) % CharacterCatalog.Genders.Length);
                    }
                    else if (item == 4)
                    {
                        Close();
                        CharacterCreatorScreen.Local?.Open(CreatorMode.Barber);
                    }
                    else if (item == 5 && Homes.HomeClient.OwnFlat != 0)
                    {
                        // The server answers with a message; the old keys are gone at that moment.
                        Homes.CityServicesNet.Instance?.Ask(Homes.HomeRequest.ReplaceLost, 0);
                        Close();
                    }
                    else if (item == 6 && Life.LifeClient.Task.fines > 0)
                    {
                        Close();
                        Life.LifeNet.Instance?.OpenPage("payfines");
                    }
                    else if (item == 7)
                    {
                        Close();
                    }
                    break;
                case Page.Pose:
                    if (item < 3)
                    {
                        pose = (byte)item;
                        focus = 3;
                    }
                    else if (item == 3)
                    {
                        Send(poseFor, pose, 0, string.Empty, string.Empty);
                    }
                    else
                    {
                        Back();
                    }
                    break;
                case Page.Name:
                    if (item < 2)
                    {
                        typing = item + 1;
                        keyboard.Begin(item == 0 ? firstName : lastName);
                    }
                    else if (item == 2 && nameProblem == null)
                    {
                        Send(TownHallService.ChangeName, 0, 0, firstName, lastName);
                    }
                    else if (item == 3)
                    {
                        Back();
                    }
                    break;
                default:
                    if (item == 0)
                    {
                        gender = (byte)((gender + 1) % CharacterCatalog.Genders.Length);
                    }
                    else if (item == 1)
                    {
                        Send(TownHallService.ChangeGender, 0, gender, string.Empty, string.Empty);
                    }
                    else
                    {
                        Back();
                    }
                    break;
            }
        }

        private static bool CanCollect(OwnCharacterState state)
        {
            return state.cardStatus == OwnCharacterState.NoCard || state.cardStatus == (byte)IdCardStatus.Replaced;
        }

        private void OpenPose(TownHallService service)
        {
            poseFor = service;
            page = Page.Pose;
            pose = 0;
            focus = 0;
            CharacterLooks looks = PlayerCharacter.Local.Looks;
            CharacterStudio studio = CharacterStudio.Get();
            for (int i = 0; i < portraits.Length; i++)
            {
                portraits[i] = studio.Portrait(looks, (byte)i, 200, 250);
            }
        }

        private void ReleasePortraits()
        {
            for (int i = 0; i < portraits.Length; i++)
            {
                if (portraits[i] != null)
                {
                    portraits[i].Release();
                    Destroy(portraits[i]);
                    portraits[i] = null;
                }
            }
        }

        private void Send(TownHallService service, byte chosenPose, byte chosenGender, string first, string last)
        {
            if (pending || PlayerCharacter.Local == null)
            {
                return;
            }
            pending = true;
            message = "One moment...";
            PlayerCharacter.Local.SendTownHall(service, chosenPose, chosenGender, first, last);
        }

        private void OnAnswered(CharacterRequest kind, bool ok, string text)
        {
            if (!open || !pending || kind != CharacterRequest.TownHall)
            {
                return;
            }
            pending = false;
            if (!ok)
            {
                message = text;
                return;
            }
            GameMessages.Show(page == Page.Pose ? "Here is your new ID card. Press C to take it out." : page == Page.Name ? "Your name was changed. Your new ID card is in your pocket." : "The gender on your ID card was changed.");
            Close();
        }

        private void ApplyTyped()
        {
            string text = keyboard.Text;
            if (typing == 1 && text != firstName)
            {
                firstName = text;
                CheckName();
            }
            else if (typing == 2 && text != lastName)
            {
                lastName = text;
                CheckName();
            }
        }

        private void CheckName()
        {
            nameProblem = NameRules.CheckFull(NameRules.Tidy(firstName), NameRules.Tidy(lastName), filter);
        }

    }
}
