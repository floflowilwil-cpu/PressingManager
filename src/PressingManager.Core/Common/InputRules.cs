namespace PressingManager.Core.Common;

/// <summary>
/// Règles de saisie communes à tous les formulaires (fonctions pures, testables).
/// Chaque méthode retourne un message d'erreur destiné à l'utilisateur, ou null si la valeur est correcte.
/// </summary>
public static class InputRules
{
    public const int MinPhoneDigits = 8;
    public const int MaxPhoneDigits = 15;

    /// <summary>Caractère autorisé dans un nom de personne : lettres (accents compris), espace, tiret, apostrophe, point.</summary>
    public static bool IsPersonNameChar(char c) =>
        char.IsLetter(c) || c is ' ' or '-' or '\'' or '’' or '.';

    /// <summary>Caractère autorisé dans un numéro de téléphone saisi : chiffres, espace, + . - ( ).</summary>
    public static bool IsPhoneChar(char c) =>
        char.IsAsciiDigit(c) || c is ' ' or '+' or '-' or '.' or '(' or ')';

    public static bool ContainsLetter(string? value) => value?.Any(char.IsLetter) == true;

    /// <summary>Nom d'une personne : lettres uniquement (pas de chiffre ni de symbole).</summary>
    public static string? ValidatePersonName(string? value, string fieldLabel, int maxLength = 150)
    {
        var text = value?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return $"{fieldLabel} est obligatoire.";
        }

        if (text.Length > maxLength)
        {
            return $"{fieldLabel} ne doit pas dépasser {maxLength} caractères.";
        }

        if (!text.All(IsPersonNameChar) || !ContainsLetter(text))
        {
            return $"{fieldLabel} ne doit contenir que des lettres (pas de chiffre ni de symbole).";
        }

        return null;
    }

    /// <summary>Libellé libre (service, produit, catégorie, article) : chiffres permis, mais au moins une lettre.</summary>
    public static string? ValidateLabel(string? value, string fieldLabel, int maxLength)
    {
        var text = value?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return $"{fieldLabel} est obligatoire.";
        }

        if (text.Length > maxLength)
        {
            return $"{fieldLabel} ne doit pas dépasser {maxLength} caractères.";
        }

        return ContainsLetter(text)
            ? null
            : $"{fieldLabel} doit contenir au moins une lettre (des chiffres seuls ne sont pas acceptés).";
    }

    /// <summary>Numéro de téléphone : chiffres (avec + initial, espaces, tirets ou points), de 8 à 15 chiffres.</summary>
    public static string? ValidatePhone(string? value, string fieldLabel = "Le téléphone")
    {
        var text = value?.Trim();

        if (string.IsNullOrEmpty(text))
        {
            return $"{fieldLabel} est obligatoire.";
        }

        if (!text.All(IsPhoneChar) || text.LastIndexOf('+') > 0)
        {
            return $"{fieldLabel} ne doit contenir que des chiffres (le signe + est permis au début).";
        }

        var digits = text.Count(char.IsAsciiDigit);
        if (digits is < MinPhoneDigits or > MaxPhoneDigits)
        {
            return $"{fieldLabel} doit contenir entre {MinPhoneDigits} et {MaxPhoneDigits} chiffres.";
        }

        return null;
    }
}
