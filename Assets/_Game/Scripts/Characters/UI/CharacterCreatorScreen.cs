using System.Collections.Generic;
using CityGame.Core;
using CityGame.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Characters.UI
{
    public enum CreatorMode
    {
        /// <summary>First character: every tab, free, cannot be closed.</summary>
        Create,
        /// <summary>Free redo at the welcome desk in the arrival area.</summary>
        Redo,
        /// <summary>An admin asked for a new name: only the name, cannot be closed.</summary>
        Rename,
        /// <summary>Barber: body, face and hair for the look fee.</summary>
        Barber
    }

    /// <summary>
    /// The full-screen character creator (temporary IMGUI). The live 3D preview fills the left of the screen and turns by
    /// dragging, A/D or the right stick; the panel on the right holds the tabs. Every row works with mouse, keyboard
    /// (arrows, Enter, PgUp/PgDn) and controller (d-pad, A, B, bumpers). Only sends a request; the server decides.
    /// </summary>
    public sealed partial class CharacterCreatorScreen : MonoBehaviour, IVisualOnly
    {
        private enum Tab { Body, Face, Hair, Name, Finish }

        private enum Row { BodyType, SkinTone, Height, Width, FaceShape, EyeColor, FacialHair, HairStyle, HairColor, FirstName, LastName, Gender, Confirm, Cancel }

        private const float RepeatDelay = 0.35f;
        private const float RepeatRate = 0.12f;
        private const float TurnSpeed = 140f;

        [SerializeField] private InputActionAsset controls;

        private InputAction navigateAction;
        private InputAction rotateAction;
        private InputAction nextTabAction;
        private InputAction prevTabAction;
        private InputAction submitAction;
        private InputAction backAction;
        private InputAction closeAction;

        private bool open;
        private CreatorMode mode;
        private readonly List<Tab> tabs = new List<Tab>();
        private readonly List<Row> rows = new List<Row>();
        private int tab;
        private int row;
        private CharacterLooks looks;
        private CharacterLooks startLooks;
        private string firstName = string.Empty;
        private string lastName = string.Empty;
        private string startFirst = string.Empty;
        private string startLast = string.Empty;
        private string nameProblem;
        private string message;
        private bool pending;
        private int typing;
        private readonly OnScreenKeyboard keyboard = new OnScreenKeyboard();
        private readonly List<Camera> pausedCameras = new List<Camera>();
        private Vector2 heldDirection;
        private float repeatAt;
        private bool textFocused;
        private System.Random random;
        private NameFilter filter;

        /// <summary>The creator on the local player, if any.</summary>
        public static CharacterCreatorScreen Local { get; private set; }

        public bool IsOpen => open;
        public CreatorMode Mode => mode;

        private void Awake()
        {
            useGUILayout = false;
            if (controls != null)
            {
                navigateAction = controls.FindAction("Character/Navigate", true);
                rotateAction = controls.FindAction("Character/Rotate", true);
                nextTabAction = controls.FindAction("Character/NextTab", true);
                prevTabAction = controls.FindAction("Character/PrevTab", true);
                submitAction = controls.FindAction("Character/Submit", true);
                backAction = controls.FindAction("Character/Back", true);
                closeAction = controls.FindAction("System/ReleaseCursor", true);
            }
        }

        private void OnEnable()
        {
            PlayerCharacter.OwnChanged += OnOwnChanged;
            PlayerCharacter.Answered += OnAnswered;
        }

        private void OnDisable()
        {
            PlayerCharacter.OwnChanged -= OnOwnChanged;
            PlayerCharacter.Answered -= OnAnswered;
            Close();
            if (Local == this)
            {
                Local = null;
            }
        }

        private void Start()
        {
            PlayerCharacter character = GetComponent<PlayerCharacter>();
            if (character != null && character.IsOwner)
            {
                Local = this;
                OnOwnChanged();
            }
        }

        // ---------------------------------------------------------------- opening and closing

        private void OnOwnChanged()
        {
            PlayerCharacter character = PlayerCharacter.Local;
            if (character == null || character.gameObject != gameObject)
            {
                return;
            }
            OwnCharacterState state = character.Own;
            if (!state.inWorld && state.mode == CharacterMode.Create && !(open && mode == CreatorMode.Create))
            {
                Open(CreatorMode.Create);
            }
            else if (!state.inWorld && state.mode == CharacterMode.Rename && !(open && mode == CreatorMode.Rename))
            {
                Open(CreatorMode.Rename);
            }
            else if (open && (mode == CreatorMode.Create || mode == CreatorMode.Rename) && state.mode == CharacterMode.Playing)
            {
                Close();
            }
        }

        public void Open(CreatorMode newMode)
        {
            PlayerCharacter character = PlayerCharacter.Local;
            if (character == null)
            {
                return;
            }
            mode = newMode;
            OwnCharacterState state = character.Own;
            looks = character.Looks;
            if (newMode == CreatorMode.Create && !character.IsMade)
            {
                random = random ?? new System.Random();
                looks = CharacterService.RandomLooks(random);
            }
            startLooks = looks;
            firstName = state.firstName.ToString();
            lastName = state.lastName.ToString();
            startFirst = firstName;
            startLast = lastName;
            filter = filter ?? NameFilter.FromResources();
            message = newMode == CreatorMode.Rename ? "An admin asked you to choose a new name." : null;
            pending = false;
            typing = 0;
            BuildTabs();
            tab = 0;
            SelectTab(0);
            CheckName();

            if (!open)
            {
                open = true;
                UiFocus.Open();
                EnableInput(true);
                PauseWorldCameras(true);
            }
            CharacterStudio studio = CharacterStudio.Get();
            studio.SetLooks(looks);
            studio.SetLive(true, PreviewViewport());
        }

        public void Close()
        {
            if (!open)
            {
                return;
            }
            open = false;
            typing = 0;
            EnableInput(false);
            PauseWorldCameras(false);
            CharacterStudio.Get().SetLive(false, new Rect(0f, 0f, 1f, 1f));
            UiFocus.Close();
        }

        private bool CanClose => mode == CreatorMode.Redo || mode == CreatorMode.Barber;

        private void EnableInput(bool on)
        {
            InputAction[] all = { navigateAction, rotateAction, nextTabAction, prevTabAction, submitAction, backAction, closeAction };
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null)
                {
                    continue;
                }
                if (on)
                {
                    all[i].Enable();
                }
                else if (all[i] != closeAction)
                {
                    all[i].Disable();
                }
            }
        }

        /// <summary>The world is not drawn while the creator covers the screen (saves the whole frame on weak laptops).</summary>
        private void PauseWorldCameras(bool pause)
        {
            if (pause)
            {
                pausedCameras.Clear();
                Camera[] cameras = Camera.allCameras;
                for (int i = 0; i < cameras.Length; i++)
                {
                    if ((cameras[i].cullingMask & CharacterStudio.LayerMask) == 0)
                    {
                        cameras[i].enabled = false;
                        pausedCameras.Add(cameras[i]);
                    }
                }
                return;
            }
            for (int i = 0; i < pausedCameras.Count; i++)
            {
                if (pausedCameras[i] != null)
                {
                    pausedCameras[i].enabled = true;
                }
            }
            pausedCameras.Clear();
        }

        private void BuildTabs()
        {
            tabs.Clear();
            if (mode != CreatorMode.Rename)
            {
                tabs.Add(Tab.Body);
                tabs.Add(Tab.Face);
                tabs.Add(Tab.Hair);
            }
            if (mode != CreatorMode.Barber)
            {
                tabs.Add(Tab.Name);
            }
            tabs.Add(Tab.Finish);
        }

        private void SelectTab(int index)
        {
            tab = (index + tabs.Count) % tabs.Count;
            row = 0;
            typing = 0;
            rows.Clear();
            switch (tabs[tab])
            {
                case Tab.Body:
                    rows.Add(Row.BodyType);
                    rows.Add(Row.SkinTone);
                    rows.Add(Row.Height);
                    rows.Add(Row.Width);
                    break;
                case Tab.Face:
                    rows.Add(Row.FaceShape);
                    rows.Add(Row.EyeColor);
                    rows.Add(Row.FacialHair);
                    break;
                case Tab.Hair:
                    rows.Add(Row.HairStyle);
                    rows.Add(Row.HairColor);
                    break;
                case Tab.Name:
                    rows.Add(Row.FirstName);
                    rows.Add(Row.LastName);
                    if (mode != CreatorMode.Rename)
                    {
                        rows.Add(Row.Gender);
                    }
                    break;
                default:
                    rows.Add(Row.Confirm);
                    if (CanClose)
                    {
                        rows.Add(Row.Cancel);
                    }
                    break;
            }
            Tab current = tabs[tab];
            CharacterStudio.Get().SetFraming(current == Tab.Face || current == Tab.Hair ? 1f : current == Tab.Name ? 0.55f : 0f);
            GUI.FocusControl(null);
        }

        // ---------------------------------------------------------------- changing values

        private void Change(Row target, int delta)
        {
            switch (target)
            {
                case Row.BodyType: looks.bodyType = Wrap(looks.bodyType, delta, CharacterCatalog.BodyTypes.Length); break;
                case Row.SkinTone: looks.skinTone = Wrap(looks.skinTone, delta, CharacterCatalog.SkinTones.Length); break;
                case Row.Height: looks.height = (byte)Mathf.Clamp(looks.height + delta, 0, CharacterCatalog.HeightSteps - 1); break;
                case Row.Width: looks.width = (byte)Mathf.Clamp(looks.width + delta, CharacterCatalog.NarrowestPercent, CharacterCatalog.WidestPercent); break;
                case Row.FaceShape: looks.faceShape = Wrap(looks.faceShape, delta, CharacterCatalog.FaceShapes.Length); break;
                case Row.EyeColor: looks.eyeColor = Wrap(looks.eyeColor, delta, CharacterCatalog.EyeColors.Length); break;
                case Row.FacialHair: looks.facialHair = Wrap(looks.facialHair, delta, CharacterCatalog.FacialHairStyles.Length); break;
                case Row.HairStyle: looks.hairStyle = Wrap(looks.hairStyle, delta, CharacterCatalog.HairStyles.Length); break;
                case Row.HairColor: looks.hairColor = Wrap(looks.hairColor, delta, CharacterCatalog.HairColors.Length); break;
                case Row.Gender: looks.gender = Wrap(looks.gender, delta, CharacterCatalog.Genders.Length); break;
                default: return;
            }
            CharacterStudio.Get().SetLooks(looks);
        }

        private static byte Wrap(byte value, int delta, int count)
        {
            return (byte)((value + delta % count + count) % count);
        }

        private void Activate(Row target)
        {
            switch (target)
            {
                case Row.FirstName:
                case Row.LastName:
                    typing = target == Row.FirstName ? 1 : 2;
                    keyboard.Begin(typing == 1 ? firstName : lastName);
                    break;
                case Row.Confirm:
                    Confirm();
                    break;
                case Row.Cancel:
                    Close();
                    break;
                default:
                    if (row < rows.Count - 1)
                    {
                        row++;
                    }
                    else
                    {
                        SelectTab(tab + 1);
                    }
                    break;
            }
        }

        private void SetTyped(string text)
        {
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

        private void FinishTyping()
        {
            typing = 0;
        }

        private void CheckName()
        {
            nameProblem = mode == CreatorMode.Barber ? null : NameRules.CheckFull(NameRules.Tidy(firstName), NameRules.Tidy(lastName), filter);
        }

        private bool NothingChanged =>
            (mode == CreatorMode.Barber || mode == CreatorMode.Redo) && looks.Equals(startLooks)
            && (mode == CreatorMode.Barber || (NameRules.Tidy(firstName) == startFirst && NameRules.Tidy(lastName) == startLast));

        private void Confirm()
        {
            PlayerCharacter character = PlayerCharacter.Local;
            if (character == null || pending)
            {
                return;
            }
            if (nameProblem != null)
            {
                message = nameProblem;
                return;
            }
            if (NothingChanged)
            {
                message = "You did not change anything yet.";
                return;
            }
            pending = true;
            message = "Saving...";
            switch (mode)
            {
                case CreatorMode.Create: character.SendCharacter(CharacterRequest.Create, firstName, lastName, looks); break;
                case CreatorMode.Redo: character.SendCharacter(CharacterRequest.Redo, firstName, lastName, looks); break;
                case CreatorMode.Rename: character.SendCharacter(CharacterRequest.Rename, firstName, lastName, looks); break;
                default: character.SendBarber(looks); break;
            }
        }

        private void OnAnswered(CharacterRequest kind, bool ok, string text)
        {
            if (!open || !pending || kind > CharacterRequest.Barber)
            {
                return;
            }
            pending = false;
            if (!ok)
            {
                message = text;
                return;
            }
            message = null;
            if (mode == CreatorMode.Redo || mode == CreatorMode.Barber)
            {
                GameMessages.Show(mode == CreatorMode.Barber ? "New look: " + Money.Format(CharacterSettings.Current.fee_look_change_cents) + " paid." : "Your character was changed.");
                Close();
            }
        }
    }
}
