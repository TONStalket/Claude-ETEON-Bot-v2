using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using Eteon.Shared.Protocol;

namespace Eteon.SmokeTest;

/// <summary>
/// Минимальный клиент протокола ETEON для тестов: подключается по TCP,
/// складывает входящие пакеты в очередь и умеет ждать пакет нужного типа.
/// </summary>
public sealed class TestClient : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly BlockingCollection<(PacketId Id, byte[] Payload)> _incoming = new();

    public TestClient(string host, int port)
    {
        _tcp = new TcpClient();
        _tcp.Connect(host, port);
        _tcp.NoDelay = true;
        _stream = _tcp.GetStream();

        var thread = new Thread(ReceiveLoop) { IsBackground = true };
        thread.Start();
    }

    private void ReceiveLoop()
    {
        try
        {
            while (PacketFraming.TryRead(_stream, out var id, out var payload))
                _incoming.Add((id, payload));
        }
        catch (Exception) { }
        finally
        {
            _incoming.CompleteAdding();
        }
    }

    public void Send(PacketId id, Action<BinaryWriter> writePayload)
    {
        var frame = PacketFraming.Build(id, writePayload);
        _stream.Write(frame, 0, frame.Length);
    }

    /// <summary>Ждёт первый пакет с указанным Id, игнорируя остальные.</summary>
    public T WaitFor<T>(PacketId id, Func<BinaryReader, T> read)
    {
        foreach (var packet in Pump())
        {
            if (packet.Id != id) continue;
            return Parse(packet.Payload, read);
        }
        throw new TimeoutException($"Не дождались пакета {id}");
    }

    /// <summary>Ждёт дельта-снапшот, удовлетворяющий условию (по Updates).</summary>
    public WorldSnapshot WaitForSnapshotWhere(Func<WorldSnapshot, bool> predicate)
    {
        foreach (var packet in Pump())
        {
            if (packet.Id != PacketId.WorldSnapshot) continue;
            var snapshot = Parse(packet.Payload, WorldSnapshot.Read);
            if (predicate(snapshot))
                return snapshot;
        }
        throw new TimeoutException("Не дождались подходящего снапшота");
    }

    public ChatBroadcast WaitForChatFrom(int senderId)
    {
        foreach (var packet in Pump())
        {
            if (packet.Id != PacketId.ChatBroadcast) continue;
            var chat = Parse(packet.Payload, ChatBroadcast.Read);
            if (chat.SenderId == senderId)
                return chat;
        }
        throw new TimeoutException($"Не дождались чата от игрока {senderId}");
    }

    private IEnumerable<(PacketId Id, byte[] Payload)> Pump()
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (_incoming.TryTake(out var packet, TimeSpan.FromMilliseconds(250)))
                yield return packet;
            if (_incoming.IsAddingCompleted && _incoming.Count == 0)
                throw new IOException("Соединение закрыто сервером");
        }
    }

    private static T Parse<T>(byte[] payload, Func<BinaryReader, T> read)
    {
        using var ms = new MemoryStream(payload);
        using var r = new BinaryReader(ms);
        return read(r);
    }

    public void Dispose()
    {
        try { _tcp.Close(); } catch { }
    }
}
