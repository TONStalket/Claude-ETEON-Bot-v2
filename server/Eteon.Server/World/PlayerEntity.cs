using Eteon.Shared;
using Eteon.Shared.Protocol;

namespace Eteon.Server.World;

/// <summary>Игрок, находящийся в мире (после успешного логина).</summary>
public sealed class PlayerEntity
{
    public required int Id { get; init; }
    public required string Username { get; init; }

    public Vec3 Position;
    public float Yaw;
    public MoveState MoveState;
    public int Money;

    /// <summary>Момент последнего принятого стейта — для валидации скорости.</summary>
    public DateTime LastStateUtc = DateTime.UtcNow;

    /// <summary>Активный заказ курьера; null — не работает.</summary>
    public Jobs.CourierOrder? ActiveOrder;
}
