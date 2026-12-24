using System.Collections.Generic;
using System.IO;
using System.Text;
using Mono.Cecil;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>
    /// City/Build: the Linux server (Builds/Server) and the Windows, Mac and Linux clients. Database and admin code
    /// is compiled into the server build only (define CITY_SERVER); every client build is checked for it afterwards.
    /// </summary>
    public static class BuildMenu
    {
        public const string ServerDefine = "CITY_SERVER";
        public const string ServerFolder = "Builds/Server";
        /// <summary>Makes a client that says it is build 0, to try the update with.</summary>
        private const string UpdateTestDefine = "CITY_UPDATE_TEST";
        private const string ServerFile = "cityserver.x86_64";
        private static readonly string[] Scenes = { "Assets/_Game/Scenes/Neighbourhood.unity" };

        /// <summary>Text that may not occur in the code files of a client build.</summary>
        private static readonly string[] ServerOnlyFiles = { "CityGame.Server.dll", "MySqlConnector.dll", "System.Diagnostics.DiagnosticSource.dll" };
        private static readonly string[] ServerOnlyWords = { "MySqlConnector", "ServerAdmin", "ServerHost", "db_password", "AdminApp", "admin_owner" };

        [MenuItem("City/Build/Linux Dedicated Server", priority = 60)]
        public static void BuildServer()
        {
            Report(Server(BuildOptions.None));
        }

        [MenuItem("City/Build/Client Windows", priority = 61)]
        public static void BuildWindows()
        {
            Report(Client(BuildTarget.StandaloneWindows64, "Builds/Client-Windows", "Game.exe", BuildOptions.None));
        }

        [MenuItem("City/Build/Client Mac", priority = 62)]
        public static void BuildMac()
        {
            Report(Client(BuildTarget.StandaloneOSX, "Builds/Client-Mac", "Game.app", BuildOptions.None));
        }

        [MenuItem("City/Build/Client Linux", priority = 63)]
        public static void BuildLinux()
        {
            Report(Client(BuildTarget.StandaloneLinux64, "Builds/Client-Linux", "Game.x86_64", BuildOptions.None));
        }

        [MenuItem("City/Build/All", priority = 80)]
        public static void BuildAll()
        {
            Report(Server(BuildOptions.None)
                + "\n" + BuildClients());
        }

        /// <summary>The three clients for players. tools\publish-update.cmd uses this and reads the text.</summary>
        public static string BuildClients()
        {
            return Client(BuildTarget.StandaloneLinux64, "Builds/Client-Linux", "Game.x86_64", BuildOptions.None)
                + "\n" + Client(BuildTarget.StandaloneOSX, "Builds/Client-Mac", "Game.app", BuildOptions.None)
                + "\n" + Client(BuildTarget.StandaloneWindows64, "Builds/Client-Windows", "Game.exe", BuildOptions.None);
        }

        /// <summary>The same when the project is not open in Unity (command line, -batchmode).</summary>
        public static void BuildClientsBatch()
        {
            string result = BuildClients();
            Report(result);
            if (result.Contains("FAILED"))
            {
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("City/Build/Update Test Client (Windows, says build 0)", priority = 82)]
        public static void BuildUpdateTest()
        {
            Report(Client(BuildTarget.StandaloneWindows64, "Builds/Update-Test", "Game.exe", BuildOptions.None, UpdateTestDefine));
        }

        /// <summary>A Windows development client and server for end-to-end tests on this computer.</summary>
        [MenuItem("City/Build/Test Client and Server (Windows, development)", priority = 81)]
        public static void BuildTestPair()
        {
            string result = Client(BuildTarget.StandaloneWindows64, "Builds/Test-Client", "Game.exe", BuildOptions.Development);
            Report(result + "\n" + TestServer());
        }

        /// <summary>Only the Windows test server, so that it can be built in a second copy of the project next to the test client.</summary>
        public static void BuildTestServer()
        {
            Report(TestServer());
        }

        private static string TestServer()
        {
            string result = Build("Test server", BuildTarget.StandaloneWindows64, "Builds/Test-Server/cityserver.exe", BuildOptions.None, true, false);
            CopyServerFiles("Builds/Test-Server");
            return result;
        }

        /// <summary>Only the Windows test client: enough for the online test in the editor.</summary>
        public static void BuildTestClient()
        {
            Report(Client(BuildTarget.StandaloneWindows64, "Builds/Test-Client", "Game.exe", BuildOptions.Development));
        }

        /// <summary>A Linux development client for end-to-end tests on a Linux machine (a test client that runs without a screen).</summary>
        public static void BuildTestLinux()
        {
            Report(Client(BuildTarget.StandaloneLinux64, "Builds/Test-Client-Linux", "Game.x86_64", BuildOptions.Development));
        }

        /// <summary>True when Unity's smaller "Linux Dedicated Server" module is installed.</summary>
        public static bool HasDedicatedServerModule()
        {
            string engine = BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.StandaloneLinux64, BuildOptions.None);
            return !string.IsNullOrEmpty(engine) && Directory.Exists(Path.Combine(engine, "Variations/linux64_server_nondevelopment_mono"));
        }

        private static string Server(BuildOptions options)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64))
            {
                return "FAILED  Linux server: the module 'Linux Build Support' is not installed. Add it in Unity Hub (Installs, Add modules).";
            }
            bool dedicated = HasDedicatedServerModule();
            string result = Build("Linux server", BuildTarget.StandaloneLinux64, ServerFolder + "/" + ServerFile, options, true, dedicated);
            CopyServerFiles(ServerFolder);
            if (!dedicated)
            {
                result += "\n        Note: the module 'Linux Dedicated Server Build Support' is not installed, so this is a normal Linux build that"
                    + " runs without a screen (-batchmode -nographics). It works the same but is larger. Add the module in Unity Hub to get the small one.";
            }
            return result;
        }

        private static string Client(BuildTarget target, string folder, string file, BuildOptions options, params string[] defines)
        {
            // The text the system shows when it asks for the microphone (Mac); voice chat is the only use.
            PlayerSettings.macOS.microphoneUsageDescription = "The game uses the microphone for voice chat with other players. It is only sent while you talk.";

            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            {
                return "FAILED  " + folder + ": the build module for " + target + " is not installed. Add it in Unity Hub (Installs, Add modules).";
            }
            string result = Build(folder, target, folder + "/" + file, options, false, false, defines);
            WriteVersion(folder);
            List<string> found = FindServerCode(folder);
            return found.Count == 0 ? result : "FAILED  " + folder + " contains server code: " + string.Join(", ", found);
        }

        private static string Build(string name, BuildTarget target, string path, BuildOptions options, bool server, bool dedicated, params string[] defines)
        {
            string folder = Path.GetDirectoryName(path);
            if (Directory.Exists(folder))
            {
                FileUtil.DeleteFileOrDirectory(folder);
            }
            Directory.CreateDirectory(folder);
            BuildTarget previousTarget = EditorUserBuildSettings.activeBuildTarget;
            StandaloneBuildSubtarget previousSubtarget = EditorUserBuildSettings.standaloneBuildSubtarget;
            BuildPlayerOptions settings = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = path,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)(dedicated ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
                options = options,
                extraScriptingDefines = server ? new[] { ServerDefine } : defines
            };
            BuildReport report = BuildPipeline.BuildPlayer(settings);
            EditorUserBuildSettings.standaloneBuildSubtarget = previousSubtarget;
            if (EditorUserBuildSettings.activeBuildTarget != previousTarget)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, previousTarget);
            }
            if (report.summary.result != BuildResult.Succeeded)
            {
                return "FAILED  " + name + ": " + report.summary.totalErrors + " errors, see the console.";
            }
            return "OK      " + name + " -> " + path + " (" + (report.summary.totalSize / (1024 * 1024)) + " MB)";
        }

        /// <summary>Writes next to the client which version its own code says it is, so an old build is never published under a new number.</summary>
        private static void WriteVersion(string folder)
        {
            string target = folder + ".version.json";
            File.Delete(target);
            string[] code = Directory.GetFiles(folder, "CityGame.Shared.dll", SearchOption.AllDirectories);
            if (code.Length != 1)
            {
                return;
            }
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(code[0]))
            {
                TypeDefinition version = assembly.MainModule.GetType(typeof(CityGame.Net.GameVersion).FullName);
                File.WriteAllText(target, "{\"build\":" + Number(version, "Build") + ",\"protocol\":" + Number(version, "Protocol") + "}\n");
            }
        }

        private static int Number(TypeDefinition type, string name)
        {
            foreach (FieldDefinition field in type.Fields)
            {
                if (field.Name == name)
                {
                    return (int)field.Constant;
                }
            }
            return -1;
        }

        private static void CopyServerFiles(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return;
            }
            string migrations = Path.Combine(folder, "migrations");
            Directory.CreateDirectory(migrations);
            foreach (string file in Directory.GetFiles("server/migrations", "*.sql"))
            {
                File.Copy(file, Path.Combine(migrations, Path.GetFileName(file)), true);
            }
            File.Copy("server/server.config.example.json", Path.Combine(folder, "server.config.example.json"), true);
            File.Copy("server/vehicles.config.example.json", Path.Combine(folder, "vehicles.config.example.json"), true);
            File.Copy("server/player.config.example.json", Path.Combine(folder, "player.config.example.json"), true);
            File.Copy("server/life.config.example.json", Path.Combine(folder, "life.config.example.json"), true);
        }

        /// <summary>Server-only files or names inside a client build (empty = clean).</summary>
        public static List<string> FindServerCode(string folder)
        {
            List<string> found = new List<string>();
            foreach (string file in Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (System.Array.IndexOf(ServerOnlyFiles, name) >= 0)
                {
                    found.Add(name);
                }
                if (name != "Assembly-CSharp.dll" && name != "CityGame.Shared.dll")
                {
                    continue;
                }
                byte[] bytes = File.ReadAllBytes(file);
                string ascii = Encoding.ASCII.GetString(bytes);
                string wide = Encoding.Unicode.GetString(bytes);
                for (int i = 0; i < ServerOnlyWords.Length; i++)
                {
                    if (ascii.Contains(ServerOnlyWords[i]) || wide.Contains(ServerOnlyWords[i]))
                    {
                        found.Add(name + ": " + ServerOnlyWords[i]);
                    }
                }
            }
            return found;
        }

        private static void Report(string text)
        {
            if (text.Contains("FAILED"))
            {
                Debug.LogError("Build result:\n" + text);
            }
            else
            {
                Debug.Log("Build result:\n" + text);
            }
        }
    }
}
