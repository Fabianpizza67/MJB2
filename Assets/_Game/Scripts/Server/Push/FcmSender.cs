using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace CityGame.Server
{
    /// <summary>One notification: short, without names, addresses or amounts.</summary>
    public sealed class PushMessage
    {
        public string title;
        public string body;

        /// <summary>Which screen opens when it is tapped. Also: a newer one of the same screen and title takes the place of the older one.</summary>
        public string screen;
    }

    /// <summary>
    /// Sends notifications with Firebase Cloud Messaging (HTTP v1): signs a request with the key of the service account, gets an access key for an hour
    /// and posts the message. Blocking; used by one thread. Never writes keys or answers in a log or an error text.
    /// </summary>
    public sealed class FcmSender : IDisposable
    {
        private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";
        private const string AccessUrl = "https://oauth2.googleapis.com/token";
        private const string GrantType = "urn:ietf:params:oauth:grant-type:jwt-bearer";
        private const int TimeoutSeconds = 15;
        private const int AccessSeconds = 3600;
        private const int RenewBeforeSeconds = 300;

        public enum Result
        {
            Sent,

            /// <summary>The device does not listen at this address any more (the app was removed, or gets a new address).</summary>
            DeviceGone,

            /// <summary>Try again later.</summary>
            Failed
        }

        [Serializable]
        private sealed class KeyFile
        {
            public string project_id = string.Empty;
            public string client_email = string.Empty;
            public string private_key = string.Empty;
        }

        [Serializable]
        private sealed class AccessAnswer
        {
            public string access_token = string.Empty;
            public int expires_in = 0;
        }

        [Serializable]
        private sealed class Note
        {
            public string title;
            public string body;
        }

        [Serializable]
        private sealed class Data
        {
            public string screen;
        }

        [Serializable]
        private sealed class AndroidNote
        {
            public string channel_id = "alerts";
            public string tag;
        }

        [Serializable]
        private sealed class Android
        {
            public string priority = "HIGH";
            public AndroidNote notification = new AndroidNote();
        }

        [Serializable]
        private sealed class Message
        {
            public string token;
            public Note notification = new Note();
            public Data data = new Data();
            public Android android = new Android();
        }

        [Serializable]
        private sealed class Envelope
        {
            public bool validate_only;
            public Message message = new Message();
        }

        private readonly string project;
        private readonly string account;
        private readonly RSA rsa;
        private readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(TimeoutSeconds) };
        private readonly Func<DateTime> clock;
        private string access;
        private DateTime accessUntil;

        private FcmSender(KeyFile file, Func<DateTime> clock)
        {
            project = file.project_id;
            account = file.client_email;
            this.clock = clock;
            rsa = RSA.Create();
            rsa.ImportParameters(RsaKeyFile.Read(file.private_key));
        }

        /// <summary>Null when it cannot be used; <paramref name="problem"/> then says why, without anything from the file.</summary>
        public static FcmSender Load(string path, Func<DateTime> clock, out string problem)
        {
            problem = null;
            try
            {
                KeyFile file = JsonUtility.FromJson<KeyFile>(File.ReadAllText(path));
                if (file == null || string.IsNullOrEmpty(file.project_id) || string.IsNullOrEmpty(file.client_email) || Uri.EscapeDataString(file.project_id) != file.project_id)
                {
                    problem = "it is not the key file of a service account";
                    return null;
                }
                return new FcmSender(file, clock);
            }
            catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException)
            {
                problem = "the file is not there";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                problem = "the file cannot be read";
            }
            catch (Exception e) when (e is ArgumentException || e is FormatException || e is CryptographicException)
            {
                problem = "it is not the key file of a service account";
            }
            return null;
        }

        /// <summary>Sends one message. With <paramref name="onlyCheck"/> Google checks everything but delivers nothing.</summary>
        public Result Send(string deviceAddress, PushMessage push, bool onlyCheck, out string problem)
        {
            problem = null;
            try
            {
                if (!Access(out problem))
                {
                    return Result.Failed;
                }
                using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "https://fcm.googleapis.com/v1/projects/" + project + "/messages:send"))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
                    request.Content = new StringContent(BodyOf(deviceAddress, push, onlyCheck), Encoding.UTF8, "application/json");
                    using (HttpResponseMessage answer = http.SendAsync(request).GetAwaiter().GetResult())
                    {
                        if (answer.IsSuccessStatusCode)
                        {
                            return Result.Sent;
                        }
                        string text = answer.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                        problem = "HTTP " + ((int)answer.StatusCode).ToString(CultureInfo.InvariantCulture);
                        if (answer.StatusCode == HttpStatusCode.Unauthorized)
                        {
                            access = null;
                        }
                        return text.Contains("UNREGISTERED") || (answer.StatusCode == HttpStatusCode.BadRequest && text.Contains("INVALID_ARGUMENT")) ? Result.DeviceGone : Result.Failed;
                    }
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException || e is IOException || e is WebException)
            {
                problem = "no connection";
                return Result.Failed;
            }
        }

        /// <summary>Public for the self-tests.</summary>
        public static string BodyOf(string deviceAddress, PushMessage push, bool onlyCheck)
        {
            Envelope envelope = new Envelope { validate_only = onlyCheck };
            envelope.message.token = deviceAddress;
            envelope.message.notification.title = push.title;
            envelope.message.notification.body = push.body;
            envelope.message.data.screen = push.screen;
            envelope.message.android.notification.tag = push.screen + "-" + push.title;
            return JsonUtility.ToJson(envelope);
        }

        private bool Access(out string problem)
        {
            problem = null;
            if (access != null && clock() < accessUntil)
            {
                return true;
            }
            string form = "grant_type=" + Uri.EscapeDataString(GrantType) + "&assertion=" + SignedClaim();
            using (StringContent content = new StringContent(form, Encoding.ASCII, "application/x-www-form-urlencoded"))
            using (HttpResponseMessage answer = http.PostAsync(AccessUrl, content).GetAwaiter().GetResult())
            {
                if (!answer.IsSuccessStatusCode)
                {
                    problem = "the service account was refused, HTTP " + ((int)answer.StatusCode).ToString(CultureInfo.InvariantCulture);
                    return false;
                }
                AccessAnswer given = JsonUtility.FromJson<AccessAnswer>(answer.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                if (given == null || string.IsNullOrEmpty(given.access_token))
                {
                    problem = "the service account got no access";
                    return false;
                }
                access = given.access_token;
                accessUntil = clock().AddSeconds(Math.Max(0, (given.expires_in > 0 ? given.expires_in : AccessSeconds) - RenewBeforeSeconds));
                return true;
            }
        }

        private string SignedClaim()
        {
            long now = new DateTimeOffset(clock()).ToUnixTimeSeconds();
            string head = Base64Url(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
            string claim = Base64Url(Encoding.UTF8.GetBytes("{\"iss\":\"" + account + "\",\"scope\":\"" + Scope + "\",\"aud\":\"" + AccessUrl + "\",\"iat\":"
                + now.ToString(CultureInfo.InvariantCulture) + ",\"exp\":" + (now + AccessSeconds).ToString(CultureInfo.InvariantCulture) + "}"));
            byte[] signature = rsa.SignData(Encoding.ASCII.GetBytes(head + "." + claim), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return head + "." + claim + "." + Base64Url(signature);
        }

        private static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public void Dispose()
        {
            http.Dispose();
            rsa.Dispose();
        }
    }
}
