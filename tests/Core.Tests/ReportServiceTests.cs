using Core.Reports;

namespace Core.Tests;

public sealed class ReportServiceTests
{
    [Theory]
    [InlineData(10000, 3)]
    [InlineData(20000, 1)]
    [InlineData(50000, 0)]
    public void ExpensiveOrders_CountsOnlyAboveOrEqualThreshold(decimal threshold, int expectedCount)
    {
        var result = ReportService.ExpensiveOrders(TestData.Orders(), threshold);
        Assert.Equal(expectedCount, result.Count);
    }

    [Fact]
    public void TopByTotal_IsDeterministic()
    {
        // ORD-MID-A і ORD-MID-B мають однакову суму 10000, тому ORD-MID-A має бути перед ORD-MID-B
        var top = ReportService.TopByTotal(TestData.Orders(), 3);
        Assert.Equal(["ORD-BIG", "ORD-MID-A", "ORD-MID-B"], top.Select(x => x.Id));
    }
}
