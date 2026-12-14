using Core.Domain;

namespace Core.Tests;

internal static class TestData
{
    public static IReadOnlyList<Order> Orders()
    {
        var o1 = Order.Create("ORD-BIG", "Велике");
        o1.AddLine("Ноутбук", 30000m, 1);

        var o2 = Order.Create("ORD-MID-A", "Середнє A");
        o2.AddLine("Монітор", 10000m, 1);

        var o3 = Order.Create("ORD-MID-B", "Середнє B");
        o3.AddLine("Клавіатура", 10000m, 1);

        var o4 = Order.Create("ORD-SMALL", "Мале");
        o4.AddLine("Кабель", 500m, 1);

        return [o4, o3, o1, o2];
    }
}
