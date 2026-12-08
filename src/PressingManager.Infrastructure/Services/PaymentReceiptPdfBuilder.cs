using System.Globalization;
using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PressingManager.Infrastructure.Services;

/// <summary>
/// Construit le recu officiel de paiement au format PDF avec QuestPDF (licence Community).
/// </summary>
public static class PaymentReceiptPdfBuilder
{
    private const string Navy = "#0F2A4A";
    private const string Turquoise = "#14B8A6";
    private const string Emerald = "#10B981";
    private const string EmeraldLight = "#ECFDF5";
    private const string Amber = "#D97706";
    private const string AmberLight = "#FEF3C7";
    private const string SlateLight = "#F8FAFC";
    private const string BorderGrey = "#E2E8F0";

    private static readonly CultureInfo FrenchCulture = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");

    static PaymentReceiptPdfBuilder()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static void BuildReceiptPdf(PaymentReceiptDto receipt, string filePath, bool isEnglish = false)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        CreateDocument(receipt, isEnglish).GeneratePdf(filePath);
    }

    public static byte[] BuildReceiptPdfBytes(PaymentReceiptDto receipt, bool isEnglish = false)
    {
        ArgumentNullException.ThrowIfNull(receipt);

        return CreateDocument(receipt, isEnglish).GeneratePdf();
    }

    public static byte[] BuildQrPng(PaymentReceiptDto receipt, bool isEnglish = false)
    {
        ArgumentNullException.ThrowIfNull(receipt);

        return OrderTicketPdfBuilder.BuildQrPng(PaymentReceiptGenerator.BuildQrPayload(receipt, isEnglish));
    }

    private static IDocument CreateDocument(PaymentReceiptDto receipt, bool isEnglish)
    {
        var statusText = isEnglish
            ? (receipt.IsFullyPaid ? "PAID IN FULL" : "PARTIAL PAYMENT")
            : (receipt.IsFullyPaid ? "COMMANDE SOLDEE" : "PAIEMENT PARTIEL");
        var statusBg = receipt.IsFullyPaid ? EmeraldLight : AmberLight;
        var statusColor = receipt.IsFullyPaid ? Emerald : Amber;
        var culture = isEnglish ? EnglishCulture : FrenchCulture;
        var dateFormat = isEnglish ? "MM/dd/yyyy HH:mm" : "dd/MM/yyyy HH:mm";
        var localDateText = receipt.PaidAt.ToLocalTime().ToString(dateFormat, culture);
        var methodLabel = PaymentReceiptGenerator.GetMethodLabel(receipt.Method, isEnglish);
        var qrPng = BuildQrPng(receipt, isEnglish);

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(24);
                page.DefaultTextStyle(style => style.FontSize(10).FontColor(Navy));

                page.Header().Background(Navy).Padding(14).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("PRESSING MANAGER")
                            .FontSize(15).Bold().FontColor(Colors.White);
                        col.Item().Text(isEnglish ? "OFFICIAL PAYMENT RECEIPT" : "RECU OFFICIEL DE PAIEMENT")
                            .FontSize(9).SemiBold().FontColor(Turquoise);
                    });

                    row.AutoItem().AlignMiddle().Background(Turquoise).PaddingHorizontal(10).PaddingVertical(5)
                        .Text(receipt.ReceiptNumber)
                        .FontSize(9).Bold().FontColor(Colors.White);
                });

                page.Content().PaddingVertical(4).Column(column =>
                {
                    column.Spacing(8);

                    // Bandeau de validation visuelle
                    column.Item().Background(EmeraldLight).Border(1).BorderColor("#A7F3D0").Padding(12).Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text(isEnglish ? "PAYMENT SUCCESSFULLY VALIDATED" : "PAIEMENT VALIDE AVEC SUCCES")
                                .FontSize(12).Bold().FontColor("#065F46");
                            col.Item().Text(isEnglish ? $"Recorded on {localDateText}" : $"Enregistre le {localDateText}")
                                .FontSize(9).FontColor("#047857");
                        });

                        row.AutoItem().AlignMiddle().Background(statusBg).Border(1).BorderColor(statusColor)
                            .PaddingHorizontal(8).PaddingVertical(4)
                            .Text(statusText).FontSize(8).Bold().FontColor(statusColor);
                    });

                    // Informations client / commande / paiement
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn();
                            cols.RelativeColumn();
                        });

                        InfoCell(table.Cell(), isEnglish ? "CUSTOMER" : "CLIENT", receipt.CustomerName);
                        InfoCell(table.Cell(), isEnglish ? "ORDER NO." : "N° COMMANDE", receipt.OrderNumber);
                        InfoCell(table.Cell(), isEnglish ? "PAYMENT METHOD" : "MODE DE PAIEMENT", methodLabel);
                        InfoCell(table.Cell(), isEnglish ? "CASHIER" : "CAISSIER", receipt.CashierName);

                        if (!string.IsNullOrWhiteSpace(receipt.Reference))
                        {
                            InfoCell(table.Cell().ColumnSpan(2), isEnglish ? "TRANSACTION REFERENCE" : "REFERENCE TRANSACTION", receipt.Reference);
                        }
                    });

                    // Tableau financier
                    column.Item().Background(SlateLight).Border(1).BorderColor(BorderGrey).Padding(12).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn();
                            cols.ConstantColumn(115);
                        });

                        AmountRow(table, isEnglish ? "Order total" : "Total de la commande", FormatAmount(receipt.OrderTotal, isEnglish), false, Navy);
                        AmountRow(table, isEnglish ? "Amount paid (this receipt)" : "Montant verse (ce recu)", FormatAmount(receipt.AmountPaid, isEnglish), true, Emerald);
                        AmountRow(table, isEnglish ? "Total paid to date" : "Total deja paye", FormatAmount(receipt.TotalPaidOnOrder, isEnglish), false, Navy);
                        AmountRow(table, isEnglish ? "Remaining balance" : "Solde restant a payer", FormatAmount(receipt.RemainingBalance, isEnglish), true, statusColor);
                    });

                    column.Item().Background(SlateLight).Border(1).BorderColor(BorderGrey).Padding(8).Row(row =>
                    {
                        row.AutoItem().Background(Colors.White).Border(1).BorderColor(BorderGrey).Padding(4)
                            .Width(68).Image(qrPng);

                        row.RelativeItem().PaddingLeft(12).AlignMiddle().Column(col =>
                        {
                            col.Spacing(3);
                            col.Item().Text(isEnglish ? "QR CODE — INVOICE REFERENCE" : "CODE QR — RÉFÉRENCE FACTURE")
                                .FontSize(8.5f).Bold().FontColor(Navy);
                            col.Item().Text($"{receipt.ReceiptNumber}  •  {receipt.OrderNumber}")
                                .FontSize(9).SemiBold().FontColor(Turquoise);
                            col.Item().Text(isEnglish
                                    ? "Scan this QR code to verify the official reference of this invoice."
                                    : "Scannez ce QR code pour vérifier les références officielles de cette facture.")
                                .FontSize(8).FontColor("#64748B");
                        });
                    });

                    // Signatures : case client + cachet / P.M / nom du caissier (comme sur le ticket de dépôt).
                    column.Item().Element(c =>
                        SignatureBlocks.Compose(c, isEnglish, isEnglish ? "Cashier" : "Caissier", receipt.CashierName));
                });

                page.Footer().AlignCenter().Column(col =>
                {
                    col.Item().LineHorizontal(0.5f).LineColor(BorderGrey);
                    col.Item().PaddingTop(6).AlignCenter()
                        .Text(isEnglish ? "Thank you for your business! Please keep this receipt." : "Merci pour votre confiance ! Conservez ce justificatif.")
                        .FontSize(9).SemiBold().FontColor(Turquoise);
                });
            });
        });
    }

    private static string FormatAmount(decimal amount, bool isEnglish) =>
        isEnglish ? amount.ToString("N2", EnglishCulture) : MoneyFormatter.Format(amount);

    private static void InfoCell(IContainer cell, string label, string value)
    {
        cell.PaddingVertical(4).PaddingRight(8).Column(col =>
        {
            col.Item().Text(label).FontSize(8).Bold().FontColor("#64748B");
            col.Item().Text(value).FontSize(10).SemiBold().FontColor(Navy);
        });
    }

    private static void AmountRow(TableDescriptor table, string label, string formattedAmount, bool highlight, string amountColor)
    {
        var labelText = table.Cell().PaddingVertical(3).Text(label).FontSize(highlight ? 11 : 9.5f);
        if (highlight)
        {
            labelText.Bold();
        }

        var valueText = table.Cell().PaddingVertical(3).AlignRight().Text(formattedAmount)
            .FontSize(highlight ? 12 : 9.5f).FontColor(amountColor);
        if (highlight)
        {
            valueText.Bold();
        }
    }
}
