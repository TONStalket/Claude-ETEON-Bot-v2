using System.Collections.Generic;
using Eteon.Client.Net;
using Eteon.Client.UI;
using Eteon.Client.Util;
using Eteon.Shared;
using Eteon.Shared.Protocol;
using UnityEngine;

namespace Eteon.Client.Game
{
    /// <summary>
    /// Точка входа клиента. Добавьте этот компонент на пустой GameObject
    /// в пустой сцене и нажмите Play: окружение, UI и сеть собираются
    /// автоматически, ручная настройка сцены не нужна.
    /// </summary>
    public sealed class EteonGame : MonoBehaviour
    {
        private NetworkClient _net;
        private LoginScreen _loginScreen;
        private HudScreen _hud;
        private ThirdPersonCamera _camera;

        private LocalPlayerController _localPlayer;
        private int _localPlayerId = -1;
        private readonly Dictionary<int, RemotePlayer> _remotePlayers = new Dictionary<int, RemotePlayer>();
        private readonly Dictionary<int, string> _knownNames = new Dictionary<int, string>();

        private float _nextSendTime;
        private float _nextPingTime;

        private void Awake()
        {
            Application.targetFrameRate = 60;

            SceneBuilder.BuildTestCity();

            var cameraGo = new GameObject("MainCamera");
            cameraGo.tag = "MainCamera";
            cameraGo.AddComponent<Camera>();
            cameraGo.AddComponent<AudioListener>();
            _camera = cameraGo.AddComponent<ThirdPersonCamera>();
            cameraGo.transform.position = new Vector3(0f, 12f, -18f);
            cameraGo.transform.LookAt(Vector3.zero);

            var canvas = UiBuilder.CreateCanvas();
            _hud = new HudScreen(canvas.transform);
            _hud.Hide();
            _hud.OnChatSubmitted += text => _net.SendChat(text);

            _loginScreen = new LoginScreen(canvas.transform);
            _loginScreen.OnLoginClicked += HandleLoginClicked;
            _loginScreen.OnRegisterClicked += HandleRegisterClicked;

            _net = new NetworkClient();
            WireNetworkEvents();
        }

        private void WireNetworkEvents()
        {
            _net.OnConnectFailed += error =>
            {
                _loginScreen.SetBusy(false);
                _loginScreen.SetStatus($"Не удалось подключиться: {error}", isError: true);
            };
            _net.OnDisconnected += HandleDisconnected;
            _net.OnRegisterResponse += response =>
            {
                _loginScreen.SetBusy(false);
                _loginScreen.SetStatus(response.Ok ? "Аккаунт создан — нажмите «Войти»." : response.Error, !response.Ok);
            };
            _net.OnLoginResponse += HandleLoginResponse;
            _net.OnSnapshot += HandleSnapshot;
            _net.OnPlayerJoined += HandlePlayerJoined;
            _net.OnPlayerLeft += HandlePlayerLeft;
            _net.OnChat += chat => _hud.AddChatLine(chat.SenderId == 0
                ? $"<color=#8fd3ff>[{chat.SenderName}]</color> {chat.Text}"
                : $"<color=#ffd479>{chat.SenderName}:</color> {chat.Text}");
            _net.OnServerMessage += msg => _hud.AddChatLine($"<color=#8fd3ff>{msg.Text}</color>");
            _net.OnPong += pong =>
            {
                int rtt = (int)(NowMs() - pong.ClientTimeMs);
                _hud.SetPing(rtt);
            };
            _net.OnKicked += reason =>
            {
                HandleDisconnected();
                _loginScreen.SetStatus($"Отключены: {reason}", isError: true);
            };
        }

        // ---------- Логин ----------

        private string _pendingUsername;
        private string _pendingPassword;
        private bool _pendingIsRegister;

        private void HandleLoginClicked(string host, int port, string username, string password) =>
            StartConnect(host, port, username, password, isRegister: false);

        private void HandleRegisterClicked(string host, int port, string username, string password) =>
            StartConnect(host, port, username, password, isRegister: true);

        private void StartConnect(string host, int port, string username, string password, bool isRegister)
        {
            _pendingUsername = username;
            _pendingPassword = password;
            _pendingIsRegister = isRegister;

            _loginScreen.SetBusy(true);
            _loginScreen.SetStatus("Подключение…");

            if (_net.IsConnected)
            {
                SendAuth();
                return;
            }

            _net.OnConnected += SendAuthOnce;
            _net.Connect(host, port);
        }

        private void SendAuthOnce()
        {
            _net.OnConnected -= SendAuthOnce;
            SendAuth();
        }

        private void SendAuth()
        {
            if (_pendingIsRegister)
                _net.SendRegister(_pendingUsername, _pendingPassword);
            else
                _net.SendLogin(_pendingUsername, _pendingPassword);
        }

        private void HandleLoginResponse(LoginResponse response)
        {
            _loginScreen.SetBusy(false);
            if (!response.Ok)
            {
                _loginScreen.SetStatus(response.Error, isError: true);
                return;
            }

            _localPlayerId = response.PlayerId;
            _knownNames[response.PlayerId] = _pendingUsername;

            var avatar = PlayerAvatar.Create(_pendingUsername, new Color(0.3f, 0.8f, 1f));
            avatar.transform.position = response.SpawnPosition.ToUnity();
            _localPlayer = avatar.AddComponent<LocalPlayerController>();
            _localPlayer.Joystick = _hud.Joystick;
            _localPlayer.CameraTransform = _camera.transform;
            _localPlayer.IsInputBlocked = () => _hud.IsChatFocused;
            _camera.Target = avatar.transform;

            _loginScreen.Hide();
            _hud.Show();
            _hud.SetMoney(response.Money);
            _hud.AddChatLine("<color=#8fd3ff>Добро пожаловать в ETEON RP! /help — команды.</color>");
        }

        private void HandleDisconnected()
        {
            if (_localPlayer != null)
                Destroy(_localPlayer.gameObject);
            _localPlayer = null;
            _localPlayerId = -1;

            foreach (var remote in _remotePlayers.Values)
                Destroy(remote.gameObject);
            _remotePlayers.Clear();
            _knownNames.Clear();

            _hud.Hide();
            _loginScreen.Show();
            _loginScreen.SetBusy(false);
            _loginScreen.SetStatus("Соединение потеряно.", isError: true);
        }

        // ---------- Мир ----------

        private void HandlePlayerJoined(PlayerJoined joined)
        {
            _knownNames[joined.PlayerId] = joined.Username;
            if (joined.PlayerId == _localPlayerId || _remotePlayers.ContainsKey(joined.PlayerId))
                return;
            SpawnRemote(joined.PlayerId, joined.Username, joined.Position.ToUnity(), joined.Yaw);
        }

        private void HandlePlayerLeft(PlayerLeft left)
        {
            if (_remotePlayers.TryGetValue(left.PlayerId, out var remote))
            {
                Destroy(remote.gameObject);
                _remotePlayers.Remove(left.PlayerId);
            }
            _knownNames.Remove(left.PlayerId);
        }

        private void HandleSnapshot(WorldSnapshot snapshot)
        {
            _hud.SetOnline(snapshot.Players.Count);

            foreach (var entry in snapshot.Players)
            {
                if (entry.PlayerId == _localPlayerId)
                    continue;

                if (!_remotePlayers.TryGetValue(entry.PlayerId, out var remote))
                {
                    var name = _knownNames.TryGetValue(entry.PlayerId, out var known) ? known : $"Игрок {entry.PlayerId}";
                    remote = SpawnRemote(entry.PlayerId, name, entry.Position.ToUnity(), entry.Yaw);
                }
                remote.ApplySnapshot(entry.Position, entry.Yaw, entry.MoveState);
            }
        }

        private RemotePlayer SpawnRemote(int playerId, string username, Vector3 position, float yaw)
        {
            var avatar = PlayerAvatar.Create(username, new Color(1f, 0.55f, 0.35f));
            var remote = avatar.AddComponent<RemotePlayer>();
            remote.Initialize(playerId, username, position, yaw);
            _remotePlayers[playerId] = remote;
            return remote;
        }

        // ---------- Цикл ----------

        private void Update()
        {
            _net.Pump();

            if (_localPlayer != null && _net.IsConnected)
            {
                if (Time.time >= _nextSendTime)
                {
                    _nextSendTime = Time.time + 1f / GameConstants.ClientSendRate;
                    _net.SendState(_localPlayer.SharedPosition, _localPlayer.Yaw, _localPlayer.CurrentMoveState);
                }
                if (Time.time >= _nextPingTime)
                {
                    _nextPingTime = Time.time + 2f;
                    _net.SendPing(NowMs());
                }
            }
        }

        private static long NowMs() => System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private void OnDestroy() => _net?.Dispose();
    }
}
