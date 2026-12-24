using CityGame.Characters;
using CityGame.Network;
using CityGame.Papers;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Contracts over the network: what a player writes and signs goes to the server, and the paper comes back as the server knows it.</summary>
    public sealed partial class LifeNet
    {
        private void BeginPapers()
        {
            life.Papers.Shown += OnPaper;
            life.Papers.SignatureChanged += OnSignature;
            CharacterSignatures.Source = SignatureOfClient;
        }

        private void EndPapers()
        {
            life.Papers.Shown -= OnPaper;
            life.Papers.SignatureChanged -= OnSignature;
            CharacterSignatures.Source = null;
        }

        private string SignatureOfClient(ulong client)
        {
            return life.Papers.SignatureOf(life.OwnerOf(client));
        }

        private void OnPaper(ulong client, PaperView view)
        {
            PaperViewRpc(JsonUtility.ToJson(view), RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        private void OnSignature(ulong client, string strokes)
        {
            SignatureRpc(strokes, RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        /// <summary>Client: asks something about a contract. The text that was typed is always sent, also while another question is under way.</summary>
        public void AskPaper(PaperAsk what, PaperRequest request)
        {
            if (what == PaperAsk.Save || !LifeClient.Waiting)
            {
                LifeClient.Wait();
                PaperRpc((byte)what, request.id, request.version, request.company, request.title ?? string.Empty, request.text ?? string.Empty, request.strokes ?? string.Empty);
            }
        }

        [Rpc(SendTo.Server)]
        private void PaperRpc(byte what, long id, int version, long company, string title, string text, string strokes, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || life == null || life.Player(sender) == null)
            {
                return;
            }
            // The text may be a bit longer than allowed: the server cuts it. Much longer is not something the game sends.
            if (what > (byte)PaperAsk.Signature || title == null || text == null || strokes == null || title.Length > LongestText || text.Length > 2 * life.config.papers.most_letters
                || strokes.Length > Strokes.LongestText)
            {
                RpcGuard.Invalid(sender, "contract");
                return;
            }
            life.Player(sender).idle = 0f;
            PaperRequest request = new PaperRequest { id = id, version = version, company = company, title = title, text = text, strokes = strokes };
            AnswerRpc(life.Papers.Do(sender, (PaperAsk)what, request) ?? string.Empty, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void PaperViewRpc(string json, RpcParams rpcParams)
        {
            // Without a screen there is no window that listens, only the scripted client of the tests.
            PaperClient.Show(JsonUtility.FromJson<PaperView>(json));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SignatureRpc(string strokes, RpcParams rpcParams)
        {
            PaperClient.SetSignature(strokes);
        }
    }
}
