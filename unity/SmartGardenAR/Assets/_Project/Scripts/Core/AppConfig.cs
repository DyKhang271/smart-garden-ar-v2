using System;
using SmartGarden.Net;
using UnityEngine;

namespace SmartGarden.Core
{
    [CreateAssetMenu(menuName = "SmartGarden/App Config")]
    public sealed class AppConfig : ScriptableObject
    {
        public string apiBaseUrl = "http://127.0.0.1:8002";
        [NonSerialized] public string apiKey = "";
        public bool useMock = true;
        public void Load()
        {
            apiBaseUrl = PlayerPrefs.GetString("sg.v2.url", apiBaseUrl);
            apiKey = PlayerPrefs.GetString("sg.v2.key", "");
            useMock = PlayerPrefs.GetInt("sg.v2.mock", 1) == 1;
            if (FirebaseSettings.IsFirebaseUrl(apiBaseUrl) && (apiKey.Contains(":") || apiBaseUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
                Save(apiBaseUrl, apiKey, useMock);
        }
        public static bool ValidUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == "http" || uri.Scheme == "https") && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && uri.AbsolutePath == "/";
        public void Save(string url, string key, bool mock)
        {
            apiBaseUrl = url.Trim().TrimEnd('/'); apiKey = key.Trim(); useMock = mock;
            // Firebase: never persist the password; the account email plus a refresh token are enough (ADR-011).
            string storedKey = apiKey;
            if (FirebaseSettings.IsFirebaseUrl(apiBaseUrl))
            {
                apiBaseUrl = FirebaseSettings.SecureUrl(apiBaseUrl);
                storedKey = FirebaseSettings.TryParseCredential(apiKey, out var email, out _) ? email : "";
                if (mock) apiKey = storedKey;
            }
            PlayerPrefs.SetString("sg.v2.url", apiBaseUrl); PlayerPrefs.SetString("sg.v2.key", storedKey);
            PlayerPrefs.SetInt("sg.v2.mock", mock ? 1 : 0); PlayerPrefs.Save();
        }
    }
}
