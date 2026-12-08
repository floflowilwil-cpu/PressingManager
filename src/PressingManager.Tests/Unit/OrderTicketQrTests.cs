using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;
using PressingManager.Infrastructure.Services;

namespace PressingManager.Tests.Unit;

public class OrderTicketQrTests
{
    private static OrderDetailsDto SampleOrder(int itemCount = 2) => new(
        Id: 3,
        OrderNumber: "CMD-20261208-0003",
        CustomerId: 1,
        CustomerName: "Awa Nkodo",
        CreatedAt: new DateTime(2026, 12, 8, 10, 30, 0, DateTimeKind.Utc),
        ExpectedDate: new DateTime(2026, 12, 10),
        Status: OrderStatus.Received,
        Subtotal: 3000m,
        Discount: 0m,
        Fees: 0m,
        Total: 3000m,
        Notes: null,
        Items: Enumerable.Range(1, itemCount)
            .Select(i => new OrderItemDto(i, 1, i == 1 ? "Chemise" : $"Article {i}", i == 1 ? 3 : 1, 1000m, 1000m * (i == 1 ? 3 : 1), null))
            .ToList(),
        CustomerPhone: "697425265");

    [Fact]
    public void BuildPayload_ContainsAppCustomerItemsTotalAndDates()
    {
        var payload = OrderTicketQr.BuildPayload(SampleOrder());

        Assert.StartsWith("PRESSING MANAGER", payload);
        Assert.Contains("Commande: CMD-20261208-0003", payload);
        Assert.Contains("Client: Awa Nkodo", payload);
        Assert.Contains("- 3 x Chemise", payload);
        Assert.Contains("Total:", payload);
        Assert.Contains("Date:", payload);
        Assert.Contains("Retrait: 10/12/2026", payload);
    }

    [Fact]
    public void BuildPayload_English_UsesEnglishLabels()
    {
        var payload = OrderTicketQr.BuildPayload(SampleOrder(), isEnglish: true);

        Assert.Contains("Order: CMD-20261208-0003", payload);
        Assert.Contains("Customer: Awa Nkodo", payload);
        Assert.Contains("Pick-up: 12/10/2026", payload);
    }

    [Fact]
    public void BuildPayload_SummarisesExtraItems_AndStillFitsInAQrCode()
    {
        var payload = OrderTicketQr.BuildPayload(SampleOrder(itemCount: 40));

        Assert.Contains("+ 28 autre(s)", payload);
        Assert.NotEmpty(OrderTicketPdfBuilder.BuildQrPng(payload));
    }

    [Theory]
    [InlineData("CMD-20261208-0003", "CMD-20261208-0003")]
    [InlineData("  cmd-20261208-0003 ", "cmd-20261208-0003")]
    [InlineData("Awa", "Awa")]
    public void NormalizeSearch_LeavesNormalTextUntouched(string input, string expected) =>
        Assert.Equal(expected, OrderTicketQr.NormalizeSearch(input));

    [Fact]
    public void NormalizeSearch_ExtractsOrderNumberFromScannedTicketContent() =>
        Assert.Equal("CMD-20261208-0003", OrderTicketQr.NormalizeSearch(OrderTicketQr.BuildPayload(SampleOrder())));
}
