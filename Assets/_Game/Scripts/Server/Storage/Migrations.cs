using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CityGame.Server
{
    /// <summary>One numbered SQL script, e.g. 001_initial.sql.</summary>
    public class Migration
    {
        public int number;
        public string name;
        public List<string> statements;
    }

    /// <summary>Reads the numbered scripts in server/migrations. MySqlStore applies the ones a database does not have yet.</summary>
    public static class Migrations
    {
        public static List<Migration> Read(string folder)
        {
            if (!Directory.Exists(folder))
            {
                throw new DirectoryNotFoundException("The migrations folder is missing next to the server.");
            }
            string[] files = Directory.GetFiles(folder, "*.sql");
            List<Migration> migrations = new List<Migration>();
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileNameWithoutExtension(files[i]);
                int underscore = name.IndexOf('_');
                if (underscore <= 0 || !int.TryParse(name.Substring(0, underscore), NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                {
                    throw new FormatException("Migration " + name + " must start with a number, like 002_something.sql.");
                }
                migrations.Add(new Migration { number = number, name = name, statements = Split(File.ReadAllText(files[i])) });
            }
            migrations.Sort((a, b) => a.number.CompareTo(b.number));
            for (int i = 1; i < migrations.Count; i++)
            {
                if (migrations[i].number == migrations[i - 1].number)
                {
                    throw new FormatException("Two migrations have number " + migrations[i].number + ".");
                }
            }
            return migrations;
        }

        /// <summary>Splits a script on semicolons at the end of a line; lines starting with -- are comments.</summary>
        public static List<string> Split(string script)
        {
            List<string> statements = new List<string>();
            StringBuilder current = new StringBuilder();
            string[] lines = script.Replace("\r", string.Empty).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd();
                if (line.Length == 0 || line.TrimStart().StartsWith("--", StringComparison.Ordinal))
                {
                    continue;
                }
                bool ends = line.EndsWith(";", StringComparison.Ordinal);
                current.Append(ends ? line.Substring(0, line.Length - 1) : line).Append('\n');
                if (ends)
                {
                    statements.Add(current.ToString());
                    current.Clear();
                }
            }
            if (current.Length > 0)
            {
                statements.Add(current.ToString());
            }
            return statements;
        }
    }
}
