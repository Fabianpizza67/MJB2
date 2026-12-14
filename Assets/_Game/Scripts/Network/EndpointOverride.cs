#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using CityGame.Net;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Development only (not compiled into released clients): a different server address. In the editor from the
    /// git-ignored file Assets/_Game/Settings/Local/server-endpoint.json, in development builds from the command
    /// line: -cityauth http://127.0.0.1:8080 -citygame 127.0.0.1:7790.
    /// </summary>
    [Serializable]
    public class EndpointOverride
    {
        public const string RelativePath = "_Game/Settings/Local/server-endpoint.json";

        public string auth_url;
        public string game_host;
        public ushort game_port;

        public static EndpointOverride Find()
        {
            string[] args = Environment.GetCommandLineArgs();
            int auth = Array.IndexOf(args, "-cityauth");
            int game = Array.IndexOf(args, "-citygame");
            if (auth >= 0 && auth + 1 < args.Length && game >= 0 && game + 1 < args.Length)
            {
                string[] parts = args[game + 1].Split(':');
                return new EndpointOverride
                {
                    auth_url = args[auth + 1], game_host = parts[0],
                    game_port = parts.Length > 1 && ushort.TryParse(parts[1], out ushort port) ? port : ServerEndpoint.GamePort
                };
            }
#if UNITY_EDITOR
            string path = Path.Combine(Application.dataPath, RelativePath);
            if (File.Exists(path))
            {
                return JsonUtility.FromJson<EndpointOverride>(File.ReadAllText(path));
            }
#endif
            return null;
        }
    }
}
#endif
