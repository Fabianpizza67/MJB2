#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using CityGame.Player;
using CityGame.Voice;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Voice steps of the test client (start it with -voicetone hertz): voicemode open|ptt (open mic sends the tone, push to talk sends nothing),
    /// quality low|medium|high, wall (a solid wall halfway to the nearest other player), hear (one line about what is heard right now).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator VoiceStep(string[] words)
        {
            switch (words[0])
            {
                case "voicemode":
                    // voicemode open|act|ptt [gate]: the noise gate is switched off unless "gate" is given (the settings of a real player have it on).
                    VoiceSettings.Mode = words[1] == "open" ? MicMode.OpenMic : words[1] == "act" ? MicMode.VoiceActivation : MicMode.PushToTalk;
                    VoiceSettings.NoiseGate = words.Length > 2 && words[2] == "gate";
                    Say("voicemode " + VoiceSettings.Mode);
                    break;
                case "quality":
                {
                    string[] names = QualitySettings.names;
                    for (int i = 0; i < names.Length; i++)
                    {
                        if (names[i].ToLowerInvariant().Contains(words[1]))
                        {
                            Settings.GraphicsSettings.Instance.SetPreset(Settings.QualityTier.ForLevel(i));
                        }
                    }
                    Say("quality " + CityGame.Settings.QualityTier.Current);
                    break;
                }
                case "wall":
                {
                    Vector3 mine = NetworkManager.Singleton.LocalClient.PlayerObject.transform.position;
                    float best = float.MaxValue;
                    Vector3 other = mine;
                    foreach (NetworkObject player in FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                    {
                        if (player.GetComponent<PlayerController>() != null && player != NetworkManager.Singleton.LocalClient.PlayerObject)
                        {
                            float d = (player.transform.position - mine).sqrMagnitude;
                            if (d < best)
                            {
                                best = d;
                                other = player.transform.position;
                            }
                        }
                    }
                    GameObject wall = new GameObject("TestWall");
                    wall.transform.position = (mine + other) * 0.5f + Vector3.up * 2f;
                    wall.transform.rotation = Quaternion.LookRotation(new Vector3(other.x - mine.x, 0f, other.z - mine.z));
                    wall.AddComponent<BoxCollider>().size = new Vector3(30f, 8f, 0.6f);
                    Physics.SyncTransforms();
                    Say("wall at " + wall.transform.position);
                    break;
                }
                case "voiceask":
                {
                    // voiceask mute|unmute|list: the nearest other player is the one looked at.
                    ulong other = ulong.MaxValue;
                    float best = float.MaxValue;
                    Vector3 mine = NetworkManager.Singleton.LocalClient.PlayerObject.transform.position;
                    foreach (NetworkObject player in FindObjectsByType<NetworkObject>(FindObjectsSortMode.None))
                    {
                        if (player.GetComponent<PlayerController>() != null && player != NetworkManager.Singleton.LocalClient.PlayerObject
                            && (player.transform.position - mine).sqrMagnitude < best)
                        {
                            best = (player.transform.position - mine).sqrMagnitude;
                            other = player.OwnerClientId;
                        }
                    }
                    VoiceInfoView before = VoiceClient.Instance.Info;
                    VoiceClient.Instance.Ask(words[1] == "mute" ? VoiceAsk.Mute : words[1] == "list" ? VoiceAsk.List : VoiceAsk.Unmute, (long)other);
                    float until = Time.unscaledTime + 10f;
                    while (VoiceClient.Instance.Info == before && Time.unscaledTime < until)
                    {
                        yield return null;
                    }
                    VoiceInfoView info = VoiceClient.Instance.Info;
                    string names = string.Empty;
                    for (int i = 0; i < info.mutes.Length; i++)
                    {
                        names += info.mutes[i].name + ",";
                    }
                    Say("voiceask " + words[1] + " muted=" + info.mutes.Length + " names=" + names + " serverMuted=" + info.serverMuted + " text=" + info.text);
                    break;
                }
                case "voicestats":
                {
                    // Cumulative numbers of the first voice that is playing; two of these lines give a measurement.
                    VoiceClient voice = VoiceClient.Instance;
                    VoiceTalker talker = voice != null ? voice.ActiveTalker(0) : null;
                    if (talker == null)
                    {
                        Say("voicestats " + words[1] + " none");
                        break;
                    }
                    if (words[1].StartsWith("s"))
                    {
                        talker.LongestGapSamples = 0;
                    }
                    VoiceJitterBuffer j = talker.Jitter;
                    Say("voicestats " + words[1] + " played=" + talker.Played + " dry=" + talker.UnderrunSamples + " gap=" + talker.LongestGapSamples + " rx=" + j.Received + " lost=" + j.Lost
                        + " late=" + j.Late + " concealed=" + talker.Concealed + " trimmed=" + j.Trimmed + " starved=" + j.Starved + " depthMs=" + j.DepthMs.ToString("0") + " jitterMs=" + j.JitterMs.ToString("0.0")
                        + " decoded=" + talker.Decoded);
                    break;
                }
                case "voiceaudio":
                {
                    // voiceaudio sN / eN: measures what really comes out of the audio thread of the first voice (the client needs -voiceaudio and real audio).
                    VoiceClient voice = VoiceClient.Instance;
                    VoiceTalker talker = voice != null ? voice.ActiveTalker(0) : null;
                    VoiceAudioTap tap = talker != null ? talker.Tap : null;
                    if (tap == null)
                    {
                        Say("voiceaudio " + words[1] + " none");
                        break;
                    }
                    tap.Measuring = false;
                    if (words[1].StartsWith("s"))
                    {
                        tap.Clear();
                        tap.Measuring = true;
                        Say("voiceaudio " + words[1] + " started rate=" + tap.OutputRate);
                        break;
                    }
                    Say("voiceaudio " + words[1] + " frames=" + tap.Frames + " dropoutframes=" + tap.DropoutFrames + " longest=" + tap.LongestRun + " dropouts=" + tap.Dropouts + " rate=" + tap.OutputRate
                        + " calls=" + tap.Calls + " underruns=" + talker.Underruns + " missing=" + talker.UnderrunSamples + " rx=" + talker.Jitter.Received);
                    break;
                }
                case "hear":
                {
                    VoiceClient voice = VoiceClient.Instance;
                    VoiceTalker talker = voice != null ? voice.ActiveTalker(0) : null;
                    int count = voice != null ? voice.ActiveTalkers : -1;
                    Say(string.Format(CultureInfo.InvariantCulture, "hear {0} n={1} dist={2:F1} gain={3:F2} cutoff={4:F0} blocked={5} level={6:F3} quality={7} age={8:F1}",
                        words.Length > 1 ? words[1] : "-", count, talker != null ? talker.Distance : 0f, talker != null ? talker.TargetGain : 0f,
                        talker != null ? talker.TargetCutoff : 0f, talker != null && talker.Blocked, talker != null ? talker.Level : 0f, CityGame.Settings.QualityTier.Current,
                        talker != null ? Time.unscaledTime - talker.LastPacket : 99f));
                    yield return null;
                    break;
                }
                default:
                    yield return CabinUnknown(words);
                    break;
            }
        }
    }
}
#endif
