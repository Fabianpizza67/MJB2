using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using CityGame.Core;
using CityGame.Net;
using UnityEngine;

namespace CityGame.Updates
{
    public enum UpdateState : byte
    {
        /// <summary>Nothing to tell: not looked yet, no internet, or this is the newest version.</summary>
        Idle = 0,
        Checking = 1,
        Available = 2,
        Working = 3,
        Failed = 4,
        Restarting = 5
    }

    /// <summary>
    /// Looks once, shortly after the start, whether there is a newer version, and installs it when the player presses "Update now" - never by
    /// itself and never while playing. Off in the editor, on servers and with -noupdate. For tests: -updatemanifest with an address on this
    /// computer, and -updatetest with a log file (only together): presses the button by itself and quits after the restart.
    /// </summary>
    public sealed class UpdateService : MonoBehaviour
    {
        public const string NoUpdateFlag = "-noupdate";
        public const string ManifestFlag = "-updatemanifest";
        public const string TestFlag = "-updatetest";
        public const string UpdatedFlag = "-updated";
        private const float CheckAfterSeconds = 1.5f;
        private const float TestSeconds = 60f;
        private const string NothingYet = "There is no update to download yet. Please try again later.";

        private UpdateInstaller installer;
        private UpdateJob job;
        private Uri address;
        private bool test;
        private string testLog;
        private bool later;
        private bool asked;
        private float startedAt;
        private volatile string answer;
        private volatile bool answered;
        private volatile UpdateDownload checking;
        private long speedBytes;
        private bool pressedEarly;
        private float speedSince;

        public static UpdateService Instance { get; private set; }

        public UpdateState State { get; private set; }

        public UpdateManifest Manifest { get; private set; }

        public UpdatePackage Package { get; private set; }

        /// <summary>Why it failed, or a message about the last update.</summary>
        public string Message { get; private set; }

        public UpdateStep Step => job != null ? job.Step : UpdateStep.Download;

        public long Received => job != null ? job.Received : 0L;

        public float BytesPerSecond { get; private set; }

        /// <summary>The server just said "Update the game".</summary>
        public static bool Refused => Network.OnlineClient.Instance != null && Network.OnlineClient.Instance.Message == AuthTexts.UpdateGame;

        /// <summary>The player cannot log in with this version: there is no "Later".</summary>
        public bool Required => Manifest != null && (Manifest.protocol != GameVersion.Protocol || Refused);

        /// <summary>The panel is on the login screen.</summary>
        public bool PanelOpen => State == UpdateState.Available && (!later || Required) || State >= UpdateState.Working;

        /// <summary>No logging in now: the game is about to restart.</summary>
        public static bool Busy => Instance != null && (Instance.State == UpdateState.Working || Instance.State == UpdateState.Restarting);

        public static bool IsNewer(UpdateManifest manifest, int build)
        {
            return manifest != null && manifest.build > build;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
#if !CITY_FRAME_TEST
            string[] args = Environment.GetCommandLineArgs();
            if (Application.isEditor || HeadlessMode.Active || Array.IndexOf(args, NoUpdateFlag) >= 0)
            {
                return;
            }
            GameObject go = new GameObject("Updates");
            DontDestroyOnLoad(go);
            go.AddComponent<UpdateService>().Begin(args);
#endif
        }

        private static string After(string[] args, string flag)
        {
            int at = Array.IndexOf(args, flag);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private void Begin(string[] args)
        {
            Instance = this;
            startedAt = Time.unscaledTime;
            installer = UpdateInstaller.ForThisGame();
            address = new Uri(UpdateManifest.Address);
            string other = After(args, ManifestFlag);
            if (other != null && Uri.TryCreate(other, UriKind.Absolute, out Uri local) && UpdateManifest.IsThisComputer(local))
            {
                address = local;
                test = true;
                testLog = After(args, TestFlag);
            }
            bool updated = Array.IndexOf(args, UpdatedFlag) >= 0;
            Message = installer.AfterStart(updated);
            if (Message != null)
            {
                State = UpdateState.Failed;
            }
            if (testLog != null && (updated || Message != null))
            {
                WriteTestLog(updated ? "updated" : "failed");
                Application.Quit();
            }
        }

        private void WriteTestLog(string what)
        {
            File.AppendAllText(testLog, what + " build " + GameVersion.Build + " protocol " + GameVersion.Protocol + "\n");
        }

        private void OnDestroy()
        {
            checking?.Cancel();
            job?.Cancel();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private bool Allowed(Uri uri)
        {
            return test ? UpdateManifest.IsThisComputer(uri)
                : uri.Scheme == Uri.UriSchemeHttps && (uri.Host == "github.com" || uri.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal));
        }

        private void Update()
        {
            if (!asked && Time.unscaledTime - startedAt > CheckAfterSeconds)
            {
                Check();
            }
            if (State == UpdateState.Working)
            {
                Follow();
            }
            else if (answered)
            {
                answered = false;
                UseAnswer(answer);
            }
            if (testLog != null && Time.unscaledTime - startedAt > TestSeconds && State != UpdateState.Restarting)
            {
                WriteTestLog("no result: " + State + " " + Message);
                testLog = null;
                Application.Quit();
            }
        }

        private void Check()
        {
            asked = true;
            if (checking != null)
            {
                return;
            }
            if (State == UpdateState.Idle)
            {
                State = UpdateState.Checking;
            }
            UpdateDownload ask = new UpdateDownload();
            checking = ask;
            new Thread(() =>
            {
                try
                {
                    answer = ask.Text(address, UpdateManifest.MaxBytes, Allowed);
                }
                catch (Exception)
                {
                    // No internet or nothing published: the player does not have to know.
                    answer = null;
                }
                checking = null;
                answered = true;
            }) { IsBackground = true, Name = "Update check" }.Start();
        }

        private void UseAnswer(string text)
        {
            UpdateManifest found = text != null ? UpdateManifest.Read(text) : null;
            UpdatePackage package = found?.For(Application.platform);
            if (IsNewer(found, GameVersion.Build) && UpdateManifest.IsUsable(package, test))
            {
                Manifest = found;
                Package = package;
                if (State == UpdateState.Idle || State == UpdateState.Checking)
                {
                    State = UpdateState.Available;
                }
                if (testLog != null && State == UpdateState.Available)
                {
                    WriteTestLog("found build " + found.build + " with");
                    UpdateNow();
                }
            }
            else if (State == UpdateState.Checking)
            {
                State = UpdateState.Idle;
            }
            if (pressedEarly)
            {
                pressedEarly = false;
                if (State == UpdateState.Available)
                {
                    later = false;
                }
                else if (State == UpdateState.Idle)
                {
                    State = UpdateState.Failed;
                    Message = NothingYet;
                }
            }
        }

        /// <summary>The button under "Update the game": opens the panel, after looking (again) whether there is something.</summary>
        public void Open()
        {
            later = false;
            if (Manifest == null && State != UpdateState.Working)
            {
                State = UpdateState.Idle;
                pressedEarly = true;
                Check();
            }
        }

        /// <summary>The player pressed "Update now" or "Try again". This is the only place where a download starts.</summary>
        public void UpdateNow()
        {
            if (Manifest == null)
            {
                Open();
                return;
            }
            if (State == UpdateState.Working || State == UpdateState.Restarting || Network.OnlineClient.IsOnline)
            {
                return;
            }
            Message = null;
            job = new UpdateJob(Package, installer, Allowed);
            job.Start();
            speedSince = Time.unscaledTime;
            speedBytes = 0L;
            BytesPerSecond = 0f;
            State = UpdateState.Working;
        }

        public void Cancel()
        {
            job?.Cancel();
        }

        /// <summary>"Later", or closing a message.</summary>
        public void Later()
        {
            if (State == UpdateState.Failed)
            {
                Message = null;
                State = Manifest != null ? UpdateState.Available : UpdateState.Idle;
            }
            later = true;
        }

        private void Follow()
        {
            if (Network.OnlineClient.IsOnline)
            {
                // Never while playing. Logging in is blocked during a download, so this is only to be sure.
                job.Cancel();
            }
            float passed = Time.unscaledTime - speedSince;
            if (passed >= 0.5f)
            {
                BytesPerSecond = (job.Received - speedBytes) / passed;
                speedBytes = job.Received;
                speedSince = Time.unscaledTime;
            }
            switch (job.Step)
            {
                case UpdateStep.Cancelled:
                    State = UpdateState.Available;
                    break;
                case UpdateStep.Failed:
                    Message = job.Problem;
                    State = UpdateState.Failed;
                    break;
                case UpdateStep.Ready when !Network.OnlineClient.IsOnline:
                    Restart();
                    break;
            }
        }

        private void Restart()
        {
            try
            {
                string arguments = testLog != null ? ManifestFlag + " " + address + " " + TestFlag + " \"" + testLog + "\"" : test ? ManifestFlag + " " + address : string.Empty;
                using (Process self = Process.GetCurrentProcess())
                {
                    installer.Launch(self.Id, arguments)?.Dispose();
                }
                State = UpdateState.Restarting;
                PlayerPrefs.Save();
                Application.Quit();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception || e is InvalidOperationException)
            {
                UpdateFiles.TryDelete(installer.Work);
                Message = "The update could not be started. Please try again.";
                State = UpdateState.Failed;
            }
        }
    }
}
