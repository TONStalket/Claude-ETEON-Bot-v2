using Eteon.Server;

var config = ServerConfig.Load(args);

Console.WriteLine("=== ETEON RP Server ===");
Console.WriteLine($"Порт: {config.Port}, тикрейт: {Eteon.Shared.GameConstants.ServerTickRate} Гц");
Console.WriteLine($"Хранилище данных: {config.DataDirectory}");

var server = new GameServer(config);

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    server.Stop();
};

await server.RunAsync();
Console.WriteLine("Сервер остановлен.");
