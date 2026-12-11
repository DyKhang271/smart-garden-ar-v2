using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace SmartGarden.Net
{
    public sealed class RestResponse
    {
        public long Code;
        public string Text;
        public string ETag;
        public bool NetworkError;
        public bool Ok => !NetworkError && Code >= 200 && Code < 300;
    }

    // Thin Realtime Database REST client. Runs on Unity's main thread like HttpGardenApi.
    public sealed class FirebaseRest
    {
        readonly string origin, ns;
        readonly FirebaseAuth auth;
        // Server clock minus device clock, from the HTTP Date header (1 s resolution is enough for 30 s liveness).
        public TimeSpan ClockOffset { get; private set; }
        public DateTimeOffset Now => DateTimeOffset.UtcNow + ClockOffset;

        public FirebaseRest(string databaseUrl, string emulatorNamespace, FirebaseAuth auth)
        {
            origin = databaseUrl.TrimEnd('/'); ns = emulatorNamespace; this.auth = auth;
        }

        public static string Query(params (string Key, string Value)[] pairs)
        {
            var parts = new List<string>();
            foreach (var (key, value) in pairs) if (value != null) parts.Add(key + "=" + Uri.EscapeDataString(value));
            return string.Join("&", parts);
        }

        public string Url(string path, string token, string query = null)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(ns)) parts.Add("ns=" + Uri.EscapeDataString(ns));
            if (!string.IsNullOrEmpty(query)) parts.Add(query);
            if (!string.IsNullOrEmpty(token)) parts.Add("auth=" + Uri.EscapeDataString(token));
            return origin + "/" + path.Trim('/') + ".json" + (parts.Count > 0 ? "?" + string.Join("&", parts) : "");
        }

        public Task<RestResponse> Get(string path, CancellationToken ct, string query = null, bool etag = false) => Send("GET", path, null, ct, query, etag);
        public Task<RestResponse> Put(string path, string json, CancellationToken ct, string ifMatch = null) => Send("PUT", path, json, ct, null, false, ifMatch);
        public Task<RestResponse> Patch(string path, string json, CancellationToken ct) => Send("PATCH", path, json, ct);
        public Task<RestResponse> Post(string path, string json, CancellationToken ct) => Send("POST", path, json, ct);

        async Task<RestResponse> Send(string method, string path, string json, CancellationToken ct, string query = null, bool etag = false, string ifMatch = null)
        {
            for (int attempt = 0; ; attempt++)
            {
                string token = await auth.Token(ct, forceRefresh: attempt > 0);
                var response = await Execute(method, Url(path, token, query), json, ct, etag, ifMatch);
                // An expired ID token is refreshed once; a second 401 means the account lacks access.
                if (response.Code == 401 && attempt == 0) continue;
                return response;
            }
        }

        public async Task<RestResponse> Execute(string method, string url, string json, CancellationToken ct, bool etag = false, string ifMatch = null, int timeout = 10)
        {
            using var request = new UnityWebRequest(url, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = timeout, redirectLimit = 0 };
            if (json != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (etag || ifMatch != null) request.SetRequestHeader("X-Firebase-ETag", "true");
            if (ifMatch != null) request.SetRequestHeader("if-match", ifMatch);
            var operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                if (ct.IsCancellationRequested) { request.Abort(); ct.ThrowIfCancellationRequested(); }
                await Task.Yield();
            }
            ct.ThrowIfCancellationRequested();
            ObserveDate(request.GetResponseHeader("Date"));
            return new RestResponse
            {
                Code = request.responseCode,
                Text = request.downloadHandler?.text,
                ETag = request.GetResponseHeader("ETag"),
                NetworkError = request.result == UnityWebRequest.Result.ConnectionError || request.responseCode == 0
            };
        }

        void ObserveDate(string header)
        {
            if (string.IsNullOrEmpty(header)) return;
            if (DateTimeOffset.TryParseExact(header, "r", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var server))
                ClockOffset = server - DateTimeOffset.UtcNow;
        }
    }
}
