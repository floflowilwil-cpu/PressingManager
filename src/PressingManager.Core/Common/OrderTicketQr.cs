using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PressingManager.Core.DTOs;

namespace PressingManager.Core.Common;

/// <summary>
/// Contenu du QR code du ticket de dépôt : nom de l'application, client, articles, total et dates
/// (comme le QR du reçu de paiement). Classe pure, facile à tester.
/// </summary>
public static partial class OrderTicketQr
{
    /// <summary>Au-delà, les articles restants sont résumés (« + N autres ») pour garder un QR lisible.</summary>
    public const int MaxItemLines = 12;

    private static readonly CultureInfo FrenchCulture = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");

    [GeneratedRegex(@"CMD-\d{8}-\d{4}", RegexOptions.IgnoreCase)]
    private static partial Regex OrderNumberRegex();

    public static string BuildPayload(OrderDetailsDto order, bool isEnglish = false)
    {
        ArgumentNullException.ThrowIfNull(order);

        var culture = isEnglish ? EnglishCulture : FrenchCulture;
        var dateTimeFormat = isEnglish ? "MM/dd/yyyy HH:mm" : "dd/MM/yyyy HH:mm";
        var dateFormat = isEnglish ? "MM/dd/yyyy" : "dd/MM/yyyy";

        var sb = new StringBuilder();
        sb.AppendLine("PRESSING MANAGER");
        sb.AppendLine(isEnglish
            ? $"Order: {order.OrderNumber}"
            : $"Commande: {order.OrderNumber}");
        sb.AppendLine(isEnglish
            ? $"Customer: {order.CustomerName}"
            : $"Client: {order.CustomerName}");

        if (!string.IsNullOrWhiteSpace(order.CustomerPhone))
        {
            sb.AppendLine(isEnglish
                ? $"Phone: {order.CustomerPhone.Trim()}"
                : $"Tel: {order.CustomerPhone.Trim()}");
        }

        sb.AppendLine(isEnglish ? "Items:" : "Articles:");
        foreach (var item in order.Items.Take(MaxItemLines))
        {
            sb.AppendLine($"- {item.Quantity} x {item.ItemType}");
        }

        if (order.Items.Count > MaxItemLines)
        {
            var more = order.Items.Count - MaxItemLines;
            sb.AppendLine(isEnglish ? $"- + {more} more" : $"- + {more} autre(s)");
        }

        sb.AppendLine($"Total: {MoneyFormatter.FormatFcfa(order.Total)}");
        sb.AppendLine($"Date: {order.CreatedAt.ToLocalTime().ToString(dateTimeFormat, culture)}");

        if (order.ExpectedDate is { } expected)
        {
            sb.Append(isEnglish
                ? $"Pick-up: {expected.ToString(dateFormat, culture)}"
                : $"Retrait: {expected.ToString(dateFormat, culture)}");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Recherche d'une commande : si le texte saisi ou « scanné » est le contenu complet d'un QR de ticket,
    /// on en extrait le numéro de commande ; sinon le texte est rendu tel quel (nettoyé).
    /// </summary>
    public static string NormalizeSearch(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return trimmed;
        }

        if (trimmed.Contains("PRESSING MANAGER", StringComparison.OrdinalIgnoreCase)
            && OrderNumberRegex().Match(trimmed) is { Success: true } match)
        {
            return match.Value.ToUpperInvariant();
        }

        return trimmed;
    }
}
