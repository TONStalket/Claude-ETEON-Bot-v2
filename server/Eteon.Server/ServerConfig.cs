using Eteon.Shared;

namespace Eteon.Server;

public sealed class ServerConfig
{
    public int Port { get; init; } = GameConstants.DefaultPort;
    public string DataDirectory { get; init; } = "data";
    public int MaxPlayers { get; init; } = 200;

    /// <summary>Простейший разбор аргументов: --port 7777 --data ./data --max-players 200</summary>
    public static ServerConfig Load(string[] args)
    {
        int port = GameConstants.DefaultPort;
        string dataDir = "data";
        int maxPlayers = 200;

        for (int i = 0; i < args.Length - 1; i++)
        {
            switch (args[i])
            {
                case "--port":
                    port = int.Parse(args[i + 1]);
                    break;
                case "--data":
                    dataDir = args[i + 1];
                    break;
                case "--max-players":
                    maxPlayers = int.Parse(args[i + 1]);
                    break;
            }
        }

        return new ServerConfig { Port = port, DataDirectory = dataDir, MaxPlayers = maxPlayers };
    }
}
