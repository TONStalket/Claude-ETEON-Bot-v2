using Eteon.Server.World;
using Eteon.Shared;

namespace Eteon.Server.Jobs;

public sealed class CourierOrder
{
    public required Vec3 Target { get; init; }
    public required int Payout { get; init; }
    public required string PointName { get; init; }
}

/// <summary>
/// Работа «Курьер»: выдаёт случайную точку доставки, оплата зависит от
/// дистанции. Точки лежат на «улицах» тестового города (свободные клетки
/// сетки застройки, см. SceneBuilder на клиенте).
/// </summary>
public static class CourierService
{
    private const int BasePayout = 150;
    private const float PayoutPerMeter = 6f;

    private static readonly (string Name, Vec3 Position)[] DeliveryPoints =
    {
        ("Рынок",       new Vec3(52f, 1f, 0f)),
        ("Порт",        new Vec3(0f, 1f, 52f)),
        ("Заправка",    new Vec3(-52f, 1f, 0f)),
        ("Больница",    new Vec3(0f, 1f, -52f)),
        ("Автовокзал",  new Vec3(52f, 1f, 52f)),
        ("Склад",       new Vec3(-52f, 1f, -52f)),
        ("Стройка",     new Vec3(104f, 1f, 0f)),
        ("Парк",        new Vec3(0f, 1f, -104f)),
    };

    /// <summary>Выдаёт заказ до точки, отличной от той, где игрок стоит сейчас.</summary>
    public static CourierOrder CreateOrder(PlayerEntity player)
    {
        var rng = Random.Shared;
        (string Name, Vec3 Position) point;
        do
        {
            point = DeliveryPoints[rng.Next(DeliveryPoints.Length)];
        }
        while (Vec3.Distance(point.Position, player.Position) < GameConstants.JobCompleteRadius * 2f);

        float distance = Vec3.Distance(player.Position, point.Position);
        return new CourierOrder
        {
            Target = point.Position,
            Payout = BasePayout + (int)(distance * PayoutPerMeter),
            PointName = point.Name,
        };
    }

    public static bool IsDelivered(PlayerEntity player, CourierOrder order) =>
        Vec3.Distance(player.Position, order.Target) <= GameConstants.JobCompleteRadius;
}
