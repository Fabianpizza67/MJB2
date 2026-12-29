#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using System.Text;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Sitting, emote and animation steps of the test client: sit seat, stand, emote id, emotespam count (ignores the own
    /// cooldown, as a cheater would), pitch degrees (look up or down), seatlook yaw pitch (in a seat, from straight ahead), untilfree seat (waits until nobody sits there),
    /// poses (what this client got of the other players: seat, emote, look pitch, grounded; with a screen also state and level).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator PoseStep(string[] words)
        {
            PlayerPose own = PlayerPose.Local;
            switch (words[0])
            {
                case "sit":
                {
                    int seat = (int)Number(words, 1);
                    own.RequestSit(seat);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Say("sit " + seat + " " + (own.Seat == seat ? "ok" : "refused") + " seat " + own.Seat);
                    break;
                }
                case "stand":
                    own.RequestStand();
                    yield return new WaitForSecondsRealtime(1f);
                    Say("stand seat " + own.Seat);
                    break;
                case "emote":
                    Say("emote " + words[1] + " " + (own.RequestEmote((byte)Number(words, 1)) ? "sent" : "cooldown"));
                    yield return new WaitForSecondsRealtime(0.5f);
                    Say("emote playing " + own.Emote);
                    break;
                case "emotespam":
                {
                    int count = (int)Number(words, 1);
                    for (int i = 0; i < count; i++)
                    {
                        own.TestSendEmoteRaw((byte)(i % Emotes.Count + 1));
                        yield return new WaitForSecondsRealtime(0.1f);
                    }
                    Say("emotespam " + count + " sent");
                    break;
                }
                case "pitch":
                    PlayerView.TestPitch = Number(words, 1);
                    Say("pitch " + words[1]);
                    break;
                case "seatlook":
                    PlayerView.TestSeatYaw = Number(words, 1);
                    PlayerView.TestPitch = Number(words, 2);
                    yield return new WaitForSecondsRealtime(1f);
                    Say("seatlook " + words[1] + " " + words[2]);
                    break;
                case "untilfree":
                {
                    int seat = (int)Number(words, 1);
                    float until = Time.unscaledTime + 60f;
                    while (Time.unscaledTime < until && PlayerPose.SeenOccupied(seat))
                    {
                        yield return null;
                    }
                    Say("seat " + seat + " free " + !PlayerPose.SeenOccupied(seat));
                    break;
                }
                case "poses":
                {
                    StringBuilder seen = new StringBuilder();
                    int count = 0;
                    foreach (PlayerPose other in Object.FindObjectsByType<PlayerPose>(FindObjectsSortMode.None))
                    {
                        if (other.IsOwner)
                        {
                            continue;
                        }
                        count++;
                        // What arrived over the network (the animation input); test clients run headless, so they draw
                        // and animate nobody, and the animator part only shows in a client with a screen.
                        AnimPack pack = AnimPack.FromUInt(other.GetComponent<PlayerController>().ShownAnim);
                        seen.Append(" [seat ").Append(other.Seat).Append(" emote ").Append(other.Emote)
                            .Append(" pitch ").Append(Mathf.RoundToInt(pack.Pitch).ToString(CultureInfo.InvariantCulture))
                            .Append(" grounded ").Append(pack.IsGrounded);
                        CharacterAnimator animator = CharacterAnimSystem.AnimatorOf(other);
                        if (animator != null)
                        {
                            seen.Append(" state ").Append(animator.State).Append(" level ").Append(CharacterAnimSystem.LevelOf(other));
                        }
                        seen.Append(']');
                    }
                    Say("poses " + count + seen);
                    break;
                }
                default:
                    yield return VehicleStep(words);
                    break;
            }
        }
    }
}
#endif
