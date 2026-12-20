using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using CityGame.Net;
using UnityEngine;

namespace CityGame.Server
{
    /// <summary>
    /// The HTTP side of login: POST /register, POST /login and GET /health. Plain HTTP on the LAN only; nginx in
    /// front of it does HTTPS.
    /// </summary>
    public sealed class AuthApi : IDisposable
    {
        private readonly AuthService service;
        private readonly IReadOnlyList<string> trustedProxies;
        private readonly TinyHttpServer http;
        private int warnedAboutProxy;

        public AuthApi(IPEndPoint endPoint, IReadOnlyList<string> trustedProxies, AuthService service)
        {
            this.service = service;
            this.trustedProxies = trustedProxies;
            http = new TinyHttpServer(endPoint, Handle);
        }

        public void Start()
        {
            http.Start();
        }

        public void Dispose()
        {
            http.Dispose();
        }

        /// <summary>Public so the self-tests can call it with any socket address.</summary>
        public HttpReply Handle(HttpRequest request)
        {
            if (request.path == "/health" && request.method == "GET")
            {
                return new HttpReply(200, "{\"ok\":true}");
            }
            bool login = request.path == "/login";
            if (!login && request.path != "/register")
            {
                return new HttpReply(404, "{\"ok\":false}");
            }
            if (request.method != "POST")
            {
                return new HttpReply(405, "{\"ok\":false}");
            }

            AuthRequest body = null;
            try
            {
                body = JsonUtility.FromJson<AuthRequest>(request.body);
            }
            catch (ArgumentException)
            {
                // Not JSON: answered below.
            }
            if (body == null)
            {
                return Reply(new AuthResponse { ok = false, code = AuthCodes.BadRequest, message = "Bad request." });
            }

            string forwardedFor = request.Header("x-forwarded-for");
            string realIp = request.Header("x-real-ip");
            WarnAboutUntrustedProxy(request.remote, forwardedFor ?? realIp);
            string ip = ClientAddress.Resolve(request.remote, forwardedFor, realIp, trustedProxies);
            return Reply(login ? service.Login(body, ip) : service.Register(body, ip));
        }

        private void WarnAboutUntrustedProxy(IPAddress remote, string forwarded)
        {
            if (forwarded != null && !ClientAddress.IsTrusted(ClientAddress.Normalize(remote), trustedProxies)
                && Interlocked.Exchange(ref warnedAboutProxy, 1) == 0)
            {
                ServerLog.Warning("A request had an X-Forwarded-For or X-Real-IP header but did not come from trusted_proxy_ips, so the header was "
                    + "ignored. If it was your nginx, put its LAN address in trusted_proxy_ips; otherwise every player seems to have the proxy's address.");
            }
        }

        private static HttpReply Reply(AuthResponse response)
        {
            return new HttpReply(StatusFor(response.code), JsonUtility.ToJson(response));
        }

        private static int StatusFor(string code)
        {
            switch (code)
            {
                case AuthCodes.Ok:
                    return 200;
                case AuthCodes.BadRequest:
                case AuthCodes.Invalid:
                    return 400;
                case AuthCodes.WrongLogin:
                    return 401;
                case AuthCodes.Banned:
                case AuthCodes.RulesRequired:
                case AuthCodes.BadInvite:
                    return 403;
                case AuthCodes.NameTaken:
                case AuthCodes.AlreadyOnline:
                    return 409;
                case AuthCodes.UpdateGame:
                    return 426;
                case AuthCodes.TooMany:
                    return 429;
                default:
                    return 503;
            }
        }
    }
}
