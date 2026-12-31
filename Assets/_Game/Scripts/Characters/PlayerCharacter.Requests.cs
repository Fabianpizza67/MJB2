using System;
using CityGame.Life;
using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Characters
{
    public enum CharacterRequest : byte
    {
        Create = 0,
        Redo = 1,
        Rename = 2,
        Barber = 3,
        TownHall = 4,
        Hold = 5,
        Drop = 6,
        Show = 7
    }

    /// <summary>Requests from the owner and the server's answers. Every request is checked again by the server.</summary>
    public sealed partial class PlayerCharacter
    {
        private const int MaxNameChars = 64;
        private const float ShowDistance = 2.5f;

        /// <summary>Owner: the server's answer to a request (ok, or the reason it was refused).</summary>
        public static event Action<CharacterRequest, bool, string> Answered;

        /// <summary>A card was shown to this client (true when it is the player's own card).</summary>
        public static event Action<ShownCard, bool> CardShown;

        // ---------------------------------------------------------------- owner: send

        public void SendCharacter(CharacterRequest kind, string firstName, string lastName, CharacterLooks chosen)
        {
            CharacterRpc((byte)kind, NameRules.Tidy(firstName), NameRules.Tidy(lastName), chosen.PackBody(), chosen.PackOutfit(), chosen.width);
        }

        public void SendBarber(CharacterLooks chosen)
        {
            BarberRpc(chosen.PackBody(), chosen.width);
        }

        public void SendTownHall(TownHallService kind, byte pose, byte gender, string firstName, string lastName)
        {
            TownHallRpc((byte)kind, pose, gender, NameRules.Tidy(firstName), NameRules.Tidy(lastName));
        }

        public void SendDrop()
        {
            DropRpc();
        }

        public void SendShow()
        {
            ShowRpc();
        }

        /// <summary>The own card as it is printed, for the owner's own card view.</summary>
        public ShownCard OwnCard()
        {
            OwnCharacterState state = own.Value;
            CharacterLooks body = looks.Value.Looks;
            body.gender = state.cardGender;
            return new ShownCard
            {
                firstName = state.cardFirstName, lastName = state.cardLastName, citizenNumber = state.citizenNumber, gender = state.cardGender,
                pose = state.cardPose, version = state.cardVersion, issuedTicks = state.cardIssuedTicks, licenceTicks = state.licenceTicks, body = body.PackBody(), outfit = body.PackOutfit(), width = body.width, clothes = body.clothes,
                signature = CharacterSignatures.Own
            };
        }

        public static void ShowOwnCard()
        {
            if (Local != null && Local.own.Value.HasValidCard)
            {
                CardShown?.Invoke(Local.OwnCard(), true);
            }
        }

        // ---------------------------------------------------------------- server: receive

        private bool Accept(ulong sender, string what, params string[] texts)
        {
            if (sender != OwnerClientId || service == null || !RpcGuard.Allow(sender, RpcGuard.Kind.Action))
            {
                return false;
            }
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] == null || texts[i].Length > MaxNameChars)
                {
                    RpcGuard.Invalid(sender, what);
                    return false;
                }
            }
            return true;
        }

        [Rpc(SendTo.Server)]
        private void CharacterRpc(byte kind, string firstName, string lastName, ulong body, ulong outfit, byte width, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!Accept(sender, "character", firstName, lastName))
            {
                return;
            }
            CharacterLooks chosen = CharacterLooks.Unpack(body, outfit, 0, width);
            // Clothes are changed at a wardrobe or in a fitting room; here the server keeps what somebody wears.
            chosen.top = chosen.bottom = 0;
            string problem;
            switch ((CharacterRequest)kind)
            {
                case CharacterRequest.Create: problem = service.Finish(sender, firstName, lastName, chosen); break;
                case CharacterRequest.Redo: problem = service.Redo(sender, firstName, lastName, chosen); break;
                case CharacterRequest.Rename: problem = service.Rename(sender, firstName, lastName); break;
                default:
                    RpcGuard.Invalid(sender, "character kind");
                    return;
            }
            AnswerRpc(kind, problem == null, problem ?? string.Empty);
        }

        [Rpc(SendTo.Server)]
        private void BarberRpc(ulong body, byte width, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!Accept(sender, "barber"))
            {
                return;
            }
            string problem = service.Barber(sender, CharacterLooks.Unpack(body, 0, 0, width));
            AnswerRpc((byte)CharacterRequest.Barber, problem == null, problem ?? string.Empty);
        }

        [Rpc(SendTo.Server)]
        private void TownHallRpc(byte kind, byte pose, byte gender, string firstName, string lastName, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!Accept(sender, "town hall", firstName, lastName))
            {
                return;
            }
            if (kind > (byte)TownHallService.ChangeGender)
            {
                RpcGuard.Invalid(sender, "town hall service");
                return;
            }
            string problem = service.TownHall(sender, (TownHallService)kind, pose, gender, firstName, lastName);
            AnswerRpc((byte)CharacterRequest.TownHall, problem == null, problem ?? string.Empty);
        }

        [Rpc(SendTo.Server)]
        private void DropRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!Accept(sender, "drop"))
            {
                return;
            }
            string problem = service.DropCard(sender);
            if (problem == null && LifeWorld.Exists && LifeWorld.Current.Player(sender) is LifePlayer who)
            {
                LifeWorld.Current.CheckCard(who);
            }
            AnswerRpc((byte)CharacterRequest.Drop, problem == null, problem ?? string.Empty);
        }

        [Rpc(SendTo.Server)]
        private void ShowRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!Accept(sender, "show"))
            {
                return;
            }
            if (!service.CanShowCard(sender))
            {
                AnswerRpc((byte)CharacterRequest.Show, false, "Hold your ID card first.");
                return;
            }
            string problem = ShowTo(FindPersonInFront());
            AnswerRpc((byte)CharacterRequest.Show, problem == null, problem ?? ShownText);
        }

        private const string ShownText = "You showed your ID card.";

        /// <summary>Only this one person gets to see it. Null when it was done.</summary>
        private string ShowTo(ulong target)
        {
            CharacterEntry mine = service.Find(OwnerClientId);
            if (target == ulong.MaxValue)
            {
                return "Nobody is standing in front of you.";
            }
            if (mine == null || !mine.record.HasValidCard)
            {
                return "You have no valid ID card.";
            }
            CardRpc(ShownCard.From(mine.record, CharacterLicences.Of(OwnerClientId), CharacterSignatures.Of(OwnerClientId)), RpcTarget.Single(target, RpcTargetUse.Temp));
            CharacterService.Log(mine.username + " showed their ID card to client " + target + ".");
            return null;
        }

        /// <summary>Server: shows the card of this player to who stands in front of them, also when it is not in the hand. Returns what to say.</summary>
        public static string ServerShow(ulong clientId)
        {
            PlayerCharacter character = ServerChecks.TryGetPlayer(clientId, out NetworkObject player) ? player.GetComponent<PlayerCharacter>() : null;
            return character == null || character.service == null ? "Not now." : character.ShowTo(character.FindPersonInFront()) ?? ShownText;
        }

        /// <summary>Server: who stands in front of this player, or ulong.MaxValue.</summary>
        public static ulong PersonInFront(ulong clientId)
        {
            PlayerCharacter character = ServerChecks.TryGetPlayer(clientId, out NetworkObject player) ? player.GetComponent<PlayerCharacter>() : null;
            return character != null && character.service != null ? character.FindPersonInFront() : ulong.MaxValue;
        }

        /// <summary>The closest player within reach that this player is facing, or ulong.MaxValue.</summary>
        private ulong FindPersonInFront()
        {
            Vector3 origin = transform.position;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            ulong best = ulong.MaxValue;
            float bestDistance = ShowDistance;
            foreach (NetworkClient client in NetworkManager.ConnectedClientsList)
            {
                NetworkObject other = client.PlayerObject;
                if (other == null || client.ClientId == OwnerClientId)
                {
                    continue;
                }
                CharacterEntry entry = service.Find(client.ClientId);
                if (entry == null || !entry.inWorld)
                {
                    continue;
                }
                Vector3 offset = other.transform.position - origin;
                if (Mathf.Abs(offset.y) > 1.2f)
                {
                    continue;
                }
                offset.y = 0f;
                float distance = offset.magnitude;
                if (distance > bestDistance || distance < 0.01f || Vector3.Dot(offset / distance, forward) < 0.55f)
                {
                    continue;
                }
                best = client.ClientId;
                bestDistance = distance;
            }
            return best;
        }

        // ---------------------------------------------------------------- answers

        [Rpc(SendTo.Owner)]
        private void AnswerRpc(byte kind, bool ok, string message)
        {
            Answered?.Invoke((CharacterRequest)kind, ok, message);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CardRpc(ShownCard card, RpcParams rpcParams)
        {
            CardShown?.Invoke(card, false);
        }
    }
}
