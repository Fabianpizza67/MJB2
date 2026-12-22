using System;
using System.Collections;
using System.IO;
using System.Threading;
using CityGame.Core.EditorTools;
using CityGame.Phones.UI;
using CityGame.Radio;
using CityGame.Settings;
using CityGame.Vehicles.Screens;
using UnityEditor;
using UnityEngine;

namespace CityGame.Vehicles.Editor
{
    /// <summary>
    /// The radio in the car with Unity's real sound: a station from a web server on this computer is heard, costs no memory per frame, follows the
    /// volume and the track buttons, and is gone with its thread and connection after getting out. Also ogg files, messages and real stations.
    /// </summary>
    public static partial class CabinPlayTest
    {
        private const string RadioOnlyKey = "City.CabinPlayTest.RadioOnly";
        private const string RadioData = "Assets/_Game/Scripts/Radio/Editor/TestData/";
        private static readonly float[] Output = new float[4096];

        [MenuItem("City/Run Car Radio Play Test", priority = 110)]
        public static void RunRadio()
        {
            SessionState.SetBool(RadioOnlyKey, true);
            Run();
        }

        private static byte[] RadioFile(string name)
        {
            return AssetDatabase.LoadAssetAtPath<TextAsset>(RadioData + name + ".bytes").bytes;
        }

        private static IEnumerator Radio()
        {
            byte[] tone = RadioFile("tone-44-stereo");
            byte[] ogg = RadioFile("tone-ogg");
            float volume = PhoneRadio.Volume;
            float master = AudioListener.volume;
            using TestWebServer server = new TestWebServer((path, head, stream) => Station(path, stream, tone, ogg));
            try
            {
                AudioListener.volume = 1f;
                QualitySettings.SetQualityLevel(LevelOf(GraphicsPreset.Low), true);
                yield return Beside(VehicleConfigStore.Current.ModelIndex("corvane_eq"));
                SitDown(0);
                // The engine is off here: accessory mode keeps the screens and the radio on for as long as this takes.
                Service.TryCabin(car.net, Me, CabinAction.Accessory, 1);
                yield return 1f;
                Check(car.net.Cabin.Accessory && car.net.Cabin.Powered, "radio: accessory mode gives power with the engine off");
                yield return CountGarbage("radio off");
                // Unity only starts to keep what goes to the speakers when somebody asks for it the first time.
                Check(Loudness() < 0.02f, "radio: it is quiet before");
                double without = garbagePerFrame;

                PhoneRadio.Volume = 0.5f;
                PhoneRadio.Play(server.Address("/live"));
                Check(PhoneRadio.State == RadioState.Loading, "radio: says that it is connecting");
                yield return WaitFor(() => PhoneRadio.State == RadioState.Playing);
                yield return 0.5f;
                float half = Loudness();
                Check(PhoneRadio.State == RadioState.Playing && half > 0.03f, "radio: the stream is heard (loudness " + half.ToString("0.000") + ", " + PhoneRadio.Error + ")");
                yield return CountGarbage("radio on");
                Check(garbagePerFrame < MostGarbage && garbagePerFrame - without < 200f && ownPerFrame < MostOwnGarbage,
                    "radio: playing costs next to no memory per frame (" + garbagePerFrame.ToString("0") + " bytes, without radio " + without.ToString("0") + ")");
                CabinButtons.Media(CabinControl.VolumeDown);
                CabinButtons.Media(CabinControl.VolumeDown);
                yield return 0.5f;
                float less = Loudness();
                Check(Mathf.Abs(PhoneRadio.Volume - 0.3f) < 0.01f && less < half * 0.75f && less > half * 0.45f, "radio: the volume buttons work while it plays (" + half.ToString("0.000") + " to " + less.ToString("0.000") + ")");
                yield return 8f;
                Check(PhoneRadio.State == RadioState.Playing && Loudness() > 0.01f, "radio: still plays after more sound than was there at the start");

                CabinButtons.Media(CabinControl.NextTrack);
                Check(PhoneRadio.Link == RadioStations.All[0].link, "radio: next track goes to a built-in station");
                CabinButtons.Media(CabinControl.NextTrack);
                Check(PhoneRadio.Link == RadioStations.All[1].link, "radio: and then to the one after it");
                CabinButtons.Media(CabinControl.PreviousTrack);
                Check(PhoneRadio.Link == RadioStations.All[0].link, "radio: previous track goes back");
                yield return WaitFor(() => PhoneRadio.State != RadioState.Loading);
                yield return 1.5f;
                // Without internet this says so on the screen; with internet it plays.
                Debug.Log("RADIO REAL STATION " + RadioStations.All[0].name + ": " + PhoneRadio.State + ", loudness " + Loudness().ToString("0.000") + " " + PhoneRadio.Error);
                Check(PhoneRadio.State == RadioState.Playing || PhoneRadio.Error == RadioTexts.NotReachable, "radio: a real station plays, or says that it cannot be reached");

                PhoneRadio.Play(server.Address("/missing"));
                yield return WaitFor(() => PhoneRadio.State == RadioState.Failed);
                Check(CarRadioPage.Status() == RadioTexts.NotReachable, "radio: a broken link gives a message on the car screen (" + CarRadioPage.Status() + ")");
                PhoneRadio.Play(server.Address("/file.ogg"));
                yield return WaitFor(() => PhoneRadio.State == RadioState.Playing);
                yield return 0.4f;
                Check(PhoneRadio.State == RadioState.Playing && Loudness() > 0.01f, "radio: an ogg file still plays (" + PhoneRadio.State + ", " + PhoneRadio.Error + ")");
                yield return WaitFor(() => PhoneRadio.State == RadioState.Off);
                Check(PhoneRadio.State == RadioState.Off, "radio: and stops at its end");

                PhoneRadio.Play(server.Address("/live"));
                yield return WaitFor(() => PhoneRadio.State == RadioState.Playing);
                Check(PhoneRadio.State == RadioState.Playing && server.Open > 0 && RadioStream.RunningThreads == 1, "radio: plays again, with one thread (" + RadioStream.RunningThreads + ")");
                yield return LeaveAndRemove();
                yield return WaitFor(() => RadioStream.RunningThreads == 0 && WebConnection.OpenSockets == 0 && server.Open == 0);
                Check(PhoneRadio.State == RadioState.Off, "radio: it stops when the car it plays in is taken away");
                Check(RadioStream.RunningThreads == 0 && WebConnection.OpenSockets == 0 && server.Open == 0,
                    "radio: no thread and no connection is left (" + RadioStream.RunningThreads + ", " + WebConnection.OpenSockets + ", " + server.Open + ")");
            }
            finally
            {
                PhoneRadio.Stop();
                PhoneRadio.Volume = volume;
                AudioListener.volume = master;
            }
        }

        private static IEnumerator WaitFor(Func<bool> done)
        {
            float until = Time.unscaledTime + 15f;
            while (!done() && Time.unscaledTime < until)
            {
                yield return 0f;
            }
        }

        /// <summary>The highest peak that really goes to the speakers now (the test tone has short silences where it starts again).</summary>
        private static float Loudness()
        {
            AudioListener.GetOutputData(Output, 0);
            float peak = 0f;
            for (int i = 0; i < Output.Length; i++)
            {
                peak = Mathf.Max(peak, Mathf.Abs(Output[i]));
            }
            return peak;
        }

        /// <summary>A station that sends as fast as it plays, after a few seconds at once, like a real one.</summary>
        private static void Station(string path, Stream stream, byte[] tone, byte[] ogg)
        {
            if (path == "/file.ogg")
            {
                TestWebServer.Send(stream, ogg, "audio/ogg");
                return;
            }
            if (path != "/live")
            {
                TestWebServer.Send(stream, new byte[0], "text/html", "404 Not Found");
                return;
            }
            TestWebServer.Write(stream, "HTTP/1.0 200 OK\r\nContent-Type: audio/mpeg\r\n\r\n");
            for (int round = 0; ; round++)
            {
                stream.Write(tone, 0, tone.Length);
                Thread.Sleep(round < 2 ? 0 : 1950);
            }
        }
    }
}
