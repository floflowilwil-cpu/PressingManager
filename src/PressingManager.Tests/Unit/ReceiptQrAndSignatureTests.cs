using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;
using PressingManager.Infrastructure.Services;

namespace PressingManager.Tests.Unit;

public class ReceiptQrAndSignatureTests
{
    private static PaymentReceiptDto SampleReceipt(decimal amountPaid = 5000m, decimal remaining = 2500m) => new(
        ReceiptNumber: "REC-20261207-0012",
        PaymentId: 12,
        OrderId: 3,
        OrderNumber: "CMD-20261207-0003",
        CustomerName: "Awa Nkodo",
        OrderTotal: 7500m,
        AmountPaid: amountPaid,
        TotalPaidOnOrder: amountPaid,
        RemainingBalance: remaining,
        Method: PaymentMethod.Cash,
        MethodLabel: "Espèces",
        Reference: null,
        PaidAt: new DateTime(2026, 12, 7, 10, 30, 0, DateTimeKind.Utc),
        CashierName: "Paul Caissier");

    [Fact]
    public void ReceiptPdf_WithQrCodeAndSignatures_IsAValidPdf_InBothLanguages()
    {
        foreach (var english in new[] { false, true })
        {
            var bytes = PaymentReceiptPdfBuilder.BuildReceiptPdfBytes(SampleReceipt(), english);

            Assert.True(bytes.Length > 1000);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));

            // Le bloc de signatures ne doit pas faire déborder le reçu sur une 2e page.
            Assert.Contains("/Count 1", System.Text.Encoding.ASCII.GetString(bytes));
        }
    }

    [Fact]
    public void PressingStamp_IsAValidPngImage()
    {
        var png = PressingStamp.Png;

        Assert.True(png.Length > 100);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
    }

    [Fact]
    public void OrderTicketPdf_WithSignatureLines_IsAValidPdf()
    {
        var order = new OrderDetailsDto(
            Id: 1,
            OrderNumber: "CMD-20261207-0001",
            CustomerId: 2,
            CustomerName: "Awa Nkodo",
            CreatedAt: new DateTime(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc),
            ExpectedDate: new DateTime(2026, 12, 9),
            Status: OrderStatus.Received,
            Subtotal: 6000m,
            Discount: 500m,
            Fees: 0m,
            Total: 5500m,
            Notes: null,
            Items: new List<OrderItemDto> { new(1, 1, "Chemise", 3, 2000m, 6000m, null) },
            CustomerPhone: "699000000");

        var path = Path.Combine(Path.GetTempPath(), $"pressing-ticket-test-{Guid.NewGuid():N}.pdf");
        try
        {
            OrderTicketPdfBuilder.BuildTicketPdf(order, path, agentName: "Marie Agent");

            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length > 500);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
