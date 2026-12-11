using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

namespace SmartGarden.Net
{
    public sealed class FirebaseAuthException : Exception
    {
        public readonly string Code;
        public FirebaseAuthException(string code, string message) : base(message) { Code = code; }
    }

    // Firebase Auth email/password over REST (Identity Toolkit + Secure Token). Only the refresh token is persisted.
    public sealed class FirebaseAuth
    {
        readonly string apiKey, identityBase, tokenBase, email;
        string password, refreshToken, idToken;
        DateTimeOffset expiresAt;
        Task<string> pending;
        public string Uid { get; private set; }
        public event Action<string> RefreshTokenChanged;

        public FirebaseAuth(string apiKey, string email, string password, string refreshToken, string authEmulator = null)
        {
            this.apiKey = apiKey; this.email = email; this.password = password; this.refreshToken = refreshToken;
            string root = string.IsNullOrEmpty(authEmulator) ? "https://" : authEmulator.TrimEnd('/') + "/";
            identityBase = root + "identitytoolkit.googleapis.com/v1/";
            tokenBase = root + "securetoken.googleapis.com/v1/";
        }

        public bool HasCredential => !string.IsNullOrEmpty(password) || !string.IsNullOrEmpty(refreshToken);

        public Task<string> Token(CancellationToken ct, bool forceRefresh = false)
        {
            if (!forceRefresh && idToken != null && DateTimeOffset.UtcNow < expiresAt) return Task.FromResult(idToken);
            if (pending == null || pending.IsCompleted) pending = Acquire(forceRefresh);
            return WaitWithCancel(pending, ct);
        }

        static async Task<string> WaitWithCancel(Task<string> task, CancellationToken ct)
        {
            while (!task.IsCompleted) { ct.ThrowIfCancellationRequested(); await Task.Yield(); }
            return await task;
        }

        async Task<string> Acquire(bool forceRefresh)
        {
            if (string.IsNullOrEmpty(apiKey)) throw new FirebaseAuthException("CONFIG", "Thiếu Web API key trong Resources/Firebase/config.json.");
            if (!string.IsNullOrEmpty(refreshToken))
            {
                var refreshed = await Post(tokenBase + "token?key=" + Uri.EscapeDataString(apiKey),
                    "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(refreshToken), "application/x-www-form-urlencoded");
                if (refreshed.Item1 == 200) return Accept(JObject.Parse(refreshed.Item2), "id_token", "refresh_token", "expires_in", "user_id");
                if (refreshed.Item1 == 0) throw new FirebaseAuthException("NETWORK", "Không kết nối được máy chủ đăng nhập.");
                refreshToken = null; // Revoked or expired: fall back to the password if we still have it.
            }
            if (string.IsNullOrEmpty(password)) throw new FirebaseAuthException("UNAUTHORIZED", "Phiên đăng nhập đã hết hạn. Nhập lại email:mật khẩu trong Cài đặt.");
            var body = new JObject { ["email"] = email, ["password"] = password, ["returnSecureToken"] = true }.ToString(Newtonsoft.Json.Formatting.None);
            var signIn = await Post(identityBase + "accounts:signInWithPassword?key=" + Uri.EscapeDataString(apiKey), body, "application/json");
            if (signIn.Item1 == 0) throw new FirebaseAuthException("NETWORK", "Không kết nối được máy chủ đăng nhập.");
            if (signIn.Item1 != 200) throw new FirebaseAuthException("UNAUTHORIZED", "Sai email hoặc mật khẩu Firebase.");
            password = null; // Never kept after a successful sign-in.
            return Accept(JObject.Parse(signIn.Item2), "idToken", "refreshToken", "expiresIn", "localId");
        }

        string Accept(JObject json, string idKey, string refreshKey, string expiresKey, string uidKey)
        {
            idToken = (string)json[idKey];
            Uid = (string)json[uidKey] ?? Uid;
            int seconds = int.TryParse((string)json[expiresKey], out var s) ? s : 3600;
            expiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, seconds - 300));
            var next = (string)json[refreshKey];
            if (!string.IsNullOrEmpty(next) && next != refreshToken) { refreshToken = next; RefreshTokenChanged?.Invoke(next); }
            if (string.IsNullOrEmpty(idToken)) throw new FirebaseAuthException("INVALID_RESPONSE", "Phản hồi đăng nhập không hợp lệ.");
            return idToken;
        }

        static async Task<(long, string)> Post(string url, string body, string contentType)
        {
            using var request = new UnityWebRequest(url, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer(), timeout = 10, redirectLimit = 0
            };
            request.SetRequestHeader("Content-Type", contentType);
            var operation = request.SendWebRequest();
            while (!operation.isDone) await Task.Yield();
            return (request.result == UnityWebRequest.Result.ConnectionError ? 0 : request.responseCode, request.downloadHandler.text);
        }
    }
}
