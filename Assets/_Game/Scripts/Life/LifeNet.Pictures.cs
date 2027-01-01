using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Network;
using CityGame.Pictures;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// Pictures of players over the network. They go in small parts beside the game: one upload at a time for every player, and downloads not faster than the
    /// settings allow. A client asks for a picture by its number and says which copy it has already.
    /// </summary>
    public sealed partial class LifeNet
    {
        /// <summary>Small enough to fit between everything else.</summary>
        public const int PicturePart = 8 * 1024;
        private const int MostAsked = 400;
        private const float UploadSeconds = 60f;

        private sealed class Upload
        {
            public PictureKind kind;
            public string name;
            public byte[] data;
            public int got;
            public float last;
            public Task<PictureWorld.Made> work;
        }

        private sealed class Sending
        {
            public readonly Queue<long> asked = new Queue<long>();
            public long id;
            public byte[] data;
            public int at;
            public float room;
        }

        private readonly Dictionary<ulong, Upload> uploads = new Dictionary<ulong, Upload>();
        private readonly Dictionary<ulong, Sending> sendings = new Dictionary<ulong, Sending>();
        private readonly List<ulong> pictureGone = new List<ulong>();
        private float sendRoom;

        private void BeginPictures()
        {
            life.Pictures.Changed += OnPicture;
        }

        private void EndPictures()
        {
            life.Pictures.Changed -= OnPicture;
            uploads.Clear();
            sendings.Clear();
            toldPictures.Clear();
        }

        private void OnPicture(long id, bool visible)
        {
            PictureChangedRpc(id, visible);
        }

        // ---------------------------------------------------------------- a player adds a picture

        /// <summary>Client: the server answers with <see cref="PictureUpload.OnStart"/>.</summary>
        public void StartUpload(PictureKind kind, string name, int bytes)
        {
            UploadRpc((byte)kind, name, bytes);
        }

        public void SendPart(byte[] part)
        {
            UploadPartRpc(part);
        }

        [Rpc(SendTo.Server)]
        private void UploadRpc(byte kind, string name, int bytes, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || life == null || life.Player(sender) == null)
            {
                return;
            }
            if (kind > (byte)PictureKind.Design || name == null || name.Length > LongestText)
            {
                RpcGuard.Invalid(sender, "picture");
                return;
            }
            long owner = life.OwnerOf(sender);
            string no = uploads.TryGetValue(sender, out Upload before) && before.work != null ? "Your last picture is not ready yet."
                : ((PictureKind)kind == PictureKind.Design ? life.Designs.WhyNotAdd(owner, name) : null) ?? life.Pictures.WhyNotAdd(owner, (PictureKind)kind, bytes);
            if (no == null)
            {
                uploads[sender] = new Upload { kind = (PictureKind)kind, name = name, data = new byte[bytes], last = Time.unscaledTime };
            }
            UploadStartRpc(no ?? string.Empty, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server)]
        private void UploadPartRpc(byte[] part, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Picture) || life == null || part == null || !uploads.TryGetValue(sender, out Upload u) || u.work != null)
            {
                return;
            }
            if (part.Length == 0 || part.Length > PicturePart || u.got + part.Length > u.data.Length)
            {
                uploads.Remove(sender);
                RpcGuard.Invalid(sender, "part of a picture");
                return;
            }
            System.Buffer.BlockCopy(part, 0, u.data, u.got, part.Length);
            u.got += part.Length;
            u.last = Time.unscaledTime;
            if (u.got == u.data.Length)
            {
                byte[] data = u.data;
                PictureKind kind = u.kind;
                int side = life.Pictures.Rules.most_side;
                u.data = null;
                u.work = Task.Run(() => PictureWorld.Make(data, kind, side));
            }
        }

        /// <summary>Client: which pictures of mine are there? The answer goes to <see cref="OwnPictures"/>.</summary>
        public void AskOwnPictures()
        {
            OwnPicturesRpc();
        }

        [Rpc(SendTo.Server)]
        private void OwnPicturesRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || life == null || life.Player(sender) == null)
            {
                return;
            }
            List<Picture> own = life.Pictures.Of(life.OwnerOf(sender), PictureKind.Picture);
            own.RemoveAll(p => !p.Visible);
            long[] ids = new long[own.Count];
            string names = string.Empty;
            for (int i = 0; i < own.Count; i++)
            {
                ids[i] = own[i].id;
                names += (i > 0 ? "\n" : string.Empty) + own[i].name.Replace('\n', ' ');
            }
            OwnPicturesListRpc(ids, names, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void OwnPicturesListRpc(long[] ids, string names, RpcParams rpcParams)
        {
            OwnPictures.OnList(ids, names);
        }

        private void TickUploads()
        {
            foreach (KeyValuePair<ulong, Upload> pair in uploads)
            {
                Upload u = pair.Value;
                if (u.work == null && Time.unscaledTime - u.last > UploadSeconds || life.Player(pair.Key) == null)
                {
                    pictureGone.Add(pair.Key);
                }
                else if (u.work != null && u.work.IsCompleted)
                {
                    pictureGone.Add(pair.Key);
                    string no = "This is not a picture that the game can read.";
                    long owner = life.OwnerOf(pair.Key);
                    long made = 0;
                    if (!u.work.IsFaulted)
                    {
                        made = u.kind == PictureKind.Design ? life.Designs.Add(owner, u.name, u.work.Result, out no)?.id ?? 0 : life.Pictures.Add(owner, u.kind, u.name, u.work.Result, out no)?.id ?? 0;
                    }
                    UploadDoneRpc(made, made != 0 ? string.Empty : no, RpcTarget.Single(pair.Key, RpcTargetUse.Temp));
                    life.Notify(owner, LifeView.Phone);
                }
            }
            for (int i = 0; i < pictureGone.Count; i++)
            {
                uploads.Remove(pictureGone[i]);
            }
            pictureGone.Clear();
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void PictureRulesRpc(int mostSide, RpcParams rpcParams)
        {
            PictureUpload.MostSide = mostSide;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void UploadStartRpc(string no, RpcParams rpcParams)
        {
            PictureUpload.OnStart(no);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void UploadDoneRpc(long id, string no, RpcParams rpcParams)
        {
            PictureUpload.OnDone(id, no);
        }

        // ---------------------------------------------------------------- a player wants to see pictures

        /// <summary>Client: for every picture the first bits of the copy that is on this computer, 0 for none.</summary>
        public void AskPictures(long[] ids, uint[] copies)
        {
            WantPicturesRpc(ids, copies);
        }

        [Rpc(SendTo.Server)]
        private void WantPicturesRpc(long[] ids, uint[] copies, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Picture) || life == null || !here.Contains(sender))
            {
                return;
            }
            if (ids == null || copies == null || ids.Length != copies.Length || ids.Length > 64)
            {
                RpcGuard.Invalid(sender, "pictures");
                return;
            }
            bool admin = IsPictureAdmin(sender);
            for (int i = 0; i < ids.Length; i++)
            {
                Picture p = life.Pictures.Find(ids[i]);
                bool may = p != null && (p.Visible || admin && p.state == PictureState.Reported);
                bool same = may && copies[i] != 0 && copies[i] == PictureFile.Short(p.hash);
                if (!may || same)
                {
                    PictureHeadRpc(ids[i], p == null || p.state == PictureState.Removed ? PictureAnswer.Gone : may ? PictureAnswer.Same : PictureAnswer.Hidden, 0, 0, RpcTarget.Single(sender, RpcTargetUse.Temp));
                    continue;
                }
                if (!sendings.TryGetValue(sender, out Sending s))
                {
                    sendings.Add(sender, s = new Sending());
                }
                if (s.id != ids[i] && s.asked.Count < MostAsked && !s.asked.Contains(ids[i]))
                {
                    s.asked.Enqueue(ids[i]);
                }
            }
        }

        private void TickSending()
        {
            float dt = Time.unscaledDeltaTime;
            PictureRules r = life.Pictures.Rules;
            sendRoom = Mathf.Min(sendRoom + dt * r.send_all_kb_per_second * 1024f, Mathf.Max(PicturePart, r.send_all_kb_per_second * 256f));
            foreach (KeyValuePair<ulong, Sending> pair in sendings)
            {
                Sending s = pair.Value;
                if (!here.Contains(pair.Key))
                {
                    pictureGone.Add(pair.Key);
                    continue;
                }
                s.room = Mathf.Min(s.room + dt * r.send_kb_per_second * 1024f, 2f * PicturePart);
                while (s.room >= PicturePart && sendRoom >= PicturePart && Next(pair.Key, s))
                {
                    int n = Mathf.Min(PicturePart, s.data.Length - s.at);
                    byte[] part = new byte[n];
                    System.Buffer.BlockCopy(s.data, s.at, part, 0, n);
                    PicturePartRpc(s.id, part, RpcTarget.Single(pair.Key, RpcTargetUse.Temp));
                    s.at += n;
                    s.room -= n;
                    sendRoom -= n;
                    if (s.at == s.data.Length)
                    {
                        s.data = null;
                        s.id = 0;
                    }
                }
            }
            for (int i = 0; i < pictureGone.Count; i++)
            {
                sendings.Remove(pictureGone[i]);
            }
            pictureGone.Clear();
        }

        /// <summary>True when there is a picture to go on with.</summary>
        private bool Next(ulong client, Sending s)
        {
            if (s.data != null)
            {
                return true;
            }
            if (s.id == 0)
            {
                if (s.asked.Count == 0)
                {
                    return false;
                }
                s.id = s.asked.Dequeue();
            }
            if (!life.Pictures.Fetch(s.id))
            {
                return false;
            }
            Picture p = life.Pictures.Find(s.id);
            byte[] data = p != null && (p.Visible || p.state == PictureState.Reported && IsPictureAdmin(client)) ? life.Pictures.Ready(s.id) : null;
            PictureHeadRpc(s.id, data != null ? PictureAnswer.Comes : p != null && p.state == PictureState.Reported ? PictureAnswer.Hidden : PictureAnswer.Gone, data?.Length ?? 0, p != null ? PictureFile.Short(p.hash) : 0,
                RpcTarget.Single(client, RpcTargetUse.Temp));
            s.data = data;
            s.at = 0;
            s.id = data != null ? s.id : 0;
            return data != null;
        }

        /// <summary>Admins also see what was reported: they have to decide about it.</summary>
        private static bool IsPictureAdmin(ulong client)
        {
            return PlayerAccounts.TryGet(client, out PlayerAccounts.Entry entry) && entry.isAdmin;
        }

        private readonly HashSet<ulong> toldPictures = new HashSet<ulong>();

        private void TickPictures()
        {
            foreach (ulong id in here)
            {
                if (toldPictures.Add(id))
                {
                    PictureRulesRpc(life.Pictures.Rules.most_side, RpcTarget.Single(id, RpcTargetUse.Temp));
                }
            }
            toldPictures.IntersectWith(here);
            TickUploads();
            TickSending();
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void PictureHeadRpc(long id, PictureAnswer answer, int bytes, uint copy, RpcParams rpcParams)
        {
            PictureClient.OnHead(id, answer, bytes, copy);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void PicturePartRpc(long id, byte[] part, RpcParams rpcParams)
        {
            PictureClient.OnPart(id, part);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PictureChangedRpc(long id, bool visible)
        {
            PictureClient.OnChanged(id, visible);
        }
    }
}
