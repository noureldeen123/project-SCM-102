using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace ServiceA.Bookings.WebSockets;

public sealed class BookingWebSocketManager
{
    private readonly ConcurrentDictionary<string, WebSocketClientSession> _sessions = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task HandleConnectionAsync(WebSocket socket, CancellationToken ct)
    {
        var sessionId = Guid.NewGuid().ToString("N");
        var session = new WebSocketClientSession(sessionId, socket);
        _sessions[sessionId] = session;

        var buffer = new byte[4096];

        try
        {
            while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                var sb = new StringBuilder();
                WebSocketReceiveResult result;

                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", ct);
                        return;
                    }

                    sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                }
                while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    await ProcessIncomingMessageAsync(session, sb.ToString(), ct);
                }
            }
        }
        finally
        {
            _sessions.TryRemove(sessionId, out _);
            if (socket.State == WebSocketState.Open || socket.State == WebSocketState.CloseReceived)
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed", CancellationToken.None);
            }
            socket.Dispose();
        }
    }

    private async Task ProcessIncomingMessageAsync(WebSocketClientSession session, string rawJson, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;

            var action = root.TryGetProperty("action", out var actionProp) ? actionProp.GetString()?.Trim().ToLowerInvariant() : null;
            var resourceId = root.TryGetProperty("resourceId", out var resProp) ? resProp.GetString()?.Trim() : null;

            if (action != "subscribe" && action != "unsubscribe")
            {
                await SendJsonAsync(session.Socket, new
                {
                    type = "error",
                    message = "Validation error: 'action' must be 'subscribe' or 'unsubscribe'."
                }, ct);
                return;
            }

            if (string.IsNullOrWhiteSpace(resourceId))
            {
                await SendJsonAsync(session.Socket, new
                {
                    type = "error",
                    message = "Validation error: 'resourceId' is required."
                }, ct);
                return;
            }

            if (action == "subscribe")
            {
                session.SubscribedResources.Add(resourceId);
                await SendJsonAsync(session.Socket, new
                {
                    type = "ack",
                    message = $"Subscribed to resource '{resourceId}'.",
                    resourceId
                }, ct);
            }
            else
            {
                session.SubscribedResources.Remove(resourceId);
                await SendJsonAsync(session.Socket, new
                {
                    type = "ack",
                    message = $"Unsubscribed from resource '{resourceId}'.",
                    resourceId
                }, ct);
            }
        }
        catch (JsonException)
        {
            await SendJsonAsync(session.Socket, new
            {
                type = "error",
                message = "Validation error: invalid JSON payload."
            }, ct);
        }
    }

    public async Task BroadcastEventAsync(string transactionId, string resourceId, string eventType, int remainingCapacity, CancellationToken ct = default)
    {
        var payload = new
        {
            transactionId,
            resourceId,
            eventType,
            remainingCapacity
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);
        var segment = new ArraySegment<byte>(bytes);

        foreach (var session in _sessions.Values)
        {
            if (session.Socket.State != WebSocketState.Open)
                continue;

            if (!session.SubscribedResources.Contains(resourceId))
                continue;

            try
            {
                await session.Socket.SendAsync(segment, WebSocketMessageType.Text, true, ct);
            }
            catch
            {
                // تجاهل الجلسات المغلقة
            }
        }
    }

    private static async Task SendJsonAsync(WebSocket socket, object payload, CancellationToken ct)
    {
        if (socket.State != WebSocketState.Open)
            return;

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);
        await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
    }

    private sealed class WebSocketClientSession
    {
        public string SessionId { get; }
        public WebSocket Socket { get; }
        public HashSet<string> SubscribedResources { get; } = new(StringComparer.OrdinalIgnoreCase);

        public WebSocketClientSession(string sessionId, WebSocket socket)
        {
            SessionId = sessionId;
            Socket = socket;
        }
    }
}