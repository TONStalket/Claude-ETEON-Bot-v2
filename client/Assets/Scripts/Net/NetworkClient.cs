using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using Eteon.Shared;
using Eteon.Shared.Protocol;

namespace Eteon.Client.Net
{
    /// <summary>
    /// Сетевой клиент: TCP-соединение, приём в фоновом потоке, выдача
    /// событий строго из главного потока Unity через Pump() — вызывайте
    /// его каждый кадр из Update().
    /// </summary>
    public sealed class NetworkClient : IDisposable
    {
        private TcpClient _tcp;
        private NetworkStream _stream;
        private Thread _receiveThread;
        private readonly ConcurrentQueue<(PacketId Id, byte[] Payload)> _incoming = new ConcurrentQueue<(PacketId, byte[])>();
        private volatile bool _connected;
        private volatile bool _disconnectQueued;

        public bool IsConnected => _connected;

        public event Action OnConnected;
        public event Action<string> OnConnectFailed;
        public event Action OnDisconnected;
        public event Action<RegisterResponse> OnRegisterResponse;
        public event Action<LoginResponse> OnLoginResponse;
        public event Action<WorldSnapshot> OnSnapshot;
        public event Action<PlayerJoined> OnPlayerJoined;
        public event Action<PlayerLeft> OnPlayerLeft;
        public event Action<ChatBroadcast> OnChat;
        public event Action<ServerMessage> OnServerMessage;
        public event Action<Pong> OnPong;
        public event Action<string> OnKicked;
        public event Action<JobStarted> OnJobStarted;
        public event Action<JobCompleted> OnJobCompleted;
        public event Action<JobCancelled> OnJobCancelled;

        private volatile string _pendingConnectError;
        private volatile bool _pendingConnected;

        public void Connect(string host, int port)
        {
            Disconnect();
            var thread = new Thread(() =>
            {
                try
                {
                    var tcp = new TcpClient();
                    tcp.Connect(host, port);
                    tcp.NoDelay = true;
                    _tcp = tcp;
                    _stream = tcp.GetStream();
                    _connected = true;
                    _pendingConnected = true;
                    ReceiveLoop();
                }
                catch (Exception e)
                {
                    _pendingConnectError = e.Message;
                }
            })
            { IsBackground = true };
            _receiveThread = thread;
            thread.Start();
        }

        private void ReceiveLoop()
        {
            try
            {
                while (PacketFraming.TryRead(_stream, out var id, out var payload))
                    _incoming.Enqueue((id, payload));
            }
            catch (Exception) { }
            finally
            {
                if (_connected)
                {
                    _connected = false;
                    _disconnectQueued = true;
                }
            }
        }

        /// <summary>Вызывать каждый кадр из главного потока Unity.</summary>
        public void Pump(int maxPacketsPerFrame = 64)
        {
            if (_pendingConnectError != null)
            {
                var error = _pendingConnectError;
                _pendingConnectError = null;
                OnConnectFailed?.Invoke(error);
            }
            if (_pendingConnected)
            {
                _pendingConnected = false;
                OnConnected?.Invoke();
            }

            for (int i = 0; i < maxPacketsPerFrame && _incoming.TryDequeue(out var packet); i++)
                Dispatch(packet.Id, packet.Payload);

            if (_disconnectQueued)
            {
                _disconnectQueued = false;
                OnDisconnected?.Invoke();
            }
        }

        private void Dispatch(PacketId id, byte[] payload)
        {
            using (var ms = new MemoryStream(payload))
            using (var r = new BinaryReader(ms))
            {
                switch (id)
                {
                    case PacketId.RegisterResponse: OnRegisterResponse?.Invoke(RegisterResponse.Read(r)); break;
                    case PacketId.LoginResponse: OnLoginResponse?.Invoke(LoginResponse.Read(r)); break;
                    case PacketId.WorldSnapshot: OnSnapshot?.Invoke(WorldSnapshot.Read(r)); break;
                    case PacketId.PlayerJoined: OnPlayerJoined?.Invoke(PlayerJoined.Read(r)); break;
                    case PacketId.PlayerLeft: OnPlayerLeft?.Invoke(PlayerLeft.Read(r)); break;
                    case PacketId.ChatBroadcast: OnChat?.Invoke(ChatBroadcast.Read(r)); break;
                    case PacketId.ServerMessage: OnServerMessage?.Invoke(ServerMessage.Read(r)); break;
                    case PacketId.Pong: OnPong?.Invoke(Pong.Read(r)); break;
                    case PacketId.Kick: OnKicked?.Invoke(Kick.Read(r).Reason); break;
                    case PacketId.JobStarted: OnJobStarted?.Invoke(JobStarted.Read(r)); break;
                    case PacketId.JobCompleted: OnJobCompleted?.Invoke(JobCompleted.Read(r)); break;
                    case PacketId.JobCancelled: OnJobCancelled?.Invoke(JobCancelled.Read(r)); break;
                }
            }
        }

        // ---------- Отправка ----------

        private void Send(PacketId id, Action<BinaryWriter> writePayload)
        {
            if (!_connected) return;
            try
            {
                var frame = PacketFraming.Build(id, writePayload);
                _stream.Write(frame, 0, frame.Length);
            }
            catch (Exception)
            {
                _connected = false;
                _disconnectQueued = true;
            }
        }

        public void SendRegister(string username, string password) =>
            Send(PacketId.RegisterRequest, w => new RegisterRequest { Username = username, Password = password }.Write(w));

        public void SendLogin(string username, string password) =>
            Send(PacketId.LoginRequest, w => new LoginRequest
            {
                ProtocolVersion = GameConstants.ProtocolVersion,
                Username = username,
                Password = password,
            }.Write(w));

        public void SendState(Vec3 position, float yaw, MoveState moveState) =>
            Send(PacketId.PlayerStateUpdate, w => new PlayerStateUpdate
            {
                Position = position,
                Yaw = yaw,
                MoveState = moveState,
            }.Write(w));

        public void SendChat(string text) =>
            Send(PacketId.ChatSend, w => new ChatSend { Text = text }.Write(w));

        public void SendPing(long clientTimeMs) =>
            Send(PacketId.Ping, w => new Ping { ClientTimeMs = clientTimeMs }.Write(w));

        public void Disconnect()
        {
            _connected = false;
            try { _tcp?.Close(); } catch { }
            _tcp = null;
            _stream = null;
        }

        public void Dispose() => Disconnect();
    }
}
