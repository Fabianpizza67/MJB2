using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using CityGame.Core.EditorTools;
using CityGame.Server;
using UnityEditor.Compilation;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>The repository is public: no secrets or addresses in tracked files, no server code in client builds.</summary>
    public static class SelfTestsRepository
    {
        private static readonly string[] TextTypes = { ".cs", ".json", ".md", ".sh", ".sql", ".txt", ".service", ".asmdef", ".yml", ".yaml", ".cfg", ".conf" };
        private static readonly Regex Address = new Regex(@"(?<![\d.])(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})(?![\d.])");
        private static readonly Regex Secret = new Regex("(password|passwd|secret|api_?key)\"?\\s*[:=]\\s*\"(?<value>[^\"]{4,})\"", RegexOptions.IgnoreCase);
        private static readonly Regex PrivateKey = new Regex("-----BEGIN [A-Z ]*PRIVATE KEY-----|ghp_[A-Za-z0-9]{30}|AKIA[0-9A-Z]{16}");

        public static void Run()
        {
            TrackedFiles();
            Assemblies();
            ClientBuilds();
        }

        private static void TrackedFiles()
        {
            string[] tracked = Git("ls-files").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            SelfTests.Check(tracked.Length > 100, "repository: git lists the tracked files");
            List<string> found = new List<string>();
            for (int i = 0; i < tracked.Length; i++)
            {
                SearchFile(tracked[i].Trim(), found);
            }
            SelfTests.Check(found.Count == 0, "repository: no secrets or real addresses in tracked files: " + string.Join("; ", found));
            string[] ignored = { ServerConfig.FileName, "Builds/Server/" + ServerConfig.FileName, "Assets/" + EndpointOverride.RelativePath, "ServerLogs/server.log" };
            for (int i = 0; i < ignored.Length; i++)
            {
                SelfTests.Check(Git("check-ignore \"" + ignored[i] + "\"").Trim().Length > 0, "repository: git ignores " + ignored[i]);
            }
        }

        private static void SearchFile(string path, List<string> found)
        {
            string name = Path.GetFileName(path);
            if (name == ServerConfig.FileName || name == "secrets.json" || name == ".env" || name == "server-endpoint.json" || path.StartsWith("Builds/", StringComparison.Ordinal))
            {
                found.Add(path + " may not be tracked");
            }
            if (Array.IndexOf(TextTypes, Path.GetExtension(path).ToLowerInvariant()) < 0 || path.StartsWith("Packages/", StringComparison.Ordinal) || !File.Exists(path))
            {
                return;
            }
            string text = File.ReadAllText(path);
            foreach (Match match in Address.Matches(text))
            {
                if (!IsHarmless(match))
                {
                    found.Add(path + ": address " + match.Value);
                }
            }
            foreach (Match match in Secret.Matches(text))
            {
                string value = match.Groups["value"].Value;
                if (!value.StartsWith("CHANGE-ME", StringComparison.Ordinal) && !value.Contains(" "))
                {
                    found.Add(path + ": looks like a secret");
                }
            }
            if (PrivateKey.IsMatch(text))
            {
                found.Add(path + ": private key");
            }
        }

        /// <summary>Loopback, "any address", documentation ranges and the made-up addresses of the tests.</summary>
        private static bool IsHarmless(Match match)
        {
            int[] part = new int[4];
            for (int i = 0; i < 4; i++)
            {
                part[i] = int.Parse(match.Groups[i + 1].Value);
                if (part[i] > 255)
                {
                    return true;
                }
            }
            return part[0] == 127 || part[0] == 0 || (part[0] == 192 && part[1] == 0 && part[2] == 2) || (part[0] == 198 && part[1] == 51 && part[2] == 100)
                || (part[0] == 203 && part[1] == 0 && part[2] == 113) || match.Value == "10.0.0.5" || match.Value == "1.2.3.4";
        }

        /// <summary>The assemblies Unity compiles for a client (no CITY_SERVER define) must not include the server.</summary>
        private static void Assemblies()
        {
            foreach (Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies))
            {
                SelfTests.Check(assembly.name != "CityGame.Server", "client: the server assembly is not compiled for players");
                if (assembly.name == "Assembly-CSharp")
                {
                    bool uses = Array.Exists(assembly.compiledAssemblyReferences, path => path.Contains("MySqlConnector"));
                    SelfTests.Check(!uses, "client: the game code does not refer to the database library");
                }
            }
        }

        private static void ClientBuilds()
        {
            int searched = 0;
            if (Directory.Exists("Builds"))
            {
                foreach (string folder in Directory.GetDirectories("Builds", "Client-*"))
                {
                    List<string> found = BuildMenu.FindServerCode(folder);
                    SelfTests.Check(found.Count == 0, "client build " + folder + " has no database or admin code: " + string.Join(", ", found));
                    searched++;
                }
                if (Directory.Exists(BuildMenu.ServerFolder))
                {
                    SelfTests.Check(BuildMenu.FindServerCode(BuildMenu.ServerFolder).Count > 0, "the same search does find that code in the server build");
                }
            }
            UnityEngine.Debug.Log("Server self-tests: client builds searched for server code: " + searched + ".");
        }

        private static string Git(string arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo("git", arguments) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
            using (Process process = Process.Start(info))
            {
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                return output;
            }
        }
    }
}
