using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Data;
using SmartGarden.State;
using SmartGarden.Util;

namespace SmartGarden.Net
{
    public sealed class RealtimeClient : IDisposable
    {
        readonly IGardenApi api;
        readonly GardenStore store;
        readonly MainThreadDispatcher dispatcher;
        readonly Uri uri;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        ClientWebSocket socket;
        CancellationTokenSource polling;
        volatile bool disposed;
        public Task Completion { get; private set; }
        public RealtimeClient(IGardenApi api, GardenStore store, MainThreadDispatcher dispatcher, string url, string key)
        {
            this.api = api; this.store = store; this.dispatcher = dispatcher;
            var builder = new UriBuilder(url) { Scheme = url.StartsWith("https", StringComparison.OrdinalIgnoreCase) ? "wss" : "ws", Path = "/ws", Query = "api_key=" + Uri.EscapeDataString(key) };
            uri = builder.Uri;
        }
        public void Start() => Completion = Task.Run(Run);
        async Task Run()
        {
            int failures = 0;
            var ct = lifetime.Token;
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    using (var current = new ClientWebSocket())
                    {
                        socket = current;
                        try
                        {
                            using (var connectDeadline = CancellationTokenSource.CreateLinkedTokenSource(ct))
                            {
                                connectDeadline.CancelAfter(TimeSpan.FromSeconds(10));
                                await current.ConnectAsync(uri, connectDeadline.Token).ConfigureAwait(false);
                            }
                            failures = 0;
                            Post(() => { StopPolling(); store.SetConnection(ConnectionMode.Live); _ = Resync(ct); });
                            byte[] buffer = new byte[8192];
                            while (current.State == WebSocketState.Open)
                            {
                                using var data = new MemoryStream();
                                WebSocketReceiveResult part;
                                do
                                {
                                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                                    deadline.CancelAfter(TimeSpan.FromSeconds(45));
                                    part = await current.ReceiveAsync(new ArraySegment<byte>(buffer), deadline.Token).ConfigureAwait(false);
                                    if (part.MessageType == WebSocketMessageType.Close) throw new IOException("closed");
                                    data.Write(buffer, 0, part.Count);
                                    if (data.Length > 256 * 1024) throw new IOException("oversized");
                                } while (!part.EndOfMessage);
                                if (part.MessageType != WebSocketMessageType.Text) continue;
                                var evt = Json.Read<WsEvent>(Encoding.UTF8.GetString(data.ToArray()));
                                if (evt == null) Post(() => UnityEngine.Debug.LogWarning("Bỏ qua sự kiện không hỗ trợ."));
                                else Post(() => store.Apply(evt));
                            }
                        }
                        catch (Exception error) when (error is WebSocketException || error is IOException || error is Newtonsoft.Json.JsonException || error is OperationCanceledException || error is ObjectDisposedException)
                        { if (ct.IsCancellationRequested) break; }
                    }
                    if (ct.IsCancellationRequested) break;
                    failures++;
                    Post(() => store.SetConnection(ConnectionMode.Offline));
                    if (failures >= 2) Post(StartPolling);
                    await Task.Delay(BackoffMilliseconds(failures), ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
        }
        public static int BackoffMilliseconds(int failures) => (int)Math.Min(30000, 1000 * Math.Pow(2, Math.Min(10, Math.Max(0, failures - 1))));
        void Post(Action action) => dispatcher.Post(() => { if (!disposed) action(); });
        async Task Resync(CancellationToken ct)
        {
            try
            {
                var result = await api.GetPlants(ct); ct.ThrowIfCancellationRequested();
                if (!disposed && result.Ok) store.ReplacePlants(result.Value);
            }
            catch (OperationCanceledException) { }
        }
        void StartPolling()
        {
            if (disposed || lifetime.IsCancellationRequested || polling != null) return;
            polling = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            _ = Poll(polling.Token);
        }
        async Task Poll(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var result = await api.GetPlants(ct);
                    ct.ThrowIfCancellationRequested();
                    if (result.Ok) { store.ReplacePlants(result.Value); store.SetConnection(ConnectionMode.Polling); }
                    else store.SetConnection(ConnectionMode.Offline);
                    await Task.Delay(5000, ct);
                }
            }
            catch (OperationCanceledException) { }
        }
        void StopPolling() { polling?.Cancel(); polling?.Dispose(); polling = null; }
        public void Dispose()
        {
            if (disposed) return; disposed = true; lifetime.Cancel();
            try { socket?.Abort(); } catch (ObjectDisposedException) { }
            StopPolling();
            // Run may not have captured the source token yet; dispose it after completion.
            if (Completion == null) lifetime.Dispose(); else _ = Completion.ContinueWith(_ => lifetime.Dispose());
        }
    }
}
