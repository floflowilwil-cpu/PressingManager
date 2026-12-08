using System.Globalization;
using PressingManager.Core.DTOs;
using PressingManager.Core.Common;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PressingManager.Infrastructure.Services;

/// <summary>
/// Ticket de dépôt remis au client : numéro de commande, articles, date de retrait et QR code
/// (le QR contient l'application, le client, les articles, le total et les dates ; le numéro de commande
/// qu'il contient est reconnu par la recherche de l'onglet Commandes).
/// Format ticket 80 mm, QuestPDF (licence Community).
/// </summary>
public static class OrderTicketPdfBuilder
{
    private const string Navy = "#0F2A4A";
    private const string Muted = "#64748B";

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    static OrderTicketPdfBuilder()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static void BuildTicketPdf(OrderDetailsDto order, string filePath, bool isEnglish = false, string? agentName = null)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        CreateDocument(order, isEnglish, agentName).GeneratePdf(filePath);
    }

    public static byte[] BuildQrPng(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }

    private static IDocument CreateDocument(OrderDetailsDto order, bool isEnglish, string? agentName)
    {
        var culture = isEnglish ? English : French;
        var created = order.CreatedAt.ToLocalTime().ToString(isEnglish ? "MM/dd/yyyy HH:mm" : "dd/MM/yyyy HH:mm", culture);
        var expected = order.ExpectedDate?.ToString(isEnglish ? "MM/dd/yyyy" : "dd/MM/yyyy", culture) ?? "—";
        var qr = BuildQrPng(OrderTicketQr.BuildPayload(order, isEnglish));

        string T(string fr, string en) => isEnglish ? en : fr;

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                // Ticket 80 mm, hauteur adaptée au contenu.
                page.ContinuousSize(80, Unit.Millimetre);
                page.Margin(8);
                page.DefaultTextStyle(style => style.FontSize(9).FontColor(Navy));

                page.Content().Column(col =>
                {
                    col.Spacing(4);

                    col.Item().AlignCenter().Text("PRESSING MANAGER").FontSize(14).Bold();
                    col.Item().AlignCenter().Text(T("TICKET DE DÉPÔT", "DROP-OFF TICKET")).FontSize(9).SemiBold().FontColor(Muted);
                    col.Item().PaddingVertical(2).LineHorizontal(0.5f).LineColor(Muted);

                    col.Item().AlignCenter().Text(order.OrderNumber).FontSize(13).Bold();
                    col.Item().AlignCenter().Text(created).FontSize(8).FontColor(Muted);

                    col.Item().PaddingTop(4).Text(text =>
                    {
                        text.Span(T("Client : ", "Customer: ")).SemiBold();
                        text.Span(order.CustomerName);
                    });

                    if (!string.IsNullOrWhiteSpace(order.CustomerPhone))
                    {
                        col.Item().Text(text =>
                        {
                            text.Span(T("Tél : ", "Phone: ")).SemiBold();
                            text.Span(order.CustomerPhone!);
                        });
                    }

                    col.Item().PaddingVertical(2).LineHorizontal(0.5f).LineColor(Muted);

                    foreach (var item in order.Items)
                    {
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Text($"{item.Quantity} × {item.ItemType}");
                            row.AutoItem().Text(MoneyFormatter.FormatFcfa(item.LineTotal)).SemiBold();
                        });
                    }

                    col.Item().PaddingVertical(2).LineHorizontal(0.5f).LineColor(Muted);

                    if (order.Discount > 0m)
                    {
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Text(T("Remise", "Discount"));
                            row.AutoItem().Text("- " + MoneyFormatter.FormatFcfa(order.Discount));
                        });
                    }

                    if (order.Fees > 0m)
                    {
                        col.Item().Row(row =>
                        {
                            row.RelativeItem().Text(T("Frais", "Fees"));
                            row.AutoItem().Text(MoneyFormatter.FormatFcfa(order.Fees));
                        });
                    }

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text("TOTAL").Bold().FontSize(11);
                        row.AutoItem().Text(MoneyFormatter.FormatFcfa(order.Total)).Bold().FontSize(11);
                    });

                    col.Item().PaddingTop(4).AlignCenter().Text(text =>
                    {
                        text.Span(T("Retrait prévu le : ", "Pick-up on: ")).SemiBold();
                        text.Span(expected).Bold();
                    });

                    if (DeliveryInfo.GetAddress(order.Notes) is { } deliveryAddress)
                    {
                        col.Item().PaddingTop(2).AlignCenter().Text(text =>
                        {
                            text.Span(T("Livraison à : ", "Delivery to: ")).SemiBold();
                            text.Span(deliveryAddress);
                        });
                    }

                    col.Item().PaddingTop(6).AlignCenter().Width(90).Image(qr);

                    // Signatures : case client + cachet / P.M / nom de l'agent.
                    col.Item().PaddingTop(8).Element(c =>
                        SignatureBlocks.Compose(c, isEnglish, T("Agent", "Agent"), agentName, 7.5f, 24f));

                    col.Item().AlignCenter().Text(T("Merci de votre confiance !", "Thank you!")).FontSize(8).SemiBold();
                });
            });
        });
    }
}
