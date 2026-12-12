using System;
using Newtonsoft.Json;
using UnityEngine;

namespace SmartGarden.Net
{
    // Firebase mode (ADR-011). The Web API key is not a secret; it lives in Resources/Firebase/config.json.
    // The connection "key" field carries "email:password" once; afterwards only the email and a refresh token are kept.
    public sealed class FirebaseSettings
    {
        [JsonProperty("apiKey")] public string ApiKey = "";
        [JsonProperty("databaseURL")] public string DatabaseUrl = "";
        // Local Emulator Suite: database namespace (project id) and auth emulator origin, e.g. http://127.0.0.1:9099.
        [JsonProperty("emulatorNamespace")] public string EmulatorNamespace = "";
        [JsonProperty("authEmulator")] public string AuthEmulator = "";

        const string EditorEmulatorApiKey = "fake-api-key";
        static FirebaseSettings bundled;
        public static FirebaseSettings Bundled
        {
            get
            {
                if (bundled != null) return bundled;
                var text = Resources.Load<TextAsset>("Firebase/config")?.text;
                try { bundled = string.IsNullOrWhiteSpace(text) ? new FirebaseSettings() : JsonConvert.DeserializeObject<FirebaseSettings>(text) ?? new FirebaseSettings(); }
                catch (JsonException) { bundled = new FirebaseSettings(); }
#if UNITY_EDITOR
                // Editor only: with no project configured, http://127.0.0.1:9000 talks to the local emulator that
                // `python tools/e2e.py --manual` seeds. Player builds never get these values.
                if (string.IsNullOrEmpty(bundled.ApiKey) && string.IsNullOrEmpty(bundled.DatabaseUrl))
                {
                    bundled.ApiKey = EditorEmulatorApiKey; bundled.EmulatorNamespace = "demo-garden"; bundled.AuthEmulator = "http://127.0.0.1:9099";
                }
#endif
                return bundled;
            }
        }

        public static bool IsFirebaseUrl(string url, FirebaseSettings settings = null)
        {
            settings ??= Bundled;
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out var uri)) return false;
            string host = uri.Host.ToLowerInvariant();
            if (host.EndsWith(".firebasedatabase.app", StringComparison.Ordinal) || host.EndsWith(".firebaseio.com", StringComparison.Ordinal)) return true;
            if (!string.IsNullOrEmpty(settings.DatabaseUrl) && string.Equals(url.TrimEnd('/'), settings.DatabaseUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)) return true;
            return !string.IsNullOrEmpty(settings.EmulatorNamespace) && uri.IsLoopback && uri.Port == 9000;
        }

        // Called only for Firebase. The local emulator uses plain HTTP.
        public static string SecureUrl(string url) =>
            url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !new Uri(url).IsLoopback
                ? "https://" + url.Substring(7) : url;

        // "email:password" -> (email, password); a bare email (already signed in) -> (email, null).
        public static bool TryParseCredential(string key, out string email, out string password)
        {
            email = password = null;
            if (string.IsNullOrWhiteSpace(key)) return false;
            int split = key.IndexOf(':');
            email = (split < 0 ? key : key.Substring(0, split)).Trim();
            password = split < 0 ? null : key.Substring(split + 1);
            if (password != null && password.Length == 0) password = null;
            int at = email.IndexOf('@');
            return at > 0 && at < email.Length - 1 && email.IndexOf(' ') < 0;
        }

        // Cache/photo namespace must not change when the password is replaced by a refresh token.
        public static string CacheIdentity(string key) => TryParseCredential(key, out var email, out _) ? email.ToLowerInvariant() : key;

        public static string RefreshTokenPref(string databaseUrl, string email) =>
            "sg.v2.fb.refresh." + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes((databaseUrl ?? "").TrimEnd('/').ToLowerInvariant() + "|" + (email ?? "").ToLowerInvariant()));
    }
}
