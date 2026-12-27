#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Core;
using CityGame.Life;
using CityGame.Life.Scene;
using CityGame.Player;
using CityGame.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for deliveries, with what a player sees and one real press of E: guide (the line in the corner and its marker), stepgo (walks to the
    /// marker), stepuse (looks at the marker and presses E), backlook and backuse [height] [side] (the same for the back of the nearest vehicle), crateuse (the nearest
    /// crate on the ground).
    /// </summary>
    public partial class AutoClient
    {
        private static string Hands => PlayerLife.Local != null && PlayerLife.Local.Status.Has(LifeStatus.CrateFlag) ? "a crate in the arms" : "empty hands";

        private static IEnumerator FreightStep(string[] words)
        {
            TaskView task = LifeClient.Task;
            Vector3 mark = new Vector3(task.x, task.y, task.z);
            switch (words[0])
            {
                case "guide":
                    Say("guide: '" + Plain(task.text) + "'" + (task.marker ? ", marker " + mark.ToString("F1") + " at " + Vector3.Distance(mark, Self.position).ToString("F0") + " m, prompt '" + task.prompt + "'" : ", no marker") + ", " + Hands);
                    break;
                case "stepgo":
                    if (task.marker)
                    {
                        yield return WalkTo(new Vector2(task.x, task.z), 1.6f);
                    }
                    Say("stepgo: " + (task.marker ? Vector3.Distance(mark, Self.position).ToString("F1") + " m from the marker" : "no marker"));
                    break;
                case "stepuse":
                    yield return PressAt(mark + Vector3.up * 0.9f, words[0], true, null);
                    break;
                case "crateuse":
                {
                    // The nearest crate on the ground.
                    Freight.Scene.CrateUse[] all = Object.FindObjectsByType<Freight.Scene.CrateUse>(FindObjectsSortMode.None);
                    System.Array.Sort(all, (a, b) => Vector3.Distance(a.transform.position, Self.position).CompareTo(Vector3.Distance(b.transform.position, Self.position)));
                    if (all.Length == 0)
                    {
                        Say("crateuse: no crate");
                        break;
                    }
                    yield return PressAt(all[0].transform.position + Vector3.up * 0.25f, words[0], true, null);
                    break;
                }
                case "backlook":
                case "backuse":
                {
                    VehicleNet car = null;
                    float nearest = float.MaxValue;
                    foreach (VehicleNet v in VehicleNet.All)
                    {
                        float far = Vector3.Distance(v.transform.TransformPoint(0f, 0f, -v.Model.length * 0.5f), Self.position);
                        if (far < nearest)
                        {
                            nearest = far;
                            car = v;
                        }
                    }
                    if (car == null)
                    {
                        Say(words[0] + ": no vehicle");
                        break;
                    }
                    Vector3 at = car.transform.TransformPoint(words.Length > 2 ? Number(words, 2) : 0f, words.Length > 1 ? Number(words, 1) : 1.2f, -car.Model.length * 0.5f);
                    yield return PressAt(at, words[0] + " " + car.Model.id + (car.Locked ? " locked" : string.Empty) + (car.HasCargoSpace ? car.RearOpen ? " open" : " shut" : string.Empty), words[0] == "backuse", car);
                    break;
                }
                default:
                    Say("unknown step " + words[0]);
                    break;
            }
        }

        /// <summary>Looks at a point, says which prompt is on the screen, and presses E when asked to.</summary>
        private static IEnumerator PressAt(Vector3 point, string name, bool press, VehicleNet car)
        {
            HearPages();
            shownPage = null;
            PlayerView view = Self.GetComponent<PlayerView>();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Cursor.lockState = CursorLockMode.Locked;
            view.TestLookAt(point);
            yield return new WaitForSecondsRealtime(0.35f);
            Interactable found = Aimed(view, out string how);
            string prompt = found != null ? found.Prompt : null;
            string before = Hands;
            if (press && (prompt != null || HeadlessMode.Active))
            {
                GameMessages.Show("-");
                if (HeadlessMode.Active && car != null)
                {
                    // Without a picture there is no back to look at; the request is the same one.
                    how = "without a picture";
                    car.RequestCargo();
                    yield return new WaitForSecondsRealtime(1f);
                }
                else if (HeadlessMode.Active)
                {
                    how = "without a picture";
                    LifeNet.Instance.Ask(LifeAsk.Spot, LifeClient.Task.spot);
                    yield return new WaitForSecondsRealtime(1f);
                }
                else
                {
                    yield return PressEnter(Key.E);
                }
            }
            Say(name + ": prompt '" + (prompt ?? "NONE") + "' " + how + (found != null ? " (" + found.GetType().Name + ")" : string.Empty) + ", " + before + (press ? " -> " + Hands + ", '" + GameMessages.Last + "'" : string.Empty)
                + (shownPage != null ? ", page " + PageText() : string.Empty));
        }
    }
}
#endif
