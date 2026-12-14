using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>One typed console line split into a command word and its arguments.</summary>
    public sealed class ServerCommand
    {
        public string name;
        public readonly List<string> args = new List<string>();

        /// <summary>Everything from argument number index on as one text (reasons and messages may have spaces).</summary>
        public string Rest(int index)
        {
            return index < args.Count ? string.Join(" ", args.GetRange(index, args.Count - index)) : string.Empty;
        }

        /// <summary>Null for an empty line.</summary>
        public static ServerCommand Parse(string line)
        {
            string[] words = ServerLog.Clean(line).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return null;
            }
            ServerCommand command = new ServerCommand { name = words[0].TrimStart('/').ToLowerInvariant() };
            for (int i = 1; i < words.Length; i++)
            {
                command.args.Add(words[i]);
            }
            return command;
        }
    }
}
