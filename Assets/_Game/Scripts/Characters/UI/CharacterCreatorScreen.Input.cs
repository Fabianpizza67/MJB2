using UnityEngine;

namespace CityGame.Characters.UI
{
    /// <summary>Keyboard and controller input of the creator (the mouse is handled while drawing).</summary>
    public sealed partial class CharacterCreatorScreen
    {
        // ---------------------------------------------------------------- input

        private void Update()
        {
            if (!open)
            {
                return;
            }
            PlayerCharacter character = PlayerCharacter.Local;
            if (character == null || !character.IsSpawned)
            {
                Close();
                return;
            }
            if (CanClose && closeAction != null && closeAction.WasPressedThisFrame() && typing == 0)
            {
                Close();
                return;
            }
            if (!textFocused && rotateAction != null)
            {
                CharacterStudio.Get().Turn(rotateAction.ReadValue<float>() * TurnSpeed * Time.unscaledDeltaTime);
            }
            if (textFocused)
            {
                return;
            }
            if (typing != 0)
            {
                KeyboardInput();
                return;
            }
            if (nextTabAction != null && nextTabAction.WasPressedThisFrame())
            {
                SelectTab(tab + 1);
            }
            if (prevTabAction != null && prevTabAction.WasPressedThisFrame())
            {
                SelectTab(tab - 1);
            }
            Vector2Int step = NavigationStep();
            if (step.y != 0 && rows.Count > 0)
            {
                row = (row - step.y + rows.Count) % rows.Count;
            }
            if (step.x != 0 && rows.Count > 0)
            {
                Change(rows[row], step.x);
            }
            if (submitAction != null && submitAction.WasPressedThisFrame() && rows.Count > 0)
            {
                Activate(rows[row]);
            }
            if (backAction != null && backAction.WasPressedThisFrame() && CanClose)
            {
                Close();
            }
        }

        private void KeyboardInput()
        {
            Vector2Int step = NavigationStep();
            if (step != Vector2Int.zero)
            {
                keyboard.Move(step.x, -step.y);
            }
            if (submitAction != null && submitAction.WasPressedThisFrame() && keyboard.Press())
            {
                FinishTyping();
            }
            else if (backAction != null && backAction.WasPressedThisFrame())
            {
                keyboard.Backspace();
            }
            SetTyped(keyboard.Text);
        }

        /// <summary>One step per press; holding repeats after a short delay (d-pad, stick and arrow keys alike).</summary>
        private Vector2Int NavigationStep()
        {
            Vector2 value = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            Vector2 direction = Vector2.zero;
            if (value.magnitude > 0.5f)
            {
                direction = Mathf.Abs(value.x) > Mathf.Abs(value.y) ? new Vector2(Mathf.Sign(value.x), 0f) : new Vector2(0f, Mathf.Sign(value.y));
            }
            if (direction == Vector2.zero)
            {
                heldDirection = Vector2.zero;
                return Vector2Int.zero;
            }
            float now = Time.unscaledTime;
            if (direction != heldDirection)
            {
                heldDirection = direction;
                repeatAt = now + RepeatDelay;
                return new Vector2Int((int)direction.x, (int)direction.y);
            }
            if (now >= repeatAt)
            {
                repeatAt = now + RepeatRate;
                return new Vector2Int((int)direction.x, (int)direction.y);
            }
            return Vector2Int.zero;
        }
    }
}
