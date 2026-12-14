using System;
using System.IO;
using CityGame.Server;
using UnityEditor;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// City/Server/Play As Online Server: enters Play mode as the online server, to log in with a client build.
    /// Settings come from server.config.json in the project folder (git-ignored). Console commands can be typed in
    /// the window that opens.
    /// </summary>
    [InitializeOnLoad]
    public static class ServerMenu
    {
        private const string ModeKey = "CityGame.PlayAsServer";

        static ServerMenu()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("City/Server/Play As Online Server (no database)", priority = 200)]
        private static void PlayNoDatabase()
        {
            Enter(ServerHost.NoDatabaseFlag);
        }

        [MenuItem("City/Server/Play As Online Server (MariaDB)", priority = 201)]
        private static void PlayDatabase()
        {
            Enter("db");
        }

        private static void Enter(string mode)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode first.");
                return;
            }
            SessionState.SetString(ModeKey, mode);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            string mode = SessionState.GetString(ModeKey, string.Empty);
            if (change != PlayModeStateChange.EnteredPlayMode || mode.Length == 0)
            {
                return;
            }
            SessionState.SetString(ModeKey, string.Empty);
            try
            {
                string path = Path.Combine(ServerHost.BaseFolder, ServerConfig.FileName);
                ServerHost.Launch(ServerConfig.Load(path, Environment.GetEnvironmentVariable), mode == ServerHost.NoDatabaseFlag);
                EditorWindow.GetWindow<ServerConsoleWindow>("Server console");
            }
            catch (FormatException e)
            {
                Debug.LogError("Settings problem: " + e.Message);
                EditorApplication.isPlaying = false;
            }
        }
    }
}
