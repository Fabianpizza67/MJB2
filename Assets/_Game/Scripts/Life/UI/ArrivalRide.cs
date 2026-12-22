using CityGame.Core;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Life.UI
{
    /// <summary>
    /// The arrival by ferry: about a minute on the upper deck while the harbour comes closer. Only the own camera moves; the player already stands at
    /// the terminal. E, Enter, Esc or the controller's button skips it. The menu plays it again at any time.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public sealed class ArrivalRide : MonoBehaviour
    {
        public const float Seconds = 58f;
        private const float Fade = 1.2f;
        private const float From = 250f;

        private static ArrivalRide running;

        private static readonly string[] Lines =
        {
            "The ferry has left the mainland behind.", "Ahead is your new home: canals, narrow streets and a busy harbour.",
            "There is work here for everybody who wants it, and food for everybody who needs it.", "Your apartment is small and old. But it is yours.",
            "We are almost there. Welcome!"
        };

        private float time;
        private bool first;
        private InputAction interact;
        private InputAction cancel;
        private GUIStyle style;

        public static bool IsRunning => running != null;

        /// <summary>For the tests: how far the ride is, 0 to 1.</summary>
        public static float Part => running == null ? 1f : running.time / Seconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            running = null;
        }

        /// <summary><paramref name="first"/>: the real arrival, which the server hears about when it ends.</summary>
        public static void Play(bool first)
        {
            if (running != null || HeadlessMode.Active)
            {
                return;
            }
            running = new GameObject("ArrivalRide").AddComponent<ArrivalRide>();
            running.first = first;
        }

        public static void Skip()
        {
            if (running != null)
            {
                running.time = Mathf.Max(running.time, Seconds - Fade);
            }
        }

        private void Start()
        {
            UiFocus.Open();
            interact = VehicleControlsWindow.Controls.FindAction("Player/Interact", true);
            cancel = VehicleControlsWindow.Controls.FindAction("System/ReleaseCursor", true);
            HarbourShips.RideAway = From;
        }

        private void OnDestroy()
        {
            HarbourShips.RideAway = -1f;
            UiFocus.Close();
            if (running == this)
            {
                running = null;
            }
        }

        private void Update()
        {
            time += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool enter = Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame;
            if (time > 1f && (interact.WasPressedThisFrame() || cancel.WasPressedThisFrame() || enter))
            {
                Skip();
            }
            float left = 1f - Mathf.Clamp01(time / (Seconds - 3f));
            HarbourShips.RideAway = From * Mathf.Lerp(left, left * left, 0.6f);
            if (time >= Seconds || LifeNet.Instance == null)
            {
                if (first)
                {
                    LifeNet.Instance?.Ask(LifeAsk.Arrived);
                }
                // The own view takes the camera back this same frame.
                Destroy(gameObject);
            }
        }

        private void LateUpdate()
        {
            Camera eye = Camera.main;
            Transform ferry = HarbourShips.FerryNow;
            if (eye == null || ferry == null)
            {
                return;
            }
            // Slowly from the cargo quay on the left to the beach on the right, and at the end straight ahead.
            float part = Mathf.Clamp01(time / Seconds);
            float turn = Mathf.Lerp(-42f, 34f, Mathf.SmoothStep(0f, 1f, part * 1.25f));
            turn = Mathf.Lerp(turn, 0f, Mathf.SmoothStep(0f, 1f, (part - 0.8f) * 5f));
            eye.transform.SetPositionAndRotation(Harbour.Ferry(HarbourShips.RideAway) + Quaternion.Euler(0f, 180f, 0f) * HarbourKit.FerryEye + Vector3.up * Mathf.Sin(Time.time * 0.7f) * 0.05f,
                Quaternion.Euler(4f, 180f + turn, Mathf.Sin(Time.time * 0.5f) * 0.4f));
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            GUI.depth = -100;
            float h = Screen.height;
            float w = Screen.width;
            float bar = h * 0.11f;
            float dark = Mathf.Max(1f - time / Fade, 1f - (Seconds - time) / Fade);
            LifeUi.Fill(new Rect(0f, 0f, w, bar), Color.black);
            LifeUi.Fill(new Rect(0f, h - bar, w, bar), Color.black);
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                style.normal.textColor = new Color(0.94f, 0.94f, 0.9f);
            }
            style.fontSize = Mathf.RoundToInt(h * 0.026f);
            GUI.Label(new Rect(w * 0.1f, h - bar, w * 0.8f, bar), Lines[Mathf.Clamp((int)(time / Seconds * Lines.Length), 0, Lines.Length - 1)], style);
            style.fontSize = Mathf.RoundToInt(h * 0.017f);
            GUI.Label(new Rect(w * 0.7f, 0f, w * 0.28f, bar), "E: skip", style);
            if (dark > 0f)
            {
                LifeUi.Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, Mathf.Clamp01(dark)));
            }
        }
    }
}
