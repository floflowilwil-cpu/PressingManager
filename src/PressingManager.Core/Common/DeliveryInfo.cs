namespace PressingManager.Core.Common;

/// <summary>
/// Livraison facultative : l'adresse est rangée en première ligne des notes de la commande
/// (« Livraison: adresse »), sans changement de base de données. Les frais de livraison
/// s'ajoutent aux frais de la commande.
/// </summary>
public static class DeliveryInfo
{
    public const string Prefix = "Livraison: ";

    /// <summary>Ajoute la ligne de livraison (si une adresse est donnée) devant les notes existantes.</summary>
    public static string? Compose(string? address, string? notes)
    {
        var addr = address?.Trim();
        var rest = notes?.Trim();

        if (string.IsNullOrEmpty(addr))
        {
            return string.IsNullOrEmpty(rest) ? null : rest;
        }

        var line = Prefix + addr.Replace('\r', ' ').Replace('\n', ' ');
        return string.IsNullOrEmpty(rest) ? line : line + "\n" + rest;
    }

    /// <summary>Adresse de livraison de la commande, ou null si le client vient récupérer lui-même.</summary>
    public static string? GetAddress(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return null;
        }

        var first = notes.Replace("\r", string.Empty).Split('\n')[0];
        return first.StartsWith(Prefix, StringComparison.Ordinal) && first.Length > Prefix.Length
            ? first[Prefix.Length..].Trim()
            : null;
    }

    /// <summary>Notes sans la ligne de livraison.</summary>
    public static string? GetPlainNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return null;
        }

        if (GetAddress(notes) is null)
        {
            return notes.Trim();
        }

        var lines = notes.Replace("\r", string.Empty).Split('\n').Skip(1);
        var rest = string.Join("\n", lines).Trim();
        return rest.Length == 0 ? null : rest;
    }
}
