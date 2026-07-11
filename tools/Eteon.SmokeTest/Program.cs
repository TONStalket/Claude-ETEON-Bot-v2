// End-to-end smoke-тест сервера ETEON RP.
// Подключает двух симулированных клиентов по настоящему TCP и проверяет:
// регистрацию, логин, снапшоты мира, движение, чат, валидацию скорости.
// Выход с кодом 0 — все проверки прошли.

using Eteon.Shared;
using Eteon.Shared.Protocol;
using Eteon.SmokeTest;

var host = args.Length > 0 ? args[0] : "127.0.0.1";
int port = args.Length > 1 ? int.Parse(args[1]) : GameConstants.DefaultPort;

int passed = 0;
void Check(bool condition, string name)
{
    if (!condition)
    {
        Console.WriteLine($"FAIL: {name}");
        Environment.Exit(1);
    }
    passed++;
    Console.WriteLine($"ok: {name}");
}

var suffix = Random.Shared.Next(100000, 999999).ToString();
var nameA = "smoke_a_" + suffix;
var nameB = "smoke_b_" + suffix;

using var clientA = new TestClient(host, port);
using var clientB = new TestClient(host, port);

// --- Регистрация ---
clientA.Send(PacketId.RegisterRequest, w => new RegisterRequest { Username = nameA, Password = "test123456" }.Write(w));
var regA = clientA.WaitFor(PacketId.RegisterResponse, RegisterResponse.Read);
Check(regA.Ok, "регистрация клиента A");

clientA.Send(PacketId.RegisterRequest, w => new RegisterRequest { Username = nameA, Password = "test123456" }.Write(w));
var regDup = clientA.WaitFor(PacketId.RegisterResponse, RegisterResponse.Read);
Check(!regDup.Ok, "повторная регистрация отклонена");

clientB.Send(PacketId.RegisterRequest, w => new RegisterRequest { Username = nameB, Password = "test123456" }.Write(w));
Check(clientB.WaitFor(PacketId.RegisterResponse, RegisterResponse.Read).Ok, "регистрация клиента B");

// --- Логин ---
clientA.Send(PacketId.LoginRequest, w => new LoginRequest
{
    ProtocolVersion = GameConstants.ProtocolVersion, Username = nameA, Password = "wrong-pass"
}.Write(w));
Check(!clientA.WaitFor(PacketId.LoginResponse, LoginResponse.Read).Ok, "неверный пароль отклонён");

clientA.Send(PacketId.LoginRequest, w => new LoginRequest
{
    ProtocolVersion = GameConstants.ProtocolVersion, Username = nameA, Password = "test123456"
}.Write(w));
var loginA = clientA.WaitFor(PacketId.LoginResponse, LoginResponse.Read);
Check(loginA.Ok, "логин клиента A");
Check(loginA.Money == GameConstants.StartingMoney, "стартовый баланс выдан");

clientB.Send(PacketId.LoginRequest, w => new LoginRequest
{
    ProtocolVersion = GameConstants.ProtocolVersion, Username = nameB, Password = "test123456"
}.Write(w));
var loginB = clientB.WaitFor(PacketId.LoginResponse, LoginResponse.Read);
Check(loginB.Ok, "логин клиента B");

// B должен узнать про A (PlayerJoined при логине или уже в мире).
var joined = clientB.WaitFor(PacketId.PlayerJoined, PlayerJoined.Read);
Check(joined.PlayerId == loginA.PlayerId, "клиент B видит клиента A");

// --- Движение и снапшоты ---
// Валидация скорости на сервере считает dt от момента логина: даём
// времени пройти, чтобы перемещение на ~2.2 м укладывалось в лимит.
Thread.Sleep(400);
var targetPos = loginA.SpawnPosition + new Vec3(2f, 0f, 1f);
clientA.Send(PacketId.PlayerStateUpdate, w => new PlayerStateUpdate
{
    Position = targetPos, Yaw = 90f, MoveState = MoveState.Run
}.Write(w));

var snapshot = clientB.WaitForSnapshotWhere(
    s => s.Updates.Any(p => p.PlayerId == loginA.PlayerId && Vec3.Distance(p.Position, targetPos) < 0.01f));
Check(snapshot.TotalOnline >= 2, "снапшот сообщает верный онлайн");
Check(true, "движение A дошло до B через дельта-снапшот");

// --- Валидация скорости (телепорт должен быть отклонён) ---
clientA.Send(PacketId.PlayerStateUpdate, w => new PlayerStateUpdate
{
    Position = targetPos + new Vec3(500f, 0f, 0f), Yaw = 0f, MoveState = MoveState.Run
}.Write(w));
var warn = clientA.WaitFor(PacketId.ServerMessage, ServerMessage.Read);
Check(warn.Text.Length > 0, "телепорт отклонён сервером");

// --- Чат ---
clientA.Send(PacketId.ChatSend, w => new ChatSend { Text = "привет из smoke-теста" }.Write(w));
var chat = clientB.WaitForChatFrom(loginA.PlayerId);
Check(chat.Text == "привет из smoke-теста", "чат доставлен клиенту B");

// --- Команда ---
clientA.Send(PacketId.ChatSend, w => new ChatSend { Text = "/money" }.Write(w));
var moneyMsg = clientA.WaitFor(PacketId.ServerMessage, ServerMessage.Read);
Check(moneyMsg.Text.Contains(GameConstants.StartingMoney.ToString()), "команда /money работает");

// --- Пинг ---
clientA.Send(PacketId.Ping, w => new Ping { ClientTimeMs = 12345 }.Write(w));
Check(clientA.WaitFor(PacketId.Pong, Pong.Read).ClientTimeMs == 12345, "ping/pong");

// --- Работа «Курьер» ---
var currentPos = targetPos; // серверная позиция A после принятого движения

clientA.Send(PacketId.ChatSend, w => new ChatSend { Text = "/job stop" }.Write(w));
Check(clientA.WaitFor(PacketId.ServerMessage, ServerMessage.Read).Text.Contains("не работаете"),
    "/job stop без смены отклонён");

clientA.Send(PacketId.ChatSend, w => new ChatSend { Text = "/job start" }.Write(w));
var job = clientA.WaitFor(PacketId.JobStarted, JobStarted.Read);
Check(job.Payout > 0 && job.PointName.Length > 0, "заказ курьера выдан");

// Идём к точке доставки «пешком», не превышая серверный лимит скорости.
WalkTo(clientA, ref currentPos, job.TargetPosition);

var completed = clientA.WaitFor(PacketId.JobCompleted, JobCompleted.Read);
Check(completed.Payout == job.Payout, "оплата совпадает с заказом");
Check(completed.NewBalance == GameConstants.StartingMoney + job.Payout, "баланс увеличился на оплату");

// Сервер сразу выдаёт следующий заказ; завершаем смену.
var nextJob = clientA.WaitFor(PacketId.JobStarted, JobStarted.Read);
Check(nextJob.PointName.Length > 0, "следующий заказ выдан автоматически");

clientA.Send(PacketId.ChatSend, w => new ChatSend { Text = "/job stop" }.Write(w));
clientA.WaitFor(PacketId.JobCancelled, JobCancelled.Read);
Check(true, "смена завершена по /job stop");

Console.WriteLine($"\nВсе проверки пройдены: {passed}");
return 0;

// Шагает к цели пакетами состояния, укладываясь в серверный лимит скорости.
static void WalkTo(TestClient client, ref Vec3 position, Vec3 target)
{
    const float stepSize = 0.8f;
    while (Vec3.Distance(position, target) > 2f)
    {
        var delta = target - position;
        float distance = delta.Magnitude;
        position += delta * (MathF.Min(stepSize, distance) / distance);

        var pos = position;
        client.Send(PacketId.PlayerStateUpdate, w => new PlayerStateUpdate
        {
            Position = pos, Yaw = 0f, MoveState = MoveState.Run
        }.Write(w));
        Thread.Sleep(60);
    }
}
