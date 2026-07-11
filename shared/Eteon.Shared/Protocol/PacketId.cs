namespace Eteon.Shared.Protocol
{
    /// <summary>
    /// Идентификаторы пакетов. 1–63 — клиент → сервер, 64+ — сервер → клиент.
    /// Значения нельзя переиспользовать: только добавлять новые.
    /// </summary>
    public enum PacketId : byte
    {
        // Клиент -> Сервер
        RegisterRequest = 1,
        LoginRequest = 2,
        PlayerStateUpdate = 3,
        ChatSend = 4,
        Ping = 5,

        // Сервер -> Клиент
        RegisterResponse = 64,
        LoginResponse = 65,
        WorldSnapshot = 66,
        PlayerJoined = 67,
        PlayerLeft = 68,
        ChatBroadcast = 69,
        Pong = 70,
        ServerMessage = 71,
        Kick = 72,
        JobStarted = 73,
        JobCompleted = 74,
        JobCancelled = 75,
    }
}
