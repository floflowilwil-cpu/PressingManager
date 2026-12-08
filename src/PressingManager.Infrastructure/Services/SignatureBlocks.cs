using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace PressingManager.Infrastructure.Services;

/// <summary>
/// Bloc de signatures commun au ticket de dépôt et au reçu de paiement :
/// à gauche une case vide que le client signe à la main ; à droite le cachet du pressing (logo),
/// les initiales « P.M » en guise de signature, puis le nom de l'agent ou du caissier.
/// </summary>
internal static class SignatureBlocks
{
    private const string Navy = "#0F2A4A";
    private const string Muted = "#64748B";

    public const string PressingInitials = "P.M";

    public static void Compose(
        IContainer container,
        bool isEnglish,
        string staffRole,
        string? staffName,
        float labelSize = 8f,
        float stampSize = 26f)
    {
        container.Row(row =>
        {
            row.RelativeItem().PaddingRight(6).Column(col =>
            {
                col.Item().Text(isEnglish ? "Customer signature" : "Signature du client")
                    .FontSize(labelSize).Bold().FontColor(Muted);
                col.Item().Height(stampSize + 12);
                col.Item().LineHorizontal(0.8f).LineColor(Navy);
            });

            row.RelativeItem().PaddingLeft(6).Column(col =>
            {
                col.Item().Text(isEnglish ? "Pressing stamp" : "Cachet du pressing")
                    .FontSize(labelSize).Bold().FontColor(Muted);
                col.Item().AlignCenter().Width(stampSize).Height(stampSize).Image(PressingStamp.Png);
                col.Item().AlignCenter().Text(PressingInitials)
                    .FontSize(labelSize + 1).Bold().Italic().FontColor(Navy);
                col.Item().LineHorizontal(0.8f).LineColor(Navy);

                if (!string.IsNullOrWhiteSpace(staffName))
                {
                    col.Item().PaddingTop(2).AlignCenter().Text($"{staffRole} : {staffName.Trim()}")
                        .FontSize(labelSize).FontColor(Navy);
                }
            });
        });
    }
}
