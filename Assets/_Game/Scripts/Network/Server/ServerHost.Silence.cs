#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server
{
    /// <summary>
    /// Connections that died without a word: a killed game, a crash, a lost network. They leave by the same way as a normal logout, so the place, the car,
    /// the work and the pockets are put away once and in the same order.
    /// </summary>
    public partial class ServerHost
    {
        private const float SweepInterval = 0.1f;
        private const double EnterTimeoutSeconds = 20d;

        /// <summary>A slow computer can be busy for a while with its first look at the world.</summary>
        private const int FirstLookMs = 10000;

        private const int EndingMs = 2000;

        private const string TakenOver = "You logged in on another computer.";
        private const string TooQuiet = "The connection to the server was lost.";

        private float nextSweep;

        private void WatchConnections()
        {
            sessions.TakeOverSilenceMs = config.takeover_silence_seconds * 1000;
            ConnectionPulse.Listen(network, OnPulse);
        }

        private void OnPulse(ulong clientId)
        {
            OnlineSession session = sessions.FindClient(clientId);
            if (session != null)
            {
                session.heard = true;
                session.HeardAt = OnlineSessions.Now;
            }
        }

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
            // After a hiccup of the server itself the messages that waited are read first, so nobody is thrown out for it.
            if (Time.unscaledDeltaTime > SweepInterval * 5f)
            {
                nextSweep = Time.unscaledTime + ConnectionPulse.Interval * 2f;
                return;
            }
            List<OnlineSession> all = sessions.Snapshot();
            for (int i = 0; i < all.Count; i++)
            {
                OnlineSession session = all[i];
                if (session.endingSince > 0)
                {
                    // Something on the way out went wrong (it is in the log): the account must not stay locked for that.
                    if (OnlineSessions.Now - session.endingSince > EndingMs)
                    {
                        Release(session);
                    }
                }
                else if (session.LeaveAsked)
                {
                    EndDead(session, TakenOver, "logs in again; the old connection was dead");
                }
                else if (!network.ConnectedClients.ContainsKey(session.clientId))
                {
                    // Vanished while the character was still loading, or its cleaning up was broken off.
                    if (session.entered || (DateTime.UtcNow - session.connectedAt).TotalSeconds > EnterTimeoutSeconds)
                    {
                        Release(session);
                    }
                }
                else if (session.entered && OnlineSessions.Now - session.HeardAt > config.dead_connection_seconds * 1000L + (session.heard ? 0 : FirstLookMs))
                {
                    EndDead(session, TooQuiet, "said nothing for " + config.dead_connection_seconds + " seconds");
                }
            }
        }

        /// <summary>The connection goes the normal way out, at the end of this frame: OnLeft then frees the account.</summary>
        private void EndDead(OnlineSession session, string reason, string log)
        {
            ServerLog.Info(session.username + " " + log + ".");
            session.endingSince = OnlineSessions.Now;
            if (network.ConnectedClients.ContainsKey(session.clientId))
            {
                Disconnect(session, reason);
            }
            else
            {
                Release(session);
            }
        }
    }
}
#endif
