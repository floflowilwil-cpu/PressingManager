using System.Text;
using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;
using PressingManager.Infrastructure.Services;

namespace PressingManager.Tests.Unit;

public class PaymentReceiptGeneratorTests
{
    [Fact]
    public void FormatReceiptNumber_FormatsDateAndPaddedId()
    {
        var date = new DateTime(2026, 11, 23, 14, 30, 0, DateTimeKind.Utc);

        Assert.Equal("REC-20261123-0007", PaymentReceiptGenerator.FormatReceiptNumber(date, 7));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void FormatReceiptNumber_RefusesNonPositivePaymentId(int invalidId)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PaymentReceiptGenerator.FormatReceiptNumber(DateTime.UtcNow, invalidId));
    }

    [Theory]
    [InlineData(PaymentMethod.Cash, "Espèces")]
    [InlineData(PaymentMethod.MtnMobileMoney, "MTN Mobile Money")]
    [InlineData(PaymentMethod.OrangeMoney, "Orange Money")]
    [InlineData(PaymentMethod.Other, "Autre")]
    public void GetMethodLabel_ReturnsFrenchLabel(PaymentMethod method, string expected)
    {
        Assert.Equal(expected, PaymentReceiptGenerator.GetMethodLabel(method));
    }

    [Theory]
    [InlineData(PaymentStatus.Valid, "Validé")]
    [InlineData(PaymentStatus.Cancelled, "Annulé")]
    [InlineData(PaymentStatus.Refunded, "Remboursé")]
    public void GetStatusLabel_ReturnsFrenchLabel(PaymentStatus status, string expected)
    {
        Assert.Equal(expected, PaymentReceiptGenerator.GetStatusLabel(status));
    }

    [Fact]
    public void BuildReceipt_And_FormatTextReceipt_HandlePartialAndFullPayments()
    {
        var paidAt = new DateTime(2026, 11, 23, 16, 45, 0, DateTimeKind.Utc);
        var payment = new PaymentDto(
            Id: 12,
            OrderId: 5,
            Amount: 3500m,
            PaidAt: paidAt,
            Method: PaymentMethod.MtnMobileMoney,
            Reference: "MTN-8899",
            Status: PaymentStatus.Valid,
            ReceivedByUserId: 2,
            CashSessionId: null,
            CancelReason: null,
            CancelledByUserId: null,
            CancelledAt: null);

        var partial = PaymentReceiptGenerator.BuildReceipt(
            payment, "CMD-20261123-0005", "Marie Claire", 10000m, 3500m, "Paul Caissier");

        Assert.Equal("REC-20261123-0012", partial.ReceiptNumber);
        Assert.Equal(6500m, partial.RemainingBalance);
        Assert.False(partial.IsFullyPaid);

        var partialText = PaymentReceiptGenerator.FormatTextReceipt(partial);
        Assert.Contains("REC-20261123-0012", partialText);
        Assert.Contains("MTN-8899", partialText);
        Assert.Contains("PAIEMENT PARTIEL", partialText);

        var full = PaymentReceiptGenerator.BuildReceipt(
            payment, "CMD-20261123-0005", "Marie Claire", 10000m, 10000m, "Paul Caissier");
        Assert.True(full.IsFullyPaid);
        Assert.Contains("SOLDE", PaymentReceiptGenerator.FormatTextReceipt(full));
    }

    [Fact]
    public void BuildReceiptPdf_WritesValidPdfFileWithQuestPdf()
    {
        var payment = new PaymentDto(
            Id: 21,
            OrderId: 9,
            Amount: 5000m,
            PaidAt: new DateTime(2026, 11, 24, 9, 0, 0, DateTimeKind.Utc),
            Method: PaymentMethod.OrangeMoney,
            Reference: "OM-7788",
            Status: PaymentStatus.Valid,
            ReceivedByUserId: 1,
            CashSessionId: null,
            CancelReason: null,
            CancelledByUserId: null,
            CancelledAt: null);

        var receipt = PaymentReceiptGenerator.BuildReceipt(
            payment, "CMD-20261124-0009", "Awa Nkodo", 5000m, 5000m, "Paul Caissier");

        var tempPdfPath = Path.Combine(Path.GetTempPath(), $"pressing-receipt-test-{Guid.NewGuid():N}.pdf");
        try
        {
            PaymentReceiptPdfBuilder.BuildReceiptPdf(receipt, tempPdfPath);

            Assert.True(File.Exists(tempPdfPath));
            var bytes = File.ReadAllBytes(tempPdfPath);
            Assert.True(bytes.Length > 500);
            Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        }
        finally
        {
            if (File.Exists(tempPdfPath))
            {
                File.Delete(tempPdfPath);
            }
        }
    }

    [Theory]
    [InlineData(PaymentMethod.Cash, "Cash")]
    [InlineData(PaymentMethod.MtnMobileMoney, "MTN Mobile Money")]
    [InlineData(PaymentMethod.OrangeMoney, "Orange Money")]
    [InlineData(PaymentMethod.Other, "Other")]
    public void GetMethodLabel_ReturnsEnglishLabel_WhenIsEnglishTrue(PaymentMethod method, string expected)
    {
        Assert.Equal(expected, PaymentReceiptGenerator.GetMethodLabel(method, isEnglish: true));
    }

    [Theory]
    [InlineData(PaymentStatus.Valid, "Validated")]
    [InlineData(PaymentStatus.Cancelled, "Cancelled")]
    [InlineData(PaymentStatus.Refunded, "Refunded")]
    public void GetStatusLabel_ReturnsEnglishLabel_WhenIsEnglishTrue(PaymentStatus status, string expected)
    {
        Assert.Equal(expected, PaymentReceiptGenerator.GetStatusLabel(status, isEnglish: true));
    }

    [Fact]
    public void FormatTextReceipt_WithEnglishEnabled_OutputsEnglishLabelsAndStatus()
    {
        var fullPayment = CreateSamplePayment(30, PaymentMethod.Cash, 5000m, "CASH-30");
        var fullReceipt = PaymentReceiptGenerator.BuildReceipt(
            fullPayment, "CMD-20261124-0012", "John Doe", 5000m, 5000m, "Paul Cashier");

        var englishFull = PaymentReceiptGenerator.FormatTextReceipt(fullReceipt, isEnglish: true);

        Assert.Contains("OFFICIAL PAYMENT RECEIPT", englishFull);
        Assert.Contains("Receipt No.", englishFull);
        Assert.Contains("Method        : Cash", englishFull);
        Assert.Contains("Order total   : 5,000.00", englishFull);
        Assert.Contains("PAID IN FULL", englishFull);
        Assert.Contains("Thank you for your business!", englishFull);
        Assert.DoesNotContain("RECU OFFICIEL", englishFull);
        Assert.DoesNotContain("Espèces", englishFull);

        var partialReceipt = PaymentReceiptGenerator.BuildReceipt(
            fullPayment with { Amount = 2000m }, "CMD-20261124-0012", "John Doe", 5000m, 2000m, "Paul Cashier");

        var englishPartial = PaymentReceiptGenerator.FormatTextReceipt(partialReceipt, isEnglish: true);

        Assert.Contains("PARTIAL PAYMENT", englishPartial);
        Assert.Contains("Balance due   : 3,000.00", englishPartial);
    }

    [Fact]
    public void BuildReceiptPdfBytes_WithEnglishEnabled_ReturnsValidPdfBytes()
    {
        var payment = CreateSamplePayment(31, PaymentMethod.Cash, 2500m, reference: null);
        var receipt = PaymentReceiptGenerator.BuildReceipt(
            payment, "CMD-20261124-0015", "Jane Doe", 5000m, 2500m, "Paul Cashier");

        var pdfBytes = PaymentReceiptPdfBuilder.BuildReceiptPdfBytes(receipt, isEnglish: true);

        Assert.NotNull(pdfBytes);
        Assert.True(pdfBytes.Length > 500);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdfBytes, 0, 4));
    }

    [Fact]
    public void BuildQrPayload_IncludesInvoiceReferenceDetails_InFrenchAndEnglish()
    {
        var paymentWithRef = CreateSamplePayment(32, PaymentMethod.MtnMobileMoney, 3500m, "MTN-2026-991");
        var receiptWithRef = PaymentReceiptGenerator.BuildReceipt(
            paymentWithRef, "CMD-20261124-0020", "Jean Dupont", 5000m, 3500m, "Paul Caissier");

        var frPayload = PaymentReceiptGenerator.BuildQrPayload(receiptWithRef, isEnglish: false);
        Assert.Contains("PRESSING MANAGER", frPayload);
        Assert.Contains("Facture: REC-20261124-0032", frPayload);
        Assert.Contains("Commande: CMD-20261124-0020", frPayload);
        Assert.Contains("Client: Jean Dupont", frPayload);
        Assert.Contains("Montant paye: 3 500 FCFA / 5 000 FCFA", frPayload);
        Assert.Contains("Reste: 1 500 FCFA (PAIEMENT PARTIEL)", frPayload);
        Assert.Contains("Mode: MTN Mobile Money", frPayload);
        Assert.Contains("Ref: MTN-2026-991", frPayload);

        var enPayload = PaymentReceiptGenerator.BuildQrPayload(receiptWithRef, isEnglish: true);
        Assert.Contains("Receipt: REC-20261124-0032", enPayload);
        Assert.Contains("Order: CMD-20261124-0020", enPayload);
        Assert.Contains("Customer: Jean Dupont", enPayload);
        Assert.Contains("Balance: 1 500 FCFA (PARTIAL PAYMENT)", enPayload);
        Assert.Contains("Method: MTN Mobile Money", enPayload);
        Assert.Contains("Ref: MTN-2026-991", enPayload);

        var cashPayment = CreateSamplePayment(33, PaymentMethod.Cash, 5000m, reference: null);
        var cashReceipt = PaymentReceiptGenerator.BuildReceipt(
            cashPayment, "CMD-20261124-0021", "Awa", 5000m, 5000m, "Paul Caissier");

        var cashPayload = PaymentReceiptGenerator.BuildQrPayload(cashReceipt, isEnglish: false);
        Assert.Contains("Facture: REC-20261124-0033", cashPayload);
        Assert.Contains("Reste: 0 FCFA (SOLDE)", cashPayload);
        Assert.DoesNotContain("Ref:", cashPayload);
    }

    [Fact]
    public void BuildQrPng_And_BuildReceiptPdfBytes_GenerateValidQrAndSinglePagePdf()
    {
        var payment = CreateSamplePayment(34, PaymentMethod.OrangeMoney, 7500m, "OM-2026-778899");
        var receipt = PaymentReceiptGenerator.BuildReceipt(
            payment, "CMD-20261124-0022", "Marie Claire", 7500m, 7500m, "Paul Caissier");

        var pngBytes = PaymentReceiptPdfBuilder.BuildQrPng(receipt, isEnglish: false);
        Assert.True(pngBytes.Length > 100);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, pngBytes[..4]);

        var frPdf = PaymentReceiptPdfBuilder.BuildReceiptPdfBytes(receipt, isEnglish: false);
        var enPdf = PaymentReceiptPdfBuilder.BuildReceiptPdfBytes(receipt, isEnglish: true);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(frPdf, 0, 4));
        Assert.Equal("%PDF", Encoding.ASCII.GetString(enPdf, 0, 4));
        Assert.True(frPdf.Length > 2000);
        Assert.True(enPdf.Length > 2000);
        Assert.Contains("/Count 1", Encoding.ASCII.GetString(frPdf));
        Assert.Contains("/Count 1", Encoding.ASCII.GetString(enPdf));
    }

    private static PaymentDto CreateSamplePayment(int id, PaymentMethod method, decimal amount, string? reference) =>
        new(
            Id: id,
            OrderId: 12,
            Amount: amount,
            PaidAt: new DateTime(2026, 11, 24, 10, 15, 0, DateTimeKind.Utc),
            Method: method,
            Reference: reference,
            Status: PaymentStatus.Valid,
            ReceivedByUserId: 1,
            CashSessionId: null,
            CancelReason: null,
            CancelledByUserId: null,
            CancelledAt: null);
}
