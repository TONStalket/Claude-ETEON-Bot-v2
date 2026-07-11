namespace Eteon.Shared
{
    /// <summary>
    /// Константы, общие для сервера и клиента. Меняя протокол,
    /// обязательно увеличивайте <see cref="ProtocolVersion"/>.
    /// </summary>
    public static class GameConstants
    {
        public const int ProtocolVersion = 1;

        public const int DefaultPort = 7777;

        /// <summary>Частота тиков сервера (снапшоты мира), Гц.</summary>
        public const int ServerTickRate = 20;

        /// <summary>Частота отправки состояния локального игрока клиентом, Гц.</summary>
        public const int ClientSendRate = 15;

        public const int MaxChatLength = 160;
        public const int MaxUsernameLength = 24;
        public const int MinUsernameLength = 3;
        public const int MinPasswordLength = 6;

        /// <summary>Максимально допустимая скорость пешехода, м/с (валидация на сервере).</summary>
        public const float MaxPedestrianSpeed = 14f;

        /// <summary>Стартовый капитал нового аккаунта.</summary>
        public const int StartingMoney = 5000;

        public static readonly Vec3 SpawnPoint = new Vec3(0f, 1f, 0f);
        public const float SpawnRadius = 4f;
    }
}
