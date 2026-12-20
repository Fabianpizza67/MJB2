using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace CityGame.Updates
{
    /// <summary>Where the game is on this computer, and how its files are replaced: the new ones are put ready next to it, a small script does the rest.</summary>
    public sealed class UpdateInstaller
    {
        public const string NotWritable = "The game cannot write in its own folder. Move the game to a folder of your own, for example on the desktop, and try again.";
        public const string NotUnpacked = "The update could not be unpacked. Is there enough space on the disk?";
        public const string Translocated = "Move the game to the Applications folder first, start it there and try again.";
        private const int DefaultTries = 10;

        /// <param name="folder">The folder that the program file (or the .app) is in.</param>
        /// <param name="program">Name of the program file, or of the .app.</param>
        public UpdateInstaller(string folder, string program, RuntimePlatform platform)
        {
            Folder = folder;
            Program = program;
            Platform = platform;
        }

        public string Folder { get; }
        public string Program { get; }
        public RuntimePlatform Platform { get; }
        public string Work => UpdateFiles.WorkOf(Folder);

        private bool IsMac => Platform == RuntimePlatform.OSXPlayer;

        /// <summary>The running game. Call this on the main thread.</summary>
        public static UpdateInstaller ForThisGame()
        {
            string data = Application.dataPath;
            if (Application.platform == RuntimePlatform.OSXPlayer)
            {
                // Something.app/Contents
                string app = Path.GetDirectoryName(data);
                return new UpdateInstaller(Path.GetDirectoryName(app), Path.GetFileName(app), Application.platform);
            }
            string name = Path.GetFileName(data);
            name = name.EndsWith("_Data", StringComparison.Ordinal) ? name.Substring(0, name.Length - 5) : name;
            return new UpdateInstaller(Path.GetFullPath(Path.GetDirectoryName(data)), name + (Application.platform == RuntimePlatform.WindowsPlayer ? ".exe" : ".x86_64"), Application.platform);
        }

        /// <summary>An empty working folder, or an UpdateProblem when the game may not write there.</summary>
        public void Prepare()
        {
            if (Folder.IndexOf("/AppTranslocation/", StringComparison.Ordinal) >= 0)
            {
                throw new UpdateProblem(Translocated);
            }
            UpdateFiles.TryDelete(Work);
            try
            {
                Directory.CreateDirectory(Work);
                string test = Path.Combine(Work, "test");
                File.WriteAllText(test, "test");
                File.Delete(test);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new UpdateProblem(NotWritable);
            }
        }

        /// <summary>Unpacks the download and checks that it is a whole game.</summary>
        public void Stage(string archive, Func<bool> cancelled)
        {
            string unpacked = Path.Combine(Work, "unpacked");
            try
            {
                UpdateFiles.Unpack(archive, unpacked, cancelled);
                File.Delete(archive);
                string[] inside = Directory.GetDirectories(unpacked);
                // The packages have one folder in them with the game inside.
                string game = inside.Length == 1 && !inside[0].EndsWith(".app", StringComparison.Ordinal) ? inside[0] : unpacked;
                Complete(game);
                UpdateFiles.MoveFolder(game, Path.Combine(Work, UpdateFiles.NewFolder));
                UpdateFiles.TryDelete(unpacked);
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is FormatException || e is ArgumentException)
            {
                UpdateFiles.TryDelete(Work);
                throw new UpdateProblem(NotUnpacked);
            }
        }

        private void Complete(string game)
        {
            string[] wanted;
            if (IsMac)
            {
                string[] apps = Directory.GetDirectories(game, "*.app");
                if (apps.Length != 1 || Directory.GetFiles(Path.Combine(apps[0], "Contents/MacOS")).Length == 0)
                {
                    throw new InvalidDataException("not a whole game");
                }
                if (Path.GetFileName(apps[0]) != Program)
                {
                    // The player gave the app another name: the new one gets it too.
                    Directory.Move(apps[0], Path.Combine(game, Program));
                }
                wanted = new[] { Program + "/Contents/Info.plist", Program + "/Contents/Resources/Data/globalgamemanagers" };
            }
            else
            {
                wanted = new[] { Program, Path.GetFileNameWithoutExtension(Program) + "_Data/globalgamemanagers", Platform == RuntimePlatform.LinuxPlayer ? "UnityPlayer.so" : "UnityPlayer.dll" };
            }
            for (int i = 0; i < wanted.Length; i++)
            {
                if (!File.Exists(Path.Combine(game, wanted[i])))
                {
                    throw new InvalidDataException("missing: " + wanted[i]);
                }
            }
        }

        /// <summary>Starts the helper, which waits until this process is gone. The game must quit right after this.</summary>
        public Process Launch(int processId, string arguments, int tries = DefaultTries, string shell = null)
        {
            bool windows = shell == null && (Platform == RuntimePlatform.WindowsPlayer || Platform == RuntimePlatform.WindowsEditor);
            string script = Path.Combine(Work, windows ? UpdateScripts.WindowsName : UpdateScripts.UnixName);
            string text = windows ? UpdateScripts.Windows : UpdateScripts.Unix;
            text = text.Replace("\r\n", "\n");
            File.WriteAllText(script, windows ? text.Replace("\n", "\r\n") : text, new UTF8Encoding(false));
            ProcessStartInfo start = new ProcessStartInfo
            {
                FileName = windows ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : shell ?? "/bin/sh",
                // From the game folder, without its path: signs like & and % in that have a meaning for cmd.
                Arguments = windows ? "/d /c " + UpdateFiles.WorkFolder + "\\" + UpdateScripts.WindowsName : "\"" + script + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Folder
            };
            start.EnvironmentVariables["UPD_PID"] = processId.ToString();
            start.EnvironmentVariables["UPD_DIR"] = Folder;
            start.EnvironmentVariables["UPD_WORK"] = Work;
            start.EnvironmentVariables["UPD_NEW"] = Path.Combine(Work, UpdateFiles.NewFolder);
            start.EnvironmentVariables["UPD_BACKUP"] = Path.Combine(Work, UpdateFiles.BackupFolder);
            start.EnvironmentVariables["UPD_EXE"] = Program;
            start.EnvironmentVariables["UPD_ARGS"] = arguments;
            start.EnvironmentVariables["UPD_TRIES"] = tries.ToString();
            start.EnvironmentVariables["UPD_MAC"] = IsMac ? "1" : "0";
            return Process.Start(start);
        }

        /// <summary>At the start of the game: a message when the last update failed, and no old files left behind.</summary>
        public string AfterStart(bool updated)
        {
            if (!Directory.Exists(Work))
            {
                return null;
            }
            bool failed = File.Exists(Path.Combine(Work, UpdateFiles.FailedMark));
            string backup = Path.Combine(Work, UpdateFiles.BackupFolder);
            // Files that could not be put back stay where they are: they are the only copy.
            if (updated || !Directory.Exists(backup) || Directory.GetFileSystemEntries(backup).Length == 0)
            {
                UpdateFiles.TryDelete(Work);
            }
            return failed ? "The update could not be installed. This is still your old version. Please try again." : null;
        }
    }
}
