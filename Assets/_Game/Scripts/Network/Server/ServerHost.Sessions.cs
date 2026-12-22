#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Health;
using CityGame.Net;
using CityGame.Phones;
using CityGame.Player;
using CityGame.Server;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network.Server
{
    /// <summary>
    /// Players coming and going. The game connection is UDP through nginx, so its address is the proxy's; the real
    /// address comes with the login token. Nothing here looks at the address of the game connection.
    /// </summary>
    public partial class ServerHost
    {
        private const int LoadWaitMs = 6000;
        private const float SweepInterval = 1f;
        private const double EnterTimeoutSeconds = 20d;

        private float nextSweep;
        private bool sawConnection;

        private void HookSessions()
        {
            network.ConnectionApprovalCallback = Approve;
            network.OnClientConnectedCallback += OnEntered;
            network.OnClientDisconnectCallback += OnLeft;
            PlayerController.SavedSpawn = FindSavedSpawn;
            PlayerHealth.SavedHealth = FindSavedHealth;
            PlayerHealth.Logged += ServerLog.Info;
            PlayerController.ServerLeaving += OnPlayerLeaving;
        }

        private void UnhookSessions()
        {
            PlayerController.ServerLeaving -= OnPlayerLeaving;
            PlayerController.SavedSpawn = null;
            PlayerHealth.SavedHealth = null;
            PlayerHealth.Logged -= ServerLog.Info;
            if (network != null)
            {
                network.OnClientConnectedCallback -= OnEntered;
                network.OnClientDisconnectCallback -= OnLeft;
                if (network.ConnectionApprovalCallback == Approve)
                {
                    network.ConnectionApprovalCallback = null;
                }
            }
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            if (!sawConnection)
            {
                sawConnection = true;
                ServerLog.Info("First game connection arrived over UDP: the route to the game port works.");
            }
            response.CreatePlayerObject = true;
            string refusal = TryReserve(request, out OnlineSession session);
            if (refusal != null)
            {
                Refuse(response, refusal);
                return;
            }
            response.Pending = true;
            LoadAndAdmit(session, response);
        }

        /// <summary>Checks version and token and takes a place on the server. Returns the reason when refused.</summary>
        private string TryReserve(NetworkManager.ConnectionApprovalRequest request, out OnlineSession session)
        {
            session = null;
            if (!running)
            {
                return AuthTexts.Unavailable;
            }
            if (!ConnectPayload.TryRead(request.Payload, out int protocol, out string token) || protocol != GameVersion.Protocol)
            {
                return AuthTexts.UpdateGame;
            }
            LoginTicket ticket = tokens.Consume(token);
            if (ticket == null)
            {
                return AuthTexts.LoginExpired;
            }
            IpBan ban = ipBans.Find(ticket.ip);
            if (ban != null)
            {
                return BanDuration.Describe(ban.reason, ban.until, DateTime.UtcNow);
            }
            session = new OnlineSession
            {
                accountId = ticket.accountId, username = ticket.username, ip = ticket.ip, isAdmin = ticket.isAdmin,
                clientId = request.ClientNetworkId, connectedAt = DateTime.UtcNow
            };
            switch (sessions.Reserve(session))
            {
                case OnlineSessions.ReserveResult.AlreadyOnline:
                    return AuthTexts.AlreadyOnline;
                case OnlineSessions.ReserveResult.Full:
                    return AuthTexts.ServerFull;
                default:
                    return null;
            }
        }

        /// <summary>Loads the character while the connection waits, then lets the player in.</summary>
        private async void LoadAndAdmit(OnlineSession session, NetworkManager.ConnectionApprovalResponse response)
        {
            AccountRecord account = null;
            StoredPlayer player = null;
            StoredPhone phone = null;
            string refusal = null;
            try
            {
                // Changes of an earlier session must be stored before this account is read again.
                queue.Publish();
                await Task.Run(() =>
                {
                    if (!queue.WaitUntilStored(LoadWaitMs))
                    {
                        throw new TimeoutException("earlier changes are still being saved");
                    }
                    account = store.FindAccount(session.username);
                    player = store.LoadPlayer(session.accountId);
                    phone = store.LoadPhone(session.accountId);
                });
                if (account.banned)
                {
                    refusal = BanDuration.Describe(account.banReason, account.bannedUntil, DateTime.UtcNow);
                }
            }
            catch (Exception e)
            {
                ServerLog.Warning("Could not load " + session.username + ": " + e.Message);
                refusal = AuthTexts.Unavailable;
            }
            if (this == null || closed)
            {
                return;
            }
            if (refusal == null && (!running || sessions.FindClient(session.clientId) != session))
            {
                // Stopping, or loading took so long that the place was given up.
                refusal = AuthTexts.Unavailable;
            }
            if (refusal != null)
            {
                sessions.Release(session);
                Refuse(response, refusal);
                return;
            }
            session.isAdmin = account.isAdmin;
            session.isInviter = account.isInviter;
            session.savedPosition = ComeBackPlace(session, player);
            session.savedHealth = player.health;
            wallet.Load(WalletAccounts.ForAccount(session.accountId), player.cashCents, player.bankCents);
            PlayerAccounts.Set(session.clientId, new PlayerAccounts.Entry
            {
                accountId = session.accountId, displayName = player.displayName, isAdmin = session.isAdmin, isInviter = session.isInviter
            });
            bool hasSpot = SpawnRules.TryUse(session.savedPosition, out Vector3 spot, out float spotYaw);
            CharacterService.Current.Admit(session.clientId, session.accountId, session.username, WalletAccounts.ForAccount(session.accountId),
                player.character, hasSpot, spot, spotYaw);
            PhoneService.Current.Admit(session.clientId, session.accountId, session.username, WalletAccounts.ForAccount(session.accountId), phone);
            CityGame.Voice.VoiceService.Current.CharacterName = CharacterNameOf;
            CityGame.Voice.VoiceService.Current.Admit(session.clientId, session.accountId, session.username, player.voiceMutes, player.voiceMutedUntil);
            response.Approved = true;
            response.Pending = false;
        }

        private static void Refuse(NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            response.Approved = false;
            response.Reason = reason;
            response.Pending = false;
        }

        private void OnEntered(ulong clientId)
        {
            OnlineSession session = sessions.FindClient(clientId);
            if (session == null)
            {
                return;
            }
            session.entered = true;
            CityGame.Voice.VoiceServerRunner.Refresh(clientId);
            queue.Add(new LoginLogJob { name = session.username, ip = session.ip, result = "login" });
            ServerLog.Info(session.username + " joined (" + sessions.Count + "/" + config.max_players + ").");
        }

        private void OnLeft(ulong clientId)
        {
            OnlineSession session = sessions.FindClient(clientId);
            if (session != null)
            {
                Release(session);
            }
        }

        /// <summary>The player object is gone and its position queued; frees the account for the next login.</summary>
        private void Release(OnlineSession session)
        {
            sessions.Release(session);
            CityGame.Life.LifeNet.Instance?.Forget(session.clientId);
            PlayerAccounts.Remove(session.clientId);
            RpcGuard.Forget(session.clientId);
            if (PhoneService.Exists)
            {
                PhoneService.Current.Forget(session.clientId);
            }
            if (CharacterService.Exists)
            {
                CharacterService.Current.Forget(session.clientId);
            }
            if (CityGame.Voice.VoiceService.Exists)
            {
                CityGame.Voice.VoiceService.Current.Forget(session.clientId);
            }
            if (session.entered)
            {
                queue.Add(new LoginLogJob { name = session.username, ip = session.ip, result = "logout" });
                ServerLog.Info(session.username + " left (" + sessions.Count + "/" + config.max_players + ").");
            }
        }

        /// <summary>Frees accounts whose connection vanished while the character was still loading.</summary>
        private void UpdateSessions()
        {
            if (Time.unscaledTime < nextSweep)
            {
                return;
            }
            nextSweep = Time.unscaledTime + SweepInterval;
            if (sessions.Count == 0)
            {
                return;
            }
            List<OnlineSession> all = sessions.Snapshot();
            for (int i = 0; i < all.Count; i++)
            {
                if (!network.ConnectedClients.ContainsKey(all[i].clientId)
                    && (DateTime.UtcNow - all[i].connectedAt).TotalSeconds > EnterTimeoutSeconds)
                {
                    Release(all[i]);
                }
            }
        }

        private static string CharacterNameOf(ulong clientId)
        {
            CharacterEntry character = CharacterService.Exists ? CharacterService.Current.Find(clientId) : null;
            return character != null && character.record.finished ? character.record.FullName : null;
        }

        public void Disconnect(OnlineSession session, string reason)
        {
            if (network != null && network.IsServer && network.ConnectedClients.ContainsKey(session.clientId))
            {
                network.DisconnectClient(session.clientId, reason);
            }
        }

        private float FindSavedHealth(ulong clientId)
        {
            OnlineSession session = sessions.FindClient(clientId);
            return session != null ? session.savedHealth : PlayerConfigStore.Current.health.max_health;
        }

        private bool FindSavedSpawn(ulong clientId, out Vector3 position, out float yaw)
        {
            position = Vector3.zero;
            yaw = 0f;
            OnlineSession session = sessions.FindClient(clientId);
            return session != null && SpawnRules.TryUse(session.savedPosition, out position, out yaw);
        }
    }
}
#endif
