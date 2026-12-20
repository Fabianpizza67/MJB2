using System;
using System.IO;
using System.Threading;

namespace CityGame.Updates
{
    public enum UpdateStep : byte
    {
        Download = 0,
        Unpack = 1,
        /// <summary>The new files are ready; the game can close.</summary>
        Ready = 2,
        Failed = 3,
        Cancelled = 4
    }

    /// <summary>Downloads, checks and unpacks on its own thread. Changes nothing of the game itself.</summary>
    public sealed class UpdateJob
    {
        private readonly UpdatePackage package;
        private readonly UpdateInstaller installer;
        private readonly Func<Uri, bool> allowed;
        private readonly UpdateDownload download;
        private volatile int step;
        private volatile string problem;

        public UpdateJob(UpdatePackage package, UpdateInstaller installer, Func<Uri, bool> allowed, int patienceMs = 30000)
        {
            this.package = package;
            this.installer = installer;
            this.allowed = allowed;
            download = new UpdateDownload(patienceMs);
        }

        public UpdateStep Step => (UpdateStep)step;

        /// <summary>For the player, when it failed.</summary>
        public string Problem => problem;

        public long Received => download.Received;

        public bool Finished => Step >= UpdateStep.Ready;

        public void Start()
        {
            new Thread(Run) { IsBackground = true, Name = "Update" }.Start();
        }

        public void Cancel()
        {
            download.Cancel();
        }

        private void Run()
        {
            try
            {
                installer.Prepare();
                string archive = Path.Combine(installer.Work, package.file != null && package.file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? "download.zip" : "download.tar.gz");
                download.ToFile(package, archive, allowed);
                step = (int)UpdateStep.Unpack;
                installer.Stage(archive, () => download.Cancelled);
                if (download.Cancelled)
                {
                    throw new UpdateCancelled();
                }
                step = (int)UpdateStep.Ready;
            }
            catch (UpdateCancelled)
            {
                UpdateFiles.TryDelete(installer.Work);
                step = (int)UpdateStep.Cancelled;
            }
            catch (Exception e)
            {
                // Also what nobody thought of: a thread may never end the game.
                UpdateFiles.TryDelete(installer.Work);
                problem = e is UpdateProblem ? e.Message : "The update failed. Please try again.";
                step = (int)UpdateStep.Failed;
            }
        }
    }
}
