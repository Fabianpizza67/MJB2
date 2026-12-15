using System.Collections.Generic;
using System.Text;
using CityGame.Network;
using Unity.Netcode;

namespace CityGame.Player
{
    /// <summary>
    /// On the player prefab: carries admin panel requests to the server and the answers back. It decides nothing;
    /// the server checks the sender's admin flag for every request.
    /// </summary>
    public class PlayerAdmin : NetworkBehaviour
    {
        private const int MaxText = 220;

        /// <summary>Answers can be 200 lines, so they travel in pieces well below the transport's message limit.</summary>
        private const int MaxPiece = 3000;

        private readonly StringBuilder incoming = new StringBuilder();

        public static PlayerAdmin Local { get; private set; }

        /// <summary>Owner: raised with the complete answer.</summary>
        public event System.Action<AdminRequest, string[]> Answered;

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                Local = this;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this)
            {
                Local = null;
            }
        }

        public void Ask(AdminRequest request, string target = "", string duration = "", string reason = "")
        {
            AskRpc(request, Cut(target), Cut(duration), Cut(reason));
        }

        private static string Cut(string text)
        {
            text = (text ?? string.Empty).Trim();
            return text.Length > MaxText ? text.Substring(0, MaxText) : text;
        }

        [Rpc(SendTo.Server)]
        private void AskRpc(AdminRequest request, string target, string duration, string reason, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId || !RpcGuard.Allow(sender, RpcGuard.Kind.Admin))
            {
                return;
            }
            if (request > AdminRequest.DeleteCharacter || target == null || duration == null || reason == null
                || target.Length > MaxText || duration.Length > MaxText || reason.Length > MaxText)
            {
                RpcGuard.Invalid(sender, "admin request");
                return;
            }
            PlayerAdminBackend.Current?.Handle(sender, request, target, duration, reason, lines => Reply(request, lines));
        }

        private void Reply(AdminRequest request, List<string> lines)
        {
            if (this == null || !IsSpawned)
            {
                return;
            }
            StringBuilder piece = new StringBuilder();
            bool first = true;
            for (int i = 0; i < lines.Count; i++)
            {
                if (piece.Length > 0 && piece.Length + lines[i].Length > MaxPiece)
                {
                    AnswerRpc(request, first, false, piece.ToString());
                    piece.Clear();
                    first = false;
                }
                piece.Append(lines[i]).Append('\n');
            }
            AnswerRpc(request, first, true, piece.ToString());
        }

        [Rpc(SendTo.Owner)]
        private void AnswerRpc(AdminRequest request, bool first, bool last, string text)
        {
            if (first)
            {
                incoming.Clear();
            }
            incoming.Append(text);
            if (last)
            {
                string[] lines = incoming.ToString().Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
                incoming.Clear();
                Answered?.Invoke(request, lines);
            }
        }
    }
}
