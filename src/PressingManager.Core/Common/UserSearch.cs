using System.Globalization;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;

namespace PressingManager.Core.Common;

/// <summary>
/// Recherche dans la liste des comptes (fonction pure, testable).
/// Chaque mot saisi doit se retrouver dans le nom, l'identifiant ou le rôle ;
/// la casse et les accents sont ignorés (« role » trouve « Rôle »).
/// </summary>
public static class UserSearch
{
    public static IEnumerable<UserDto> Filter(
        IEnumerable<UserDto> users, string? query, Func<UserRole, string> roleLabel)
    {
        var terms = (query ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (terms.Length == 0)
        {
            return users;
        }

        return users.Where(user =>
        {
            var text = $"{user.FullName} {user.Username} {roleLabel(user.Role)}";
            return terms.All(term => Contains(text, term));
        });
    }

    private static bool Contains(string text, string term) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(
            text, term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
