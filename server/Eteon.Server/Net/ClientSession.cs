using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using Eteon.Server.World;
using Eteon.Shared.Protocol;

namespace Eteon.Server.Net;

/// <summary>
/// Одно TCP-соединение. Читает пакеты в фоновом таске и складывает их
/// в очередь; игровая логика обрабатывает очередь в главном тик-лупе,
/// поэтому мир никогда не трогается из нескольких потоков.
/// </summary>
public sealed class ClientSession
{
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly ConcurrentQueue<(PacketId Id, byte[] Payload)> _incoming = new();
    private readonly object _sendLock = new();
    private volatile bool _closed;

    public long SessionId { get; }
    public string RemoteEndpoint { get; }

    /// <summary>null, пока клиент не залогинился.</summary>
    public PlayerEntity? Player { get; set; }

    /// <summary>
    /// Последнее состояние каждого видимого этим клиентом игрока —
    /// база для дельта-снапшотов (interest management). Трогать только из тик-лупа.
    /// </summary>
    public readonly Dictionary<int, Eteon.Shared.Protocol.SnapshotEntry> VisibleStates = new();

    /// <summary>Когда клиенту в последний раз уходил снапшот (для heartbeat).</summary>
    public DateTime LastSnapshotUtc = DateTime.MinValue;

    public bool IsClosed => _closed;

    public ClientSession(long sessionId, TcpClient tcp)
    {
        SessionId = sessionId;
        _tcp = tcp;
        _tcp.NoDelay = true;
        _stream = tcp.GetStream();
        RemoteEndpoint = tcp.Client.RemoteEndPoint?.ToString() ?? "unknown";
    }

    /// <summary>Фоновый цикл чтения; завершается при разрыве соединения.</summary>
    public void RunReceiveLoop()
    {
        try
        {
            while (!_closed && PacketFraming.TryRead(_stream, out var id, out var payload))
                _incoming.Enqueue((id, payload));
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException) { }
        finally
        {
            Close();
        }
    }

    public bool TryDequeue(out (PacketId Id, byte[] Payload) packet) => _incoming.TryDequeue(out packet);

    public void Send(PacketId id, Action<BinaryWriter>? writePayload = null)
    {
        if (_closed) return;
        var frame = PacketFraming.Build(id, writePayload);
        SendRaw(frame);
    }

    /// <summary>Отправка заранее собранного кадра (для broadcast без пересериализации).</summary>
    public void SendRaw(byte[] frame)
    {
        if (_closed) return;
        try
        {
            lock (_sendLock)
            {
                _stream.Write(frame, 0, frame.Length);
            }
        }
        catch (Exception)
        {
            Close();
        }
    }

    public void Close()
    {
        if (_closed) return;
        _closed = true;
        try { _tcp.Close(); } catch { }
    }
}
