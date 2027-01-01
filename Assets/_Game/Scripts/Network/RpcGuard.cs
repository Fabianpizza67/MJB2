using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Server: cheap protection against message floods. Every player has a small budget per kind of request;
    /// requests over it are ignored, and a client that keeps flooding or sends impossible data is disconnected.
    /// The host's own player is never limited.
    /// </summary>
    public static class RpcGuard
    {
        public enum Kind
        {
            /// <summary>Movement input: normally 30 per second.</summary>
            Input = 0,
            /// <summary>Interactions and menu actions: holding E gives 7 per second.</summary>
            Action = 1,
            /// <summary>Camera reports: at most 4 per second.</summary>
            Report = 2,
            /// <summary>Admin panel requests.</summary>
            Admin = 3,
            /// <summary>Parts of a picture, and asking for pictures.</summary>
            Picture = 4
        }

        /// <summary>A client was disconnected for something the real game does not do: who and what.</summary>
        public static event Action<ulong, string> Suspicious;

        private const int MaxDropped = 400;
        private static readonly float[] PerSecond = { 60f, 15f, 8f, 5f, 40f };
        private static readonly float[] Burst = { 120f, 30f, 16f, 10f, 80f };

        private class Budget
        {
            public readonly float[] tokens = { 120f, 30f, 16f, 10f, 80f };
            public readonly float[] updatedAt = new float[5];
            public float dropped;
            public float droppedAt;
        }

        private static readonly Dictionary<ulong, Budget> Budgets = new Dictionary<ulong, Budget>();

        /// <summary>False when the request must be ignored.</summary>
        public static bool Allow(ulong clientId, Kind kind)
        {
            if (clientId == NetworkManager.ServerClientId)
            {
                return true;
            }
            if (!Budgets.TryGetValue(clientId, out Budget budget))
            {
                budget = new Budget();
                Budgets.Add(clientId, budget);
            }
            int i = (int)kind;
            float now = Time.unscaledTime;
            budget.tokens[i] = Mathf.Min(Burst[i], budget.tokens[i] + (now - budget.updatedAt[i]) * PerSecond[i]);
            budget.updatedAt[i] = now;
            if (budget.tokens[i] >= 1f)
            {
                budget.tokens[i] -= 1f;
                return true;
            }
            // Dropped requests fade away at 20 per second, so a hiccup is forgiven and a flood is not.
            budget.dropped = Mathf.Max(0f, budget.dropped - (now - budget.droppedAt) * 20f) + 1f;
            budget.droppedAt = now;
            if (budget.dropped > MaxDropped)
            {
                budget.dropped = 0f;
                Suspicious?.Invoke(clientId, "far too many requests");
                Disconnect(clientId, "Too many requests.");
            }
            return false;
        }

        /// <summary>The client sent something the real game never sends.</summary>
        public static void Invalid(ulong clientId, string what)
        {
            if (clientId == NetworkManager.ServerClientId)
            {
                return;
            }
            Debug.LogWarning("Client " + clientId + " sent invalid data (" + what + ") and was disconnected.");
            Suspicious?.Invoke(clientId, "impossible data (" + what + ")");
            Disconnect(clientId, "Invalid data received.");
        }

        public static void Forget(ulong clientId)
        {
            Budgets.Remove(clientId);
        }

        private static void Disconnect(ulong clientId, string reason)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsServer && manager.ConnectedClients.ContainsKey(clientId))
            {
                manager.DisconnectClient(clientId, reason);
            }
        }
    }
}
