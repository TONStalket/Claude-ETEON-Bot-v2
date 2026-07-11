using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using Eteon.Server.Accounts;
using Eteon.Server.Net;
using Eteon.Server.World;
using Eteon.Shared;
using Eteon.Shared.Protocol;

namespace Eteon.Server;

/// <summary>
/// Ядро сервера. Однопоточная игровая логика (тик-луп) + фоновые таски
/// на приём соединений и чтение сокетов. Мир меняется только из тик-лупа.
/// </summary>
public sealed class GameServer
{
    private readonly ServerConfig _config;
    private readonly AccountStore _accounts;
    private readonly TcpListener _listener;
    private readonly List<ClientSession> _sessions = new();
    private readonly Dictionary<int, ClientSession> _sessionsByPlayerId = new();
    private readonly CancellationTokenSource _cts = new();

    private long _nextSessionId = 1;
    private int _nextPlayerId = 1;
    private uint _tick;

    public GameServer(ServerConfig config)
    {
        _config = config;
        _accounts = new AccountStore(config.DataDirectory);
        _listener = new TcpListener(IPAddress.Any, config.Port);
    }

    public void Stop() => _cts.Cancel();

    public async Task RunAsync()
    {
        _listener.Start();
        _ = AcceptLoopAsync();
        Console.WriteLine("Сервер запущен, ожидаю подключения…");

        var tickInterval = TimeSpan.FromSeconds(1.0 / GameConstants.ServerTickRate);
        var stopwatch = Stopwatch.StartNew();
        var nextTickAt = stopwatch.Elapsed;

        while (!_cts.IsCancellationRequested)
        {
            nextTickAt += tickInterval;
            Tick();

            var delay = nextTickAt - stopwatch.Elapsed;
            if (delay > TimeSpan.Zero)
            {
                try { await Task.Delay(delay, _cts.Token); }
                catch (OperationCanceledException) { break; }
            }
            else
            {
                // Тик не уложился в бюджет — не копим долг.
                nextTickAt = stopwatch.Elapsed;
            }
        }

        _listener.Stop();
        lock (_sessions)
        {
            foreach (var s in _sessions)
                s.Close();
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await _listener.AcceptTcpClientAsync(_cts.Token);
            }
            catch (OperationCanceledException) { return; }
            catch (SocketException) { continue; }

            var session = new ClientSession(Interlocked.Increment(ref _nextSessionId), tcp);
            lock (_sessions)
            {
                if (_sessions.Count >= _config.MaxPlayers)
                {
                    session.Send(PacketId.Kick, w => new Kick { Reason = "Сервер заполнен." }.Write(w));
                    session.Close();
                    continue;
                }
                _sessions.Add(session);
            }
            Console.WriteLine($"[+] Подключение {session.RemoteEndpoint} (сессия {session.SessionId})");
            _ = Task.Run(session.RunReceiveLoop);
        }
    }

    // ---------- Игровой тик ----------

    private void Tick()
    {
        _tick++;

        ClientSession[] sessions;
        lock (_sessions) sessions = _sessions.ToArray();

        foreach (var session in sessions)
        {
            // До 32 пакетов за тик с одной сессии — защита от флуда.
            for (int i = 0; i < 32 && session.TryDequeue(out var packet); i++)
                HandlePacket(session, packet.Id, packet.Payload);
        }

        RemoveDeadSessions(sessions);
        BroadcastSnapshot(sessions);
    }

    private void RemoveDeadSessions(ClientSession[] sessions)
    {
        foreach (var session in sessions)
        {
            if (!session.IsClosed) continue;

            lock (_sessions) _sessions.Remove(session);

            if (session.Player is { } player)
            {
                _sessionsByPlayerId.Remove(player.Id);
                SaveMoney(player);
                Console.WriteLine($"[-] {player.Username} вышел (id {player.Id})");
                Broadcast(PacketId.PlayerLeft, w => new PlayerLeft { PlayerId = player.Id }.Write(w));
                BroadcastSystemChat($"{player.Username} покинул игру.");
            }
            else
            {
                Console.WriteLine($"[-] Сессия {session.SessionId} закрыта до логина");
            }
        }
    }

    private void BroadcastSnapshot(ClientSession[] sessions)
    {
        var snapshot = new WorldSnapshot
        {
            ServerTick = _tick,
            Players = new List<SnapshotEntry>(),
        };
        foreach (var session in sessions)
        {
            if (session.Player is { } p)
            {
                snapshot.Players.Add(new SnapshotEntry
                {
                    PlayerId = p.Id,
                    Position = p.Position,
                    Yaw = p.Yaw,
                    MoveState = p.MoveState,
                });
            }
        }

        if (snapshot.Players.Count == 0)
            return;

        var frame = PacketFraming.Build(PacketId.WorldSnapshot, snapshot.Write);
        foreach (var session in sessions)
        {
            if (session.Player != null)
                session.SendRaw(frame);
        }
    }

    // ---------- Обработка пакетов ----------

    private void HandlePacket(ClientSession session, PacketId id, byte[] payload)
    {
        using var ms = new MemoryStream(payload);
        using var r = new BinaryReader(ms);

        try
        {
            switch (id)
            {
                case PacketId.RegisterRequest:
                    HandleRegister(session, RegisterRequest.Read(r));
                    break;
                case PacketId.LoginRequest:
                    HandleLogin(session, LoginRequest.Read(r));
                    break;
                case PacketId.PlayerStateUpdate:
                    HandleStateUpdate(session, PlayerStateUpdate.Read(r));
                    break;
                case PacketId.ChatSend:
                    HandleChat(session, ChatSend.Read(r));
                    break;
                case PacketId.Ping:
                    var ping = Ping.Read(r);
                    session.Send(PacketId.Pong, w => new Pong { ClientTimeMs = ping.ClientTimeMs, ServerTick = _tick }.Write(w));
                    break;
                default:
                    Console.WriteLine($"[!] Неизвестный пакет {id} от сессии {session.SessionId}");
                    break;
            }
        }
        catch (EndOfStreamException)
        {
            Console.WriteLine($"[!] Битый пакет {id} от сессии {session.SessionId} — отключаю");
            session.Close();
        }
    }

    private void HandleRegister(ClientSession session, RegisterRequest req)
    {
        bool ok = _accounts.TryRegister(req.Username, req.Password, out var error);
        session.Send(PacketId.RegisterResponse, w => new RegisterResponse { Ok = ok, Error = error }.Write(w));
        if (ok)
            Console.WriteLine($"[=] Зарегистрирован аккаунт «{req.Username.Trim()}»");
    }

    private void HandleLogin(ClientSession session, LoginRequest req)
    {
        void Fail(string error) =>
            session.Send(PacketId.LoginResponse, w => new LoginResponse { Ok = false, Error = error }.Write(w));

        if (req.ProtocolVersion != GameConstants.ProtocolVersion)
        {
            Fail("Версия клиента устарела, обновите игру.");
            return;
        }
        if (session.Player != null)
        {
            Fail("Вы уже в игре.");
            return;
        }
        if (!_accounts.TryAuthenticate(req.Username, req.Password, out var account, out var authError) || account == null)
        {
            Fail(authError);
            return;
        }
        if (_sessionsByPlayerId.Values.Any(s => s.Player?.Username.Equals(account.Username, StringComparison.OrdinalIgnoreCase) == true))
        {
            Fail("Этот аккаунт уже в игре.");
            return;
        }

        // Разброс точек спавна, чтобы игроки не появлялись друг в друге.
        var rng = Random.Shared;
        var spawn = GameConstants.SpawnPoint + new Vec3(
            (float)(rng.NextDouble() * 2 - 1) * GameConstants.SpawnRadius,
            0f,
            (float)(rng.NextDouble() * 2 - 1) * GameConstants.SpawnRadius);

        var player = new PlayerEntity
        {
            Id = _nextPlayerId++,
            Username = account.Username,
            Position = spawn,
            Money = account.Money,
        };
        session.Player = player;
        _sessionsByPlayerId[player.Id] = session;

        session.Send(PacketId.LoginResponse, w => new LoginResponse
        {
            Ok = true,
            PlayerId = player.Id,
            SpawnPosition = player.Position,
            SpawnYaw = player.Yaw,
            Money = player.Money,
        }.Write(w));

        // Новичку — список тех, кто уже в мире; остальным — уведомление о новичке.
        ClientSession[] sessions;
        lock (_sessions) sessions = _sessions.ToArray();
        foreach (var other in sessions)
        {
            if (other == session || other.Player is not { } op) continue;
            session.Send(PacketId.PlayerJoined, w => new PlayerJoined
            {
                PlayerId = op.Id,
                Username = op.Username,
                Position = op.Position,
                Yaw = op.Yaw,
            }.Write(w));
        }
        Broadcast(PacketId.PlayerJoined, w => new PlayerJoined
        {
            PlayerId = player.Id,
            Username = player.Username,
            Position = player.Position,
            Yaw = player.Yaw,
        }.Write(w), except: session);

        Console.WriteLine($"[=] {player.Username} вошёл в игру (id {player.Id})");
        BroadcastSystemChat($"{player.Username} присоединился к игре.");
    }

    private void HandleStateUpdate(ClientSession session, PlayerStateUpdate update)
    {
        if (session.Player is not { } player)
            return;

        var now = DateTime.UtcNow;
        float dt = (float)(now - player.LastStateUtc).TotalSeconds;
        player.LastStateUtc = now;

        // Валидация скорости: телепорт/спидхак откатываем к последней принятой позиции.
        float maxDistance = GameConstants.MaxPedestrianSpeed * Math.Max(dt, 0.01f) + 1f;
        if (Vec3.Distance(player.Position, update.Position) > maxDistance)
        {
            session.Send(PacketId.ServerMessage,
                w => new ServerMessage { Text = "Слишком быстрое перемещение отклонено." }.Write(w));
            return;
        }

        player.Position = update.Position;
        player.Yaw = update.Yaw;
        player.MoveState = update.MoveState;
    }

    private void HandleChat(ClientSession session, ChatSend chat)
    {
        if (session.Player is not { } player)
            return;

        var text = (chat.Text ?? "").Trim();
        if (text.Length == 0)
            return;
        if (text.Length > GameConstants.MaxChatLength)
            text = text[..GameConstants.MaxChatLength];

        if (text.StartsWith('/'))
        {
            HandleCommand(session, player, text);
            return;
        }

        Console.WriteLine($"[chat] {player.Username}: {text}");
        Broadcast(PacketId.ChatBroadcast, w => new ChatBroadcast
        {
            SenderId = player.Id,
            SenderName = player.Username,
            Text = text,
        }.Write(w));
    }

    private void HandleCommand(ClientSession session, PlayerEntity player, string text)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (parts[0].ToLowerInvariant())
        {
            case "/help":
                SendSystem(session, "Команды: /help, /players, /money");
                break;
            case "/players":
                int online;
                lock (_sessions) online = _sessions.Count(s => s.Player != null);
                SendSystem(session, $"Игроков онлайн: {online}");
                break;
            case "/money":
                SendSystem(session, $"Ваш баланс: {player.Money} ₽");
                break;
            default:
                SendSystem(session, "Неизвестная команда. /help — список команд.");
                break;
        }
    }

    // ---------- Утилиты ----------

    private void SendSystem(ClientSession session, string text) =>
        session.Send(PacketId.ServerMessage, w => new ServerMessage { Text = text }.Write(w));

    private void BroadcastSystemChat(string text) =>
        Broadcast(PacketId.ChatBroadcast, w => new ChatBroadcast { SenderId = 0, SenderName = "СЕРВЕР", Text = text }.Write(w));

    private void Broadcast(PacketId id, Action<BinaryWriter> writePayload, ClientSession? except = null)
    {
        var frame = PacketFraming.Build(id, writePayload);
        ClientSession[] sessions;
        lock (_sessions) sessions = _sessions.ToArray();
        foreach (var session in sessions)
        {
            if (session != except && session.Player != null)
                session.SendRaw(frame);
        }
    }

    private void SaveMoney(PlayerEntity player)
    {
        if (!_accounts.TryGetAccount(player.Username, out var account) || account == null)
            return;
        account.Money = player.Money;
        _accounts.SaveAccount(account);
    }
}
