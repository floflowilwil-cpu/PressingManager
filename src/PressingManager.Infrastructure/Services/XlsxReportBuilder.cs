using ClosedXML.Excel;
using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;

namespace PressingManager.Infrastructure.Services;

/// <summary>Rapport Excel (.xlsx) mis en forme : en-tête coloré, vraies dates, montants, statuts en couleur.</summary>
public static class XlsxReportBuilder
{
    public static void BuildOrdersReport(IReadOnlyList<OrderReportRow> rows, string description, string filePath)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("Rapport");

        ws.Cell(1, 1).Value = "Pressing Manager — " + description;
        ws.Range(1, 1, 1, 7).Merge();
        ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(XLColor.FromHtml("#0F2A4A"));

        var headers = new[] { "Numéro", "Date", "Client", "Statut", "Total", "Payé", "Solde" };
        const int headerRow = 3;
        for (var c = 0; c < headers.Length; c++)
        {
            ws.Cell(headerRow, c + 1).Value = headers[c];
        }

        var head = ws.Range(headerRow, 1, headerRow, 7);
        head.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
        head.Style.Fill.SetBackgroundColor(XLColor.FromHtml("#0864D9"));
        head.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
        ws.Range(headerRow, 5, headerRow, 7).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);

        var r = headerRow;
        foreach (var row in rows)
        {
            r++;
            ws.Cell(r, 1).Value = row.OrderNumber;
            ws.Cell(r, 2).Value = row.CreatedAt;
            ws.Cell(r, 3).Value = row.CustomerName;
            ws.Cell(r, 4).Value = OrderStatusLabels.ToFrench(row.Status);
            ws.Cell(r, 5).Value = row.Total;
            ws.Cell(r, 6).Value = row.AmountPaid;
            ws.Cell(r, 7).Value = row.Balance;

            ws.Cell(r, 2).Style.DateFormat.Format = "dd/MM/yyyy HH:mm";
            ws.Range(r, 5, r, 7).Style.NumberFormat.Format = "#,##0\" FCFA\"";

            var (back, fore) = row.Status switch
            {
                OrderStatus.Delivered => ("#DFF5E6", "#1E8449"),
                OrderStatus.Cancelled => ("#FDE2E0", "#C0392B"),
                OrderStatus.ReadyForPickup => ("#DCEBFD", "#0864D9"),
                _ => ("#FFF1D6", "#9A6700")
            };
            ws.Cell(r, 4).Style.Fill.SetBackgroundColor(XLColor.FromHtml(back));
            ws.Cell(r, 4).Style.Font.SetFontColor(XLColor.FromHtml(fore)).Font.SetBold();

            // Solde : rouge s'il reste à payer, vert si soldé.
            ws.Cell(r, 7).Style.Font.SetBold().Font.SetFontColor(
                XLColor.FromHtml(row.Balance > 0m && row.Status != OrderStatus.Cancelled ? "#C0392B" : "#1E8449"));

            if ((r - headerRow) % 2 == 0)
            {
                foreach (var c in new[] { 1, 2, 3, 5, 6, 7 })
                {
                    ws.Cell(r, c).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#F3F6FB"));
                }
            }
        }

        // Ligne de totaux (commandes annulées exclues).
        r++;
        var valid = rows.Where(x => x.Status != OrderStatus.Cancelled).ToList();
        ws.Cell(r, 4).Value = "TOTAL";
        ws.Cell(r, 5).Value = valid.Sum(x => x.Total);
        ws.Cell(r, 6).Value = valid.Sum(x => x.AmountPaid);
        ws.Cell(r, 7).Value = valid.Sum(x => x.Balance);
        ws.Range(r, 5, r, 7).Style.NumberFormat.Format = "#,##0\" FCFA\"";
        var total = ws.Range(r, 1, r, 7);
        total.Style.Font.SetBold();
        total.Style.Border.SetTopBorder(XLBorderStyleValues.Medium);

        var table = ws.Range(headerRow, 1, r - 1, 7);
        table.Style.Border.SetInsideBorder(XLBorderStyleValues.Thin).Border.SetInsideBorderColor(XLColor.FromHtml("#E2E8F0"));
        table.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorderColor(XLColor.FromHtml("#CBD5E1"));

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents();
        ws.Column(1).Width = Math.Max(ws.Column(1).Width, 20);
        ws.Column(2).Width = Math.Max(ws.Column(2).Width, 18);
        ws.Column(4).Width = Math.Max(ws.Column(4).Width, 20);
        ws.Column(1).Style.Alignment.WrapText = false;

        workbook.SaveAs(filePath);
    }
}
