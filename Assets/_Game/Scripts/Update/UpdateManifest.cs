using System;
using System.Net;
using UnityEngine;

namespace CityGame.Updates
{
    /// <summary>The download for one kind of computer.</summary>
    [Serializable]
    public sealed class UpdatePackage
    {
        public string file;
        public string url;
        public long size;
        public string sha256;
    }

    /// <summary>latest.json of the newest release: what there is, and where. Written by tools\publish-update.cmd.</summary>
    [Serializable]
    public sealed class UpdateManifest
    {
        /// <summary>Always leads to the newest release that is not a draft or a pre-release.</summary>
        public const string Address = "https://github.com/Fabianpizza67/MJB2/releases/latest/download/latest.json";
        /// <summary>Downloads only ever come from the releases of this one project.</summary>
        private const string DownloadStart = "https://github.com/Fabianpizza67/MJB2/releases/download/";
        public const int MaxBytes = 64 * 1024;
        public const int MaxNotes = 1200;
        private const long MaxPackage = 2L * 1024L * 1024L * 1024L;

        public int build;
        public int protocol;
        public string notes;
        public UpdatePackage windows;
        public UpdatePackage linux;
        public UpdatePackage mac;

        /// <summary>Reads the file, or null when it makes no sense (an error page, a half file).</summary>
        public static UpdateManifest Read(string text)
        {
            UpdateManifest found;
            try
            {
                found = JsonUtility.FromJson<UpdateManifest>(text);
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (found == null || found.build <= 0 || found.protocol <= 0)
            {
                return null;
            }
            found.notes = (found.notes ?? string.Empty).Replace("\r", string.Empty).Trim();
            if (found.notes.Length > MaxNotes)
            {
                found.notes = found.notes.Substring(0, MaxNotes) + "...";
            }
            return found;
        }

        public UpdatePackage For(RuntimePlatform platform)
        {
            switch (platform)
            {
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return windows;
                case RuntimePlatform.LinuxPlayer:
                    return linux;
                case RuntimePlatform.OSXPlayer:
                    return mac;
                default:
                    return null;
            }
        }

        /// <summary>Everything that is needed to download it and check it, from a place that is allowed.</summary>
        public static bool IsUsable(UpdatePackage package, bool test)
        {
            return package != null && package.size > 0 && package.size <= MaxPackage && package.sha256 != null && package.sha256.Length == 64
                && Uri.TryCreate(package.url, UriKind.Absolute, out Uri uri)
                && (test ? IsThisComputer(uri) : package.url.StartsWith(DownloadStart, StringComparison.Ordinal) && package.url.IndexOf("..", StringComparison.Ordinal) < 0);
        }

        /// <summary>Only for tests: a web server on this computer itself.</summary>
        public static bool IsThisComputer(Uri uri)
        {
            return uri.Scheme == Uri.UriSchemeHttp && IPAddress.TryParse(uri.Host, out IPAddress address) && IPAddress.IsLoopback(address);
        }
    }
}
