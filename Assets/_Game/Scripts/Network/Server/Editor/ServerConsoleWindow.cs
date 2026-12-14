using System;
using CityGame.Server;
using UnityEditor;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>The server console while the editor plays as the online server.</summary>
    public class ServerConsoleWindow : EditorWindow
    {
        private const int MaxOutput = 12000;

        private string command = "help";
        private string output = string.Empty;
        private Vector2 scroll;

        private void OnGUI()
        {
            ServerHost host = ServerHost.Instance;
            if (host == null || !host.Running)
            {
                EditorGUILayout.HelpBox("The server is not running. Use City/Server/Play As Online Server.", MessageType.Info);
                return;
            }
            bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return;
            EditorGUILayout.BeginHorizontal();
            command = EditorGUILayout.TextField(command);
            if (GUILayout.Button("Run", GUILayout.Width(60f)) || enter)
            {
                RunCommand(host, command);
                command = string.Empty;
                GUI.FocusControl(null);
            }
            EditorGUILayout.EndHorizontal();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label(output, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }

        private async void RunCommand(ServerHost host, string line)
        {
            string answer;
            try
            {
                answer = await host.Admin.Execute(line);
            }
            catch (StoreUnavailableException)
            {
                answer = "The database is not reachable right now.";
            }
            output = "> " + line + "\n" + answer + "\n\n" + output;
            if (output.Length > MaxOutput)
            {
                output = output.Substring(0, MaxOutput);
            }
            Repaint();
        }
    }
}
