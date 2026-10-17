using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace SmartGarden.Util
{
    public sealed class MainThreadDispatcher : MonoBehaviour
    {
        readonly ConcurrentQueue<Action> queue = new ConcurrentQueue<Action>();
        bool disposed;
        public void Post(Action action) { if (!disposed) queue.Enqueue(action); }
        void Update() { while (queue.TryDequeue(out var action)) action(); }
        void OnDestroy() { disposed = true; while (queue.TryDequeue(out _)) { } }
    }
}
