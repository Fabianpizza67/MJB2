#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using CityGame.Boats;
using CityGame.Core;
using CityGame.Life;
using CityGame.Player;
using CityGame.World.Coast;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CityGame.Network
{
    /// <summary>
    /// Boat steps of the test client. It walks, aims and presses the key like a player, so a boat that cannot be aimed at fails here:
    /// walkto x z, toboat kind (over the pier to the nearest one), board kind (looks at it and presses the enter key), helm push turn seconds, leaveboat,
    /// boats (what this client sees), open page / openphone page, choose words_of_the_row (of the page that came last), untilgiven (somebody gave a key),
    /// shot file (a picture).
    /// </summary>
    public partial class AutoClient
    {
        private const float QuayX = 687f;
        private static MenuPage lastPage;
        private static bool lastPhone;
        private static bool listens;

        private static Transform Self => NetworkManager.Singleton.LocalClient.PlayerObject.transform;

        private static IEnumerator BoatStep(string[] words)
        {
            switch (words[0])
            {
                case "walkto":
                    yield return WalkTo(new Vector2(Number(words, 1), Number(words, 2)), 0.6f);
                    Say("walkto " + (FlatTo(new Vector2(Number(words, 1), Number(words, 2))) < 1.2f ? "there" : "stuck at " + Self.position));
                    break;
                case "toboat":
                    yield return ToBoat(words[1]);
                    break;
                case "board":
                    yield return Board(words[1]);
                    break;
                case "helm":
                    yield return Helm(Number(words, 1), Number(words, 2), Number(words, 3));
                    break;
                case "anchor":
                    // By the key at the helm.
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    Cursor.lockState = CursorLockMode.Locked;
                    yield return PressEnter(Key.Space);
                    Say("anchor down " + BoatNet.Local?.Anchored + ", '" + GameMessages.Last + "'");
                    break;
                case "leaveboat":
                {
                    BoatNet boat = BoatNet.Local;
                    if (boat != null)
                    {
                        boat.RequestExit();
                    }
                    yield return new WaitForSecondsRealtime(2f);
                    bool free = Self.GetComponent<PlayerController>().Mount == null;
                    Say("leaveboat " + (boat != null && BoatNet.Local == null && free ? "out" : "still in") + " at " + Self.position + (Self.position.y > -0.3f ? " dry" : " in the water"));
                    break;
                }
                case "boats":
                    foreach (BoatNet b in Object.FindObjectsByType<BoatNet>(FindObjectsSortMode.None))
                    {
                        Say("boat " + b.Spec.id + " locked " + b.Locked + " aboard " + b.Crew.Count + " at " + b.transform.position);
                    }
                    break;
                case "open":
                case "openphone":
                    Listen();
                    lastPage = null;
                    lastPhone = words[0] == "openphone";
                    LifeNet.Instance.OpenPage(words[1], lastPhone);
                    yield return WaitFor(() => lastPage != null || answered != null);
                    Say("open " + words[1] + ": " + Rows());
                    break;
                case "choose":
                    yield return Choose(words[1].Replace('_', ' '));
                    break;
                case "untilgiven":
                    yield return WaitFor(() => GameMessages.Last != null && GameMessages.Last.Contains("got the key"));
                    Say("untilgiven '" + GameMessages.Last + "'");
                    break;
                case "shot":
                    ScreenCapture.CaptureScreenshot(words[1]);
                    yield return new WaitForSecondsRealtime(1f);
                    break;
                default:
                    yield return DeckStep(words);
                    break;
            }
        }

        // ---------------------------------------------------------------- pages

        private static string answered;

        private static void Listen()
        {
            answered = null;
            if (listens)
            {
                return;
            }
            listens = true;
            LifeClient.PageCame += (phone, page) =>
            {
                if (phone == lastPhone)
                {
                    lastPage = page;
                }
            };
            LifeClient.Answered += text => answered = text;
        }

        private static string Rows()
        {
            if (lastPage == null)
            {
                return "no page, answer '" + answered + "'";
            }
            string text = lastPage.title + " [" + lastPage.answer + "]";
            for (int i = 0; i < lastPage.rows.Count; i++)
            {
                text += " | " + lastPage.rows[i].text;
            }
            return text;
        }

        private static IEnumerator Choose(string text)
        {
            MenuRow row = lastPage?.rows.Find(r => r.act.Length > 0 && r.text.Contains(text));
            if (row == null)
            {
                Say("choose '" + text + "' is not there: " + Rows());
                yield break;
            }
            MenuPage page = lastPage;
            Listen();
            lastPage = null;
            // Not faster than somebody can click.
            yield return new WaitForSecondsRealtime(0.4f);
            LifeNet.Instance.Choose(lastPhone, page, row.act, string.Empty);
            yield return WaitFor(() => lastPage != null || answered != null);
            yield return new WaitForSecondsRealtime(0.5f);
            Say("chose '" + row.text + "' -> '" + answered + "' " + Rows());
        }

        // ---------------------------------------------------------------- walking

        private static float FlatTo(Vector2 at)
        {
            return new Vector2(Self.position.x - at.x, Self.position.z - at.y).magnitude;
        }

        private static IEnumerator WalkTo(Vector2 at, float close)
        {
            PlayerView view = Self.GetComponent<PlayerView>();
            float until = Time.unscaledTime + 8f + FlatTo(at) / 2.5f;
            float look = Time.unscaledTime + 0.7f;
            Vector3 before = Self.position;
            while (Time.unscaledTime < until && FlatTo(at) > close)
            {
                if (Time.unscaledTime > look)
                {
                    // Something low in the way: jump onto it, as a player would.
                    PlayerController.TestJump = (Self.position - before).magnitude < 0.3f;
                    if (PlayerController.TestJump)
                    {
                        Say("jumps at " + Self.position);
                    }
                    before = Self.position;
                    look = Time.unscaledTime + 0.7f;
                }
                Vector3 keys = Quaternion.Euler(0f, -view.WorldYaw, 0f) * new Vector3(at.x - Self.position.x, 0f, at.y - Self.position.z).normalized;
                PlayerController.TestMove = new Vector2(keys.x, keys.z);
                yield return null;
            }
            PlayerController.TestJump = false;
            PlayerController.TestMove = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.3f);
        }

        private static BoatNet Nearest(string kind)
        {
            BoatNet best = null;
            foreach (BoatNet b in Object.FindObjectsByType<BoatNet>(FindObjectsSortMode.None))
            {
                if (b.IsSpawned && b.Spec.id == kind && (best == null || (b.transform.position - Self.position).sqrMagnitude < (best.transform.position - Self.position).sqrMagnitude))
                {
                    best = b;
                }
            }
            return best;
        }

        private static IEnumerator ToBoat(string kind)
        {
            yield return WaitFor(() => Nearest(kind) != null);
            BoatNet boat = Nearest(kind);
            if (boat == null)
            {
                Say("toboat " + kind + ": there is none");
                yield break;
            }
            Vector3 to = boat.transform.position;
            float[] piers = CoastData.Current.piers;
            int pier = 0;
            for (int i = 0; i + 3 <= piers.Length; i += 3)
            {
                pier = Mathf.Abs(piers[i + 2] - to.z) < Mathf.Abs(piers[pier + 2] - to.z) ? i : pier;
            }
            float z = piers[pier + 2];
            if (Mathf.Abs(Self.position.z - z) > 1.5f || Self.position.x < QuayX)
            {
                yield return WalkTo(new Vector2(QuayX, Self.position.z), 1f);
                yield return WalkTo(new Vector2(QuayX, z), 0.5f);
            }
            yield return WalkTo(new Vector2(Mathf.Clamp(to.x, piers[pier] + 1f, piers[pier + 1] - 1f), z), 0.4f);
            // To the edge of the pier, on the side of the boat.
            yield return WalkTo(new Vector2(Self.position.x, z + Mathf.Sign(to.z - z) * 0.9f), 0.15f);
            Say("toboat " + kind + ": " + Vector3.Distance(Self.position, boat.transform.position).ToString("F1", CultureInfo.InvariantCulture) + " m from it at " + Self.position);
        }

        // ---------------------------------------------------------------- on board

        private static Interactable Aimed(PlayerView view, out string how)
        {
            how = "aimed";
            if (PlayerInteractor.Local != null && PlayerInteractor.Local.Target != null)
            {
                return PlayerInteractor.Local.Target;
            }
            // Without a window the mouse is never captured, and then the game itself does not aim. The same look, asked for here.
            how = "looked at";
            Collider seen = PlayerInteractor.Seen(view.TestEye, Self);
            return seen != null ? seen.GetComponent<Interactable>() : null;
        }

        /// <summary>Everything on the line of sight, for when it goes wrong.</summary>
        private static string InTheWay(PlayerView view, Component boat)
        {
            Transform eye = view.TestEye;
            string text = " eye " + eye.position + " looks " + eye.forward + ", hull " + boat.GetComponent<Collider>().bounds + ", in the way:";
            foreach (RaycastHit hit in Physics.RaycastAll(eye.position, eye.forward, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                text += " " + hit.collider.name + " " + hit.distance.ToString("F2", CultureInfo.InvariantCulture);
            }
            return text;
        }

        private static IEnumerator Board(string kind)
        {
            BoatNet boat = Nearest(kind);
            if (boat == null)
            {
                Say("board " + kind + ": there is none");
                yield break;
            }
            PlayerView view = Self.GetComponent<PlayerView>();
            // The window of a test has not always the focus of the computer.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Cursor.lockState = CursorLockMode.Locked;
            Interactable found = null;
            string how = string.Empty;
            float until = Time.unscaledTime + 4f;
            while (found == null && Time.unscaledTime < until)
            {
                // A little past the side that is closest: exactly at the edge a ray goes by.
                Collider hull = boat.GetComponent<Collider>();
                view.TestLookAt(Vector3.Lerp(hull.ClosestPoint(view.TestEye.position), hull.bounds.center, 0.25f));
                yield return null;
                yield return null;
                found = Aimed(view, out how);
            }
            if (!(found is BoatInteractable))
            {
                Say("board " + kind + ": FAILED, cannot be aimed at (" + (found != null ? found.name : "nothing") + ")" + InTheWay(view, boat));
                yield break;
            }
            string prompt = found.Prompt;
            yield return PressEnter();
            string by = "the key";
            if (BoatNet.Local == null)
            {
                by = "its Interact";
                found.Interact(false);
            }
            float wait = Time.unscaledTime + 4f;
            while (BoatNet.Local == null && Time.unscaledTime < wait)
            {
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1f);
            bool sits = BoatNet.Local == boat && Self.GetComponent<PlayerController>().Mount != null;
            Say("board " + kind + ": " + (sits ? "on board, seat " + boat.Crew.SeatOf(NetworkManager.Singleton.LocalClientId) : "refused") + ", prompt '" + prompt + "', " + how + ", by " + by
                + ", '" + GameMessages.Last + "'");
        }

        private static IEnumerator PressEnter(Key key = Key.F)
        {
            // Its own keyboard: Windows switches the real one off for a window in the background.
            Keyboard keys = InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return new WaitForSecondsRealtime(1.2f);
            InputSystem.RemoveDevice(keys);
        }

        private static IEnumerator Helm(float push, float turn, float seconds)
        {
            BoatNet boat = BoatNet.Local;
            if (boat == null)
            {
                Say("helm: not on board");
                yield break;
            }
            Vector3 from = boat.transform.position;
            Vector3 last = from;
            float way = 0f;
            BoatControls.TestHelm = new Vector2(push, turn);
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until && BoatNet.Local == boat)
            {
                yield return null;
                way += Vector3.Distance(boat.transform.position, last);
                last = boat.transform.position;
            }
            BoatControls.TestHelm = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.3f);
            BoatControls.TestHelm = null;
            Say(string.Format(CultureInfo.InvariantCulture, "helm {0} sailed {1:F1} m, now at {2:F1} {3:F1}, {4:F1} m from the start, player {5:F1} m from its middle", boat.Spec.id, way, boat.transform.position.x,
                boat.transform.position.z, Vector3.Distance(from, boat.transform.position), Vector3.Distance(Self.position, boat.transform.position)));
        }
    }
}
#endif
