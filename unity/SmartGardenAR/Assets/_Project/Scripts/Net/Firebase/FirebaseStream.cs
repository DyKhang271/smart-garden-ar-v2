using System;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

namespace SmartGarden.Net
{
    // Realtime Database REST streaming (Server-Sent Events) on one path. Callbacks run on Unity's main thread.
    public sealed class FirebaseStream
    {
        readonly FirebaseRest rest;
        readonly FirebaseAuth auth;
        readonly string path;
        public event Action<string, string, JToken> Changed; // (event, path, data) for put/patch
        public event Action<bool> ConnectionChanged;
        public bool Connected { get; private set; }

        public FirebaseStream(FirebaseRest rest, FirebaseAuth auth, string path) { this.rest = rest; this.auth = auth; this.path = path; }

        sealed class Handler : DownloadHandlerScript
        {
            readonly SseParser parser = new SseParser();
            readonly Action<string, string> onEvent;
            public Handler(Action<string, string> onEvent) : base(new byte[8192]) { this.onEvent = onEvent; }
            protected override bool ReceiveData(byte[] bytes, int length)
            {
                if (bytes == null || length <= 0) return true;
                foreach (var (name, data) in parser.Feed(bytes, length)) onEvent(name, data);
                return true;
            }
        }

        public async Task Run(CancellationToken ct)
        {
            int failures = 0; bool refreshNext = false;
            while (!ct.IsCancellationRequested)
            {
                bool revoked = false;
                try
                {
                    string token = await auth.Token(ct, forceRefresh: refreshNext);
                    refreshNext = false;
                    DateTimeOffset lastBeat = DateTimeOffset.UtcNow;
                    var handler = new Handler((name, data) =>
                    {
                        lastBeat = DateTimeOffset.UtcNow;
                        if (name == "put" || name == "patch")
                        {
                            JObject payload;
                            try { payload = JObject.Parse(data); } catch (Newtonsoft.Json.JsonException) { return; }
                            if (!Connected) { Connected = true; failures = 0; ConnectionChanged?.Invoke(true); }
                            Changed?.Invoke(name, (string)payload["path"], payload["data"]);
                        }
                        else if (name == "auth_revoked" || name == "cancel") revoked = true;
                    });
                    using var request = new UnityWebRequest(rest.Url(path, token), "GET") { downloadHandler = handler, redirectLimit = 0 };
                    request.SetRequestHeader("Accept", "text/event-stream");
                    var operation = request.SendWebRequest();
                    // Firebase sends keep-alive about every 30 s; treat 75 s of silence as a dead socket.
                    while (!operation.isDone && !revoked && (DateTimeOffset.UtcNow - lastBeat).TotalSeconds < 75)
                    {
                        if (ct.IsCancellationRequested) { request.Abort(); break; }
                        await Task.Yield();
                    }
                    if (!operation.isDone) request.Abort();
                }
                catch (FirebaseAuthException) { }
                catch (OperationCanceledException) { break; }
                if (ct.IsCancellationRequested) break;
                if (Connected) { Connected = false; ConnectionChanged?.Invoke(false); }
                // The stream URL carries an ID token: an expired token ends the stream with auth_revoked.
                if (revoked) refreshNext = true;
                failures++;
                try { await Task.Delay(RealtimeClient.BackoffMilliseconds(failures), ct); } catch (OperationCanceledException) { break; }
            }
            if (Connected) { Connected = false; ConnectionChanged?.Invoke(false); }
        }
    }
}
