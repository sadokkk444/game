// One WebSocket to the server, for one connection's life (#133). It connects, reads every text message on a
// background thread and queues it for the main thread (TryPoll), and sends in order. It knows nothing of the
// game: GameClient makes a new one for each attempt and drops the old one.
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Net
{
    public sealed class WebSocketConnection : IDisposable
    {
        public enum EventKind { Opened, Message, Closed }

        public readonly struct Event
        {
            public readonly EventKind Kind;
            public readonly string Text;            // the message, or why the connection closed

            public Event(EventKind kind, string text) { Kind = kind; Text = text; }
        }

        private readonly ConcurrentQueue<Event> events = new ConcurrentQueue<Event>();
        private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly ClientWebSocket socket = new ClientWebSocket();
        private int closed;

        /// <summary>Starts connecting. Opened, then every Message, then one Closed come through TryPoll.</summary>
        public WebSocketConnection(Uri url, TimeSpan connectTimeout)
        {
            _ = Run(url, connectTimeout);
        }

        public bool TryPoll(out Event e) => events.TryDequeue(out e);

        public void Send(string text)
        {
            if (Volatile.Read(ref closed) == 0) _ = SendAsync(Encoding.UTF8.GetBytes(text));
        }

        /// <summary>Drops the connection at once. No more events come after this.</summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref closed, 1) == 1) return;
            stop.Cancel();
            try { socket.Abort(); } catch (Exception) { /* already gone */ }
            socket.Dispose();
            while (events.TryDequeue(out _)) { }
        }

        private async Task Run(Uri url, TimeSpan connectTimeout)
        {
            string reason = "closed";
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    timeout.CancelAfter(connectTimeout);
                    await socket.ConnectAsync(url, timeout.Token).ConfigureAwait(false);
                }
                Queue(new Event(EventKind.Opened, null));
                var buffer = new byte[16 * 1024];
                var message = new MemoryStream();
                while (socket.State == WebSocketState.Open)
                {
                    var part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), stop.Token).ConfigureAwait(false);
                    if (part.MessageType == WebSocketMessageType.Close)
                    {
                        reason = $"closed by the server ({part.CloseStatus} {part.CloseStatusDescription})";
                        break;
                    }
                    message.Write(buffer, 0, part.Count);
                    if (!part.EndOfMessage) continue;
                    if (part.MessageType == WebSocketMessageType.Text)
                        Queue(new Event(EventKind.Message, Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length)));
                    message.SetLength(0);
                }
            }
            catch (Exception e)
            {
                reason = e is OperationCanceledException ? "timed out or dropped" : e.Message;
            }
            Queue(new Event(EventKind.Closed, reason));
        }

        private async Task SendAsync(byte[] bytes)
        {
            try
            {
                await sendLock.WaitAsync(stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            try
            {
                if (socket.State == WebSocketState.Open)
                    await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, stop.Token).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The receive loop sees the drop and reports Closed.
            }
            finally
            {
                sendLock.Release();
            }
        }

        private void Queue(Event e)
        {
            if (Volatile.Read(ref closed) == 0) events.Enqueue(e);
        }
    }
}
